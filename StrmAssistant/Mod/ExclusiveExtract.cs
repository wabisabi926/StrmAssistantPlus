using Emby.Media.Model.ProbeModel;
using HarmonyLib;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.MediaInfo;
using MediaBrowser.Model.Services;
using StrmAssistant.Common;
using StrmAssistant.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using static StrmAssistant.Mod.PatchManager;
using static StrmAssistant.Options.MediaInfoExtractOptions;
using static StrmAssistant.Options.Utility;

namespace StrmAssistant.Mod
{
    public class ExclusiveExtract : PatchBase<ExclusiveExtract>
    {
        internal class RefreshContext
        {
            public long InternalId { get; set; }
            public MetadataRefreshOptions MetadataRefreshOptions { get; set; }
            public bool IsNewItem { get; set; }
            public bool IsScanning { get; set; }
            public bool IsPlayback { get; set; }
            public bool IsFileChanged { get; set; }
            public bool IsExternalSubtitleChanged { get; set; }
            public bool IsPersistInScope { get; set; }
            public bool MediaInfoUpdated { get; set; }
            public bool HasMetadataFetchers { get; set; }
        }

        private static MethodInfo _canRefreshMetadata;
        private static MethodInfo _canRefreshImage;
        private static MethodInfo _clearImages;
        private static MethodInfo _isSaverEnabledForItem;
        private static MethodInfo _afterMetadataRefresh;
        private static MethodInfo _isProbingAllowed;
        private static MethodInfo _runFfProcess;
        private static MethodInfo _getInputArgument;
        private static MethodInfo _getMediaInfo;

        private static MethodInfo _addVirtualFolder;
        private static MethodInfo _removeVirtualFolder;
        private static MethodInfo _addMediaPath;
        private static MethodInfo _removeMediaPath;

        private static MethodInfo _saveChapters;
        private static MethodInfo _deleteChapters;

        private static MethodInfo _getRefreshOptions;
        private static MethodInfo _refreshSingleItem;
        private static MethodInfo _getPlayackMediaSources7;
        private static MethodInfo _getPlayackMediaSources8;
        private static MethodInfo _addMediaInfoWithProbeSafe;
        private static MethodInfo _getMediaInfoRequest;
        private static ExclusiveExtractCapabilities _capabilities;

        internal static ExclusiveExtractCapabilities Capabilities => _capabilities;

        private static readonly AsyncLocal<bool> ShouldCleanEmbeddedMetadata = new AsyncLocal<bool>();
        private static readonly AsyncLocal<long> ExclusiveItem = new AsyncLocal<long>();
        private static readonly AsyncLocal<long> ProtectIntroItem = new AsyncLocal<long>();
        private static readonly AsyncLocal<RefreshContext> CurrentRefreshContext = new AsyncLocal<RefreshContext>();
        private static readonly ConcurrentDictionary<string, DateTimeOffset> PlaybackItems =
            new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<string, DateTimeOffset> PlaybackPaths =
            new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan PlaybackAllowTtl = TimeSpan.FromMinutes(10);

        public ExclusiveExtract()
        {
            var enabled = Plugin.Instance.MediaInfoExtractStore.GetOptions().ExtractionPerformance.ExclusiveExtract;
            PatchTracker.IsFeatureEnabled = enabled;

            Initialize();

            PatchFfProbeProcess();

            if (enabled)
            {
                Patch();
            }
        }

