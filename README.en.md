# Emby StrmAssistant Plus

![logo](StrmAssistant/Properties/thumb.png "logo")

Community Edition based on StrmAssistant, continuously adapted to the latest Emby with AI. Issues are not resolved here — please refer to the [Pro version](https://github.com/sjtuross/StrmAssistant).

[中文](README.md)

## Docs

- **Changelog**: [CHANGELOG.md](CHANGELOG.md)
- **Contributing**: [CONTRIBUTING.md](CONTRIBUTING.md)
- **Public API (ratings / ProviderIds)**: [API.md](API.md)
- **Install & usage**: [Wiki](https://github.com/sjtuross/StrmAssistant/wiki)

## Version Info

| Item | Value |
|---|---|
| Plugin Version | **4.0.4.1** |
| Minimum Emby Version | 4.10.0.0 |
| Advertised Version | 4.11.0.28 |
| Tested On | 4.10.3.0 / 4.11.0.28 |
| Target Framework | .NET 6.0 |
| Architecture | x64 (fully tested) / ARM64 (NAS basic deployment and self-check passed) |

> See [CHANGELOG.md](CHANGELOG.md) for per-version details.

> **Before upgrading to 4.0**: legacy config migrations are no longer bundled. Direct upgrade is supported only from **3.0.0.78 or later**. If you are on an older version, install 3.0.0.78 and start Emby once to complete the migration, then upgrade to 4.0.

## Latest Optimizations (v3.0.0.66 ~ v4.0.4.1)

✅ **Online scraping wording and default order (4.0.4.1)**
- "Enable online scraping" now describes filling markers from TheOtherDB, IntroDB and TheIntroDB; the key field is renamed "TheOtherDB API Key" with the same description style as the other two sources
- Default provider order is now IntroDb,Todb,Tidb (for Chinese content, Todb,IntroDb,Tidb); legacy defaults are normalized automatically, custom orders stay unchanged


✅ **Automatic plugin updates (4.0.4.0)**
- The "Strm Assistant Update" scheduled task now downloads, verifies and replaces the plugin DLL automatically when a newer release is available, and asks to restart Emby; one old backup is kept
- Works across major versions too; if the new version requires a newer Emby, only a notification is sent


✅ **TheOtherDB scraping source (4.0.3.0)**
- Online scraping adds TheOtherDB (TODB): matches the right playback version by TMDB ID and fills missing intro and credits markers, used as a fallback after IntroDb and TheIntroDB by default
- New optional "Todb API Key" setting raises the daily usage limit
- Online scraping (IntroDb / TheIntroDB / TODB) now follows the plugin network proxy settings; the default scrape proxy whitelist covers all three sources


✅ **Settings cleanup and 4.11 layout fixes (4.0.2.0)**
- Fixes the Emby 4.11 settings layout: no more large blank gaps in groups, broken empty-label selects or split groups; the proxy status banner is placed at the end of its group, the media-info persistence radio group gets a title, and the 💎 mark is restored on the brand line
- Fixes the series-card "total episodes" badge and the Douban rating badge fallback on item pages; the intro-detection keyword blacklist works again on Emby 4.11
- Simplifies settings and drops legacy features: dry-run mode, config export/import, auto-download/GitHub settings for plugin updates, Douban open-platform access token, and home-page shortcut buttons; minimum supported Emby is now 4.10 (4.9 and earlier are no longer supported)


✅ **Music direct link and media check noise reduction (4.0.1.11)**
- Multichannel STRM music is no longer misjudged as direct-play for HLS/transcoding requests; Emby transcodes it while keeping source channels, and the "Multichannel Audio Compatibility" switch is removed
- Media check tightens fake-4K detection so 2880/2960 quasi-4K is no longer flagged; the Markdown report is exported on demand and lists only the first 300 critical/warning issues

✅ **Emby 4.11.0.27 Chinese search adaptation (4.0.1.10)**
- Fixes all searches failing after upgrading to Emby 4.11.0.27; Chinese, pinyin, traditional and TMDb ID searches work again

✅ **Emby 4.11.0.26 baseline sync (4.0.1.9)**
- About page shows the Emby baseline as 4.11.0.26

📝 **Rating task wording (4.0.1.9)**
- "Sync Rating Data" keeps its name; its description now states that it fills Douban IDs, subject cache and selected auxiliary fields, and only writes CommunityRating when its source is Douban

✅ **Emby 4.11.0.24 deep delete fix and multi-source ratings (4.0.1.8)**
- Deep delete works again on Emby 4.11.0.24: files behind strm and symlinks are removed together, and delete notifications are restored

✅ **Emby 4.11.0.21 compatibility and album covers (4.0.1.7)**
- Declares support for Emby 4.11.0.21, with search and chapter-marker protection verified on that version

✅ **Music STRM improvements (4.0.1.6)**
- Adds batch media-info extraction and deletion for tracks, albums, artists, and genres

✅ **Emby 4.11 capability completion (4.0.1.5)**
- Restores exclusive-extraction refresh gates, playback-boundary allowance, and optional strict probe blocking

✅ **Copy and runtime finalization (4.0.1.4)**
- Streamlines trilingual settings and messages, with consistent terminology, punctuation, defaults, and scope

✅ **Emby 4.11 adaptation and settings cleanup (4.0.1.3)**
- Restores MovieDb, DTO, Chinese search, ISO, screenshots, chapter protection, external subtitles, and box-set blocking on Emby 4.11

✅ **Intro/credits clearing and movie coverage (4.0.1.2)**
- The Clear Intro & Credits Markers action no longer depends on Enable Playback Detection; online scraping or fingerprint detection alone is enough

✅ **Intro/credits scrape diagnostics (4.0.1.1)**
- No-data results are split into "no submissions", "episode not found", and "media ID could not be resolved", with per-run counts

✅ **Precise ISO media info (4.0.1.0)**
- Fixed extremely low ISO probing bitrate: recalculates from actual title bytes instead of reporting a few kbps

✅ **TheIntroDB v4 migration and dual-source strategy (4.0.0.9)**
- Adapts to TheIntroDB API v4 with quota-based throttling and automatic cooldown on 429

✅ **Scheduled task robustness fixes (4.0.0.7 ~ 4.0.0.8)**
- Fixed the running flag staying true after cancelling a scheduled task, so the post-scan auto catch-up is no longer permanently skipped by a false "scheduled task is running" state

✅ **Frontend injection fallback (4.0.0.6)**
- Disabled plugin no longer serves empty frontend modules, so home page and library card rendering no longer break wholesale

✅ **Playback and log fixes (4.0.0.5)**
- Audio HLS/transcode requests are no longer redirected to the raw file; multichannel sources request AAC/HLS as 2-channel audio, fixing silent stops or track skipping after ~60 seconds

✅ **Intro/credits marker protection (4.0.0.3)**
- Media info prefetch, extraction and JSON restore no longer clear existing intro/credits markers

✅ **Online plugin updates (4.0.0.2)**
- New "Plugin Update" settings group: current/latest version, manual check and auto-download toggle

✅ **Intro scope and marker protection (4.0.0.1)**
- Playback detection, fingerprint detection and online scraping can each select TV/mixed libraries; blank includes all

✅ **Upgrade threshold and legacy config protection (4.0.0.0)**
- Direct upgrade requires 3.0.0.78 or later; older versions must upgrade to 3.0.0.78 and start once to complete the config migration

✅ **Settings page order (3.0.0.78)**
- "Advanced" now shows Playback & Cleanup before display/order groups, with dry-run moved to the end; "Media Info" shows HDR tagging before ISO tools; storage paths unchanged

✅ **Intro markers and media health (3.0.0.77)**
- Renamed the task to "Scrape Intro/Credits (External Intro DB)"; aligned Chinese/English task names

✅ **Fixes and rating enhancements (3.0.0.75 ~ 3.0.0.76)**
- Fixed Linux/Docker local ISO extraction, custom ffprobe startup timing, and ISO chapter/language backfill

✅ **Community rating sync (3.0.0.74)**
- Community rating source can be TMDb, IMDb or Douban; the old Douban override migrates automatically

✅ **Playback experience (3.0.0.73)**
- Normalizes external audio/subtitle language tags and adds a language normalization task

✅ **Home and settings redesign (3.0.0.72)**
- Home is now a dashboard: a one-line runtime overview for memory, tasks, queue and index; one-click common tasks; separate Config Transfer and Maintenance groups

✅ **Per-library play progress (3.0.0.72)**
- Track progress and favorites separately when a title exists in multiple libraries; restart and run 'Rebuild Progress Index' after toggling

✅ **Server-side version label (3.0.0.72)**
- Version labels are written into `MediaSourceInfo.Name`, visible in Kodi, Apple TV and mobile apps; audio badges support Atmos / DTS:X

✅ **Config, cache and safety (3.0.0.72)**
- Config export/import with secrets omitted, metadata cache TTL and read-only verification, dry-run for destructive tasks

✅ **Douban rating backfill (3.0.0.71)**
- Cache hits now also write the Douban rating, so Kodi no longer misses it when the cached score exists

✅ **Douban rating (3.0.0.68 ~ 3.0.0.70)**
- Shown on the web detail page; readable by Kodi via `ProviderIds`; refresh on demand instead of full-library polling

✅ **Automatic media-info catch-up (3.0.0.70)**
- Missing items are extracted after each scan; failed items are retried (up to 3 attempts)

✅ **Search and compatibility (3.0.0.66 ~ 3.0.0.67)**
- Search ratings fixed for Emby 4.10.2; Chinese search no longer self-disables on upgrade; ISO mount misdetection cached for 5 minutes; Dolby Vision P7 detection corrected

## Latest Optimizations (v3.0.0.57)

✅ **Media info backup / restore split**
- "Export Media Info" and "Restore Media Info" are separate tasks, with selective restore by library or item
- Force re-extract marker: after clearing media info, items can truly re-probe and rebuild the JSON

✅ **Settings page polish**
- "UI Features" split into Item Display / Library & Sorting / Search & Logs, with runtime status moved to the page end
- Friendly hint when an action fails after a server restart
- Chinese dropdowns for multi-version display and sorting

✅ **Full ISO extraction pipeline**
- Remote/local ISO titles are sampled for ffprobe and get MPLS chapters; Linux/Docker needs no mount or libudfread
- Persistent mount manifest + startup reconciliation + shutdown release hook
- Rewritten frame extraction for ISO screenshots/chapter images, fixed corrupted frames

✅ **Douban enhancements**
- Community rating can read Douban directly (subject page / V2 API first, IMDb fallback); the rating override switch and scope list are removed
- Season mapping table (title-body validation + single-season fallback) with a "Clear Season Map" button
- Fixed four blocking layers (language fallback / Wikidata genid filtering / IMDb path fallback / full-pipeline logging)
- Same-source rating badge marking, rating snapshot backfill, incremental Douban ID population with retry queue

✅ **Stability & engineering**
- Chinese search: fixed metadata write failures caused by missing tokenizer on write connections, index restore on disable, tokenizer initialization per library connection
- LiveTv direct-link race fixed, `ContinueWith` replaced with `async/await`, timing probes added
- IntroDB scrape log aggregation (90+ warnings per task → 1 summary line)
- New unit test project (32 cases), fixed in-process UDF file enumeration
- Build-time resx key consistency check with auto-repair, unified LF line endings

## Previous Optimizations (v26.3.25)

✅ **ARM64/aarch64 compatibility path (2026-09)**
- **Harmony 2.4.2**: upgraded Lib.Harmony 2.3.6 → 2.4.2, fixing `NotImplementedException` in patches on arm64
- **Chinese search enhancement on arm64**: built arm64 `libsimple.so` (SQLite FTS5 Chinese/Pinyin tokenizer)
- **libsimple source integrated**: full source + one-click build script in `StrmAssistant/Tokenizer/libsimple-src/`

✅ **Architecture refactoring**
- New `EmbyVersionAdapter` for Emby version detection and adaptation
- `ServiceLocator` for unified global service management
- Enhanced `PatchTracker` with detailed patch status tracking

✅ **Historical adaptation for Emby 4.9.1.90 / 4.10.0.29**
- Optimized API calls for 4.9.1.90 and 4.10.0.29
- Adapted to the MediaSources and notification interfaces of those versions
- These are historical baselines; see Compatibility for the current scope

✅ **Enhanced error handling**
- More detailed diagnostic logging and error tracking
- Multi-layer fallback: Harmony → Reflection → Public API
- Degrades by available capability; see Compatibility for current limits

## Features

### Startup Speed & Media Info

- **Pre-extract media info**: probe before/after library import so playback starts without waiting for ffprobe
- **Exclusive extraction mode**: takes over Emby's native ffprobe and image capture; custom ffprobe binary supported (rffmpeg for distributed extraction)
- **ISO sample extraction**: on Linux/Docker, in-process UDF title selection feeds a title sample to ffprobe, with MPLS playlist language and chapter parsing (no mount or libudfread required)
- **Media info persistence**: writes `*-mediainfo.json` with backup / restore / clear-then-re-extract support
- **Image capture**: video screenshots, preview thumbnails, backdrop generation (with multi-select post-processing)
- **HDR tagging**: detects CUVA dynamic metadata and shows the range label as `HDR Vivid`; dual-layer Dolby Vision is tagged Profile 7 on the enhancement layer
- **Concurrency & timeout control**: 1–20 concurrent tasks, configurable timeouts and screenshot timeout multiplier

### Intro & Credits

- **Fingerprint detection**: audio fingerprint extraction based on Emby's native intro detection
- **Behavior detection**: marks intros/credits from playback behavior
- **Online scraping**: syncs markers from IntroDB / TheIntroDB / TheOtherDB (TODB), with batch scraping by library or series
- **Manual control**: mark, clear, or re-detect per episode or per season

### Multi-Version

- **Automatic merging**: movies merge by folder and series by library by default; cross-library merging requires Global Scope. Strict naming rules are not required
- **Display enhancement**: labels show resolution tier, codec, bitrate and size (e.g. `4K HEVC 46.1Mbps 168.4MB`)
- **Sorting**: by quality, size, or path; customizable display format
- **Delete preview**: before deleting a whole-season version, see which files would be removed and which candidates are skipped as ambiguous

### Metadata Enhancement

- **Chinese metadata**: custom TMDb / TVDB fallback languages and priority order
- **Douban enhancements**: Community rating can let Douban take over the community rating; badge rating, ProviderIds rating output, overview, cast, poster and critic rating are independent options; season matching with title validation and mapping cache
- **ProviderIds multi-rating output**: Writes Douban and MdbList ratings (IMDb / Metacritic / Trakt / Rotten Tomatoes / Letterboxd, etc.) to `ProviderIds` for Kodi skins, skin helpers or third-party tools, without touching the community rating. MdbList switches stay visible but disabled when the API key is empty. See [API.md](API.md)
- **Episode group scraping**: TMDb episode groups and local episode group JSON
- **Person enhancement**: cast aliases, season cast import, series cast merging
- **Poster & sorting**: original-language poster priority, Pinyin initial sorting, NFO enhancement, tagline clearing
- **Local metadata cache**: two-layer `override/` + `cache/` structure, enables offline library rebuild
- **Scraping optimization**: season-level episode metadata fetch, optional skip of per-episode fallback and episode images
- **Sync tasks**: new items update automatically after scraping; "Unify Community Rating" and "Sync Rating Data" ship without triggers — add a weekly or monthly trigger in Emby's Scheduled Tasks if needed

#### ProviderIds multi-rating output

`ProviderIds` is a generic Emby key-value store, not a Kodi-only field. Once written, Kodi skins, skin helpers, third-party tools and scripts can read it through the Emby API. The default selection is **IMDb, Metacritic and Trakt**; other sources can be enabled in settings.

| Source | ProviderIds | Kodi type | Notes |
|---|---|---|---|
| Douban | `DoubanRating` | `douban` | existing |
| IMDb | `ImdbRating` | `imdb` | shared with the community-rating snapshot |
| Metacritic | `MetacriticRating` | `metacritic` | 0–100 → /10 |
| Metacritic User | `MetacriticUserRating` | `metacriticuser` | 0–100 → /10 |
| Rotten Tomatoes | `TomatoesRating` | `tomatometerallcritics` | same source as `CriticRating` |
| RT Audience | `PopcornRating` | `tomatometerallaudience` | 0–100 → /10 |
| Trakt | `TraktRating` | `trakt` | 0–100 → /10 |
| Letterboxd | `LetterboxdRating` | `letterboxd` | uses `score/10` |
| RogerEbert | `RogerEbertRating` | `rogerebert` | skipped when `score` is empty |
| MyAnimeList | `MyAnimeListRating` | `myanimelist` | skipped without a score |

Reading paths:

- **Kodi + E4K fork**: `core/common.py:get_Ratings()` maps ProviderIds into Kodi's `rating` table; skins read `ListItem.Rating(metacritic)`, etc. Official E4K only knows `default` and `tomatometerallcritics`.
- **Kodi + skin helper**: query `GET /StrmAssistant/Ratings?Ids=...` (or `Keys=tt...`) or Emby `Fields=ProviderIds`, then write a window property for the detail page.
- **Other tools/scripts**: read `GET /Users/{uid}/Items/{id}?Fields=ProviderIds`, or use `/StrmAssistant/Ratings`.

Kodi limits:

- Kodi 22 list/card items only carry the default rating; non-default `Rating(douban)` / `Rating(metacritic)` are empty. Kodi 23+ fills typed ratings in lists/widgets.
- Kodi drops ratings of 0 and >10, so percentages must be divided by 10 first.
- E4K does not write votes; `ListItem.Votes(...)` is empty.

### Search & Network

- **Chinese search enhancement**: SQLite FTS5 + libsimple tokenizer for Chinese fuzzy search and Pinyin search
- **Proxy & direct link**: HTTP proxy, local server discovery, media direct-link redirection
- **TMDb replacement**: replace the TMDb API endpoint

## Settings Page

The plugin settings are organized into 6 tabs, with a **master switch** at the top (when off, patches are not loaded, events are not subscribed and queues are not initialized; restart required after changing):

| Tab | Contents |
|---|---|
| Basic | Enable Plugin and catch-up, Task Concurrency, Chinese Search, Memory, Diagnostics and Maintenance |
| Advanced Features | Multiple Versions, Playback, Cleanup & Safety, Item Display, Library & Sorting, Logs (4.11) / Notifications & Logs (4.10) |
| Media Info | Extraction Scope, Extraction Policy, Persistence, Image Capture, ISO & HDR, Advanced · Extraction Control & Performance |
| Metadata | Chinese metadata, community ratings, Douban enhancements, episode groups, scraping optimization, person enhancement, poster & sorting, metadata refresh, local metadata cache |
| Intro & Credits | Playback Detection, Intro & Credits Detection (4.11) / Fingerprint Detection (4.10), Online Scraping |
| Network & API | Network & local discovery, media direct link, TMDb replacement |

## Scheduled Tasks

| Task | Description |
|---|---|
| Extract Media Info | Batch probe media info and screenshots |
| Export Media Info | Export or refresh JSON for existing items; does not probe or copy media files |
| Restore Media Info | Restore media info from JSON backups |
| Extract Video Thumbnails | Generate chapter preview thumbnails (enable "Generate video preview thumbnails" in the library settings first) |
| Detect Intro Fingerprints | Extract fingerprints, detect intros and write intro markers (intro only) |
| Scrape Intro & Credits Markers | Fill missing markers within the selected library scope without overwriting other sources; movies are excluded by default |
| Merge Multiple Versions | Scan and merge multiple versions of the same title |
| Sync Rating Data | Sync Douban IDs, cache, badge/ProviderIds ratings, overview, cast, poster and critic ratings for the whole library |
| Populate Douban IDs | Incrementally fill missing Douban IDs (with retry queue) |
| Refresh Episode Metadata | Refresh episode metadata by scope and lookback days |
| Refresh People | Refresh people metadata and images |
| Delete All People | Delete all Person items |
| Scan External Subtitles & Audio | Scan external subtitle and audio tracks and update changed tracks in media info |

## Install

1. Download the DLL from Releases, rename it to `StrmAssistantPlus.dll`, and place it in Emby's `plugins` folder
2. Restart Emby
3. Check the plugin version and configure settings on the Plugins page

See the [Wiki](https://github.com/sjtuross/StrmAssistant/wiki) for installation and usage details.

## Compatibility

The plugin adapts dynamically: it detects the Emby version at startup, prefers Harmony patches, falls back to reflection, then to public APIs.

| Emby Version | Status | Notes |
|---|---|---|
| 4.11.0.28 | ✅ Tested | Current target; Chinese/pinyin/traditional/TMDb ID/IMDb ID searches work, music and video direct links, media check and Health all pass; deep delete and marker protection rely on 4.11.0.27 results and were not revalidated in this round |
| 4.11.0.27 | ✅ Legacy baseline | Previously tested; Chinese search 7-parameter adaptation, deep delete, delete notifications and MediaInfoApi strongly-typed delegate all working, not revalidated in this round |
| 4.11.0.26 | ✅ Legacy baseline | Previously tested; deep delete, delete notifications and MediaInfoApi strongly-typed delegate all working, not revalidated in this round |
| 4.11.0.24 | ✅ Legacy baseline | Previously tested; deep delete and delete notifications restored, not revalidated in this round |
| 4.11.0.21 | ✅ Legacy baseline | Previously tested; not revalidated in this round |
| 4.10.3.0 | ✅ Tested | Current regression baseline |
| 4.10.1.x | ✅ Legacy baseline | Previously tested; not revalidated in this round |
| 4.10.0.x | ✅ Legacy baseline | Previously tested; not revalidated in this round |
| < 4.10.0.0 | ❌ Unsupported | Emby 4.9 and earlier are no longer supported; the plugin refuses to load |

| Architecture | Status | Notes |
|---|---|---|
| x86-64 / x64 | ✅ Tested in this round | 4.10.3.0 and 4.11.0.28 |
| ARM64 / aarch64 | 🟡 4.0.1.2 basic acceptance passed | 43 modules initialized, Healthy, ffprobe self-check passed; the 4.0.1.10 DLL hash and full feature parity remain unverified |

### Emby 4.11 capability boundaries

- **Restored**: MovieDb Chinese metadata, people filtering and episode-name beautification, Chinese/pinyin/traditional search, single-title ISO extraction, image capture, marker snapshot/restore, local discovery, deep delete, multi-version merge/split, the plugin external-subtitle/audio scan task, and BoxSet auto-creation blocking.
- **Alternative implementations**: batch DTO filtering uses model setters; intro detection uses native MarkerDetector; discovery overrides use serialization; image capture has a direct-extraction fallback.
- **Compatible**: Emby 4.11 exclusive extraction restores metadata, image, and saver gates, with playback-boundary allowance and optional strict probe blocking; player-internal probing remains outside server control.
- **Completed**: numeric TMDb and provider-ID exact search; episode updates are grouped into an independent series notification.
- **Currently unavailable**: plugin fingerprint task, native Webhook summary injection, and `-skip_frame` keyframe optimization.
- **Limited**: no global `SaveChapters` protection hook; deep delete handles local targets only and keeps empty folders.
- **Not yet validated**: the 4.0.1.6 ARM64 DLL hash and full feature parity.
- **Accepted**: 4.0.1.2 ARM64 NAS basic deployment and self-checks, Edge credits overlay, real STRM intro/credits detection, real multi-m2ts ISO, the 300-segment safe fallback, and weak-network fallback.
- **Scope**: Only Emby 4.10 / 4.11 are supported; Emby 4.9 and earlier are no longer supported; BDMV is not supported.

> ISO extraction: Emby's third-party `IsoMounter` plugin is incompatible with 4.10 and blocks ISO probing; disable or remove it. This plugin does not depend on it. Local ISOs need no mount on Linux/Docker, and Windows falls back to title sampling when mounting fails.

## Build

### Method 1: GitHub Actions (recommended)

CI can be triggered two ways:

- **Automatic on tag push**: `git push origin v4.0.1.6` builds and publishes that version (the tag name is validated against the project version)
- **Manually**: open the Actions tab, choose `Build Plugin`, then click `Run workflow`

When done, download `StrmAssistantPlus_v<version>.dll` for the matching tag (e.g. `v4.0.1.6`) from [Releases](https://github.com/wabisabi926/StrmAssistantPlus/releases), rename it to `StrmAssistantPlus.dll`, overwrite `config/plugins/StrmAssistantPlus.dll`, then restart Emby.

> Manual Release deployment uses `StrmAssistantPlus.dll`; local auto-deployment uses `StrmAssistant.dll`. Keep only one loadable DLL in the plugin folder to avoid duplicate loading.

### Method 2: Local build

- Requires .NET 6.0 SDK or higher
- On Linux, `build-local.sh` builds the merged DLL; it expects .NET and ILRepack under the root user's home directory

```bash
bash build-local.sh
```

Output: `StrmAssistant/bin/Release/StrmAssistant.merged.dll` — copy it into the plugins folder as `StrmAssistantPlus.dll`.

### Build libsimple.so (Chinese/Pinyin tokenizer)

Source and one-click script live in `StrmAssistant/Tokenizer/libsimple-src/` (see its README).

## License

This project is licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE) for the full text.

This project is based on the community edition of [OneManJS/StrmAssistant](https://github.com/OneManJS/StrmAssistant) and its community forks. Modifications are also released under GPL-3.0. Copyright in upstream code belongs to the original authors and community contributors; retain the copyright notices and license text when using, modifying, or redistributing this project.

> GPL-3.0 permits commercial use. If you redistribute this project or a derivative work, you must continue to provide the source under GPL-3.0 and retain the copyright and disclaimer notices.

## Disclaimer

This is a GPL-3.0 open-source project not affiliated with, authorized, or endorsed by Emby LLC. It is intended to provide extra enhancements and convenience for users who have legally purchased and installed Emby.

### Terms of Use

1. **Legal use**: This project applies only to users with a legally installed and licensed Emby. Users must comply with Emby's terms of service and license agreement.
2. **Free and licensed**: This project is free of charge and has no paid edition. Use, modification and redistribution are governed by [GPL-3.0](LICENSE); derivative works must also be released under GPL-3.0 with copyright notices retained. The authors do not provide paid commercial support.
3. **No proprietary Emby components**: This project contains no proprietary Emby components (DLLs, code, icons or other copyrighted assets).
4. **Feature limits**: This project does not bypass Emby's licensing, DRM, or unlock any paid features.
5. **User responsibility**: Users are responsible for complying with applicable laws and regulations.

### Limitation of Liability

1. The developers are not liable for any direct or indirect consequences (including but not limited to data loss, software failure, or legal disputes) arising from the use of this project.
2. If you believe this project may infringe any rights, please contact the developer.

### Star History

[![Star History Chart](https://api.star-history.com/svg?repos=wabisabi926/StrmAssistantPlus&type=Date)](https://www.star-history.com/#wabisabi926/StrmAssistantPlus&Date)
