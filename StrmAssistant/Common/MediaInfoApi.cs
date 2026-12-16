using HarmonyLib;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Audio;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Configuration;
using MediaBrowser.Model.Dlna;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.MediaInfo;
using MediaBrowser.Model.Serialization;
using StrmAssistant.Core;
using StrmAssistant.Mod;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace StrmAssistant.Common
{
    public class MediaInfoApi
    {
        private readonly ILogger _logger;
        private readonly ILibraryManager _libraryManager;
        private readonly IMediaSourceManager _mediaSourceManager;
        private readonly IItemRepository _itemRepository;
        private readonly IJsonSerializer _jsonSerializer;
        private readonly IFileSystem _fileSystem;
        private readonly IProviderManager _providerManager;

        private const string MediaInfoFileExtension = "-mediainfo.json";
        private static readonly ConcurrentDictionary<long, SemaphoreSlim> JsonWriteLocks =
            new ConcurrentDictionary<long, SemaphoreSlim>();

        private static readonly PatchTracker PatchTracker =
            new PatchTracker(typeof(MediaInfoApi),
                Plugin.Instance.IsModSupported ? PatchApproach.Harmony : PatchApproach.Reflection);

        private readonly bool _fallbackApproach;
        private readonly MethodInfo _getStaticMediaSources;

        // 4.11 的 MediaSourceManager 被重新混淆后，Harmony ReversePatch 会因解析成员引用失败而抛
        // "Unexpected null ... ldfld ILibraryManager"；改用一次性绑定的强类型委托直接调用同一方法，
        // 既保留最优调用性能，也不依赖混淆后的成员名。4.10 及更早版本仍走原有 ReversePatch 路径。
        private delegate List<MediaSourceInfo> GetStaticMediaSourcesDelegate(BaseItem item,
            bool enablePathSubstitution, bool fillChapters, DeviceProfile deviceProfile, User user);

        private GetStaticMediaSourcesDelegate _getStaticMediaSourcesDirect;

        internal class MediaSourceWithChapters
        {
            public MediaSourceInfo MediaSourceInfo { get; set; }
            public List<ChapterInfo> Chapters { get; set; } = new List<ChapterInfo>();
            public bool? ZeroFingerprintConfidence { get; set; }
            public string EmbeddedImage { get; set; }
            public AudioMetadataSnapshot AudioMetadata { get; set; }
            public string SourcePath { get; set; }
            public string SourceItemId { get; set; }
        }

        public sealed class AudioMetadataSnapshot
        {
            public string Name { get; set; }
            public string Album { get; set; }
            public string[] AlbumArtists { get; set; }
            public string[] Artists { get; set; }
            public string[] Genres { get; set; }
            public int? IndexNumber { get; set; }
            public int? ParentIndexNumber { get; set; }
            public int? ProductionYear { get; set; }

            /// <summary>
            /// 专辑条目的路径。音乐库里封面通常挂在专辑上，歌曲本身没有 PrimaryImage；
            /// Emby 4.11 的 Audio DTO 不再返回 AlbumPrimaryImageTag，歌曲就显示不出封面。
            /// 记录专辑路径后，恢复时可从专辑取图并物化到歌曲条目。
            /// </summary>
            public string AlbumPath { get; set; }

            public Dictionary<string, string> ProviderIds { get; set; } =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public static AudioMetadataSnapshot Capture(Audio audio, string albumPath = null)
            {
                if (audio == null) return null;

                return new AudioMetadataSnapshot
                {
                    Name = audio.Name,
                    Album = audio.Album,
                    AlbumArtists = audio.AlbumArtists?.ToArray(),
                    Artists = audio.Artists?.ToArray(),
                    Genres = audio.Genres?.ToArray(),
                    IndexNumber = audio.IndexNumber,
                    ParentIndexNumber = audio.ParentIndexNumber,
                    ProductionYear = audio.ProductionYear,
                    AlbumPath = albumPath,
                    ProviderIds = audio.ProviderIds == null
                        ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                        : new Dictionary<string, string>(audio.ProviderIds, StringComparer.OrdinalIgnoreCase)
                };
            }

            public static void Apply(Audio audio, AudioMetadataSnapshot snapshot)
            {
                if (audio == null || snapshot == null) return;

                if (!string.IsNullOrWhiteSpace(snapshot.Name)) audio.Name = snapshot.Name;
                if (snapshot.Album != null) audio.Album = snapshot.Album;
                if (snapshot.AlbumArtists != null) audio.AlbumArtists = snapshot.AlbumArtists;
                if (snapshot.Artists != null) audio.Artists = snapshot.Artists;
                if (snapshot.Genres != null) audio.Genres = snapshot.Genres;
                if (snapshot.IndexNumber.HasValue) audio.IndexNumber = snapshot.IndexNumber;
                if (snapshot.ParentIndexNumber.HasValue) audio.ParentIndexNumber = snapshot.ParentIndexNumber;
                if (snapshot.ProductionYear.HasValue) audio.ProductionYear = snapshot.ProductionYear;
                if (snapshot.ProviderIds != null)
                    audio.SetProviderIds(new ProviderIdDictionary(snapshot.ProviderIds));
            }
        }

        public MediaInfoApi(ILibraryManager libraryManager, IFileSystem fileSystem, IProviderManager providerManager,
            IMediaSourceManager mediaSourceManager, IItemRepository itemRepository, IJsonSerializer jsonSerializer,
            ILibraryMonitor libraryMonitor)
        {
            _logger = Plugin.Instance.Logger;
            _libraryManager = libraryManager;
            _fileSystem = fileSystem;
            _providerManager = providerManager;
            _mediaSourceManager = mediaSourceManager;
            _itemRepository = itemRepository;
            _jsonSerializer = jsonSerializer;

            if (EmbyVersionAdapter.Instance.IsVersionAtLeast(EmbyApiVersion.V4_9_1))
            {
                try
                {
                    var managerType = mediaSourceManager.GetType();
                    var currentVersion = EmbyVersionAdapter.Instance.CurrentVersion;
                    
                    // 使用EmbyVersionAdapter查找兼容的方法签名
                    _getStaticMediaSources = EmbyVersionAdapter.Instance.FindCompatibleMethod(
                        managerType,
                        "GetStaticMediaSources",
                        BindingFlags.Public | BindingFlags.Instance,
                        new[] { typeof(BaseItem), typeof(bool), typeof(bool), typeof(DeviceProfile), typeof(User) }
                    );
                    
                    if (_getStaticMediaSources != null)
                    {
                        _fallbackApproach = true;
                        var paramCount = _getStaticMediaSources.GetParameters().Length;
                        _logger.Info($"{nameof(MediaInfoApi)} - Found GetStaticMediaSources method ({paramCount} parameters) for Emby {currentVersion}");
                        
                        EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                            nameof(MediaInfoApi), 
                            true, 
                            $"GetStaticMediaSources method located with {paramCount} parameters");
                    }
                }
                catch (Exception e)
                {
                    _logger.Error($"{nameof(MediaInfoApi)} - Failed to locate GetStaticMediaSources method: {e.Message}");
                    if (Plugin.Instance.DebugMode)
                    {
                        _logger.Debug(e.StackTrace);
                    }
                    
                    EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                        nameof(MediaInfoApi), 
                        false, 
                        "GetStaticMediaSources method lookup failed");
                }

                if (_getStaticMediaSources is null)
                {
                    _logger.Info($"{nameof(MediaInfoApi)} - GetStaticMediaSources method not found via reflection - Will use public API");
                    // 如果找不到反射方法，但可以使用公共API，功能仍然可用
                    PatchTracker.FallbackPatchApproach = PatchApproach.Reflection;
                    _logger.Info($"{nameof(MediaInfoApi)} - Public API fallback enabled (feature works normally)");
                }
                else if (EmbyVersionAdapter.Instance.IsVersionAtLeast(EmbyApiVersion.V4_11))
                {
                    // 4.11：混淆后的成员名导致 ReversePatch 复制 IL 时按名解析失败（Unexpected null），
                    // 直接缓存一个绑定到目标实例的强类型委托，调用开销与 ReversePatch 同级，
                    // 且不再依赖混淆符号。创建失败时再退回 Reflection/公共 API。
                    try
                    {
                        _getStaticMediaSourcesDirect =
                            (GetStaticMediaSourcesDelegate)_getStaticMediaSources.CreateDelegate(
                                typeof(GetStaticMediaSourcesDelegate), mediaSourceManager);

                        if (_getStaticMediaSourcesDirect != null)
                        {
                            PatchTracker.FallbackPatchApproach = PatchApproach.Reflection;
                            _logger.Info($"{nameof(MediaInfoApi)} - Cached strongly-typed delegate active (performance: optimal, obfuscation-independent)");
                            EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                                nameof(MediaInfoApi),
                                true,
                                "Strongly-typed delegate to GetStaticMediaSources - optimal performance without Harmony IL copy");
                        }
                    }
                    catch (Exception ex)
                    {
                        _getStaticMediaSourcesDirect = null;
                        _logger.Warn($"{nameof(MediaInfoApi)} - Cached delegate unavailable: {ex.Message}");
                    }

                    if (_getStaticMediaSourcesDirect == null)
                    {
                        PatchTracker.FallbackPatchApproach = PatchApproach.Reflection;
                        _logger.Info($"{nameof(MediaInfoApi)} - Using optimized Reflection (performance: excellent)");
                        EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                            nameof(MediaInfoApi),
                            true,
                            "Reflection fallback when strongly-typed delegate is unavailable");
                    }
                }
                else if (Plugin.Instance.IsModSupported)
                {
                    // 4.10 及更早版本：保持原有 ReversePatch 路径
                    var reversePatchSuccess = PatchManager.ReversePatch(PatchTracker, _getStaticMediaSources,
                        nameof(GetStaticMediaSourcesStub), suppressWarnings: false);

                    if (!reversePatchSuccess && PatchTracker.FallbackPatchApproach == PatchApproach.Reflection)
                    {
                        _logger.Info($"{nameof(MediaInfoApi)} - Using optimized Reflection (performance: excellent)");
                        EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                            nameof(MediaInfoApi),
                            true,
                            "Reflection mode with direct method invoke - performance optimized");
                    }
                    else if (reversePatchSuccess)
                    {
                        _logger.Info($"{nameof(MediaInfoApi)} - Harmony ReversePatch active (performance: optimal)");
                        EmbyVersionAdapter.Instance.LogCompatibilityInfo(
                            nameof(MediaInfoApi),
                            true,
                            "Harmony ReversePatch - best performance");
                    }
                }
                else
                {
                    // 不支持Harmony，但找到了反射方法，使用Reflection
                    PatchTracker.FallbackPatchApproach = PatchApproach.Reflection;
                    _logger.Info($"{nameof(MediaInfoApi)} - Reflection approach active (Harmony not supported on this platform)");
                }
            }

            // 尝试修改LibraryMonitor以忽略.json文件（这个失败不影响MediaInfoApi的核心功能）
		try
		{
			var embyServerImplementationsAssembly = Assembly.Load("Emby.Server.Implementations");
			var libraryMonitorImpl = embyServerImplementationsAssembly.GetType("Emby.Server.Implementations.IO.LibraryMonitor");
    
			// 4.9 诊断显示存在 _tempIgnoredPaths，虽然它不是过滤后缀的，但可以避免报错
			var field = libraryMonitorImpl.GetField("_alwaysIgnoreExtensions", BindingFlags.Instance | BindingFlags.NonPublic)
						?? libraryMonitorImpl.GetField("alwaysIgnoreExtensions", BindingFlags.Instance | BindingFlags.NonPublic);

			if (field != null) 
			{
				var currentArray = (string[])field.GetValue(libraryMonitor);
				if (!currentArray.Contains(".json", StringComparer.OrdinalIgnoreCase))
				{
					var newArray = currentArray.Concat(new[] { ".json" }).ToArray();
					field.SetValue(libraryMonitor, newArray);
				}
			}
		}
		catch { /* 4.9.1.90+ 结构改变，静默跳过即可 */ }

            PatchTracker.MarkInitialized();
        }

        [HarmonyReversePatch]
        // ★ 4.9/4.10 兼容修复：真实签名 GetStaticMediaSources(BaseItem item, bool enablePathSubstitution,
        //   bool fillChapters, DeviceProfile deviceProfile, User user) 为 5 参数；旧 stub 声明 7 个业务参数
        //   （含 enableAlternateMediaSources/LibraryOptions）与真实签名不匹配 → ReversePatch 生成非法 IL
        //   → CLR invalid program → 被迫走 Reflection。改为只声明与真实签名一致的参数，Harmony 可正常生成。
        private static List<MediaSourceInfo> GetStaticMediaSourcesStub(IMediaSourceManager instance, BaseItem item,
            bool enablePathSubstitution, bool fillChapters, DeviceProfile deviceProfile, User user) =>
            throw new NotImplementedException();

        private List<MediaSourceInfo> GetStaticMediaSourcesByApi(BaseItem item, bool enableAlternateMediaSources,
            LibraryOptions libraryOptions)
        {
            // Emby 4.9.1.80+: GetStaticMediaSources(BaseItem item, bool enablePathSubstitution, bool enableUserData, DeviceProfile profile, User user)
            // 参数顺序: item, enablePathSubstitution, enableUserData, profile, user
            return _mediaSourceManager.GetStaticMediaSources(item, enableAlternateMediaSources, false, null, null);
        }

        private List<MediaSourceInfo> GetStaticMediaSourcesByRef(BaseItem item, bool enableAlternateMediaSources,
            LibraryOptions libraryOptions)
        {
            using (PerformanceMonitor.Instance?.Measure("MediaInfoApi.GetStaticMediaSources"))
            {
                // 4.11 的缓存委托：参数顺序与原 5 参方法一致（item, enablePathSubstitution, fillChapters, profile, user）
                if (_getStaticMediaSourcesDirect != null)
                {
                    try
                    {
                        return _getStaticMediaSourcesDirect(item, enableAlternateMediaSources, false, null, null);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error($"Cached delegate invocation failed: {ex.Message}");
                        _getStaticMediaSourcesDirect = null;
                        return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                    }
                }

                switch (PatchTracker.FallbackPatchApproach)
                {
                    case PatchApproach.Harmony:
                        try
                        {
                            return GetStaticMediaSourcesStub(_mediaSourceManager, item, enableAlternateMediaSources,
                                false, null, null);
                        }
                        catch (Exception ex)
                        {
                            _logger.Error($"Harmony stub invocation failed, falling back to reflection: {ex.Message}");
                            if (Plugin.Instance.DebugMode)
                            {
                                _logger.Debug(ex.StackTrace);
                            }
                            // 尝试降级到反射
                            PatchTracker.FallbackPatchApproach = PatchApproach.Reflection;
                            return GetStaticMediaSourcesByRef(item, enableAlternateMediaSources, libraryOptions);
                        }
                    
                case PatchApproach.Reflection:
                    if (_getStaticMediaSources == null)
                    {
                        // 反射方法不可用，使用公共API
                        return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                    }
                    
                    try
                    {
                        // 动态检测参数数量并调用相应的方法签名
                        var parameters = _getStaticMediaSources.GetParameters();
                        object[] args;
                        
                        if (parameters.Length == 5)
                        {
                            // 版本1 (4.9.1.80+): (item, enablePathSubstitution, enableUserData, profile, user)
                            args = new object[] { item, enableAlternateMediaSources, false, null, null };
                        }
                        else if (parameters.Length == 7)
                        {
                            // 版本2 (旧版本): (item, enablePathSubstitution, enableUserData, fillChapters, libraryOptions, profile, user)
                            args = new object[] { item, enableAlternateMediaSources, false, false, libraryOptions, null, null };
                        }
                        else if (parameters.Length == 6)
                        {
                            // 版本3 (可能的其他签名): 6个参数
                            // 尝试智能匹配参数类型
                            if (parameters[4].ParameterType == typeof(LibraryOptions))
                            {
                                args = new object[] { item, enableAlternateMediaSources, false, false, libraryOptions, null };
                            }
                            else
                            {
                                args = new object[] { item, enableAlternateMediaSources, false, false, null, null };
                            }
                        }
                        else
                        {
                            _logger.Warn($"GetStaticMediaSources unexpected parameter count: {parameters.Length}");
                            _logger.Warn($"Parameter types: {string.Join(", ", parameters.Select(p => p.ParameterType.Name))}");
                            
                            // 尝试使用最常见的5参数版本
                            if (parameters.Length >= 5)
                            {
                                args = new object[] { item, enableAlternateMediaSources, false, null, null };
                                // 补充额外的null参数
                                if (parameters.Length > 5)
                                {
                                    var extendedArgs = new object[parameters.Length];
                                    Array.Copy(args, extendedArgs, Math.Min(args.Length, parameters.Length));
                                    args = extendedArgs;
                                }
                            }
                            else
                            {
                                // 参数太少，回退到公共API
                                _logger.Error($"Cannot invoke method with only {parameters.Length} parameters");
                                return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                            }
                        }
                        
                        var result = _getStaticMediaSources.Invoke(_mediaSourceManager, args);
                        if (result is List<MediaSourceInfo> mediaSourceList)
                        {
                            return mediaSourceList;
                        }
                        else
                        {
                            _logger.Error($"Unexpected return type from GetStaticMediaSources: {result?.GetType().Name ?? "null"}");
                            return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                        }
                    }
                    catch (TargetInvocationException tie)
                    {
                        var innerEx = tie.InnerException ?? tie;
                        _logger.Error($"Failed to invoke GetStaticMediaSources via reflection: {innerEx.Message}");
                        if (Plugin.Instance.DebugMode)
                        {
                            _logger.Debug($"Inner exception: {innerEx.GetType().Name}");
                            _logger.Debug(innerEx.StackTrace);
                        }
                        // 回退到公共API
                        return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                    }
                    catch (Exception ex)
                    {
                        _logger.Error($"Failed to invoke GetStaticMediaSources via reflection: {ex.Message}");
                        if (Plugin.Instance.DebugMode)
                        {
                            _logger.Debug($"Exception type: {ex.GetType().Name}");
                            _logger.Debug(ex.StackTrace);
                        }
                        // 回退到公共API
                        return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                    }
                    
                    default:
                        // 回退到公共API
                        return GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, libraryOptions);
                }
            }
        }

        public List<MediaSourceInfo> GetStaticMediaSources(BaseItem item, bool enableAlternateMediaSources)
        {
            var options = _libraryManager.GetLibraryOptions(item);

            return !_fallbackApproach
                ? GetStaticMediaSourcesByApi(item, enableAlternateMediaSources, options)
                : GetStaticMediaSourcesByRef(item, enableAlternateMediaSources, options);
        }

        public MetadataRefreshOptions GetMediaInfoRefreshOptions()
        {
            return new MetadataRefreshOptions(new DirectoryService(_logger, _fileSystem))
            {
                EnableRemoteContentProbe = true,
                MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                ReplaceAllMetadata = false,
                ImageRefreshMode = MetadataRefreshMode.ValidationOnly,
                ReplaceAllImages = false,
                EnableThumbnailImageExtraction = false,
                EnableSubtitleDownloading = false
            };
        }

        public static string GetMediaInfoJsonPath(BaseItem item)
        {
            var jsonRootFolder = Plugin.Instance.MediaInfoExtractStore.GetOptions().MediaInfoPersist.MediaInfoJsonRootFolder;
            return MediaInfoBackupPaths.GetPath(item.ContainingFolderPath,
                item.FileNameWithoutExtension + MediaInfoFileExtension, jsonRootFolder);
        }

        private static string GetLegacyMediaInfoJsonPath(BaseItem item)
        {
            var jsonRootFolder = Plugin.Instance.MediaInfoExtractStore.GetOptions().MediaInfoPersist.MediaInfoJsonRootFolder;
            var relativePath = item.ContainingFolderPath;
            if (!string.IsNullOrEmpty(jsonRootFolder) && Path.IsPathRooted(item.ContainingFolderPath))
            {
                relativePath = Path.GetRelativePath(Path.GetPathRoot(item.ContainingFolderPath)!,
                    item.ContainingFolderPath);
            }

            var mediaInfoJsonPath = !string.IsNullOrEmpty(jsonRootFolder)
                ? Path.Combine(jsonRootFolder, relativePath, item.FileNameWithoutExtension + MediaInfoFileExtension)
                : Path.Combine(item.ContainingFolderPath!, item.FileNameWithoutExtension + MediaInfoFileExtension);

            return mediaInfoJsonPath;
        }

        public static string GetMediaInfoJsonReadPath(BaseItem item, IDirectoryService directoryService)
        {
            var path = GetMediaInfoJsonPath(item);
            if (directoryService.GetFile(path)?.Exists == true) return path;
            var legacy = GetLegacyMediaInfoJsonPath(item);
            return !string.Equals(path, legacy, StringComparison.OrdinalIgnoreCase) &&
                   directoryService.GetFile(legacy)?.Exists == true ? legacy : path;
        }

        public bool HasMediaInfoJson(BaseItem item)
        {
            if (item == null) return false;
            var directoryService = new DirectoryService(_logger, _fileSystem);
            return directoryService.GetFile(GetMediaInfoJsonReadPath(item, directoryService))?.Exists == true;
        }

        private bool IsBackupForItem(MediaSourceWithChapters backup, BaseItem item, string path)
        {
            if (!string.IsNullOrEmpty(backup?.SourcePath))
            {
                var comparison = MediaInfoBackupPaths.HasWindowsRoot(item.ContainingFolderPath)
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (string.Equals(backup.SourcePath, item.Path, comparison)) return true;
                _logger.Warn("MediaInfoPersist - Backup source identity differs; leaving backup untouched: " + path);
                return false;
            }
            var root = Plugin.Instance.MediaInfoExtractStore.GetOptions().MediaInfoPersist.MediaInfoJsonRootFolder;
            if (!string.IsNullOrEmpty(root) && MediaInfoBackupPaths.HasWindowsRoot(item.ContainingFolderPath))
            {
                _logger.Warn("MediaInfoPersist - Legacy centralized Windows backup has no source identity; " +
                    "regenerate it or explicitly migrate it to avoid restoring another drive/share: " + path);
                return false;
            }
            return backup != null;
        }

        private async Task<bool> SerializeMediaInfo(BaseItem item, IDirectoryService directoryService, bool overwrite,
            string source)
        {
            var mediaInfoJsonPath = GetMediaInfoJsonPath(item);
            var file = directoryService.GetFile(mediaInfoJsonPath);

            if (overwrite || file?.Exists != true)
            {
                try
                {
                    var options = _libraryManager.GetLibraryOptions(item);
                    var mediaSources = item.GetMediaSources(false, false, options);
                    var chapters = _itemRepository.GetChapters(item);
                    var mediaSourcesWithChapters = mediaSources.Select(mediaSource =>
                            new MediaSourceWithChapters
                                { MediaSourceInfo = mediaSource, Chapters = chapters, SourcePath = item.Path })
                        .ToList();

                    foreach (var jsonItem in mediaSourcesWithChapters)
                    {
                        jsonItem.SourceItemId = jsonItem.MediaSourceInfo.ItemId;
                        jsonItem.MediaSourceInfo.Id = null;
                        jsonItem.MediaSourceInfo.ItemId = null;
                        jsonItem.MediaSourceInfo.Path = null;

                        foreach (var subtitle in jsonItem.MediaSourceInfo.MediaStreams.Where(m =>
                                     m.IsExternal && m.Type == MediaStreamType.Subtitle &&
                                     m.Protocol == MediaProtocol.File))
                        {
                            subtitle.Path = _fileSystem.GetFileInfo(subtitle.Path).Name;
                        }

                        foreach (var chapter in jsonItem.Chapters)
                        {
                            chapter.ImageTag = null;
                        }

                        if (item is Episode)
                        {
                            jsonItem.ZeroFingerprintConfidence =
                                !string.IsNullOrEmpty(_itemRepository.GetIntroDetectionFailureResult(item.InternalId));
                        }

                        if (item is Audio audio)
                        {
                            if (ReferenceEquals(jsonItem, mediaSourcesWithChapters[0]))
                                jsonItem.AudioMetadata = AudioMetadataSnapshot.Capture(audio, ResolveAlbumPath(audio));

                            var primaryImageInfo = item.GetImageInfo(ImageType.Primary, 0);
                            if (primaryImageInfo != null && _fileSystem.FileExists(primaryImageInfo.Path))
                            {
                                var imageBytes = await _fileSystem
                                    .ReadAllBytesAsync(primaryImageInfo.Path, CancellationToken.None)
                                    .ConfigureAwait(false);
                                var base64String = Convert.ToBase64String(imageBytes);
                                jsonItem.EmbeddedImage = base64String;
                            }
                        }
                    }

                    var parentDirectory = Path.GetDirectoryName(mediaInfoJsonPath);
                    if (!string.IsNullOrEmpty(parentDirectory))
                    {
                        Directory.CreateDirectory(parentDirectory);
                    }

                    var writeLock = JsonWriteLocks.GetOrAdd(item.InternalId, _ => new SemaphoreSlim(1, 1));
                    await writeLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                    var tempPath = mediaInfoJsonPath + ".tmp-" + Guid.NewGuid().ToString("N");
                    try
                    {
                        using (var stream = _fileSystem.GetFileStream(tempPath, FileOpenMode.Create, FileAccessMode.Write))
                        {
                            _jsonSerializer.SerializeToStream(mediaSourcesWithChapters, stream,
                                new MediaBrowser.Model.Serialization.JsonSerializerOptions { Indent = true });
                        }

                        AtomicFileReplacer.Replace(tempPath, mediaInfoJsonPath);
                    }
                    finally
                    {
                        writeLock.Release();
                        if (File.Exists(tempPath)) File.Delete(tempPath);
                    }

                    _logger.Info("MediaInfoPersist - Serialization Success (" + source + "): " + mediaInfoJsonPath);

                    return true;
                }
                catch (Exception e)
                {
                    _logger.Error("MediaInfoPersist - Serialization Failed (" + source + "): " + mediaInfoJsonPath);
                    _logger.Error(e.Message);
                    _logger.Debug(e.StackTrace);
                }
            }

            return false;
        }

        public async Task<bool> SerializeMediaInfo(long itemId, IDirectoryService directoryService, bool overwrite,
            string source)
        {
            var workItem = _libraryManager.GetItemById(itemId);

            if (!Plugin.LibraryApi.IsLibraryInScope(workItem)) return false;

            if (!Plugin.LibraryApi.HasMediaInfo(workItem))
            {
                _logger.Info("MediaInfoPersist - Serialization Skipped - No MediaInfo (" + source + ")");
                return false;
            }
            
            var ds = directoryService ?? new DirectoryService(_logger, _fileSystem);

            return await SerializeMediaInfo(workItem, ds, overwrite, source).ConfigureAwait(false);
        }

        public Task<bool> DeserializeMediaInfo(BaseItem item, IDirectoryService directoryService, string source,
            bool ignoreFileChange, CancellationToken cancellationToken = default)
        {
            return DeserializeMediaInfo(item, directoryService, source, ignoreFileChange, false, cancellationToken);
        }

        /// <summary>
        /// 调用方**已经确认** <c>HasMediaInfo(item) == false</c>（OnItemAdded、扫描期的 ExclusiveExtract）时，
        /// 传 <paramref name="skipHasMediaInfoCheck"/> = true，省掉 GetItemById + GetMediaStreams 两次 DB 往返。
        /// 扫库高频场景下能明显降低 library.db 压力。
        /// </summary>
        public Task<bool> DeserializeMediaInfo(BaseItem item, IDirectoryService directoryService, string source,
            bool ignoreFileChange, bool skipHasMediaInfoCheck)
        {
            return DeserializeMediaInfo(item, directoryService, source, ignoreFileChange, skipHasMediaInfoCheck,
                CancellationToken.None);
        }

        private async Task<bool> DeserializeMediaInfo(BaseItem item, IDirectoryService directoryService, string source,
            bool ignoreFileChange, bool skipHasMediaInfoCheck, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            BaseItem workItem;

            if (skipHasMediaInfoCheck)
            {
                workItem = item;
            }
            else
            {
                workItem = _libraryManager.GetItemById(item.InternalId);

                if (Plugin.LibraryApi.HasMediaInfo(workItem)) return true;
            }

            var mediaInfoJsonPath = GetMediaInfoJsonReadPath(item, directoryService);
            var file = directoryService.GetFile(mediaInfoJsonPath);

            if (file?.Exists == true)
            {
                try
                {
                    var backups = (await _jsonSerializer
                            .DeserializeFromFileAsync<List<MediaSourceWithChapters>>(mediaInfoJsonPath)
                            .ConfigureAwait(false))?
                        .Where(backup => backup?.MediaSourceInfo != null)
                        .ToList();
                    cancellationToken.ThrowIfCancellationRequested();
                    if (backups == null || backups.Count == 0) return false;

                    var primary = backups.FirstOrDefault(backup =>
                            !string.IsNullOrEmpty(backup.SourceItemId) &&
                            string.Equals(backup.SourceItemId, item.Id.ToString(), StringComparison.OrdinalIgnoreCase))
                        ?? backups[0];
                    if (!IsBackupForItem(primary, item, mediaInfoJsonPath)) return false;

                    if (primary.MediaSourceInfo.RunTimeTicks.HasValue &&
                        (ignoreFileChange || !Plugin.LibraryApi.HasFileChanged(item, directoryService)))
                    {
                        var restoreTargets = backups.Count > 1 && backups.All(backup => !string.IsNullOrEmpty(backup.SourceItemId))
                            ? backups
                            : new List<MediaSourceWithChapters> { primary };
                        var restored = 0;

                        foreach (var backup in restoreTargets)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            var targetItem = workItem;
                            if (!string.IsNullOrEmpty(backup.SourceItemId) &&
                                !string.Equals(backup.SourceItemId, item.Id.ToString(), StringComparison.OrdinalIgnoreCase))
                            {
                                targetItem = _libraryManager.GetItemById(backup.SourceItemId);
                            }

                            if (targetItem == null)
                            {
                                _logger.Warn("MediaInfoPersist - source item missing during restore: " + backup.SourceItemId);
                                continue;
                            }

                            foreach (var subtitle in backup.MediaSourceInfo.MediaStreams.Where(m =>
                                         m.IsExternal && m.Type == MediaStreamType.Subtitle &&
                                         m.Protocol == MediaProtocol.File))
                            {
                                subtitle.Path = Path.Combine(targetItem.ContainingFolderPath,
                                    _fileSystem.GetFileInfo(subtitle.Path).Name);
                            }

                            _itemRepository.SaveMediaStreams(targetItem.InternalId,
                                backup.MediaSourceInfo.MediaStreams, cancellationToken);

                            if (targetItem is Video video)
                            {
                                ChapterChangeTracker.BypassInstance(video);
                                await DeserializeChapterInfo(video, backup.Chapters, directoryService,
                                    source, cancellationToken).ConfigureAwait(false);

                                if (video is Episode episode && backup.ZeroFingerprintConfidence is true)
                                {
                                    cancellationToken.ThrowIfCancellationRequested();
                                    _itemRepository.LogIntroDetectionFailureFailure(episode.InternalId,
                                        episode.DateModified.ToUnixTimeSeconds());
                                }
                            }

                            if (targetItem.InternalId == workItem.InternalId && workItem is Audio audio)
                            {
                                if (ReferenceEquals(backup, primary) && backup.AudioMetadata != null)
                                {
                                    AudioMetadataSnapshot.Apply(audio, backup.AudioMetadata);
                                    audio.UpdateToRepository(ItemUpdateType.MetadataImport);
                                    _logger.Info($"MediaInfoPersist - Audio metadata restored: {audio.Name}, track={audio.IndexNumber}, disc={audio.ParentIndexNumber}");
                                }

                                if (!audio.HasImage(ImageType.Primary))
                                {
                                    if (!string.IsNullOrEmpty(backup.EmbeddedImage))
                                    {
                                        var imageBytes = Convert.FromBase64String(backup.EmbeddedImage);
                                        var tempPath = Path.Combine(Plugin.Instance.ApplicationPaths.TempDirectory,
                                            Guid.NewGuid() + ".jpg");
                                        try
                                        {
                                            await _fileSystem.WriteAllBytesAsync(tempPath, imageBytes, cancellationToken)
                                                .ConfigureAwait(false);

                                            var libraryOptions = _libraryManager.GetLibraryOptions(workItem);
                                            await _providerManager.SaveImage(workItem, libraryOptions, tempPath,
                                                    ImageType.Primary, null, Array.Empty<long>(), directoryService,
                                                    false,
                                                    cancellationToken)
                                                .ConfigureAwait(false);
                                        }
                                        finally
                                        {
                                            if (File.Exists(tempPath)) File.Delete(tempPath);
                                        }
                                    }
                                    else
                                    {
                                        // 音乐库封面通常挂在专辑上，歌曲本身没有主图；
                                        // 4.11 的 Audio DTO 不再返回 AlbumPrimaryImageTag，
                                        // 因此需要从专辑取图物化到歌曲，否则客户端显示不出封面。
                                        await MaterializeAlbumCoverAsync(audio, backup.AudioMetadata, workItem,
                                                directoryService, cancellationToken)
                                            .ConfigureAwait(false);
                                    }
                                }
                            }

                            restored++;
                        }

                        if (restored == 0) return false;

                        cancellationToken.ThrowIfCancellationRequested();
                        workItem.Size = primary.MediaSourceInfo.Size.GetValueOrDefault();
                        workItem.RunTimeTicks = primary.MediaSourceInfo.RunTimeTicks;
                        workItem.Container = primary.MediaSourceInfo.Container;
                        workItem.TotalBitrate = primary.MediaSourceInfo.Bitrate.GetValueOrDefault();

                        var videoStream = primary.MediaSourceInfo.MediaStreams
                            .Where(s => s.Type == MediaStreamType.Video && s.Width.HasValue && s.Height.HasValue)
                            .OrderByDescending(s => (long)s.Width.Value * s.Height.Value)
                            .FirstOrDefault();

                        if (videoStream != null)
                        {
                            workItem.Width = videoStream.Width.GetValueOrDefault();
                            workItem.Height = videoStream.Height.GetValueOrDefault();
                        }

                        _libraryManager.UpdateItems(new List<BaseItem> { workItem }, null,
                            ItemUpdateType.MetadataImport, false, false, null, cancellationToken);

                        _logger.Info("MediaInfoPersist - Deserialization Success (" + source + "): " + mediaInfoJsonPath +
                                     $", sources={restored}");
                        return true;
                    }

                    _logger.Info("MediaInfoPersist - Deserialization Skipped (" + source + "): " + mediaInfoJsonPath);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    _logger.Error("MediaInfoPersist - Deserialization Failed (" + source + "): " + mediaInfoJsonPath);
                    _logger.Error(e.Message);
                    _logger.Debug(e.StackTrace);
                }
            }

            return false;
        }

        /// <summary>
        /// 解析歌曲所属专辑条目的路径。
        ///
        /// <see cref="BaseItem.Parent"/> 的 getter 走全局 <c>LibraryManager</c> 的缓存，
        /// 跨实例或重建后可能拿不到；因此先试 Parent，再按 <see cref="BaseItem.ParentId"/> 查库。
        /// 都拿不到就返回 null，不影响提取本身。
        /// </summary>
        private string ResolveAlbumPath(Audio audio)
        {
            if (audio == null) return null;

            try
            {
                var album = audio.Parent as MusicAlbum;
                if (album == null && audio.ParentId > 0)
                {
                    album = _libraryManager.GetItemById(audio.ParentId) as MusicAlbum;
                }

                return album?.Path;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 歌曲没有自己的主图时，从快照记录的专辑条目取封面并物化到歌曲条目。
        ///
        /// 音乐库的封面通常只挂在专辑上，歌曲通过 <c>AlbumPrimaryImageTag</c> 继承显示；
        /// Emby 4.11 的 Audio DTO 不再返回该字段，歌曲就显示不出封面。物化后歌曲自己有
        /// <see cref="ImageType.Primary"/>，不再依赖 DTO 回退。
        ///
        /// 只在歌曲缺失主图时执行，不覆盖用户手动设置的封面；失败只记 Warn，不影响恢复流程。
        /// </summary>
        private async Task<bool> MaterializeAlbumCoverAsync(Audio audio, AudioMetadataSnapshot snapshot,
            BaseItem workItem, IDirectoryService directoryService, CancellationToken cancellationToken)
        {
            if (audio == null || snapshot == null || string.IsNullOrEmpty(snapshot.AlbumPath)) return false;

            try
            {
                var album = _libraryManager.FindByPath(snapshot.AlbumPath, false) as MusicAlbum;
                var imageInfo = album?.GetImageInfo(ImageType.Primary, 0);
                if (imageInfo == null || string.IsNullOrEmpty(imageInfo.Path) ||
                    !_fileSystem.FileExists(imageInfo.Path))
                {
                    return false;
                }

                var libraryOptions = _libraryManager.GetLibraryOptions(workItem);
                await _providerManager.SaveImage(audio, libraryOptions, imageInfo.Path,
                        ImageType.Primary, null, Array.Empty<long>(), directoryService, false, cancellationToken)
                    .ConfigureAwait(false);

                _logger.Info(
                    $"MediaInfoPersist - Album cover materialized: {audio.Name} (album={album.Name})");
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception e)
            {
                _logger.Warn(
                    $"MediaInfoPersist - Album cover materialize failed for {audio.Name}: {e.Message}");
                return false;
            }
        }

        public void ClearMediaInfoJson(BaseItem item, string source)
        {
            if (DryRunMode.Skip($"clear media info json ({source}): {item.Name}", _logger)) return;

            DeleteMediaInfoJson(item, new DirectoryService(_logger, _fileSystem), source);

            // 标记为「需重新提取」：清 json 不会清 Emby DB 的 MediaSources，
            // 不加标记的话提取任务会认为该条目已处理（实测 Number of items: 0）。
            LibraryApi.MarkForceReExtract(item.InternalId);
            _logger.Info($"MediaInfoPersist - marked for re-extraction ({source}): {item.Name}");
        }

        public void DeleteMediaInfoJson(BaseItem item, IDirectoryService directoryService, string source)
        {
            if (DryRunMode.Skip($"delete media info json ({source}): {item.Name}", _logger)) return;

            var mediaInfoJsonPath = GetMediaInfoJsonPath(item);

            var file = directoryService.GetFile(mediaInfoJsonPath);

            if (file?.Exists is true)
            {
                try
                {
                    _logger.Info($"MediaInfoPersist - Attempting to delete ({source}): {mediaInfoJsonPath}");
                    _fileSystem.DeleteFile(mediaInfoJsonPath);

                    var jsonRoot = Plugin.Instance.MediaInfoExtractStore.GetOptions().MediaInfoPersist.MediaInfoJsonRootFolder;

                    if (!string.IsNullOrWhiteSpace(jsonRoot))
                    {
                        jsonRoot = _fileSystem.GetFullPath(jsonRoot).TrimEnd(Path.DirectorySeparatorChar);

                        var currentDir =
                            _fileSystem.GetFullPath(_fileSystem.GetDirectoryName(mediaInfoJsonPath) ?? string.Empty);

                        while (!string.IsNullOrEmpty(currentDir) &&
                               !string.Equals(currentDir, jsonRoot, StringComparison.OrdinalIgnoreCase) &&
                               CommonUtility.IsDirectoryEmpty(currentDir))
                        {
                            _logger.Info(
                                $"MediaInfoPersist - Attempting to delete empty folder ({source}): {currentDir}");
                            _fileSystem.DeleteDirectory(currentDir, false);
                            currentDir = Path.GetDirectoryName(currentDir);
                        }
                    }
                }
                catch (Exception e)
                {
                    _logger.Error(e.Message);
                    _logger.Debug(e.StackTrace);
                }
            }
        }

        public async Task<bool> DeserializeIntroMarker(Episode item, IDirectoryService directoryService, string source)
        {
            var mediaInfoJsonPath = GetMediaInfoJsonReadPath(item, directoryService);
            var file = directoryService.GetFile(mediaInfoJsonPath);

            if (file?.Exists == true)
            {
                try
                {
                    var mediaSourceWithChapters =
                        (await _jsonSerializer
                            .DeserializeFromFileAsync<List<MediaSourceWithChapters>>(mediaInfoJsonPath)
                            .ConfigureAwait(false))?.FirstOrDefault();
                    if (!IsBackupForItem(mediaSourceWithChapters, item, mediaInfoJsonPath)) return false;

                    if (mediaSourceWithChapters.ZeroFingerprintConfidence is true)
                    {
                        _itemRepository.LogIntroDetectionFailureFailure(item.InternalId,
                            item.DateModified.ToUnixTimeSeconds());

                        _logger.Info("ChapterInfoPersist - Log Zero Fingerprint Confidence (" + source + "): " + mediaInfoJsonPath);

                        return true;
                    }

                    var introStart = mediaSourceWithChapters.Chapters
                        .FirstOrDefault(c => c.MarkerType == MarkerType.IntroStart);

                    var introEnd = mediaSourceWithChapters.Chapters
                        .FirstOrDefault(c => c.MarkerType == MarkerType.IntroEnd);

                    if (introStart != null && introEnd != null && introEnd.StartPositionTicks > introStart.StartPositionTicks)
                    {
                        var chapters = _itemRepository.GetChapters(item);
                        chapters.RemoveAll(c =>
                            c.MarkerType == MarkerType.IntroStart || c.MarkerType == MarkerType.IntroEnd);
                        chapters.Add(introStart);
                        chapters.Add(introEnd);
                        chapters.Sort((c1, c2) => c1.StartPositionTicks.CompareTo(c2.StartPositionTicks));

                        ChapterChangeTracker.BypassInstance(item);
                        _itemRepository.SaveChapters(item.InternalId, chapters);

                        _logger.Info("ChapterInfoPersist - Deserialization Success (" + source + "): " + mediaInfoJsonPath);

                        return true;
                    }
                }
                catch (Exception e)
                {
                    _logger.Error("ChapterInfoPersist - Deserialization Failed (" + source + "): " + mediaInfoJsonPath);
                    _logger.Error(e.Message);
                    _logger.Debug(e.StackTrace);
                }
            }

            return false;
        }

        public async Task<bool> DeserializeChapterInfo(Video item, List<ChapterInfo> chapters,
            IDirectoryService directoryService, string source, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var thumbnailResult = false;

            if (Plugin.Instance.IsModSupported || !item.IsShortcut)
            {
                var localThumbnailSets =
                    Video.GetLocalThumbnailSetInfos(item.Path, item.Id, false, directoryService);

                if (localThumbnailSets.Length > 0)
                {
                    var options = _libraryManager.GetLibraryOptions(item);
                    var dummyLibraryOptions = new LibraryOptions
                    {
                        ThumbnailImagesIntervalSeconds = 10,
                        CacheImages = options.CacheImages
                    };

                    thumbnailResult = await Plugin.VideoThumbnailApi.RefreshThumbnailImages(item,
                        dummyLibraryOptions, directoryService, chapters, false, false,
                        cancellationToken);

                    if (thumbnailResult)
                    {
                        _logger.Info("ChapterInfoPersist - Video Thumbnail Restore Success (" + source + "): " +
                                     localThumbnailSets[0].Path);
                    }
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            _itemRepository.SaveChapters(item.InternalId, true, chapters);

            return thumbnailResult;
        }

        public void QueueRefreshAlternateVersions(BaseItem item, MetadataRefreshOptions options, bool force)
        {
            if (!(item is Video video)) return;

            var altIds = video.GetAlternateVersionIds();

            if (!altIds.Any()) return;

            var itemsToRefresh = force
                ? altIds
                : _libraryManager.GetItemList(new InternalItemsQuery
                    {
                        ItemIds = altIds.ToArray(),
                        HasPath = true,
                        HasAudioStream = false,
                        MediaTypes = new[] { MediaType.Video }
                    })
                    .Select(i => i.InternalId);

            foreach (var altId in itemsToRefresh)
            {
                _providerManager.QueueRefresh(altId, options, RefreshPriority.Normal);
            }
        }

        public BaseItem GetItemByMediaSourceId(BaseItem item, string mediaSourceId)
        {
            if (string.IsNullOrEmpty(mediaSourceId)) return null;

            BaseItem targetItem = null;

            if (item.GetDefaultMediaSourceId() == mediaSourceId)
            {
                targetItem = item;
            }
            else
            {
                var mediaSource = item.GetMediaSources(true, false, null).FirstOrDefault(s => s.Id == mediaSourceId);

                if (mediaSource != null)
                {
                    targetItem = _libraryManager.GetItemById(mediaSource.ItemId);
                }
            }

            return targetItem;
        }
    }
}