        protected override void OnInitialize()
        {
            var embyProviders = Assembly.Load("Emby.Providers");
            var providerManager = embyProviders.GetType("Emby.Providers.Manager.ProviderManager");
            _canRefreshMetadata = providerManager.GetMethod("CanRefresh", BindingFlags.Static | BindingFlags.NonPublic);
            _canRefreshImage = providerManager.GetMethod("CanRefresh", BindingFlags.Instance | BindingFlags.NonPublic);
            var itemImageProvider = embyProviders.GetType("Emby.Providers.Manager.ItemImageProvider");
            _clearImages = itemImageProvider?.GetMethod("ClearImages", BindingFlags.Instance | BindingFlags.NonPublic);
            _isSaverEnabledForItem =
                providerManager.GetMethod("IsSaverEnabledForItem", BindingFlags.Instance | BindingFlags.NonPublic);
            _afterMetadataRefresh =
                typeof(BaseItem).GetMethod("AfterMetadataRefresh", BindingFlags.Instance | BindingFlags.Public);
            var fFProbeProvider = embyProviders.GetType("Emby.Providers.MediaInfo.FFProbeProvider");
            _isProbingAllowed =
                fFProbeProvider?.GetMethod("IsProbingAllowed", BindingFlags.Static | BindingFlags.NonPublic);

            var mediaEncodingAssembly = Assembly.Load("Emby.Server.MediaEncoding");
            var mediaProbeManager =
                mediaEncodingAssembly.GetType("Emby.Server.MediaEncoding.Probing.MediaProbeManager");
            _runFfProcess =
                mediaProbeManager?.GetMethod("RunFfProcess", BindingFlags.Instance | BindingFlags.NonPublic);
            var encodingHelpers = mediaEncodingAssembly.GetType("Emby.Server.MediaEncoding.Encoder.EncodingHelpers");
            _getInputArgument =
                encodingHelpers?.GetMethod("GetInputArgument", BindingFlags.Static | BindingFlags.Public);
            var probeResultNormalizer =
                mediaEncodingAssembly.GetType("Emby.Server.MediaEncoding.Probing.ProbeResultNormalizer");
            _getMediaInfo =
                probeResultNormalizer?.GetMethod("GetMediaInfo", BindingFlags.Instance | BindingFlags.Public);

            _capabilities = ExclusiveExtractHookCatalog.Resolve(providerManager, fFProbeProvider,
                Plugin.Instance.MediaSourceManager?.GetType(), Plugin.Instance.MediaProbeManager?.GetType());
            _getPlayackMediaSources7 = _capabilities?.GetPlayackMediaSources7.Method;
            _getPlayackMediaSources8 = _capabilities?.GetPlayackMediaSources8.Method;
            _addMediaInfoWithProbeSafe = _capabilities?.AddMediaInfoWithProbeSafe.Method;
            _getMediaInfoRequest = _capabilities?.GetMediaInfo.Method;
            LogCapabilities();

            var embyApi = Assembly.Load("Emby.Api");
            var libraryStructureService = embyApi.GetType("Emby.Api.Library.LibraryStructureService");
            _addVirtualFolder = libraryStructureService?.GetMethod("Post",
                new[] { embyApi.GetType("Emby.Api.Library.AddVirtualFolder") });
            _removeVirtualFolder = libraryStructureService?.GetMethod("Any",
                new[] { embyApi.GetType("Emby.Api.Library.RemoveVirtualFolder") });
            _addMediaPath = libraryStructureService?.GetMethod("Post",
                new[] { embyApi.GetType("Emby.Api.Library.AddMediaPath") });
            _removeMediaPath = libraryStructureService?.GetMethod("Any",
                new[] { embyApi.GetType("Emby.Api.Library.RemoveMediaPath") });
            
            var embyServerImplementationsAssembly = Assembly.Load("Emby.Server.Implementations");
            var sqliteItemRepository =
                embyServerImplementationsAssembly.GetType("Emby.Server.Implementations.Data.SqliteItemRepository") ??
                EmbyTargetResolver.FindImplementationType(embyServerImplementationsAssembly,
                    typeof(MediaBrowser.Controller.Persistence.IItemRepository));
            _saveChapters = sqliteItemRepository?.GetMethod("SaveChapters",
                BindingFlags.Instance | BindingFlags.Public, null,
                new[] { typeof(long), typeof(bool), typeof(List<ChapterInfo>) }, null);
            _deleteChapters = sqliteItemRepository?.GetMethod("DeleteChapters",
                BindingFlags.Instance | BindingFlags.Public, null,
                new[] { typeof(long), typeof(MarkerType[]) }, null);

            var itemRefreshService = embyApi.GetType("Emby.Api.ItemRefreshService");
            _getRefreshOptions =
                itemRefreshService?.GetMethod("GetRefreshOptions", BindingFlags.Instance | BindingFlags.NonPublic) ??
                EmbyTargetResolver.ResolveBySignature(itemRefreshService,
                    new[] { embyApi.GetType("Emby.Api.RefreshItem") },
                    typeof(MetadataRefreshOptions), false).Method;

            if (EmbyVersionAdapter.Instance.ApiVersion >= EmbyApiVersion.V4_11)
            {
                // 4.11 的刷新门禁仍存在，但方法名被混淆；仅启用独占时通过 Prepare 挂载。
                _canRefreshMetadata = _capabilities?.CanRefreshMetadata.Method;
                _canRefreshImage = _capabilities?.CanRefreshImage.Method;
                _clearImages = null;
                _isSaverEnabledForItem = _capabilities?.IsSaverEnabledForItem.Method;
                _isProbingAllowed = null;
                _runFfProcess = null;
                _getInputArgument = null;

                _refreshSingleItem = EmbyTargetResolver.ResolveByName(providerManager, "RefreshSingleItem",
                    new[]
                    {
                        typeof(BaseItem), typeof(MetadataRefreshOptions), typeof(BaseItem[]),
                        typeof(LibraryOptions), typeof(CancellationToken)
                    }).Method;

                var activeLevel = _canRefreshMetadata != null && _canRefreshImage != null &&
                                  _isSaverEnabledForItem != null
                    ? "compatible"
                    : "limited";
                Plugin.Instance.Logger.Info(
                    $"ExclusiveExtract - 4.11 active mode={activeLevel}; signature catalog={_capabilities?.Level}; native chapter transaction, content-probe cleanup and alternate-version hooks active");
            }
        }

