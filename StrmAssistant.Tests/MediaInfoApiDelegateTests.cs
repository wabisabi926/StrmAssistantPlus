using System;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    /// <summary>
    /// MediaInfoApi 的 4.11 分支：用缓存的强类型委托替代 Harmony ReversePatch，
    /// 避免混淆符号导致 IL 复制失败。这里校验源码中的路径选择与参数顺序，
    /// 真正的行为由 4.11 实机冒烟覆盖。
    /// </summary>
    public class MediaInfoApiDelegateTests
    {
        private static string Source
        {
            get
            {
                var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                    "..", "..", "..", ".."));
                return File.ReadAllText(Path.Combine(root, "StrmAssistant/Common/MediaInfoApi.cs"));
            }
        }

        [Fact]
        public void Emby411_UsesCachedDelegate_WithoutReversePatch()
        {
            var source = Source;

            Assert.Contains("IsVersionAtLeast(EmbyApiVersion.V4_11)", source);
            Assert.Contains("_getStaticMediaSources.CreateDelegate(", source);
            Assert.Contains("Cached strongly-typed delegate active", source);
        }

        [Fact]
        public void CachedDelegate_IsInvokedBeforeReflectionSwitch()
        {
            var source = Source;

            var delegateCall = source.IndexOf("_getStaticMediaSourcesDirect(item,", StringComparison.Ordinal);
            var reflectionSwitch = source.IndexOf("switch (PatchTracker.FallbackPatchApproach)",
                StringComparison.Ordinal);

            Assert.True(delegateCall > 0, "cached delegate must be invoked");
            Assert.True(reflectionSwitch > 0, "reflection switch must remain as fallback");
            Assert.True(delegateCall < reflectionSwitch,
                "cached delegate must run before reflection switch");
        }

        [Fact]
        public void Pre411_StillKeepsReversePatchPath()
        {
            var source = Source;

            Assert.Contains("nameof(GetStaticMediaSourcesStub), suppressWarnings: false", source);
            Assert.Contains("else if (Plugin.Instance.IsModSupported)", source);
            Assert.Contains("Harmony ReversePatch active", source);
        }

        [Fact]
        public void DelegateSignature_MatchesFiveParameterMethod()
        {
            var source = Source;

            Assert.Contains("private delegate List<MediaSourceInfo> GetStaticMediaSourcesDelegate(BaseItem item,",
                source);
            Assert.Contains("bool enablePathSubstitution, bool fillChapters, DeviceProfile deviceProfile, User user)",
                source);
            Assert.Contains("_getStaticMediaSourcesDirect(item, enableAlternateMediaSources, false, null, null)",
                source);
        }
    }
}
