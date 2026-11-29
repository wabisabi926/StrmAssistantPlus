using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.MediaInfo;
using StrmAssistant.Core;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.Mod
{
    internal enum ExclusiveExtractCapabilityLevel
    {
        Limited,
        Compatible,
        Full
    }

    internal sealed class ExclusiveExtractCapabilities
    {
        public ExclusiveExtractCapabilities(TargetResolution canRefreshMetadata, TargetResolution canRefreshImage,
            TargetResolution isSaverEnabledForItem, TargetResolution isProbingAllowed,
            TargetResolution getPlayackMediaSources7, TargetResolution getPlayackMediaSources8,
            TargetResolution addMediaInfoWithProbeSafe, TargetResolution getMediaInfo)
        {
            CanRefreshMetadata = canRefreshMetadata;
            CanRefreshImage = canRefreshImage;
            IsSaverEnabledForItem = isSaverEnabledForItem;
            IsProbingAllowed = isProbingAllowed;
            GetPlayackMediaSources7 = getPlayackMediaSources7;
            GetPlayackMediaSources8 = getPlayackMediaSources8;
            AddMediaInfoWithProbeSafe = addMediaInfoWithProbeSafe;
            GetMediaInfo = getMediaInfo;
        }

        public TargetResolution CanRefreshMetadata { get; }
        public TargetResolution CanRefreshImage { get; }
        public TargetResolution IsSaverEnabledForItem { get; }
        public TargetResolution IsProbingAllowed { get; }
        public TargetResolution GetPlayackMediaSources7 { get; }
        public TargetResolution GetPlayackMediaSources8 { get; }
        public TargetResolution AddMediaInfoWithProbeSafe { get; }
        public TargetResolution GetMediaInfo { get; }

        public IEnumerable<TargetResolution> All => new[]
        {
            CanRefreshMetadata, CanRefreshImage, IsSaverEnabledForItem, IsProbingAllowed,
            GetPlayackMediaSources7, GetPlayackMediaSources8, AddMediaInfoWithProbeSafe, GetMediaInfo
        };

        public bool SupportsPlaybackBoundary =>
            GetPlayackMediaSources7.IsFound && GetPlayackMediaSources8.IsFound && AddMediaInfoWithProbeSafe.IsFound;

        public bool SupportsStrictProbe => GetMediaInfo.IsFound;

        public ExclusiveExtractCapabilityLevel Level
        {
            get
            {
                if (CanRefreshMetadata.IsFound && CanRefreshImage.IsFound &&
                    IsSaverEnabledForItem.IsFound && IsProbingAllowed.IsFound)
                    return ExclusiveExtractCapabilityLevel.Full;

                if (CanRefreshMetadata.IsFound && CanRefreshImage.IsFound && IsProbingAllowed.IsFound)
                    return ExclusiveExtractCapabilityLevel.Compatible;

                return ExclusiveExtractCapabilityLevel.Limited;
            }
        }
    }

    internal static class ExclusiveExtractHookCatalog
    {
        public static ExclusiveExtractCapabilities Resolve(Type providerManagerType, Type ffProbeProviderType,
            Type mediaSourceManagerType, Type mediaProbeManagerType)
        {
            return new ExclusiveExtractCapabilities(
                EmbyTargetResolver.ResolveBySignature(providerManagerType,
                    new[]
                    {
                        typeof(IMetadataProvider), typeof(BaseItem), typeof(LibraryOptions),
                        typeof(bool), typeof(bool), typeof(bool)
                    },
                    typeof(bool), true),
                EmbyTargetResolver.ResolveBySignature(providerManagerType,
                    new[]
                    {
                        typeof(IImageProvider), typeof(BaseItem), typeof(LibraryOptions),
                        typeof(ImageRefreshOptions), typeof(bool), typeof(bool)
                    },
                    typeof(bool), false),
                EmbyTargetResolver.ResolveBySignature(providerManagerType,
                    new[]
                    {
                        typeof(IMetadataSaver), typeof(BaseItem), typeof(LibraryOptions),
                        typeof(ItemUpdateType), typeof(bool), typeof(bool)
                    },
                    typeof(bool), false),
                EmbyTargetResolver.ResolveBySignature(ffProbeProviderType,
                    new[] { typeof(BaseItem), typeof(MetadataRefreshOptions) },
                    typeof(bool), true),
                EmbyTargetResolver.ResolveBySignature(mediaSourceManagerType,
                    new[]
                    {
                        typeof(BaseItem), typeof(User), typeof(bool), typeof(string), typeof(bool), typeof(bool),
                        typeof(CancellationToken)
                    },
                    typeof(Task<List<MediaSourceInfo>>), false),
                EmbyTargetResolver.ResolveBySignature(mediaSourceManagerType,
                    new[]
                    {
                        typeof(BaseItem), typeof(User), typeof(bool), typeof(string), typeof(bool), typeof(bool),
                        typeof(DeviceProfile), typeof(CancellationToken)
                    },
                    typeof(Task<List<MediaSourceInfo>>), false),
                EmbyTargetResolver.ResolveByNameOrSignature(mediaSourceManagerType, "AddMediaInfoWithProbeSafe",
                    new[] { typeof(MediaSourceInfo), typeof(bool), typeof(bool), typeof(CancellationToken) },
                    typeof(Task), false),
                EmbyTargetResolver.ResolveBySignature(mediaProbeManagerType,
                    new[] { typeof(MediaInfoRequest), typeof(CancellationToken) },
                    typeof(Task<MediaInfo>), false));
        }
    }
}