        private static void LogCapabilities()
        {
            if (_capabilities == null) return;

            foreach (var target in _capabilities.All)
            {
                if (target.IsFound)
                    Plugin.Instance.Logger.Info("ExclusiveExtract - hook available: " + target.Description);
                else
                    Plugin.Instance.Logger.Warn("ExclusiveExtract - hook unavailable: " + target);
            }
        }

        protected override void Prepare(bool apply)
        {
            if (_getPlayackMediaSources7 != null)
                PatchUnpatch(PatchTracker, apply, _getPlayackMediaSources7,
                    prefix: nameof(GetPlayackMediaSources7Prefix));
            if (_getPlayackMediaSources8 != null)
                PatchUnpatch(PatchTracker, apply, _getPlayackMediaSources8,
                    prefix: nameof(GetPlayackMediaSources8Prefix));
            if (_addMediaInfoWithProbeSafe != null)
                PatchUnpatch(PatchTracker, apply, _addMediaInfoWithProbeSafe,
                    prefix: nameof(AddMediaInfoWithProbeSafePrefix));
            if (_getMediaInfoRequest != null)
                PatchUnpatch(PatchTracker, apply, _getMediaInfoRequest,
                    prefix: nameof(GetMediaInfoPrefix));
            if (_canRefreshImage != null)
                PatchUnpatch(PatchTracker, apply, _canRefreshImage, prefix: nameof(CanRefreshImagePrefix));
            if (_canRefreshMetadata != null)
                PatchUnpatch(PatchTracker, apply, _canRefreshMetadata, prefix: nameof(CanRefreshMetadataPrefix),
                    postfix: nameof(CanRefreshMetadataPostfix));
            if (_clearImages != null)
                PatchUnpatch(PatchTracker, apply, _clearImages, prefix: nameof(ClearImagesPrefix));
            if (_isSaverEnabledForItem != null)
                PatchUnpatch(PatchTracker, apply, _isSaverEnabledForItem, prefix: nameof(IsSaverEnabledForItemPrefix));
            if (_afterMetadataRefresh != null)
                PatchUnpatch(PatchTracker, apply, _afterMetadataRefresh, prefix: nameof(AfterMetadataRefreshPrefix));
            if (_addVirtualFolder != null)
                PatchUnpatch(PatchTracker, apply, _addVirtualFolder, prefix: nameof(RefreshLibraryPrefix));
            if (_removeVirtualFolder != null)
                PatchUnpatch(PatchTracker, apply, _removeVirtualFolder, prefix: nameof(RefreshLibraryPrefix));
            if (_addMediaPath != null)
                PatchUnpatch(PatchTracker, apply, _addMediaPath, prefix: nameof(RefreshLibraryPrefix));
            if (_removeMediaPath != null)
                PatchUnpatch(PatchTracker, apply, _removeMediaPath, prefix: nameof(RefreshLibraryPrefix));
            if (_saveChapters != null && EmbyVersionAdapter.Instance.ApiVersion < EmbyApiVersion.V4_11)
                PatchUnpatch(PatchTracker, apply, _saveChapters, prefix: nameof(SaveChaptersPrefix));
            if (_deleteChapters != null)
                PatchUnpatch(PatchTracker, apply, _deleteChapters, prefix: nameof(DeleteChaptersPrefix));
            if (_getRefreshOptions != null)
                PatchUnpatch(PatchTracker, apply, _getRefreshOptions, postfix: nameof(GetRefreshOptionsPostfix));
            if (_refreshSingleItem != null)
                PatchUnpatch(PatchTracker, apply, _refreshSingleItem,
                    prefix: nameof(RefreshSingleItem411Prefix), postfix: nameof(RefreshSingleItem411Postfix));
        }

