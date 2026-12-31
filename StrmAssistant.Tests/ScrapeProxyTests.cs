using StrmAssistant.Common;
using System;
using System.Linq;
using Xunit;

namespace StrmAssistant.Tests
{
    public class ScrapeProxyTests
    {
        private static ScrapeProxy.ProxySettings Settings(NetworkOptions.ProxyRoutingMode mode, params string[] whitelist) =>
            new ScrapeProxy.ProxySettings
            {
                ProxyUri = new Uri("http://127.0.0.1:7890"),
                Schema = "http",
                Host = "127.0.0.1",
                Port = 7890,
                Mode = mode,
                Whitelist = whitelist
            };

        [Fact]
        public void ParseWhitelist_LegacyDefaultExpandsToIncludeIntroDbAndTheOtherDb()
        {
            var whitelist = ScrapeProxy.ParseWhitelist(NetworkOptions.LegacyDefaultScrapeProxyWhitelist);

            Assert.Contains("api.themoviedb.org", whitelist);
            Assert.Contains("api.thetvdb.com", whitelist);
            Assert.Contains("introdb.app", whitelist);
            Assert.Contains("theintrodb.org", whitelist);
            Assert.Contains("theotherdb.org", whitelist);

            var settings = Settings(NetworkOptions.ProxyRoutingMode.ScrapeOnly, whitelist);
            Assert.True(ScrapeProxy.ShouldProxy(settings, "https://playback.theotherdb.org/api/metadata"));
            Assert.True(ScrapeProxy.ShouldProxy(settings, "https://api.introdb.app/segments"));
            Assert.True(ScrapeProxy.ShouldProxy(settings, "https://api.theintrodb.org/v4/media"));
        }

        [Fact]
        public void ParseWhitelist_StripsWildcardAndLeadingDotAndLowercases()
        {
            var whitelist = ScrapeProxy.ParseWhitelist("*.TheOtherDB.org, .Example.com , ,Foo");

            Assert.Equal(new[] { "theotherdb.org", "example.com", "foo" }, whitelist);
        }

        [Fact]
        public void ShouldProxy_NullSettingsReturnsFalse()
        {
            Assert.False(ScrapeProxy.ShouldProxy(null, "https://playback.theotherdb.org/api/metadata"));
        }

        [Theory]
        [InlineData("https://example.com/x", true)]
        [InlineData("https://playback.theotherdb.org/api/metadata", true)]
        [InlineData("http://127.0.0.1:8096/emby", false)]
        [InlineData("http://localhost:8096/", false)]
        [InlineData("http://192.168.1.10/", false)]
        [InlineData("http://10.0.0.1/", false)]
        [InlineData("http://172.20.1.1/", false)]
        public void ShouldProxy_GlobalProxiesPublicHostsAndBypassesLocal(string url, bool expected)
        {
            var settings = Settings(NetworkOptions.ProxyRoutingMode.Global);

            Assert.Equal(expected, ScrapeProxy.ShouldProxy(settings, url));
        }

        [Theory]
        [InlineData("https://playback.theotherdb.org/api/metadata", true)]
        [InlineData("https://theotherdb.org/api/video", true)]
        [InlineData("https://evil-theotherdb.org/", false)]
        [InlineData("https://example.com/", false)]
        public void ShouldProxy_ScrapeOnlyMatchesSuffixAndSubdomains(string url, bool expected)
        {
            var settings = Settings(NetworkOptions.ProxyRoutingMode.ScrapeOnly, "theotherdb.org");

            Assert.Equal(expected, ScrapeProxy.ShouldProxy(settings, url));
        }

        [Fact]
        public void ShouldProxy_ScrapeOnlyEmptyWhitelistProxiesNothing()
        {
            var settings = Settings(NetworkOptions.ProxyRoutingMode.ScrapeOnly);

            Assert.False(ScrapeProxy.ShouldProxy(settings, "https://playback.theotherdb.org/api/metadata"));
        }

        [Fact]
        public void ProxySettings_CurlProxyUrlAndUserOmitCredentialsFromUrl()
        {
            var settings = Settings(NetworkOptions.ProxyRoutingMode.ScrapeOnly);
            settings.Username = "user";
            settings.Password = "p@ss";

            Assert.Equal("http://127.0.0.1:7890", settings.CurlProxyUrl);
            Assert.Equal("user:p@ss", settings.CurlProxyUser);
            Assert.DoesNotContain("p@ss", settings.CurlProxyUrl);
        }

        [Fact]
        public void ProxySettings_CurlProxyUserIsNullWithoutCredentials()
        {
            var settings = Settings(NetworkOptions.ProxyRoutingMode.Global);

            Assert.Null(settings.CurlProxyUser);
            Assert.False(settings.HasCredentials);
        }
    }
}
