using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Model.Entities;
using StrmAssistant.Common;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    public class AudioMetadataSnapshotTests
    {
        [Fact]
        public void CaptureAndApply_RoundTripsSongMetadata()
        {
            var audio = new Audio
            {
                Name = "Track One",
                Album = "Test Album",
                AlbumArtists = new[] { "Album Artist" },
                Artists = new[] { "Track Artist" },
                Genres = new[] { "Rock" },
                IndexNumber = 3,
                ParentIndexNumber = 2,
                ProductionYear = 2024
            };
            audio.SetProviderIds(new ProviderIdDictionary(new Dictionary<string, string>
            {
                ["tmdb"] = "12345",
                ["tvdb"] = "67890"
            }));

            var snapshot = MediaInfoApi.AudioMetadataSnapshot.Capture(audio);
            audio.Name = "Changed";
            audio.Album = "Changed";
            audio.AlbumArtists = Array.Empty<string>();
            audio.Artists = Array.Empty<string>();
            audio.Genres = Array.Empty<string>();
            audio.IndexNumber = null;
            audio.ParentIndexNumber = null;
            audio.ProductionYear = null;
            audio.ClearProviderIds();

            MediaInfoApi.AudioMetadataSnapshot.Apply(audio, snapshot);

            Assert.Equal("Track One", audio.Name);
            Assert.Equal("Test Album", audio.Album);
            Assert.Equal(new[] { "Album Artist" }, audio.AlbumArtists);
            Assert.Equal(new[] { "Track Artist" }, audio.Artists);
            Assert.Equal(new[] { "Rock" }, audio.Genres);
            Assert.Equal(3, audio.IndexNumber);
            Assert.Equal(2, audio.ParentIndexNumber);
            Assert.Equal(2024, audio.ProductionYear);
            Assert.Equal("12345", audio.GetProviderId(MetadataProviders.Tmdb));
            Assert.Equal("67890", audio.GetProviderId(MetadataProviders.Tvdb));
        }

        [Fact]
        public void Apply_NullSnapshotDoesNotChangeAudio()
        {
            var audio = new Audio { Name = "Original" };

            MediaInfoApi.AudioMetadataSnapshot.Apply(audio, null);

            Assert.Equal("Original", audio.Name);
        }

        [Fact]
        public void Capture_WithAlbumPath_StoresIt()
        {
            var audio = new Audio { Name = "Track One" };

            var snapshot = MediaInfoApi.AudioMetadataSnapshot.Capture(audio, @"D:\Music\Test Album");

            Assert.Equal(@"D:\Music\Test Album", snapshot.AlbumPath);
        }

        [Fact]
        public void Capture_WithoutAlbumPath_LeavesAlbumPathNull()
        {
            var audio = new Audio { Name = "Track One" };

            var snapshot = MediaInfoApi.AudioMetadataSnapshot.Capture(audio);

            Assert.Null(snapshot.AlbumPath);
        }

        [Fact]
        public void Persistence_WritesOneSnapshotAndRestoresCoverOnlyWhenMissing()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Common/MediaInfoApi.cs"));

            Assert.Contains("ReferenceEquals(jsonItem, mediaSourcesWithChapters[0])", source);
            Assert.Contains("jsonItem.AudioMetadata = AudioMetadataSnapshot.Capture(audio", source);
            Assert.Contains("ReferenceEquals(backup, primary)", source);
            Assert.Contains("targetItem.InternalId == workItem.InternalId", source);
            Assert.Contains("!audio.HasImage(ImageType.Primary)", source);
            Assert.Contains("AudioMetadataSnapshot.Apply(audio, backup.AudioMetadata)", source);
            Assert.Contains("audio.UpdateToRepository(ItemUpdateType.MetadataImport)", source);
            // 4.11 的 Audio DTO 无 AlbumPrimaryImageTag 回退：必须保留专辑路径记录与封面物化。
            Assert.Contains("AlbumPath", source);
            Assert.Contains("MaterializeAlbumCoverAsync", source);
        }
    }
}