        private void PatchFfProbeProcess()
        {
            if (_runFfProcess != null)
                PatchUnpatch(PatchTracker, true, _runFfProcess, prefix: nameof(RunFfProcessPrefix),
                    finalizer: nameof(RunFfProcessFinalizer));
            if (_getInputArgument != null)
                PatchUnpatch(PatchTracker, true, _getInputArgument, prefix: nameof(GetInputArgumentPrefix));
            if (_isProbingAllowed != null)
                PatchUnpatch(PatchTracker, true, _isProbingAllowed, prefix: nameof(IsProbingAllowedPrefix));
            if (_getMediaInfo != null)
                PatchUnpatch(PatchTracker, true, _getMediaInfo, postfix: nameof(GetMediaInfoPostfix));
        }

        public static void AllowExtractInstance(BaseItem item)
        {
            if (!IsExclusiveFeatureSelected(ExclusiveControl.NoIntroProtect) &&
                item.DateLastRefreshed != DateTimeOffset.MinValue && item is Episode &&
                Plugin.ChapterApi.HasIntro(item))
            {
                ProtectIntroItem.Value = item.InternalId;
            }

            ExclusiveItem.Value = item.InternalId;
        }

        internal static void AllowPlaybackItem(BaseItem item, string mediaSourceId = null)
        {
            if (item == null) return;

            RememberAllow(PlaybackItems, item.Id.ToString());
            if (!string.IsNullOrEmpty(mediaSourceId))
                RememberAllow(PlaybackItems, "source:" + mediaSourceId);

            var path = NormalizeProbePath(item.Path);
            if (path != null) RememberAllow(PlaybackPaths, path);
        }

        // PlaybackStart 晚于首次 PlaybackInfo，使用短 TTL 白名单覆盖首次及后续探测。
        [HarmonyPrefix]
        private static void GetPlayackMediaSources7Prefix(BaseItem __0, User __1, bool __2, string __3,
            bool __4, bool __5, CancellationToken __6)
        {
            AllowPlaybackItem(__0, __3);
        }

        [HarmonyPrefix]
        private static void GetPlayackMediaSources8Prefix(BaseItem __0, User __1, bool __2, string __3,
            bool __4, bool __5, DeviceProfile __6, CancellationToken __7)
        {
            AllowPlaybackItem(__0, __3);
        }

        [HarmonyPrefix]
        private static void AddMediaInfoWithProbeSafePrefix(MediaSourceInfo __0, bool __1, bool __2,
            CancellationToken __3)
        {
            if (__0 == null || !(IsPlaybackIdentity(__0.ItemId) || IsPlaybackIdentity(__0.Id))) return;

            var path = NormalizeProbePath(__0.ProbePath) ?? NormalizeProbePath(__0.Path);
            if (path != null) RememberAllow(PlaybackPaths, path);
        }

        [HarmonyPrefix]
        private static bool GetMediaInfoPrefix(MediaInfoRequest __0, CancellationToken __1,
            ref Task<MediaInfo> __result)
        {
            var source = __0?.MediaSource;
            if (source == null) return true;

            if (ExclusiveItem.Value != 0 || IsPlaybackIdentity(source.ItemId) || IsPlaybackIdentity(source.Id) ||
                IsPlaybackPath(source.ProbePath) || IsPlaybackPath(source.Path))
                return true;

            if (!IsExclusiveFeatureSelected(ExclusiveControl.StrictProbeBlock)) return true;

            __result = Task.FromResult<MediaInfo>(null);
            return false;
        }

        private static void RememberAllow(ConcurrentDictionary<string, DateTimeOffset> store, string key)
        {
            if (!string.IsNullOrEmpty(key)) store[key] = DateTimeOffset.UtcNow.Add(PlaybackAllowTtl);
        }

        private static bool IsPlaybackIdentity(string key)
        {
            return IsAllowlisted(PlaybackItems, key) || IsAllowlisted(PlaybackItems, "source:" + key);
        }

        private static bool IsPlaybackPath(string path)
        {
            return IsAllowlisted(PlaybackPaths, NormalizeProbePath(path));
        }

