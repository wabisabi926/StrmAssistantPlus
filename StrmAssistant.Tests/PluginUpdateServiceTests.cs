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

        [Fact]
        public void SelectAsset_PicksOnlyExactVersionedDll()
        {
            var version = new Version(5, 0, 0, 0);
            var assets = new[]
            {
                new PluginReleaseAsset
                {
                    Name = "StrmAssistantPlus_v4.0.3.0.dll",
                    DownloadUrl = "https://github.com/wabisabi926/StrmAssistantPlus/releases/download/v4.0.3.0/a.dll"
                },
                new PluginReleaseAsset
                {
                    Name = "StrmAssistantPlus_v5.0.0.0.dll",
                    DownloadUrl = "https://github.com/wabisabi926/StrmAssistantPlus/releases/download/v5.0.0.0/b.dll"
                },
                new PluginReleaseAsset
                {
                    Name = "StrmAssistantLite_v5.0.0.0.dll",
                    DownloadUrl = "https://github.com/wabisabi926/StrmAssistantPlus/releases/download/v5.0.0.0/c.dll"
                }
            };

            var asset = PluginUpdateService.SelectAsset(assets, version);

            Assert.NotNull(asset);
            Assert.Equal("StrmAssistantPlus_v5.0.0.0.dll", asset.Name);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("StrmAssistantPlus_v5.0.0.0.zip")]
        [InlineData("Other_v5.0.0.0.dll")]
        public void SelectAsset_RejectsWrongName(string name)
        {
            var assets = new[]
            {
                new PluginReleaseAsset
                {
                    Name = name,
                    DownloadUrl = "https://github.com/wabisabi926/StrmAssistantPlus/releases/download/v5.0.0.0/x"
                }
            };

            Assert.Null(PluginUpdateService.SelectAsset(assets, new Version(5, 0, 0, 0)));
        }

        [Fact]
        public void SelectAsset_RejectsRelativeOrMalformedUrl()
        {
            var assets = new[]
            {
                new PluginReleaseAsset { Name = "StrmAssistantPlus_v5.0.0.0.dll", DownloadUrl = "/relative/x.dll" }
            };

            Assert.Null(PluginUpdateService.SelectAsset(assets, new Version(5, 0, 0, 0)));
        }

        [Theory]
        [InlineData("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        [InlineData("0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF",
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
        public void GetDigestHex_AcceptsSha256(string digest, string expected)
        {
            Assert.Equal(expected, PluginUpdateService.GetDigestHex(digest));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("md5:0123456789abcdef0123456789abcdef")]
        [InlineData("sha256:short")]
        public void GetDigestHex_RejectsInvalid(string digest)
        {
            Assert.Null(PluginUpdateService.GetDigestHex(digest));
        }

        [Fact]
        public void RequireSha256Digest_ThrowsWhenMissing()
        {
            var asset = new PluginReleaseAsset { Name = "StrmAssistantPlus_v5.0.0.0.dll" };

            Assert.Throws<InvalidOperationException>(() => PluginUpdateService.RequireSha256Digest(asset));
        }

        [Fact]
        public void ComputeSha256_MatchesKnownHash()
        {
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "strm-sha-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.File.WriteAllText(path, "abc");
                Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                    PluginUpdateService.ComputeSha256(path));
            }
            finally
            {
                try { System.IO.File.Delete(path); } catch { }
            }
        }

        [Fact]
        public void ReadAssemblyVersion_AndMinEmbyVersion_ReadBuiltPluginAssembly()
        {
            var path = typeof(StrmAssistant.Plugin).Assembly.Location;
            Assert.False(string.IsNullOrEmpty(path));
            Assert.True(System.IO.File.Exists(path));

            var version = PluginUpdateService.ReadAssemblyVersion(path);
            Assert.NotNull(version);
            Assert.True(version.Major >= 4);

            Assert.True(PluginUpdateService.TryReadMinEmbyVersion(path, out var minEmby));
            Assert.Equal(PluginUpdateService.ParseVersion(StrmAssistant.Plugin.MinRequiredEmbyVersion), minEmby);
        }

        [Fact]
        public void ReadAssemblyVersion_MissingOrNonAssembly_ReturnsNull()
        {
            Assert.Null(PluginUpdateService.ReadAssemblyVersion(null));
            Assert.Null(PluginUpdateService.ReadAssemblyVersion("C:\\nonexistent\\x.dll"));
            Assert.False(PluginUpdateService.TryReadMinEmbyVersion("C:\\nonexistent\\x.dll", out _));
        }
    }
}
