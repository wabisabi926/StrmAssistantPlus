using Emby.Media.Common.Extensions;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Session;
using MediaBrowser.Controller.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI.Views;
using MediaBrowser.Model.Session;
using MediaBrowser.Model.Tasks;
using StrmAssistant.Common;
using StrmAssistant.Core;
using StrmAssistant.Mod;
using StrmAssistant.Options.Store;
using StrmAssistant.Options.UIBaseClasses.Views;
using StrmAssistant.Properties;
using StrmAssistant.Web.Service;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.Options.View
{
    internal class HomePageView : PluginPageView
    {
        private readonly PluginInfo _pluginInfo;
        private readonly PluginOptionsStore _store;
        private readonly ITaskManager _taskManager;
        private readonly ISessionManager _sessionManager;

        public HomePageView(PluginInfo pluginInfo, PluginOptionsStore store,
            ITaskManager taskManager, ISessionManager sessionManager)
            : base(pluginInfo.Id)
        {
            _pluginInfo = pluginInfo;
            _store = store;
            _taskManager = taskManager;
            _sessionManager = sessionManager;
            ContentData = store.GetOptions();

            PluginOptions.Initialize();
            PluginOptions.TaskConcurrency.Initialize();
            PluginOptions.ChineseSearch.Initialize();
            PluginOptions.AboutOptions.Initialize();
            PopulateOverview();
        }

        public PluginOptions PluginOptions => ContentData as PluginOptions;

        /// <summary>
        /// 刷新「运行概览」状态条：内存 / 任务 / 队列 / 索引 / 片源检查，异常时追加冲突插件与重启倒计时。
        /// 只占一行，放在品牌之下、总开关之上。
        /// </summary>
        private void PopulateOverview()
        {
            try
            {
                using var process = Process.GetCurrentProcess();
                var workingSetMb = process.WorkingSet64 / 1024 / 1024;

                var memoryOptions = _store.GetOptions().Memory;
                var threshold = memoryOptions.MemoryAutoRestartThresholdMB;
                var percent = threshold > 0
                    ? Math.Min(100, (int)(workingSetMb * 100L / threshold))
                    : 0;

                var runningTasks = _taskManager.ScheduledTasks.Count(t => t.State == TaskState.Running);

                var mediaQueue = QueueManager.MediaInfoExtractItemQueue.Count;
                var introQueue = QueueManager.FingerprintItemQueue.Count + QueueManager.IntroSkipItemQueue.Count;
                var episodeQueue = QueueManager.EpisodeRefreshItemQueue.Count;
                var pendingQueue = mediaQueue + introQueue + episodeQueue;

                var queueParts = new List<string>();
                if (mediaQueue > 0) queueParts.Add(string.Format(Resources.Overview_Status_QueueMedia, mediaQueue));
                if (introQueue > 0) queueParts.Add(string.Format(Resources.Overview_Status_QueueIntro, introQueue));
                if (episodeQueue > 0) queueParts.Add(string.Format(Resources.Overview_Status_QueueEpisode, episodeQueue));

                var queueText = queueParts.Count > 0
                    ? string.Format(Resources.Overview_Status_QueueBreakdown, pendingQueue,
                        string.Join(" / ", queueParts))
                    : pendingQueue.ToString(CultureInfo.InvariantCulture);

                var chineseSearchEnabled = _store.GetOptions().ChineseSearch.EnhanceChineseSearch;
                var indexInSync = !chineseSearchEnabled || EnhanceChineseSearch.IsSearchIndexInSync;
                string indexText;
                if (!chineseSearchEnabled)
                {
                    indexText = Resources.Overview_Status_None;
                }
                else if (!indexInSync)
                {
                    indexText = Resources.Overview_Status_IndexPending;
                }
                else
                {
                    var indexCount = EnhanceChineseSearch.GetSearchIndexCount();
                    indexText = indexCount.HasValue
                        ? FormatCount(indexCount.Value)
                        : Resources.Overview_Status_None;
                }

                var lastScan = _taskManager.ScheduledTasks
                    .FirstOrDefault(t => string.Equals(t.ScheduledTask?.Key, "RefreshLibrary", StringComparison.Ordinal))
                    ?.LastExecutionResult?.EndTimeUtc;
                var lastScanText = lastScan.HasValue
                    ? FormatLastScan(lastScan.Value)
                    : Resources.Overview_Status_None;

                MediaHealthReport healthReport = null;
                try
                {
                    healthReport = MediaHealthService.Load();
                }
                catch
                {
                    // 状态摘要读取失败不影响运行概览
                }

                var healthText = healthReport == null
                    ? Resources.Health_Status_Empty
                    : healthReport.Critical > 0
                        ? string.Format(Resources.Overview_Status_HealthCritical, healthReport.Critical)
                        : healthReport.Warning > 0
                            ? string.Format(Resources.Overview_Status_HealthWarning, healthReport.Warning)
                            : Resources.Health_Status_Normal;

                var conflicts = ConflictDetector.GetConflictingAssemblies();

                var text = string.Format(Resources.Overview_Status_Text,
                    workingSetMb, threshold, percent, runningTasks, queueText, indexText, lastScanText);
                text += string.Format(Resources.Overview_Status_Health, healthText);

                if (conflicts.Length > 0)
                {
                    text += string.Format(Resources.Overview_Status_Conflict, string.Join(", ", conflicts));
                }

                if (DryRunMode.Enabled)
                {
                    text += Resources.Overview_Status_DryRun;
                }

                if (MemoryGuard.IsRestartPending && MemoryGuard.RestartAtUtc.HasValue)
                {
                    var seconds = Math.Max(0,
                        (int)(MemoryGuard.RestartAtUtc.Value - DateTimeOffset.UtcNow).TotalSeconds);

                    text += string.Format(Resources.Overview_Status_Restart, seconds);
                }

                var status = MemoryGuard.IsRestartPending || conflicts.Length > 0 || percent >= 90
                    ? ItemStatus.Failed
                    : percent >= 75 || !indexInSync || DryRunMode.Enabled
                        ? ItemStatus.Warning
                        : ItemStatus.Succeeded;

                if (healthReport?.Critical > 0)
                {
                    status = ItemStatus.Failed;
                }
                else if (healthReport?.Warning > 0 && status != ItemStatus.Failed)
                {
                    status = ItemStatus.Warning;
                }

                PluginOptions.OverviewStatus = new StatusItem(
                    Resources.Overview_Status_Caption, text, status);
            }
            catch (Exception)
            {
                // ignored
            }
        }

        private static string FormatCount(long count) =>
            count >= 1000
                ? (count / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "k"
                : count.ToString(CultureInfo.InvariantCulture);

        private static string FormatLastScan(DateTimeOffset endTimeUtc)
        {
            var local = endTimeUtc.ToLocalTime();
            return local.Date == DateTimeOffset.Now.Date
                ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
                : local.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            switch (commandId)
            {
                case "DisclaimerDialog":
                    var disclaimerDialog = new DisclaimerDialogView(_pluginInfo);
                    return Task.FromResult<IPluginUIView>(disclaimerDialog);

                case "CleanMemoryNow":
                    MemoryCleaner.RequestCleanup("手动清理（选项页）");
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);

                case "RefreshStatus":
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);

                case "ClearMetadataCache":
                {
                    if (DryRunMode.Skip("clear passive metadata cache", Plugin.Instance.Logger))
                    {
                        PopulateOverview();
                        RaiseUIViewInfoChanged();
                        return Task.FromResult<IPluginUIView>(this);
                    }

                    var removed = LocalMetadataCache.ClearPassiveCache();

                    Plugin.Instance.Logger.Info($"HomePage - 手动清理元数据被动缓存: {removed} 个文件");

                    Plugin.NotificationApi?.SendMessageToAdmins(
                        removed >= 0
                            ? string.Format(Resources.GeneralOptions_ClearMetadataCacheResult_Cleared, removed)
                            : Resources.GeneralOptions_ClearMetadataCacheResult_NotInitialized,
                        8000);

                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);
                }

                case "VerifyMetadataCache":
                    HandleVerifyMetadataCache();
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);

                case "ExportMediaHealth":
                {
                    var exportedPath = MediaHealthService.ExportMarkdown();
                    var message = !string.IsNullOrEmpty(exportedPath)
                        ? string.Format(Resources.Health_Notify_Exported, exportedPath)
                        : File.Exists(MediaHealthService.ReportPath)
                            ? Resources.Health_Notify_WriteFailed
                            : Resources.Health_Status_Empty;

                    Plugin.Instance.Logger.Info("HomePage - " + message);
                    Plugin.NotificationApi?.SendMessageToAdmins(message, 12000);
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);
                }

                case "ScheduleIndexRebuild":
                    EnhanceChineseSearch.ScheduleIndexRebuild();
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    return Task.FromResult<IPluginUIView>(this);
                case "OptimizeSearchIndex":
                {
                    var optimizeResult = EnhanceChineseSearch.OptimizeSearchIndex();
                    PopulateOverview();
                    RaiseUIViewInfoChanged();
                    Plugin.NotificationApi?.SendMessageToAdmins(
                        optimizeResult.HasValue
                            ? string.Format(Resources.GeneralOptions_OptimizeSearchIndex_Reclaimed,
                                optimizeResult.Value.ReclaimedPages, optimizeResult.Value.ReclaimedBytes)
                            : Resources.GeneralOptions_OptimizeSearchIndex_Failed,
                        8000);
                    return Task.FromResult<IPluginUIView>(this);
                }

                case "RestartServer":
                    Task.Run(async () =>
                    {
                        Plugin.NotificationApi?.SendMessageToAdmins(
                            $"[{Resources.PluginOptions_EditorTitle_Strm_Assistant}] " +
                            Resources.RuntimeStatus_ServerRestarting, 10000);
                        await Task.Delay(3000).ConfigureAwait(false);
                        Plugin.Instance.ApplicationHost.Restart();
                    }).FireAndForget(Plugin.Instance.Logger);
                    return Task.FromResult<IPluginUIView>(this);
            }

            return base.RunCommand(itemId, commandId, data);
        }

        private void HandleVerifyMetadataCache()
        {
            try
            {
                var result = MetadataCacheVerifyService.Run();
                var message = MetadataCacheVerifyService.BuildSummary(result);
                Plugin.Instance.Logger.Info("HomePage - " + message);
                Plugin.NotificationApi?.SendMessageToAdmins(message, 12000);
            }
            catch (Exception e)
            {
                HandleOperationError(e);
            }
        }

        private void HandleOperationError(Exception exception)
        {
            Plugin.Instance.Logger.Error("HomePage - 操作失败: " + exception.Message);
            var message = Resources.Operation_Failed;
            Plugin.Instance.Logger.Error("HomePage - " + message);
            Plugin.NotificationApi?.SendMessageToAdmins(message, 12000);
        }

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            if (ContentData is PluginOptions options)
            {
                options.ValidateOrThrow();
            }

            _store.SetOptions(PluginOptions);
            return base.OnSaveCommand(itemId, commandId, data);
        }
    }
}