        private static bool IsAllowlisted(ConcurrentDictionary<string, DateTimeOffset> store, string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (store.TryGetValue(key, out var expiresAt) && expiresAt > DateTimeOffset.UtcNow) return true;

            if (expiresAt != default)
                ((ICollection<KeyValuePair<string, DateTimeOffset>>)store).Remove(
                    new KeyValuePair<string, DateTimeOffset>(key, expiresAt));
            return false;
        }

        private static string NormalizeProbePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;

            var normalized = path.Trim().Trim('"');
            if (normalized.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(5).Trim('"');

            return string.IsNullOrEmpty(normalized) ? null : normalized;
        }

        [HarmonyPrefix]
        private static void RunFfProcessPrefix(ref int timeoutMs)
        {
            if (ExclusiveItem.Value != 0)
            {
                timeoutMs = 60000 * Plugin.Instance.MainOptionsStore.GetOptions().TaskConcurrency.MaxConcurrentCount;
            }
        }

        [HarmonyPrefix]
        private static bool GetInputArgumentPrefix(ref string input, MediaProtocol protocol, ref string __result)
        {
            if (protocol == MediaProtocol.Http)
            {
                __result = string.Format(CultureInfo.InvariantCulture, "\"{0}\"", input);
                return false;
            }

            if (LibraryApi.IsFileShortcut(input))
            {
                var inputPath = input;
                var mountPath = Task.Run(async () => await Plugin.LibraryApi.GetStrmMountPath(inputPath)).Result;
                if (!string.IsNullOrEmpty(mountPath))
                {
                    input = mountPath;
                }
            }

            return true;
        }

        [HarmonyPrefix]
        private static void IsProbingAllowedPrefix(BaseItem item, MetadataRefreshOptions options)
        {
            if (item is Movie || item is Episode)
            {
                ShouldCleanEmbeddedMetadata.Value = true;
            }
        }

        [HarmonyPostfix]
        private static void GetMediaInfoPostfix(ProbeResult data, bool isAudio, string path, MediaProtocol protocol,
            MediaInfo __result)
        {
            if (isAudio) return;

            if (!ShouldCleanEmbeddedMetadata.Value) return;

            if (!Plugin.Instance.MediaInfoExtractStore.GetOptions().MediaInfoPersist.ClearEmbeddedMetadata) return;

            __result.Name = null;
            __result.Overview = null;
            __result.PremiereDate = null;
            __result.ProductionYear = null;
            __result.Studios = Array.Empty<string>();
            __result.Tags = Array.Empty<string>();
            __result.Album = null;
            __result.AlbumArtists = Array.Empty<string>();
            __result.AlbumTags = Array.Empty<string>();
            __result.Artists = Array.Empty<string>();
            __result.Genres = Array.Empty<string>();
            __result.MediaStreams = __result.MediaStreams.Where(ms => ms.Type != MediaStreamType.EmbeddedImage).ToList();
        }

        [HarmonyFinalizer]
        private static void RunFfProcessFinalizer(Task __result, Exception __exception)
        {
            if (__result.IsCanceled || __result.IsFaulted) return;

            if (ExclusiveItem.Value == 0) return;

            var result = Traverse.Create(__result).Property("Result").GetValue();

            if (result != null)
            {
                var traverseResult = Traverse.Create(result);
                var standardOutput = traverseResult.Property("StandardOutput").GetValue().ToString();
                var standardError = traverseResult.Property("StandardError").GetValue().ToString();

                if (standardOutput != null && standardError != null)
                {
                    var partialOutput = standardOutput.Length > 20
                        ? standardOutput.Substring(0, 20)
                        : standardOutput;

                    if (Regex.Replace(partialOutput, @"\s+", "") == "{}")
                    {
                        var lines = standardError.Split(new[] { '\r', '\n' },
                            StringSplitOptions.RemoveEmptyEntries);

                        if (lines.Length > 0)
                        {
                            var errorMessage = lines[lines.Length - 1].Trim();

                            Plugin.Instance.Logger.Error("MediaInfoExtract - FfProbe Error: " + errorMessage);
                        }
                    }
                }
            }
        }

