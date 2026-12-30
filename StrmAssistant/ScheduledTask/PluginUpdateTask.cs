using MediaBrowser.Common.Net;
using MediaBrowser.Model.Activity;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Net;
using MediaBrowser.Model.Tasks;
using StrmAssistant.Common;
using StrmAssistant.Properties;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.ScheduledTask
{
    /// <summary>
    /// 插件更新检查：默认每周检查一次官方 GitHub Release，发现新版本只通知，
    /// 不下载、不替换 DLL，也不自动重启 Emby。
    /// </summary>
    public class PluginUpdateTask : IScheduledTask
    {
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

            try
            {
                var tag = await GetLatestReleaseTagAsync(cancellationToken).ConfigureAwait(false);
                progress.Report(20);

                var latestVersion = PluginUpdateService.ParseVersion(tag);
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

                if (!PluginUpdateService.IsSameMajor(currentVersion, latestVersion))
                {
                    var message = string.Format(Resources.PluginUpdate_Notify_MajorAvailable, latestVersion);
                    Notify(message);
                    LogActivity(Resources.PluginUpdate_Activity_Failed, message, LogSeverity.Warn);
                    progress.Report(100);
                    return;
                }

                var updateMessage = string.Format(Resources.PluginUpdate_Notify_UpdateAvailable, latestVersion);
                Notify(updateMessage);
                LogActivity(Resources.PluginUpdate_Activity_UpdateAvailable, updateMessage, LogSeverity.Info);
                Plugin.Instance.Logger.Info($"PluginUpdate - 发现新版本 {latestVersion}（当前 {currentVersion}）");
                progress.Report(100);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                var message = e is InvalidOperationException ? e.Message : Resources.PluginUpdate_Error_Unknown;
                Notify(message);
                LogActivity(Resources.PluginUpdate_Activity_Failed, message, LogSeverity.Error);
                Plugin.Instance.Logger.Error("PluginUpdate - 检查失败: " + e.Message);
                progress.Report(100);
            }
        }

        private static async Task<string> GetLatestReleaseTagAsync(CancellationToken cancellationToken)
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
                    return await GetLatestReleaseTagFromPageAsync(cancellationToken).ConfigureAwait(false);
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidOperationException(
                        PluginUpdateService.DescribeGitHubHttpError(response.StatusCode));
                }

                using var document = await JsonDocument.ParseAsync(response.Content, default, cancellationToken)
                    .ConfigureAwait(false);
                return ParseReleaseTag(document.RootElement);
            }
            catch (HttpException e) when (e.StatusCode == HttpStatusCode.Forbidden ||
                                          e.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return await GetLatestReleaseTagFromPageAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpException e)
            {
                throw new InvalidOperationException(
                    PluginUpdateService.DescribeGitHubHttpError(e.StatusCode), e);
            }
        }

        /// <summary>
        /// API 限额用尽（403）时的回退：releases/latest 是普通页面重定向，不占用 API 额度。
        /// </summary>
        private static async Task<string> GetLatestReleaseTagFromPageAsync(CancellationToken cancellationToken)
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

                return tag;
            }
            catch (HttpException e)
            {
                throw new InvalidOperationException(
                    string.Format(Resources.PluginUpdate_Error_FallbackFailed,
                        PluginUpdateService.DescribeGitHubHttpError(e.StatusCode)), e);
            }
        }

        private static string ParseReleaseTag(JsonElement root)
        {
            if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True ||
                root.TryGetProperty("prerelease", out var prerelease) && prerelease.ValueKind == JsonValueKind.True)
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_Prerelease);
            }

            return root.TryGetProperty("tag_name", out var tag) ? tag.GetString() : null;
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
