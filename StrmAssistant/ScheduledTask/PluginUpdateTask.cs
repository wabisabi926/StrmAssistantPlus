using MediaBrowser.Common.Net;
using MediaBrowser.Model.Activity;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Net;
using MediaBrowser.Model.Tasks;
using StrmAssistant.Common;
using StrmAssistant.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.ScheduledTask
{
    /// <summary>
    /// 神医助手在线更新：每周检查官方 GitHub Release，发现新版本时自动下载、校验并替换本插件 DLL，
    /// 只保留最近一份旧版备份，更新后提示重启 Emby（不自动重启）。
    /// 跨主版本同样更新，但替换前会校验新 DLL 要求的最低 Emby 版本，不满足时只通知。
    /// </summary>
    public class PluginUpdateTask : IScheduledTask
    {
        // 在线更新备份保留份数：已有手工 .bak 也会被清理，只留最新一份。
        internal const int BackupRetentionCount = 1;

        private readonly IActivityManager _activityManager;

        public PluginUpdateTask(IActivityManager activityManager)
        {
            _activityManager = activityManager;
        }

        public string Key => "PluginUpdateTask";

        public string Name =>
            Resources.ResourceManager.GetString("PluginUpdateTask_Name_Check_Plugin_Updates",
                Plugin.Instance.DefaultUICulture);

        public string Description => Resources.ResourceManager.GetString(
            "PluginUpdateTask_Description_Checks_GitHub_Releases_and_optionally_updates",
            Plugin.Instance.DefaultUICulture);

        public string Category => Resources.ResourceManager.GetString("ScheduledTask_Category_PluginUpdate",
            Plugin.Instance.DefaultUICulture);

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
        {
            yield return new TaskTriggerInfo
            {
                Type = TaskTriggerInfo.TriggerWeekly,
                DayOfWeek = (DayOfWeek)new Random().Next(7),
                TimeOfDayTicks = TimeSpan.FromMinutes(new Random().Next(24 * 4) * 15).Ticks
            };
        }

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            progress.Report(0);

            if (!Plugin.IsPluginEnabled)
            {
                progress.Report(100);
                return;
            }

            var currentVersion = PluginUpdateService.ParseVersion(Plugin.Instance.CurrentVersion);
            string tempFile = null;
            var keepTempFile = false;

            try
            {
                var release = await GetLatestReleaseAsync(cancellationToken).ConfigureAwait(false);
                progress.Report(20);

                var latestVersion = PluginUpdateService.ParseVersion(release?.TagName);
                if (latestVersion == null)
                {
                    throw new InvalidOperationException(Resources.PluginUpdate_Error_NoVersion);
                }

                if (!PluginUpdateService.IsNewer(currentVersion, latestVersion))
                {
                    Plugin.Instance.Logger.Info($"PluginUpdate - 已是最新版本 {currentVersion}");
                    progress.Report(100);
                    return;
                }

                var localDll = ResolveLocalDll();
                if (string.IsNullOrEmpty(localDll))
                {
                    throw new InvalidOperationException(Resources.PluginUpdate_Error_CurrentDllNotFound);
                }

                // 更新已落盘但 Emby 尚未重启：内存里仍是旧版本，避免再次替换把上一版备份顶掉。
                var onDiskVersion = PluginUpdateService.ReadAssemblyVersion(localDll);
                if (onDiskVersion != null && onDiskVersion >= latestVersion)
                {
                    Plugin.Instance.Logger.Info(
                        $"PluginUpdate - 磁盘上的插件已是 {onDiskVersion}，等待重启 Emby 生效");
                    progress.Report(100);
                    return;
                }

                if (release.FromPageFallback)
                {
                    // 回退页面只有版本号，没有摘要，安全起见只通知手动更新
                    var manualMessage = string.Format(Resources.PluginUpdate_Notify_ManualUpdateRequired, latestVersion);
                    Notify(manualMessage);
                    LogActivity(Resources.PluginUpdate_Activity_UpdateAvailable, manualMessage, LogSeverity.Warn);
                    Plugin.Instance.Logger.Warn(
                        $"PluginUpdate - GitHub API 限流回退，缺少校验信息，跳过自动更新 {latestVersion}");
                    progress.Report(100);
                    return;
                }

                var asset = PluginUpdateService.SelectAsset(release.Assets, latestVersion);
                if (asset == null)
                {
                    throw new InvalidOperationException(
                        string.Format(Resources.PluginUpdate_Error_NoAsset, latestVersion));
                }

                PluginUpdateService.RequireSha256Digest(asset);

                tempFile = Path.Combine(Path.GetDirectoryName(localDll) ?? string.Empty,
                    "." + Path.GetFileName(localDll) + ".update-" + Guid.NewGuid().ToString("N") + ".tmp");

                await DownloadAsync(asset, tempFile, cancellationToken).ConfigureAwait(false);
                progress.Report(60);

                VerifyDownload(asset, tempFile, currentVersion, latestVersion);
                progress.Report(75);

                if (!PluginUpdateService.IsSameMajor(currentVersion, latestVersion))
                {
                    var currentEmbyVersion = Plugin.Instance.ApplicationHost?.ApplicationVersion;
                    if (currentEmbyVersion == null ||
                        !PluginUpdateService.TryReadMinEmbyVersion(tempFile, out var minEmbyVersion))
                    {
                        throw new InvalidOperationException(Resources.PluginUpdate_Error_MinEmbyUnreadable);
                    }

                    if (currentEmbyVersion < minEmbyVersion)
                    {
                        var message = string.Format(Resources.PluginUpdate_Notify_EmbyRequired,
                            latestVersion, minEmbyVersion, currentEmbyVersion);
                        Notify(message);
                        LogActivity(Resources.PluginUpdate_Activity_UpdateAvailable, message, LogSeverity.Warn);
                        Plugin.Instance.Logger.Warn(
                            $"PluginUpdate - 跳过跨主版本更新 {latestVersion}：需要 Emby {minEmbyVersion}，当前 {currentEmbyVersion}");
                        progress.Report(100);
                        return;
                    }
                }

                progress.Report(85);

                var backup = localDll + ".bak-" + currentVersion + "-" +
                             DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(localDll, backup, true);

                try
                {
                    File.Move(tempFile, localDll, true);
                }
                catch (Exception e)
                {
                    keepTempFile = true;
                    throw new IOException(Resources.PluginUpdate_Error_ReplaceFailed, e);
                }

                var updatedMessage = string.Format(Resources.PluginUpdate_Notify_Updated, latestVersion);
                Notify(updatedMessage);
                LogActivity(Resources.PluginUpdate_Activity_Updated, updatedMessage, LogSeverity.Info);
                Plugin.Instance.ApplicationHost?.NotifyPendingRestart();
                Plugin.Instance.Logger.Info(
                    $"PluginUpdate - 已更新到 {latestVersion}（原 {currentVersion}，备份 {Path.GetFileName(backup)}），等待重启生效");

                // 只保留最近一份旧版备份（含之前手工留下的 .bak），best-effort 不影响已完成的更新
                try
                {
                    var deleted = PruneOldBackups(localDll, BackupRetentionCount);
                    if (deleted > 0)
                    {
                        Plugin.Instance.Logger.Info(
                            $"PluginUpdate - 已清理 {deleted} 份旧 DLL 备份（保留最近 {BackupRetentionCount} 份）");
                    }
                }
                catch (Exception e)
                {
                    Plugin.Instance.Logger.Warn("PluginUpdate - 清理旧 DLL 备份失败（不影响更新）: " + e.Message);
                }

                progress.Report(100);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                var message = e is InvalidOperationException ||
                              (e is IOException && e.Message == Resources.PluginUpdate_Error_ReplaceFailed)
                    ? e.Message
                    : Resources.PluginUpdate_Error_Unknown;
                Notify(message);
                LogActivity(Resources.PluginUpdate_Activity_Failed, message, LogSeverity.Error);
                Plugin.Instance.Logger.Error("PluginUpdate - 检查/更新失败: " + e.Message);
                progress.Report(100);
            }
            finally
            {
                if (!keepTempFile && !string.IsNullOrEmpty(tempFile) && File.Exists(tempFile))
                {
                    try
                    {
                        File.Delete(tempFile);
                    }
                    catch
                    {
                        // 临时文件清理失败不影响结果
                    }
                }
            }
        }

        /// <summary>
        /// 清理旧 DLL 备份，只保留最近的 keep 份。
        /// 备份文件名形如 StrmAssistantPlus.dll.bak-4.0.3.0-20261231-220000，
        /// 按最后写入时间倒序保留；只处理本 DLL 的 .bak- 前缀文件，不碰其它文件。
        /// 返回实际删除的份数。
        /// </summary>
        internal static int PruneOldBackups(string localDll, int keep)
        {
            if (string.IsNullOrWhiteSpace(localDll) || keep < 0) return 0;

            var dir = Path.GetDirectoryName(localDll);
            var prefix = Path.GetFileName(localDll) + ".bak-";
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;

            var backups = Directory.GetFiles(dir, prefix + "*")
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.Name)
                .Skip(keep)
                .ToList();

            var deleted = 0;
            foreach (var file in backups)
            {
                try
                {
                    file.Delete();
                    deleted++;
                }
                catch
                {
                    // 单个备份删除失败不影响其余，留给下次更新再试。
                }
            }
            return deleted;
        }

        private static async Task<PluginReleaseInfo> GetLatestReleaseAsync(CancellationToken cancellationToken)
        {
            var request = new HttpRequestOptions
            {
                Url = PluginUpdateService.LatestReleaseUrl,
                CancellationToken = cancellationToken,
                AcceptHeader = "application/vnd.github+json",
                BufferContent = true,
                UserAgent = Plugin.Instance.UserAgent,
                EnableDefaultUserAgent = false
            };

            try
            {
                using var response = await Plugin.HttpClient.SendAsync(request, "GET").ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.Forbidden ||
                    response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    return await GetLatestReleaseFromPageAsync(cancellationToken).ConfigureAwait(false);
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidOperationException(
                        PluginUpdateService.DescribeGitHubHttpError(response.StatusCode));
                }

                using var document = await JsonDocument.ParseAsync(response.Content, default, cancellationToken)
                    .ConfigureAwait(false);
                return ParseRelease(document.RootElement);
            }
            catch (HttpException e) when (e.StatusCode == HttpStatusCode.Forbidden ||
                                          e.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return await GetLatestReleaseFromPageAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpException e)
            {
                throw new InvalidOperationException(
                    PluginUpdateService.DescribeGitHubHttpError(e.StatusCode), e);
            }
        }

        /// <summary>
        /// API 限额用尽（403）时的回退：releases/latest 是普通页面重定向，不占用 API 额度。
        /// 回退只有版本号，没有资产摘要，因此后续只通知手动更新。
        /// </summary>
        private static async Task<PluginReleaseInfo> GetLatestReleaseFromPageAsync(CancellationToken cancellationToken)
        {
            Plugin.Instance.Logger.Warn(
                "PluginUpdate - GitHub API rate limited, falling back to releases page");

            var request = new HttpRequestOptions
            {
                Url = PluginUpdateService.LatestReleasePageUrl,
                CancellationToken = cancellationToken,
                BufferContent = true,
                UserAgent = Plugin.Instance.UserAgent,
                EnableDefaultUserAgent = false
            };

            try
            {
                using var response = await Plugin.HttpClient.SendAsync(request, "GET").ConfigureAwait(false);

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidOperationException(
                        string.Format(Resources.PluginUpdate_Error_FallbackFailed,
                            PluginUpdateService.DescribeGitHubHttpError(response.StatusCode)));
                }

                if (!PluginUpdateService.TryParseTagFromReleaseUrl(response.ResponseUrl, out var tag))
                {
                    throw new InvalidOperationException(Resources.PluginUpdate_Error_FallbackParse);
                }

                return new PluginReleaseInfo
                {
                    TagName = tag,
                    FromPageFallback = true
                };
            }
            catch (HttpException e)
            {
                throw new InvalidOperationException(
                    string.Format(Resources.PluginUpdate_Error_FallbackFailed,
                        PluginUpdateService.DescribeGitHubHttpError(e.StatusCode)), e);
            }
        }

        private static PluginReleaseInfo ParseRelease(JsonElement root)
        {
            if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True ||
                root.TryGetProperty("prerelease", out var prerelease) && prerelease.ValueKind == JsonValueKind.True)
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_Prerelease);
            }

            var release = new PluginReleaseInfo
            {
                TagName = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() : null
            };

            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    release.Assets.Add(new PluginReleaseAsset
                    {
                        Name = asset.TryGetProperty("name", out var name) ? name.GetString() : null,
                        DownloadUrl = asset.TryGetProperty("browser_download_url", out var url)
                            ? url.GetString()
                            : null,
                        Digest = asset.TryGetProperty("digest", out var digest) ? digest.GetString() : null,
                        Size = asset.TryGetProperty("size", out var size) && size.TryGetInt64(out var length)
                            ? length
                            : (long?)null
                    });
                }
            }

            return release;
        }

        private static async Task DownloadAsync(PluginReleaseAsset asset, string tempFile,
            CancellationToken cancellationToken)
        {
            var request = new HttpRequestOptions
            {
                Url = asset.DownloadUrl,
                CancellationToken = cancellationToken,
                UserAgent = Plugin.Instance.UserAgent,
                EnableDefaultUserAgent = false
            };

            try
            {
                using var response = await Plugin.HttpClient.Get(request).ConfigureAwait(false);

                await using var file = new FileStream(tempFile, FileMode.Create, FileAccess.Write,
                    FileShare.None, 81920, true);
                await response.CopyToAsync(file, 81920, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpException e)
            {
                throw new InvalidOperationException(
                    PluginUpdateService.DescribeGitHubHttpError(e.StatusCode, true), e);
            }
        }

        internal static void VerifyDownload(PluginReleaseAsset asset, string tempFile, Version currentVersion,
            Version latestVersion, string expectedAssemblyName = null)
        {
            // 下载前已校验 Digest；替换前再次强制校验，避免缺失 Digest 的资产绕过哈希验证。
            var expected = PluginUpdateService.RequireSha256Digest(asset);

            if (asset.Size.HasValue && asset.Size.Value > 0 &&
                new FileInfo(tempFile).Length != asset.Size.Value)
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_SizeMismatch);
            }

            var actual = PluginUpdateService.ComputeSha256(tempFile);
            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_DigestMismatch);
            }

            var assemblyName = AssemblyName.GetAssemblyName(tempFile);
            var currentName = expectedAssemblyName ?? typeof(Plugin).Assembly.GetName().Name;
            if (!string.Equals(assemblyName.Name, currentName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_AssemblyMismatch);
            }

            if (assemblyName.Version != latestVersion || !PluginUpdateService.IsNewer(currentVersion, latestVersion))
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_VersionMismatch);
            }
        }

        /// <summary>
        /// Emby 可能从内存加载插件，Assembly.Location 为空；此时按程序集名在 plugins 目录查找。
        /// </summary>
        private static string ResolveLocalDll()
        {
            var assembly = Assembly.GetExecutingAssembly();
            if (!string.IsNullOrEmpty(assembly.Location) && File.Exists(assembly.Location))
            {
                return assembly.Location;
            }

            var pluginsPath = Plugin.Instance?.ApplicationPaths?.PluginsPath;
            if (string.IsNullOrEmpty(pluginsPath) || !Directory.Exists(pluginsPath)) return null;

            var assemblyName = assembly.GetName().Name;
            var preferred = Path.Combine(pluginsPath, assemblyName + ".dll");
            if (File.Exists(preferred)) return preferred;

            foreach (var file in Directory.EnumerateFiles(pluginsPath, "*.dll"))
            {
                try
                {
                    if (string.Equals(AssemblyName.GetAssemblyName(file).Name, assemblyName,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        return file;
                    }
                }
                catch
                {
                    // 非 .NET DLL 或损坏文件，跳过
                }
            }

            return null;
        }

        private static void Notify(string message) =>
            Plugin.NotificationApi?.SendMessageToAdmins(
                $"[{Resources.PluginOptions_EditorTitle_Strm_Assistant}] {message}", 12000);

        private void LogActivity(string name, string overview, LogSeverity severity)
        {
            try
            {
                _activityManager?.Create(new ActivityLogEntry
                {
                    Name = $"[{Resources.PluginOptions_EditorTitle_Strm_Assistant}] {name}",
                    Type = "PluginUpdate",
                    Overview = overview,
                    Severity = severity
                });
            }
            catch (Exception e)
            {
                Plugin.Instance.Logger.Warn("PluginUpdate - 活动日志写入失败: " + e.Message);
            }
        }
    }
}
