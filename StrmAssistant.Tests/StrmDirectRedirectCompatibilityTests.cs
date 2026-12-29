using StrmAssistant.Mod;
using StrmAssistant.Options;
using Xunit;

namespace StrmAssistant.Tests
{
    public class StrmDirectRedirectCompatibilityTests
    {
        [Theory]
        [InlineData(true, "hls", "aac", null, true)]
        [InlineData(true, "HLS", "AAC", 6, true)]
        [InlineData(true, "hls", "aac", 2, false)]
        [InlineData(true, "hls", "aac", 1, false)]
        [InlineData(false, "hls", "aac", null, false)]
        [InlineData(true, "", "aac", null, false)]
        [InlineData(true, "hls", "", null, false)]
        [InlineData(true, "progressive", "aac", null, false)]
        [InlineData(true, "hls", "mp3", null, false)]
        public void ShouldLimitMultichannelAudio_OnlyForEnabledHlsAacRequests(bool directLinkEnabled,
            string protocol, string codec, int? maxChannels, bool expected)
        {
            var actual = StrmDirectRedirect.ShouldLimitMultichannelAudio(directLinkEnabled, protocol, codec,
                maxChannels);

            Assert.Equal(expected, actual);
        }

        [Fact]
        public void DirectLinkOptions_DoesNotExposeMultichannelCompatibilitySwitch()
        {
            var property = typeof(DirectLinkOptions).GetProperty("EnableMultichannelAudioCompatibility");

            Assert.Null(property);
        }
    }
}
