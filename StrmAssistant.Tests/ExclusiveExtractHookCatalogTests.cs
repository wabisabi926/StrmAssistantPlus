using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.MediaInfo;
using StrmAssistant.Core;
using StrmAssistant.Mod;
using StrmAssistant.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace StrmAssistant.Tests
{
    public class ExclusiveExtractHookCatalogTests
    {
        [Fact]
        public void Resolve_FullCatalog_WhenAllSignaturesExist()
        {
            var capabilities = ExclusiveExtractHookCatalog.Resolve(typeof(FakeProviderManager), typeof(FakeFFProbeProvider),
                typeof(FakeMediaSourceManager), typeof(FakeMediaProbeManager));

            Assert.Equal(ExclusiveExtractCapabilityLevel.Full, capabilities.Level);
            Assert.All(capabilities.All, target => Assert.True(target.IsFound));
            Assert.True(capabilities.SupportsPlaybackBoundary);
            Assert.True(capabilities.SupportsStrictProbe);
        }

        [Fact]
        public void Resolve_CompatibleCatalog_WhenSaverGateMissing()
        {
            var capabilities = ExclusiveExtractHookCatalog.Resolve(typeof(ProviderWithoutSaver), typeof(FakeFFProbeProvider),
                typeof(FakeMediaSourceManager), typeof(FakeMediaProbeManager));

            Assert.Equal(ExclusiveExtractCapabilityLevel.Compatible, capabilities.Level);
            Assert.False(capabilities.IsSaverEnabledForItem.IsFound);
        }

        [Fact]
        public void Resolve_LimitedCatalog_WhenProbeGateMissing()
        {
            var capabilities = ExclusiveExtractHookCatalog.Resolve(typeof(FakeProviderManager), typeof(MissingFFProbeProvider),
                typeof(FakeMediaSourceManager), typeof(FakeMediaProbeManager));

            Assert.Equal(ExclusiveExtractCapabilityLevel.Limited, capabilities.Level);
            Assert.False(capabilities.IsProbingAllowed.IsFound);
        }

        [Fact]
        public void ResolveBySignature_AmbiguousSignature_ReturnsMissing()
        {
            var target = EmbyTargetResolver.ResolveBySignature(typeof(AmbiguousProvider),
                new[] { typeof(BaseItem) }, typeof(bool), true);

            Assert.False(target.IsFound);
            Assert.Contains("ambiguous", target.FailureReason);
        }

        [Fact]
        public void Active411Gates_BindFromCatalogAndKeepProbeProcessDisabled()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Mod/ExclusiveExtract.cs"));

            Assert.Contains("_canRefreshMetadata = _capabilities?.CanRefreshMetadata.Method;", source);
            Assert.Contains("_canRefreshImage = _capabilities?.CanRefreshImage.Method;", source);
            Assert.Contains("_isSaverEnabledForItem = _capabilities?.IsSaverEnabledForItem.Method;", source);
            Assert.Contains("_isProbingAllowed = null;", source);
            Assert.Contains("CanRefreshImagePrefix(IImageProvider __0, BaseItem __1", source);
            Assert.Contains("CanRefreshMetadataPrefix(IMetadataProvider __0, BaseItem __1", source);
            Assert.Contains("IsSaverEnabledForItemPrefix(IMetadataSaver __0, BaseItem __1", source);
            Assert.Contains("CurrentRefreshContext.Value = CreateRefreshContext(__0, __1, __3);", source);
            Assert.Contains("GetMediaInfoPrefix(MediaInfoRequest __0", source);
            Assert.Contains("ExclusiveControl.StrictProbeBlock", source);
            Assert.Contains("AllowPlaybackItem(__0, __3);", source);
        }

        [Fact]
        public async Task StrictProbe_BlocksUnlistedMediaSource()
        {
            var options = new MediaInfoExtractOptions
            {
                ExtractionPerformance = new ExtractionPerformanceOptions
                {
                    ExclusiveControlFeatures = MediaInfoExtractOptions.ExclusiveControl.StrictProbeBlock.ToString()
                },
                MediaInfoPersist = new MediaInfoPersistOptions { PersistMediaInfoMode = "None" }
            };
            Utility.UpdateExclusiveControlFeatures(options);
            try
            {
                var request = new MediaInfoRequest
                {
                    MediaSource = new MediaSourceInfo { ItemId = "strict-test", Path = @"C:\temp\strict-test.mp4" }
                };
                var method = typeof(ExclusiveExtract).GetMethod("GetMediaInfoPrefix",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var args = new object[] { request, CancellationToken.None, null };

                var allowed = (bool)method.Invoke(null, args);

                Assert.False(allowed);
                var result = (Task<MediaInfo>)args[2];
                Assert.NotNull(result);
                Assert.Null(await result);
            }
            finally
            {
                Utility.UpdateExclusiveControlFeatures(new MediaInfoExtractOptions());
            }
        }

        [Fact]
        public void StrictProbe_AllowsPlaybackItem()
        {
            var options = new MediaInfoExtractOptions
            {
                ExtractionPerformance = new ExtractionPerformanceOptions
                {
                    ExclusiveControlFeatures = MediaInfoExtractOptions.ExclusiveControl.StrictProbeBlock.ToString()
                },
                MediaInfoPersist = new MediaInfoPersistOptions { PersistMediaInfoMode = "None" }
            };
            Utility.UpdateExclusiveControlFeatures(options);
            try
            {
                var item = new Video { Id = Guid.NewGuid() };
                ExclusiveExtract.AllowPlaybackItem(item, "strict-playback");
                var request = new MediaInfoRequest
                {
                    MediaSource = new MediaSourceInfo
                    {
                        ItemId = item.Id.ToString(),
                        Path = @"C:\temp\strict-playback.mp4"
                    }
                };
                var method = typeof(ExclusiveExtract).GetMethod("GetMediaInfoPrefix",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var args = new object[] { request, CancellationToken.None, null };

                var allowed = (bool)method.Invoke(null, args);

                Assert.True(allowed);
                Assert.Null(args[2]);

                var playbackSource = new MediaSourceInfo
                {
                    ItemId = item.Id.ToString(),
                    Id = "dynamic-playback-source",
                    Path = @"C:\temp\dynamic-playback-source.mp4"
                };
                var addMediaInfo = typeof(ExclusiveExtract).GetMethod("AddMediaInfoWithProbeSafePrefix",
                    BindingFlags.Static | BindingFlags.NonPublic);
                addMediaInfo.Invoke(null, new object[] { playbackSource, false, false, CancellationToken.None });

                var sourceRequest = new MediaInfoRequest
                {
                    MediaSource = new MediaSourceInfo
                    {
                        Id = playbackSource.Id,
                        Path = playbackSource.Path
                    }
                };
                var sourceArgs = new object[] { sourceRequest, CancellationToken.None, null };

                Assert.True((bool)method.Invoke(null, sourceArgs));
                Assert.Null(sourceArgs[2]);
            }
            finally
            {
                Utility.UpdateExclusiveControlFeatures(new MediaInfoExtractOptions());
            }
        }

        [Fact]
        public void CreateRefreshContext_NewItem_DoesNotRequirePluginServices()
        {
            var item = new Video { DateLastRefreshed = DateTimeOffset.MinValue };
            var options = new MediaBrowser.Controller.Providers.MetadataRefreshOptions((IDirectoryService)null);
            var libraryOptions = new LibraryOptions();
            var method = typeof(ExclusiveExtract).GetMethod("CreateRefreshContext",
                BindingFlags.Static | BindingFlags.NonPublic);

            var context = (ExclusiveExtract.RefreshContext)method.Invoke(null,
                new object[] { item, options, libraryOptions });

            Assert.True(context.IsNewItem);
        }

        private sealed class FakeProviderManager
        {
            private static bool CanRefreshMetadata(IMetadataProvider provider, BaseItem item,
                LibraryOptions libraryOptions, bool includeDisabled, bool forceEnableInternetMetadata,
                bool ignoreMetadataLock) => true;

            private bool CanRefreshImage(IImageProvider provider, BaseItem item, LibraryOptions libraryOptions,
                ImageRefreshOptions refreshOptions, bool ignoreMetadataLock, bool ignoreLibraryOptions) => true;

            private bool IsSaverEnabledForItem(IMetadataSaver saver, BaseItem item,
                LibraryOptions libraryOptions, ItemUpdateType updateType, bool includeDisabled,
                bool ignoreMetadataLock) => true;
        }

        private sealed class ProviderWithoutSaver
        {
            private static bool CanRefreshMetadata(IMetadataProvider provider, BaseItem item,
                LibraryOptions libraryOptions, bool includeDisabled, bool forceEnableInternetMetadata,
                bool ignoreMetadataLock) => true;

            private bool CanRefreshImage(IImageProvider provider, BaseItem item, LibraryOptions libraryOptions,
                ImageRefreshOptions refreshOptions, bool ignoreMetadataLock, bool ignoreLibraryOptions) => true;
        }

        private static class FakeFFProbeProvider
        {
            private static bool IsProbingAllowed(BaseItem item,
                MediaBrowser.Controller.Providers.MetadataRefreshOptions options) => true;
        }

        private static class MissingFFProbeProvider
        {
        }

        private sealed class FakeMediaSourceManager
        {
            private Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user,
                bool allowMediaProbe, string probeMediaSourceId, bool enablePathSubstitution,
                bool fillChapters, CancellationToken cancellationToken) =>
                Task.FromResult(new List<MediaSourceInfo>());

            private Task<List<MediaSourceInfo>> GetPlayackMediaSources(BaseItem item, User user,
                bool allowMediaProbe, string probeMediaSourceId, bool enablePathSubstitution,
                bool fillChapters, DeviceProfile deviceProfile, CancellationToken cancellationToken) =>
                Task.FromResult(new List<MediaSourceInfo>());

            private Task AddMediaInfoWithProbeSafe(MediaSourceInfo mediaSource, bool isAudio,
                bool addProbeDelay, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        private sealed class FakeMediaProbeManager
        {
            private Task<MediaInfo> GetMediaInfo(MediaInfoRequest request, CancellationToken cancellationToken) =>
                Task.FromResult<MediaInfo>(null);
        }

        private static class AmbiguousProvider
        {
            private static bool Gate(BaseItem item) => true;
            private static bool Gate<T>(BaseItem item) => true;
        }
    }
}
