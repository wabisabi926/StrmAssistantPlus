using System;
using System.Net;
using StrmAssistant.Common;
using Xunit;

namespace StrmAssistant.Tests
{
    public class PluginUpdateServiceTests
    {
        [Theory]
        [InlineData("v4.0.0.1", 4, 0, 0, 1)]
        [InlineData("4.0.0.1", 4, 0, 0, 1)]
        [InlineData("  v5.1.0 ", 5, 1, 0, 0)]
        public void ParseVersion_AcceptsTagAndPlainVersion(string text, int major, int minor, int build,
            int revision)
        {
            Assert.Equal(new Version(major, minor, build, revision), PluginUpdateService.ParseVersion(text));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("latest")]
        [InlineData("v4.0")]
        [InlineData("v4.0.0.1-beta")]
        public void ParseVersion_RejectsInvalid(string text)
        {
            Assert.Null(PluginUpdateService.ParseVersion(text));
        }

        [Fact]
        public void IsNewer_ComparesVersions()
        {
            Assert.True(PluginUpdateService.IsNewer(new Version(4, 0, 0, 1), new Version(4, 0, 0, 2)));
            Assert.False(PluginUpdateService.IsNewer(new Version(4, 0, 0, 2), new Version(4, 0, 0, 1)));
            Assert.False(PluginUpdateService.IsNewer(new Version(4, 0, 0, 1), new Version(4, 0, 0, 1)));
        }

        [Fact]
        public void IsSameMajor_ComparesMajorOnly()
        {
            Assert.True(PluginUpdateService.IsSameMajor(new Version(4, 0, 0, 1), new Version(4, 2, 0, 0)));
            Assert.False(PluginUpdateService.IsSameMajor(new Version(4, 0, 0, 1), new Version(5, 0, 0, 0)));
        }

        [Theory]
        [InlineData("https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.0.0.3", "v4.0.0.3")]
        [InlineData("https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/4.0.0.3/", "4.0.0.3")]
        // 旧仓库名仍会通过 GitHub 重定向出现，解析器要兼容
        [InlineData("https://github.com/wabisabi926/StrmAssistant/releases/tag/v4.0.0.3", "v4.0.0.3")]
        [InlineData("https://ghproxy.example/https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/v4.1.0?x=1",
            "v4.1.0")]
        public void TryParseTagFromReleaseUrl_ParsesVersionTag(string url, string expected)
        {
            Assert.True(PluginUpdateService.TryParseTagFromReleaseUrl(url, out var tag));
            Assert.Equal(expected, tag);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("https://github.com/wabisabi926/StrmAssistantPlus/releases/latest")]
        [InlineData("https://github.com/wabisabi926/StrmAssistantPlus/releases/tag/latest")]
        [InlineData("not-a-url")]
        public void TryParseTagFromReleaseUrl_RejectsNonVersionUrl(string url)
        {
            Assert.False(PluginUpdateService.TryParseTagFromReleaseUrl(url, out var tag));
            Assert.Null(tag);
        }

        [Fact]
        public void DescribeGitHubHttpError_MapsStatusCodes()
        {
            var forbidden = PluginUpdateService.DescribeGitHubHttpError(HttpStatusCode.Forbidden);

            Assert.Contains("403", forbidden);
            Assert.Contains("401",
                PluginUpdateService.DescribeGitHubHttpError(HttpStatusCode.Unauthorized));
            Assert.Contains("404", PluginUpdateService.DescribeGitHubHttpError(HttpStatusCode.NotFound));
            Assert.Contains("500",
                PluginUpdateService.DescribeGitHubHttpError(HttpStatusCode.InternalServerError));
            Assert.False(string.IsNullOrWhiteSpace(
                PluginUpdateService.DescribeGitHubHttpError(null)));
        }
    }
}
