using MediaBrowser.Model.Tasks;
using StrmAssistant.Common;
using StrmAssistant.Options;
using StrmAssistant.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.ScheduledTask
{
    /// <summary>
    /// 统一社区评分：按「元数据增强 → 社区评分 → 来源」把全库电影与剧集的
    /// <c>CommunityRating</c> 写成同一个来源（TMDB / IMDb / 豆瓣）。
    /// 这是社区评分的唯一写入口；豆瓣虽共用入口，但取分走豆瓣缓存/快照/轻量接口，不共用
    /// CommunityRatingService 的 TMDB / IMDb 取分路径。
    ///
    /// 评分覆盖可重跑，不受演练模式影响；演练只拦截破坏性操作。
    /// 默认不自动触发，由管理员在计划任务页手动运行。
    /// </summary>
    public class UnifyCommunityRatingTask : IScheduledTask
    {
        public string Key => "UnifyCommunityRatingTask";

        public string Name => Resources.ResourceManager.GetString(
            "UnifyCommunityRatingTask_Name_Unify_Community_Rating", Plugin.Instance.DefaultUICulture);

        public string Description => Resources.ResourceManager.GetString(
            "UnifyCommunityRatingTask_Description_Unify_CommunityRating_to_the_configured_source",
            Plugin.Instance.DefaultUICulture);

        public string Category => Resources.ResourceManager.GetString(
            "ScheduledTask_Category_Metadata", Plugin.Instance.DefaultUICulture);

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => Array.Empty<TaskTriggerInfo>();

        public async Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            if (!Plugin.IsPluginEnabled) return;

            var logger = Plugin.Instance.Logger;
            var options = CommunityRatingService.GetOptions();

            // 豆瓣来源：优先豆瓣条目分，缺失时回退 IMDb 快照/轻量接口；带频控与熔断。
            if (options?.ParsedSource == CommunityRatingSourceOption.Douban)
            {
                logger.Info("CommunityRating - Task Execute (source=Douban, subject first, IMDb fallback)");
                var doubanReport = await Plugin.DoubanAssist
                    .UnifyRatingsAsync(progress, cancellationToken).ConfigureAwait(false);
                logger.Info(doubanReport.BuildSummary());

                Plugin.NotificationApi?.SendMessageToAdmins(
                    $"[{Resources.PluginOptions_EditorTitle_Strm_Assistant}] {doubanReport.BuildUserSummary()}", 15000);

                return;
            }

            logger.Info("CommunityRating - Task Execute (apply)");

            var report = await Plugin.RatingUnifier
                .UnifyAllAsync(progress, cancellationToken).ConfigureAwait(false);

            logger.Info(report.BuildSummary());

            foreach (var sample in report.Samples)
            {
                logger.Info("CommunityRating - " + sample);
            }

            if (report.Total == 0)
            {
                logger.Info("CommunityRating - nothing to do (source not TMDB/IMDb, or no items)");
                progress.Report(100);
                return;
            }

            Plugin.NotificationApi?.SendMessageToAdmins(
                $"[{Resources.PluginOptions_EditorTitle_Strm_Assistant}] {report.BuildUserSummary()}", 15000);
        }
    }
}
