using Emby.Web.GenericEdit.Elements;
using StrmAssistant.Options;
using System;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    public class SettingsCleanupContractTests
    {
        [Fact]
        public void IntroDbCache_HasCapacityAndExpiryCleanup()
        {
            var source = ReadSource("StrmAssistant/Common/IntroDbApi.cs");

            Assert.Contains("MaxCacheEntries", source);
            Assert.Contains("OrderBy(p => p.Value.Expiry)", source);
        }

        [Fact]
        public void PatchLifecycle_SynchronizesFeatureFlag()
        {
            var source = ReadSource("StrmAssistant/Mod/PatchBase.cs");

            Assert.Contains("PatchTracker.IsFeatureEnabled = true", source);
            Assert.Contains("PatchTracker.IsFeatureEnabled = false", source);
        }

        [Fact]
        public void ChapterSerialization_UsesTrackedBackgroundTasks()
        {
            var source = ReadSource("StrmAssistant/Mod/ChapterChangeTracker.cs");

            Assert.Contains("BackgroundTaskRunner.Run", source);
            Assert.DoesNotContain("ConfigureAwait(false)", source);
        }

        [Fact]
        public void SettingsConditions_DependOnMasterSwitches()
        {
            var hdr = ReadSource("StrmAssistant/Options/HdrTaggingOptions.cs");
            var playback = ReadSource("StrmAssistant/Options/ExperiencePlaybackOptions.cs");
            var network = ReadSource("StrmAssistant/Options/NetworkOptions.cs");

            Assert.Contains("[EnabledCondition(nameof(EnableHdrTagging), SimpleCondition.IsTrue)]", hdr);
            Assert.Contains("[MinValue(5), MaxValue(100)]", playback);
            Assert.DoesNotContain("ProxyServerStatus.StatusText = string.Empty", network);
        }

        [Fact]
        public void SettingsConditions_FollowSourceAndEmbyVersion()
        {
            var community = ReadSource("StrmAssistant/Options/CommunityRatingOptions.cs");
            var experience = ReadSource("StrmAssistant/Options/ExperienceEnhanceOptions.cs");
            var intro = ReadSource("StrmAssistant/Options/IntroSkipOptions.cs");
            var fingerprint = ReadSource("StrmAssistant/Options/IntroSkipFingerprintOptions.cs");

            Assert.Contains("[VisibleCondition(nameof(IsTmdbSource), SimpleCondition.IsTrue)]", community);
            Assert.Contains("[VisibleCondition(nameof(HasCommunityRatingSource), SimpleCondition.IsTrue)]", community);
            Assert.Contains("Resources.ExperienceEnhanceOptions_Group_Logs", experience);
            Assert.Contains("Resources.IntroSkipOptions_Group_IntroCreditsDetection", intro);
            Assert.Contains("Resources.IntroSkipOptions_UnlockIntroSkip_Intro_Credits_Enhanced", intro);
            Assert.Contains("nameof(ShowParallelMarkerComputation)", fingerprint);
            Assert.Contains("GetCurrentApiVersion() < EmbyApiVersion.V4_11", fingerprint);
        }

        [Fact]
        public void LegacyFingerprintTask_IsHiddenOnEmby411()
        {
            var source = ReadSource("StrmAssistant/ScheduledTask/ExtractIntroFingerprintTask.cs");

            Assert.Contains("IScheduledTask, IConfigurableScheduledTask", source);
            Assert.Contains("public bool IsHidden => EmbyVersionAdapter.GetCurrentApiVersion() >= EmbyApiVersion.V4_11;", source);
            Assert.Contains("public bool IsEnabled => true;", source);
            Assert.Contains("public bool IsLogged => true;", source);
        }

        [Fact]
        public void DynamicStatusItems_RequireCaptionBeforeShowing()
        {
            var merge = new VersionMergeOptions { MergeMultiVersion = true };
            Assert.False(merge.HasSplitMoviesStatus);
            merge.SplitMoviesStatus = new StatusItem("Split", "50%", ItemStatus.InProgress);
            Assert.True(merge.HasSplitMoviesStatus);
            merge.MergeMultiVersion = false;
            Assert.False(merge.HasSplitMoviesStatus);

            var playback = new IntroSkipPlaybackOptions();
            Assert.False(playback.HasClearIntroStatus);
            playback.ClearIntroStatus = new StatusItem("Clear", "50%", ItemStatus.InProgress);
            Assert.True(playback.HasClearIntroStatus);

            var fingerprint = new IntroSkipFingerprintOptions { UnlockIntroSkip = true };
            Assert.False(fingerprint.HasFingerprintBlacklistShowsStatus);
            fingerprint.FingerprintBlacklistShowsStatus = new StatusItem("Blacklist", "Show");
            Assert.True(fingerprint.HasFingerprintBlacklistShowsStatus);
            fingerprint.UnlockIntroSkip = false;
            Assert.False(fingerprint.HasFingerprintBlacklistShowsStatus);
        }

        [Fact]
        public void ReplaceUnplayedWithTotal_UsesCountIndicatorSelector()
        {
            var source = ReadSource("StrmAssistant/Web/Resources/strmassistant.js");

            Assert.Contains("card.querySelector('.countIndicator')", source);
        }

        [Fact]
        public void DoubanBadge_FallbackUsesDetailMediaInfoAnchors()
        {
            var source = ReadSource("StrmAssistant/Web/Resources/strmassistant.js");

            Assert.Contains(".detail-mediaInfoPrimary", source);
            Assert.Contains(".detail-mediaInfoSecondary", source);
            Assert.DoesNotContain(".itemMiscInfo-primary", source);
            Assert.DoesNotContain(".itemMiscInfo'", source);
            Assert.DoesNotContain(".infoWrapper", source);
        }

        [Fact]
        public void SettingsStyle_HidesEmptySubtitleWithoutSearchOrCleanupScript()
        {
            var source = ReadSource("StrmAssistant/Web/Resources/strmassistant.js");

            Assert.DoesNotContain("setupOptionsSearch", source);
            Assert.DoesNotContain("sa-options-search", source);
            Assert.DoesNotContain("originalDisplays", source);
            Assert.DoesNotContain("removeEmptySubCaptions", source);
            Assert.Contains("sa-settings-style", source);
            Assert.Contains(".mainContentParent > .verticalSection:has(> .mainSubTitle:empty)", source);
        }

        private static string ReadSource(string relativePath)
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            return File.ReadAllText(Path.Combine(root, relativePath));
        }
    }
}
