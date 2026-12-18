using System;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    /// <summary>
    /// 演练模式收窄：社区评分统一始终写回；破坏性操作仍由 DryRunMode 保护。
    /// 这里用源码契约防止后续把评分入口重新挂回演练开关。
    /// </summary>
    public class CommunityRatingDryRunTests
    {
        private static string RepoFile(string relativePath)
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            return File.ReadAllText(Path.Combine(root, relativePath));
        }

        [Fact]
        public void UnifyTask_DoesNotUseDryRunMode()
        {
            var source = RepoFile("StrmAssistant/ScheduledTask/UnifyCommunityRatingTask.cs");

            Assert.DoesNotContain("DryRunMode", source);
            Assert.DoesNotContain("dry-run", source, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void SettingsButton_DoesNotUseDryRunModeForUnify()
        {
            var source = RepoFile("StrmAssistant/Options/View/MetadataEnhancePageView.cs");

            Assert.DoesNotContain("DryRunMode", source);
        }

        [Fact]
        public void CommunityRatingService_AlwaysApplies()
        {
            var source = RepoFile("StrmAssistant/Common/CommunityRatingService.cs");

            Assert.Contains("UnifyAllAsync(IProgress<double> progress", source);
            Assert.DoesNotContain("if (!apply)", source);
        }

        [Fact]
        public void DryRunMode_StillGuardsDestructiveOperations()
        {
            var deepDelete = RepoFile("StrmAssistant/Web/Service/LibraryService.cs");
            var clearMarkers = RepoFile("StrmAssistant/Common/ChapterApi.cs");

            Assert.Contains("DryRunMode.Skip", deepDelete);
            Assert.Contains("DryRunMode.Skip", clearMarkers);
        }

        [Fact]
        public void SafetyDescription_StatesRatingUnifyIsNotAffected()
        {
            var resx = RepoFile("StrmAssistant/Properties/Resources.zh.resx");

            Assert.Contains("社区评分统一等可重跑的元数据覆盖不受此开关影响", resx);
        }
    }
}