        [HarmonyPrefix]
        private static bool CanRefreshImagePrefix(IImageProvider __0, BaseItem __1, LibraryOptions __2,
            ImageRefreshOptions __3, bool __4, bool __5, ref bool __result)
        {
            var provider = __0;
            var item = __1;
            var libraryOptions = __2;
            var refreshOptions = __3;

            if (ExclusiveItem.Value != 0 && ExclusiveItem.Value == item.InternalId ||
                IsPlaybackIdentity(item.Id.ToString()) || IsPlaybackPath(item.Path))
            {
                return true;
            }

            if ((item.Parent is null && item.ExtraType is null) || !(item is Video || item is Audio))
            {
                return true;
            }

            if (refreshOptions is MetadataRefreshOptions options)
            {
                CurrentRefreshContext.Value ??= CreateRefreshContext(item, options, libraryOptions);

                if (CurrentRefreshContext.Value.IsNewItem)
                {
                    return true;
                }

                if (provider is IDynamicImageProviderWithLibraryOptions && item.HasImage(ImageType.Primary) &&
                    (IsExclusiveFeatureSelected(item.InternalId, ExclusiveControl.CatchAllBlock) ||
                     !IsExclusiveFeatureSelected(ExclusiveControl.CatchAllAllow) && !options.ReplaceAllImages))
                {
                    __result = false;
                    return false;
                }
            }

            return true;
        }

        private static RefreshContext CreateRefreshContext(BaseItem item, MetadataRefreshOptions options,
            LibraryOptions libraryOptions)
        {
            var context = new RefreshContext
            {
                InternalId = item.InternalId,
                MetadataRefreshOptions = options,
                IsNewItem = item.DateLastRefreshed == DateTimeOffset.MinValue,
                IsScanning = options.MetadataRefreshMode <= MetadataRefreshMode.Default &&
                             options.ImageRefreshMode <= MetadataRefreshMode.Default,
                HasMetadataFetchers = libraryOptions?.TypeOptions?.Any(t =>
                    t.Type == item.GetType().Name && t.MetadataFetchers.Any()) == true
            };

            if (context.IsNewItem) return context;

            if (options.MetadataRefreshMode == MetadataRefreshMode.FullRefresh &&
                options.ImageRefreshMode == MetadataRefreshMode.Default &&
                !options.ReplaceAllMetadata && !options.ReplaceAllImages)
            {
                context.IsPlayback = true;
            }

            if (Plugin.LibraryApi.HasFileChanged(item, options.DirectoryService))
            {
                context.IsFileChanged = true;
            }

            if (!IsExclusiveFeatureSelected(item.InternalId, ExclusiveControl.IgnoreExtSubChange) &&
                item is Video &&
                Plugin.SubtitleApi.HasExternalSubtitleChanged(item, options.DirectoryService, false))
            {
                context.IsExternalSubtitleChanged = true;
                options.EnableRemoteContentProbe = true;
            }

            if ((!IsExclusiveFeatureSelected(ExclusiveControl.IgnoreFileChange) &&
                 IsExclusiveFeatureSelected(ExclusiveControl.ExtractOnFileChange) &&
                 context.IsFileChanged && Plugin.LibraryApi.HasMediaInfo(item)) ||
                IsExclusiveFeatureSelected(ExclusiveControl.CatchAllAllow))
            {
                options.EnableRemoteContentProbe = true;
                EnableImageCapture.AllowImageCaptureInstance(item);
            }

            return context;
        }

        [HarmonyPrefix]
        private static bool CanRefreshMetadataPrefix(IMetadataProvider __0, BaseItem __1,
            LibraryOptions __2, bool __3, bool __4, bool __5, ref bool __result, out bool __state)
        {
            var provider = __0;
            var item = __1;
            __state = false;
            
            if (ExclusiveItem.Value != 0 && ExclusiveItem.Value == item.InternalId ||
                IsPlaybackIdentity(item.Id.ToString()) || IsPlaybackPath(item.Path))
            {
                return true;
            }

            if ((item.Parent is null && item.ExtraType is null) ||
                !(provider is IPreRefreshProvider && provider.Name == "ffprobe"))
            {
                return true;
            }

            if (CurrentRefreshContext.Value != null && CurrentRefreshContext.Value.InternalId == item.InternalId)
            {
                __state = true;

                if (CurrentRefreshContext.Value.IsNewItem)
                {
                    __result = false;
                    return false;
                }

                var refreshOptions = CurrentRefreshContext.Value.MetadataRefreshOptions;

                if (!IsExclusiveFeatureSelected(ExclusiveControl.IgnoreFileChange) &&
                    CurrentRefreshContext.Value.IsFileChanged ||
                    IsExclusiveFeatureSelected(ExclusiveControl.ExtractAlternative))
                {
                    return true;
                }

                if (CurrentRefreshContext.Value.IsScanning ||
                    !IsExclusiveFeatureSelected(ExclusiveControl.CatchAllAllow) && refreshOptions.SearchResult != null)
                {
                    __result = false;
                    return false;
                }

                if (!IsExclusiveFeatureSelected(item.InternalId, ExclusiveControl.CatchAllBlock) && !item.IsShortcut &&
                    refreshOptions.ReplaceAllImages)
                {
                    return true;
                }

                if (!IsExclusiveFeatureSelected(ExclusiveControl.CatchAllAllow) && Plugin.LibraryApi.HasMediaInfo(item))
                {
                    __result = false;
                    return false;
                }

                if (IsExclusiveFeatureSelected(ExclusiveControl.CatchAllAllow) ||
                    !IsExclusiveFeatureSelected(item.InternalId, ExclusiveControl.CatchAllBlock) && !item.IsShortcut)
                {
                    return true;
                }

                if (IsExclusiveFeatureSelected(item.InternalId, ExclusiveControl.CatchAllBlock) &&
                    !CurrentRefreshContext.Value.IsPlayback)
                {
                    return false;
                }

                return true;
            }

            return true;
        }

