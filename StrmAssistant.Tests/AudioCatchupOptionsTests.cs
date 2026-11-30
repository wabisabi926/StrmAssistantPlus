using StrmAssistant.Options;
using System;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    public class AudioCatchupOptionsTests
    {
        [Fact]
        public void AudioMetadataSnapshot_IsDisabledByDefault()
        {
            var options = new MediaInfoPersistOptions();

            Assert.False(options.EnableAudioMetadataSnapshot);
        }

        [Theory]
        [InlineData("None", false)]
        [InlineData("Default", true)]
        [InlineData("Restore", true)]
        public void AudioMetadataSnapshot_RequiresPersistence(string mode, bool expected)
        {
            var options = new MediaInfoPersistOptions { PersistMediaInfoMode = mode };

            Assert.Equal(expected, options.CanUseAudioMetadataSnapshot);
        }

        [Fact]
        public void Catchup_OnlyIncludesAudioWhenSnapshotEnabledAndJsonMissing()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Common/LibraryApi.cs"));
            var mediaInfo = File.ReadAllText(Path.Combine(root, "StrmAssistant/Common/MediaInfoApi.cs"));

            Assert.Contains("var audioMetadataSnapshot = persistOptions.EnableAudioMetadataSnapshot", source);
            Assert.Contains("candidate is Audio && !Plugin.MediaInfoApi.HasMediaInfoJson(candidate)", source);
            Assert.Contains("(persistOptions.EnableAudioMetadataSnapshot && taskItem is Audio)", source);
            Assert.Contains("item is Audio && miOptions.MediaInfoPersist.EnableAudioMetadataSnapshot", source);
            Assert.Contains("!forceReExtract && !needsAudioSnapshot", source);
            Assert.Contains("public bool HasMediaInfoJson(BaseItem item)", mediaInfo);
        }
    }
}
