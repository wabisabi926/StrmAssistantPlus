using StrmAssistant.Mod;
using StrmAssistant.Options;
using Xunit;

namespace StrmAssistant.Tests
{
    public class StrmDirectRedirectCompatibilityTests
    {
        [Fact]
        public void MultichannelCompatibility_IsEnabledByDefault()
        {
            var options = new DirectLinkOptions();

            Assert.True(options.EnableMultichannelAudioCompatibility);
        }

        [Theory]
        [InlineData(true, true, "hls", "aac", null, true)]
        [InlineData(true, true, "HLS", "AAC", 6, true)]
        [InlineData(true, true, "hls", "aac", 2, false)]
        [InlineData(true, true, "hls", "aac", 1, false)]
        [InlineData(true, false, "hls", "aac", null, false)]
        [InlineData(false, true, "hls", "aac", null, false)]
        [InlineData(true, true, "", "aac", null, false)]
        [InlineData(true, true, "hls", "", null, false)]
        [InlineData(true, true, "progressive", "aac", null, false)]
        [InlineData(true, true, "hls", "mp3", null, false)]
        public void ShouldForceStereo_OnlyForEnabledHlsAacCompatibility(bool directLinkEnabled,
            bool compatibilityEnabled, string protocol, string codec, int? maxChannels, bool expected)
        {
            var actual = StrmDirectRedirect.ShouldForceStereo(directLinkEnabled, compatibilityEnabled,
                protocol, codec, maxChannels);

            Assert.Equal(expected, actual);
        }
    }
}