        [HarmonyPostfix]
        private static void CanRefreshMetadataPostfix(IMetadataProvider __0, BaseItem __1,
            LibraryOptions __2, bool __3, bool __4, bool __5, ref bool __result, bool __state)
        {
            var item = __1;
            if (!__state) return;

            var isPersistInScope = !IsExclusiveFeatureSelected(ExclusiveControl.NoPersistIntegration) && item is Video;
            CurrentRefreshContext.Value.IsPersistInScope = isPersistInScope;

            if (__result)
            {
                if (!IsExclusiveFeatureSelected(ExclusiveControl.NoIntroProtect) &&
                    (IsExclusiveFeatureSelected(ExclusiveControl.IgnoreFileChange) ||
                     !CurrentRefreshContext.Value.IsFileChanged) && item is Episode &&
                    Plugin.ChapterApi.HasIntro(item))
                {
                    ProtectIntroItem.Value = item.InternalId;
                }

                if (isPersistInScope)
                {
                    ChapterChangeTracker.BypassInstance(item);
                    CurrentRefreshContext.Value.MediaInfoUpdated = true;
                }
            }

            // 无论ffprobe是否运行，只要外挂字幕改变了就更新字幕信息
            if (CurrentRefreshContext.Value.IsExternalSubtitleChanged)
            {
                var refreshOptions = CurrentRefreshContext.Value.MetadataRefreshOptions;
                _ = Plugin.SubtitleApi.UpdateExternalSubtitles(item, refreshOptions, false, isPersistInScope)
                    .ConfigureAwait(false);
            }
        }

        [HarmonyPrefix]
        private static void ClearImagesPrefix(BaseItem item, ref ImageType[] imageTypesToClear, int numBackdropToKeep)
        {
            if (item.HasImage(ImageType.Primary) && imageTypesToClear.Contains(ImageType.Primary))
            {
                imageTypesToClear = imageTypesToClear.Where(i => i != ImageType.Primary).ToArray();
            }
        }

        [HarmonyPrefix]
        private static void IsSaverEnabledForItemPrefix(IMetadataSaver __0, BaseItem __1,
            LibraryOptions __2, ref ItemUpdateType __3, bool __4, ref bool __result)
        {
            var item = __1;
            ref var updateType = ref __3;
            if ((updateType & ItemUpdateType.MetadataDownload) == 0) return;

            if (ExclusiveItem.Value != 0 && ExclusiveItem.Value == item.InternalId)
            {
                updateType &= ~ItemUpdateType.MetadataDownload;
            }

            if (CurrentRefreshContext.Value != null && CurrentRefreshContext.Value.InternalId == item.InternalId)
            {
                if (!CurrentRefreshContext.Value.IsNewItem && CurrentRefreshContext.Value.IsScanning)
                {
                    updateType &= ~ItemUpdateType.MetadataDownload;
                }
                else if (!IsExclusiveFeatureSelected(ExclusiveControl.NoNfoSaverOptimization) &&
                         !CurrentRefreshContext.Value.HasMetadataFetchers)
                {
                    updateType &= ~ItemUpdateType.MetadataDownload;
                }
            }
        }

        [HarmonyPrefix]
        private static void AfterMetadataRefreshPrefix(BaseItem __instance)
        {
            if (CurrentRefreshContext.Value != null && CurrentRefreshContext.Value.InternalId == __instance.InternalId)
            {
                var refreshOptions = CurrentRefreshContext.Value.MetadataRefreshOptions;
                var directoryService = refreshOptions.DirectoryService;

                if (CurrentRefreshContext.Value.IsFileChanged)
                {
                    Plugin.LibraryApi.UpdateDateModifiedLastSaved(__instance, directoryService);
                }

                if (CurrentRefreshContext.Value.IsPersistInScope)
                {
                    var ignoreFileChange = IsExclusiveFeatureSelected(ExclusiveControl.IgnoreFileChange);

                    if (CurrentRefreshContext.Value.MediaInfoUpdated)
                    {
                        if (__instance.IsShortcut && !refreshOptions.EnableRemoteContentProbe)
                        {
                            if (!CurrentRefreshContext.Value.IsFileChanged)
                            {
                                _ = Plugin.MediaInfoApi.DeserializeMediaInfo(__instance, directoryService,
                                    "Exclusive Restore", true).ConfigureAwait(false);
                            }
                            else if (!ignoreFileChange)
                            {
                                Plugin.MediaInfoApi.DeleteMediaInfoJson(__instance, directoryService,
                                    "Exclusive Delete on Change");
                            }
                        }
                        else
                        {
                            _ = Plugin.MediaInfoApi.SerializeMediaInfo(__instance.InternalId, directoryService, true,
                                "Exclusive Overwrite").ConfigureAwait(false);
                        }
                    }
                    else if (!CurrentRefreshContext.Value.IsNewItem && CurrentRefreshContext.Value.IsScanning)
                    {
                        if (!Plugin.LibraryApi.HasMediaInfo(__instance))
                        {
                            // 刚查过无媒体信息，跳过 DeserializeMediaInfo 内部的重复检查
                            _ = Plugin.MediaInfoApi
                                .DeserializeMediaInfo(__instance, directoryService, "Exclusive Restore",
                                    ignoreFileChange, true).ConfigureAwait(false);
                        }
                        else if (!CurrentRefreshContext.Value.IsFileChanged)
                        {
                            _ = Plugin.MediaInfoApi.SerializeMediaInfo(__instance.InternalId, directoryService, false,
                                "Exclusive Non-existent").ConfigureAwait(false);
                        }
                    }
                }
            }

            CurrentRefreshContext.Value = null;
        }

        [HarmonyPrefix]
        private static void RefreshLibraryPrefix(IReturnVoid request)
        {
            Traverse.Create(request).Property("RefreshLibrary").SetValue(false);
        }

        [HarmonyPrefix]
        private static bool SaveChaptersPrefix(long itemId, bool clearExtractionFailureResult,
            List<ChapterInfo> chapters)
        {
            if (ProtectIntroItem.Value != 0 && ProtectIntroItem.Value == itemId) return false;

            return true;
        }

        [HarmonyPrefix]
        private static bool DeleteChaptersPrefix(long itemId, MarkerType[] markerTypes)
        {
            if (ProtectIntroItem.Value != 0 && ProtectIntroItem.Value == itemId) return false;

            return true;
        }

        [HarmonyPrefix]
        private static void RefreshSingleItem411Prefix(BaseItem __0, MetadataRefreshOptions __1, BaseItem[] __2,
            LibraryOptions __3, CancellationToken __4)
        {
            if (__0 is Movie || __0 is Episode)
            {
                ShouldCleanEmbeddedMetadata.Value = true;
            }

            if ((__0 is Video || __0 is Audio) && __1 != null && CurrentRefreshContext.Value == null)
            {
                CurrentRefreshContext.Value = CreateRefreshContext(__0, __1, __3);
            }
        }

        [HarmonyPostfix]
        private static void RefreshSingleItem411Postfix()
        {
            ShouldCleanEmbeddedMetadata.Value = false;
            CurrentRefreshContext.Value = null;
        }

        [HarmonyPostfix]
        private static void GetRefreshOptionsPostfix(object __0, MetadataRefreshOptions __result)
        {
            var id = Traverse.Create(__0).Property("Id").GetValue<string>();
            var item = BaseItem.LibraryManager.GetItemById(id);

            Plugin.MediaInfoApi.QueueRefreshAlternateVersions(item, __result, true);
        }
    }
}
