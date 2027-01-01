using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using StrmAssistant.Common;
using StrmAssistant.ScheduledTask;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace StrmAssistant.Tests
{
    public class IntroDbScrapeTests
    {
        private static List<IntroDbApi.IntroDbSegment> Seg(long? start, long? end) =>
            new List<IntroDbApi.IntroDbSegment> { new IntroDbApi.IntroDbSegment { start_ms = start, end_ms = end } };

        private static IntroDbApi.SourceResult Source(string provider, bool intro, bool credits) => new IntroDbApi.SourceResult
        {
            Provider = provider,
            Intro = intro ? Seg(1000, 2000) : null,
            Credits = credits ? Seg(3000, 4000) : null
        };

        [Theory]
        [InlineData("{\"error\":\"No submissions for this episode\",\"code\":\"no_submissions\"}", "no_submissions")]
        [InlineData("{\"error\":\"Episode not found\",\"code\":\"episode_not_found\",\"details\":\"S1E2\"}", "episode_not_found")]
        [InlineData("{\"error\":\"Media not found\",\"code\":\"media_not_found\"}", "media_not_found")]
        [InlineData("{\"code\":\" NO_SUBMISSIONS \"}", "no_submissions")]
        [InlineData("{\"code\":\"specific_media_usage_limit_exceeded\"}", "specific_media_usage_limit_exceeded")]
        public void ParseNoDataCode_ReadsTopLevelCode(string body, string expected)
        {
            Assert.Equal(expected, IntroDbApi.ParseNoDataCode(body));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("Not Found")]
        [InlineData("{}")]
        [InlineData("{\"error\":\"No submissions\"}")]
        [InlineData("{\"code\":123}")]
        [InlineData("{\"error\":{\"code\":\"no_submissions\"}}")]
        [InlineData("[1,2]")]
        public void ParseNoDataCode_ReturnsNullWhenNoUsableCode(string body)
        {
            Assert.Null(IntroDbApi.ParseNoDataCode(body));
        }

        [Fact]
        public void MovieQuery_AppliesScrapeLibraryScope()
        {
            var query = ScrapeIntroDbTask.CreateMovieQuery(new[] { @"D:\MoviesA", @"D:\MoviesB" });

            Assert.Equal(new[] { @"D:\MoviesA", @"D:\MoviesB" }, query.PathStartsWithAny);
        }

        [Fact]
        public void MovieQuery_NoScopeKeepsAllMovies()
        {
            var query = ScrapeIntroDbTask.CreateMovieQuery(Array.Empty<string>());

            Assert.Empty(query.PathStartsWithAny);
        }

        [Fact]
        public void ResolveResults_PrefersCompleteSourceOverMerging()
        {
            var results = new List<IntroDbApi.SourceResult>
            {
                Source("IntroDb", false, true),
                Source("Tidb", true, true)
            };

            var merged = IntroDbApi.ResolveResults(results, out var introSource, out var creditsSource);

            Assert.Equal("Tidb", introSource);
            Assert.Equal("Tidb", creditsSource);
            Assert.Same(results[1].Intro, merged.intro);
            Assert.Same(results[1].Credits, merged.credits);
        }

        [Fact]
        public void ResolveResults_FirstCompleteSourceWins()
        {
            var results = new List<IntroDbApi.SourceResult>
            {
                Source("IntroDb", true, true),
                Source("Tidb", true, true)
            };

            var merged = IntroDbApi.ResolveResults(results, out var introSource, out var creditsSource);

            Assert.Equal("IntroDb", introSource);
            Assert.Equal("IntroDb", creditsSource);
            Assert.Same(results[0].Intro, merged.intro);
        }

        [Fact]
        public void ResolveResults_MergesWhenNoSourceComplete()
        {
            var results = new List<IntroDbApi.SourceResult>
            {
                Source("IntroDb", false, true),
                Source("Tidb", true, false)
            };

            var merged = IntroDbApi.ResolveResults(results, out var introSource, out var creditsSource);

            Assert.Equal("Tidb", introSource);
            Assert.Equal("IntroDb", creditsSource);
            Assert.Same(results[1].Intro, merged.intro);
            Assert.Same(results[0].Credits, merged.credits);
        }

        [Fact]
        public void ResolveResults_ReturnsNullWhenNoData()
        {
            var results = new List<IntroDbApi.SourceResult> { Source("IntroDb", false, false) };

            var merged = IntroDbApi.ResolveResults(results, out var introSource, out var creditsSource);

            Assert.Null(merged);
            Assert.Null(introSource);
            Assert.Null(creditsSource);
        }

        [Fact]
        public void MaxStartDeltaMs_ReportsLargestFieldDelta()
        {
            var results = new List<IntroDbApi.SourceResult>
            {
                new IntroDbApi.SourceResult { Provider = "IntroDb", Intro = Seg(0, 47000), Credits = Seg(1360000, null) },
                new IntroDbApi.SourceResult { Provider = "Tidb", Intro = Seg(500, 47500), Credits = Seg(2783000, null) }
            };

            Assert.Equal(1423000, IntroDbApi.MaxStartDeltaMs(results));
        }

        [Fact]
        public void OrderProviders_MoviePutsTidbFirst()
        {
            var ordered = IntroDbApi.OrderProviders(new List<string> { "IntroDb", "Tidb" }, true);

            Assert.Equal(new[] { "Tidb", "IntroDb" }, ordered);
        }

        [Fact]
        public void OrderProviders_TvKeepsConfiguredOrder()
        {
            var ordered = IntroDbApi.OrderProviders(new List<string> { "IntroDb", "Tidb" }, false);

            Assert.Equal(new[] { "IntroDb", "Tidb" }, ordered);
        }

        [Fact]
        public void ParseUnifiedProviders_KeepsExplicitSingleSource()
        {
            var providers = IntroDbApi.ParseUnifiedProviders("IntroDb");

            Assert.Single(providers);
            Assert.Equal("IntroDb", providers[0]);
        }

        [Fact]
        public void ParseUnifiedProviders_UsesDefaultWhenEmpty()
        {
            var providers = IntroDbApi.ParseUnifiedProviders(string.Empty);

            Assert.Equal(new[] { "IntroDb", "Todb", "Tidb" }, providers);
        }

        [Fact]
        public void ParseUnifiedProviders_AcceptsTodbCaseInsensitively()
        {
            var providers = IntroDbApi.ParseUnifiedProviders("todb");

            Assert.Equal(new[] { "Todb" }, providers);
        }

        [Theory]
        [InlineData("IntroDb,Tidb")]
        [InlineData("IntroDb,Tidb,Todb")]
        [InlineData("introdb, TIDB, todb")]
        public void ParseUnifiedProviders_LegacyDefaultsNormalizeToNewDefault(string raw)
        {
            var providers = IntroDbApi.ParseUnifiedProviders(raw);

            Assert.Equal(new[] { "IntroDb", "Todb", "Tidb" }, providers);
        }

        [Fact]
        public void ParseUnifiedProviders_KeepsNewDefaultAndCustomOrder()
        {
            Assert.Equal(new[] { "IntroDb", "Todb", "Tidb" },
                IntroDbApi.ParseUnifiedProviders("IntroDb,Todb,Tidb"));
            Assert.Equal(new[] { "Todb", "IntroDb", "Tidb" },
                IntroDbApi.ParseUnifiedProviders("Todb,IntroDb,Tidb"));
        }

        [Fact]
        public void ParseUnifiedProviders_KeepsExplicitOrderAndDropsUnknownTokens()
        {
            var providers = IntroDbApi.ParseUnifiedProviders("Todb, Unknown, IntroDb");

            Assert.Equal(new[] { "Todb", "IntroDb" }, providers);
        }

        [Fact]
        public void ParseUnifiedProviders_DeduplicatesCaseInsensitively()
        {
            var providers = IntroDbApi.ParseUnifiedProviders("todb,Todb,TIDB");

            Assert.Equal(new[] { "Todb", "Tidb" }, providers);
        }

        [Fact]
        public void OrderProviders_MovieWithTodbKeepsRemainingOrder()
        {
            var ordered = IntroDbApi.OrderProviders(new List<string> { "IntroDb", "Tidb", "Todb" }, true);

            Assert.Equal(new[] { "Tidb", "IntroDb", "Todb" }, ordered);
        }

        [Fact]
        public void BuildTodbRequestBody_MovieUsesTmdbMoviePlatform()
        {
            var body = IntroDbApi.BuildTodbRequestBody("535167", null, null, 1);

            using var doc = System.Text.Json.JsonDocument.Parse(body);
            var root = doc.RootElement;
            Assert.Equal("tmdb_id_movie", root.GetProperty("platform_type").GetString());
            Assert.Equal("535167", root.GetProperty("platform_value").GetString());
            Assert.Equal(1, root.GetProperty("page").GetInt32());
            Assert.Equal(15, root.GetProperty("page_size").GetInt32());
            Assert.Equal("marker", root.GetProperty("includes")[0].GetString());
            Assert.False(root.TryGetProperty("season_number", out _));
            Assert.False(root.TryGetProperty("episode_number", out _));
        }

        [Fact]
        public void BuildTodbRequestBody_TvCarriesSeasonEpisodeAndPage()
        {
            var body = IntroDbApi.BuildTodbRequestBody("204541", 1, 2, 2);

            using var doc = System.Text.Json.JsonDocument.Parse(body);
            var root = doc.RootElement;
            Assert.Equal("tmdb_id_tv", root.GetProperty("platform_type").GetString());
            Assert.Equal("204541", root.GetProperty("platform_value").GetString());
            Assert.Equal(1, root.GetProperty("season_number").GetInt32());
            Assert.Equal(2, root.GetProperty("episode_number").GetInt32());
            Assert.Equal(2, root.GetProperty("page").GetInt32());
        }

        [Fact]
        public async Task CreateTodbRequest_PostsJsonWithOptionalBearerToken()
        {
            using var withKey = IntroDbApi.CreateTodbRequest("{\"page\":1}", " secret-key ", "TestAgent/1.0");
            Assert.Equal(HttpMethod.Post, withKey.Method);
            Assert.Equal(IntroDbApi.TodbMetadataUrl, withKey.RequestUri.AbsoluteUri);
            Assert.Equal("application/json", withKey.Content.Headers.ContentType.MediaType);
            Assert.Equal("Bearer secret-key", withKey.Headers.Authorization.ToString());
            Assert.Contains("TestAgent/1.0", withKey.Headers.UserAgent.ToString());

            using var noKey = IntroDbApi.CreateTodbRequest("{}", "", null);
            Assert.Null(noKey.Headers.Authorization);
            Assert.Equal("{}", await noKey.Content.ReadAsStringAsync());
        }

        [Fact]
        public void BuildTodbCurlConfig_IncludesHeadersAndEscapesBodyAndKey()
        {
            var config = IntroDbApi.BuildTodbCurlConfig("{\"a\":\"b\"}", "key\"x", "Agent/1.0");

            Assert.Contains("url = \"https://playback.theotherdb.org/api/metadata\"", config);
            Assert.Contains("request = \"POST\"", config);
            Assert.Contains("header = \"Content-Type: application/json\"", config);
            Assert.Contains("header = \"User-Agent: Agent/1.0\"", config);
            Assert.Contains("header = \"Authorization: Bearer key\\\"x\"", config);
            Assert.Contains("data-binary = \"{\\\"a\\\":\\\"b\\\"}\"", config);
        }

        [Fact]
        public void BuildTodbCurlConfig_OmitsEmptyAuthorization()
        {
            var config = IntroDbApi.BuildTodbCurlConfig("{}", "", "Agent/1.0");

            Assert.DoesNotContain("Authorization", config);
            Assert.Contains("header = \"User-Agent: Agent/1.0\"", config);
        }

        [Fact]
        public void BuildTodbCurlConfig_AddsPluginProxyAndEscapesProxyUser()
        {
            var config = IntroDbApi.BuildTodbCurlConfig("{}", "k", "Agent/1.0",
                "http://127.0.0.1:7890", "user:p\"w");

            Assert.Contains("proxy = \"http://127.0.0.1:7890\"", config);
            Assert.Contains("proxy-user = \"user:p\\\"w\"", config);
            Assert.DoesNotContain("noproxy", config);
        }

        [Fact]
        public void BuildTodbCurlConfig_ForcesDirectWhenWhitelistBypasses()
        {
            var config = IntroDbApi.BuildTodbCurlConfig("{}", "k", "Agent/1.0", bypassProxy: true);

            Assert.Contains("noproxy = \"*\"", config);
            Assert.DoesNotContain("\nproxy = ", config);
            Assert.DoesNotContain("proxy-user", config);
        }

        private static IntroDbApi.TodbResponse TodbResponse(params IntroDbApi.TodbVersion[] versions) =>
            new IntroDbApi.TodbResponse { items = versions.ToList() };

        private static IntroDbApi.TodbVersion TodbVersion(long? runtime, string platform,
            params IntroDbApi.TodbMarker[] markers) =>
            new IntroDbApi.TodbVersion { version_runtime = runtime, version_platform = platform, marker = markers.ToList() };

        private static IntroDbApi.TodbMarker TodbMarker(string type, double? start, double? end) =>
            new IntroDbApi.TodbMarker { marker_type = type, time_start = start, time_end = end };

        [Fact]
        public void SelectTodbResult_PicksVersionMatchingRuntimeAndConvertsSecondsToMs()
        {
            var response = TodbResponse(
                TodbVersion(7200, "tencent", TodbMarker("intro", 1, 2), TodbMarker("credits", 7000, null)),
                TodbVersion(7504, "youku", TodbMarker("intro", 10, 40), TodbMarker("credits", 7400, null)));

            var result = IntroDbApi.SelectTodbResult(response, 7_500_000);

            Assert.NotNull(result);
            Assert.Equal("Todb", result.Provider);
            Assert.Single(result.Intro);
            Assert.Equal(10000, result.Intro[0].start_ms);
            Assert.Equal(40000, result.Intro[0].end_ms);
            Assert.Single(result.Credits);
            Assert.Equal(7_400_000, result.Credits[0].start_ms);
            Assert.Null(result.Credits[0].end_ms);
        }

        [Fact]
        public void SelectTodbResult_ReturnsNullWhenNoVersionWithinTolerance()
        {
            var response = TodbResponse(
                TodbVersion(7504, "youku", TodbMarker("intro", 10, 40)));

            Assert.Null(IntroDbApi.SelectTodbResult(response, 6_000_000));
        }

        [Fact]
        public void SelectTodbResult_IgnoresNonIntroCreditsMarkers()
        {
            var response = TodbResponse(
                TodbVersion(5000, "tencent",
                    TodbMarker("chapter", 100, null),
                    TodbMarker("recap", 5, 20),
                    TodbMarker("advertisement", 30, 60),
                    TodbMarker("post_credits", 4800, 4900),
                    TodbMarker("preview", 4950, 5000)));

            Assert.Null(IntroDbApi.SelectTodbResult(response, 5_000_000));
        }

        [Fact]
        public void SelectTodbResult_DropsIntroWithoutEndAndKeepsCreditsWithoutEnd()
        {
            var response = TodbResponse(
                TodbVersion(5000, "tencent",
                    TodbMarker("intro", 10, null),
                    TodbMarker("credits", 4800, null),
                    TodbMarker("chapter", 100, null)));

            var result = IntroDbApi.SelectTodbResult(response, 5_000_000);

            Assert.NotNull(result);
            Assert.Null(result.Intro);
            Assert.Single(result.Credits);
            Assert.Equal(4_800_000, result.Credits[0].start_ms);
            Assert.Null(result.Credits[0].end_ms);
        }

        [Fact]
        public void SelectTodbResult_ReturnsNullOnEquidistantConflictingVersions()
        {
            var response = TodbResponse(
                TodbVersion(5000, "youku", TodbMarker("intro", 10, 40)),
                TodbVersion(5000, "tencent", TodbMarker("intro", 80, 120)));

            Assert.Null(IntroDbApi.SelectTodbResult(response, 5_000_000));
        }

        [Fact]
        public void SelectTodbResult_ReturnsResultWhenEquidistantVersionsHaveSameMarkers()
        {
            var response = TodbResponse(
                TodbVersion(5000, "youku", TodbMarker("intro", 10, 40)),
                TodbVersion(5000, "tencent", TodbMarker("intro", 10, 40)));

            var result = IntroDbApi.SelectTodbResult(response, 5_000_000);

            Assert.NotNull(result);
            Assert.Equal(10000, result.Intro[0].start_ms);
            Assert.Equal(40000, result.Intro[0].end_ms);
        }

        [Fact]
        public void SelectTodbResult_WithoutDurationPrefersSingleUserVersion()
        {
            var response = TodbResponse(
                TodbVersion(5000, "tencent", TodbMarker("credits", 4800, null)),
                TodbVersion(5000, "user", TodbMarker("intro", 10, 40)));

            var result = IntroDbApi.SelectTodbResult(response, null);

            Assert.NotNull(result);
            Assert.NotNull(result.Intro);
            Assert.Null(result.Credits);
        }

        [Fact]
        public void SelectTodbResult_WithoutDurationReturnsNullWhenAmbiguous()
        {
            var response = TodbResponse(
                TodbVersion(5000, "tencent", TodbMarker("credits", 4800, null)),
                TodbVersion(5000, "youku", TodbMarker("intro", 10, 40)));

            Assert.Null(IntroDbApi.SelectTodbResult(response, null));
        }

        [Fact]
        public void SelectTodbResult_WithoutDurationAcceptsSingleCandidate()
        {
            var response = TodbResponse(
                TodbVersion(5000, "tencent", TodbMarker("credits", 4800, null)));

            var result = IntroDbApi.SelectTodbResult(response, 0);

            Assert.NotNull(result);
            Assert.Single(result.Credits);
        }

        [Fact]
        public void SelectTodbResult_ReturnsNullForEmptyResponse()
        {
            Assert.Null(IntroDbApi.SelectTodbResult(null, 5_000_000));
            Assert.Null(IntroDbApi.SelectTodbResult(new IntroDbApi.TodbResponse(), 5_000_000));
            Assert.Null(IntroDbApi.SelectTodbResult(new IntroDbApi.TodbResponse { items = new List<IntroDbApi.TodbVersion>() }, 5_000_000));
        }

        [Fact]
        public void BuildTodbCacheKey_DistinguishesRuntimeAndMediaIdentity()
        {
            var movie = IntroDbApi.BuildTodbCacheKey("535167", null, null, 7_504_000);
            var tv = IntroDbApi.BuildTodbCacheKey("204541", 1, 1, 2_565_000);

            Assert.Equal(movie, IntroDbApi.BuildTodbCacheKey(" 535167 ", null, null, 7_504_000));
            Assert.NotEqual(movie, IntroDbApi.BuildTodbCacheKey("535167", null, null, 7_200_000));
            Assert.NotEqual(movie, tv);
        }

        [Fact]
        public void TodbResponse_DeserializesLiveShapedPayload()
        {
            // 取真实接口（三体 S1E1）响应裁剪后的结构，校验字段名契约。
            const string json = "{\"page\":1,\"page_size\":15,\"has_more\":false,\"items\":[{\"version_id\":5588," +
                                "\"version_name\":\"腾讯\",\"version_description\":null,\"version_runtime\":2565," +
                                "\"version_platform\":\"tencent\",\"todbv_id\":3990,\"video_type\":\"tv\"," +
                                "\"marker\":[{\"marker_id\":14509,\"marker_type\":\"credits\",\"title\":null," +
                                "\"time_start\":2565,\"time_end\":2565},{\"marker_id\":14510,\"marker_type\":\"chapter\"," +
                                "\"title\":\"x\",\"time_start\":552,\"time_end\":null},{\"marker_id\":1," +
                                "\"marker_type\":\"intro\",\"time_start\":0,\"time_end\":27}]}]}";

            var parsed = System.Text.Json.JsonSerializer.Deserialize<IntroDbApi.TodbResponse>(json);
            var result = IntroDbApi.SelectTodbResult(parsed, 2_565_000);

            Assert.NotNull(result);
            Assert.Single(result.Intro);
            Assert.Equal(0, result.Intro[0].start_ms);
            Assert.Equal(27000, result.Intro[0].end_ms);
            Assert.Single(result.Credits);
            Assert.Equal(2_565_000, result.Credits[0].start_ms);
        }

        [Fact]
        public void BuildTheIntroDbUrl_KeepsTmdbAndAddsTvdbEpisodeIdAsPin()
        {
            // v4 要求媒体 id + season/episode；单集 TVDB id 只能作为附加提示，不能单独使用。
            var url = IntroDbApi.BuildTheIntroDbUrl("1399", "121361", "5577121", "tt0944947", 1, 2, 3_600_000);

            Assert.Equal(
                "https://api.theintrodb.org/v4/media?tmdb_id=1399&season=1&episode=2&tvdb_episode_id=5577121&duration_ms=3600000",
                url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_MovieIgnoresTvdbEpisodeId()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl("603", "169", "5577121", "tt0133093", null, null, null);

            Assert.DoesNotContain("tvdb_episode_id", url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_FallsBackToTmdb()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl("1399", "121361", null, "tt0944947", 1, 2, null);

            Assert.Equal(
                "https://api.theintrodb.org/v4/media?tmdb_id=1399&season=1&episode=2",
                url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_FallsBackToTvdbWhenNoTmdb()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl(null, "121361", null, "tt0944947", 1, 2, null);

            Assert.Equal(
                "https://api.theintrodb.org/v4/media?tvdb_id=121361&season=1&episode=2",
                url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_FallsBackToImdb()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl(null, null, null, "tt0944947", 1, 2, null);

            Assert.Equal(
                "https://api.theintrodb.org/v4/media?imdb_id=tt0944947&season=1&episode=2",
                url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_MovieUsesTmdbWithoutType()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl("603", "169", null, "tt0133093", null, null, null);

            Assert.Equal("https://api.theintrodb.org/v4/media?tmdb_id=603", url);
            Assert.DoesNotContain("type=", url);
            Assert.DoesNotContain("season", url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_ReturnsNullWhenNoIdAvailable()
        {
            Assert.Null(IntroDbApi.BuildTheIntroDbUrl(null, null, null, null, 1, 2, null));
        }

        [Fact]
        public void BuildTheIntroDbUrl_OmitsNonPositiveDuration()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl("603", null, null, null, null, null, 0);

            Assert.DoesNotContain("duration_ms", url);
        }

        [Theory]
        [InlineData("default")]
        [InlineData("official")]
        [InlineData("dvd")]
        [InlineData("alternate")]
        [InlineData("absolute")]
        [InlineData("regional")]
        public void NormalizeTheIntroDbMapping_AcceptsSupportedValues(string mapping)
        {
            Assert.Equal(mapping, IntroDbApi.NormalizeTheIntroDbMapping(" " + mapping.ToUpperInvariant() + " "));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("unknown")]
        public void NormalizeTheIntroDbMapping_RejectsUnsupportedValues(string mapping)
        {
            Assert.Null(IntroDbApi.NormalizeTheIntroDbMapping(mapping));
        }

        [Theory]
        [InlineData("Aired", "official")]
        [InlineData("Dvd", "dvd")]
        [InlineData("Absolute", "absolute")]
        [InlineData("Unknown", null)]
        public void GetTheIntroDbMapping_MapsDisplayOrder(string displayOrder, string expected)
        {
            Assert.Equal(expected, IntroDbApi.GetTheIntroDbMapping(displayOrder));
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("", null)]
        [InlineData("Tvdb-1_aired", "official")]
        [InlineData("Tvdb-1_official", "official")]
        [InlineData("tvdb-2_dvd", "dvd")]
        [InlineData("Tvdb-3_absolute", "absolute")]
        [InlineData("dvd", "dvd")]
        [InlineData("Tvdb-custom", null)]
        public void GetTheIntroDbMappingFromSeriesOrder_MapsEmby411Order(string seriesOrder, string expected)
        {
            Assert.Equal(expected, IntroDbApi.GetTheIntroDbMappingFromSeriesOrder(seriesOrder));
        }

        [Fact]
        public void GetTheIntroDbMapping_FallsBackToDisplayOrderWhenSeriesOrderIsUnavailable()
        {
            var series = new Series { DisplayOrder = SeriesDisplayOrder.Dvd };

            Assert.Equal("dvd", IntroDbApi.GetTheIntroDbMapping(series));
        }

        [Fact]
        public void BuildTheIntroDbUrl_AddsMappingOnlyForTvdbEpisodeWithoutEpisodePin()
        {
            var url = IntroDbApi.BuildTheIntroDbUrl(null, "121361", null, "tt0944947", 1, 2, null, "dvd");

            Assert.Equal(
                "https://api.theintrodb.org/v4/media?tvdb_id=121361&season=1&episode=2&mapping=dvd",
                url);
        }

        [Fact]
        public void BuildTheIntroDbUrl_OmitsMappingForTmdbAndImdbPaths()
        {
            var tmdb = IntroDbApi.BuildTheIntroDbUrl("1399", "121361", null, "tt0944947", 1, 2, null, "dvd");
            var imdb = IntroDbApi.BuildTheIntroDbUrl(null, null, null, "tt0944947", 1, 2, null, "dvd");

            Assert.DoesNotContain("mapping=", tmdb);
            Assert.DoesNotContain("mapping=", imdb);
        }

        [Fact]
        public void BuildTheIntroDbUrl_OmitsMappingWhenEpisodeIsPinnedOrMovie()
        {
            var pinned = IntroDbApi.BuildTheIntroDbUrl(null, "121361", "5577121", null, 1, 2, null, "dvd");
            var movie = IntroDbApi.BuildTheIntroDbUrl(null, "121361", null, null, null, null, null, "dvd");

            Assert.DoesNotContain("mapping=", pinned);
            Assert.DoesNotContain("mapping=", movie);
        }

        [Fact]
        public async Task SendTheIntroDbWithMappingFallback_RetriesOnceWithoutMappingOn400()
        {
            var statuses = new Queue<HttpStatusCode>(new[] { HttpStatusCode.BadRequest, HttpStatusCode.OK });
            var urls = new List<string>();
            Task<HttpResponseMessage> Send(HttpRequestMessage request)
            {
                urls.Add(request.RequestUri.AbsoluteUri);
                return Task.FromResult(new HttpResponseMessage(statuses.Dequeue()));
            }

            var result = await IntroDbApi.SendTheIntroDbWithMappingFallbackAsync(Send,
                "https://api.theintrodb.org/v4/media?tvdb_id=1&mapping=dvd",
                "https://api.theintrodb.org/v4/media?tvdb_id=1", null, null, CancellationToken.None);
            using (result.Response)
            {
                Assert.True(result.UsedFallback);
                Assert.Equal(HttpStatusCode.OK, result.Response.StatusCode);
                Assert.Equal(2, urls.Count);
                Assert.Contains("mapping=dvd", urls[0]);
                Assert.DoesNotContain("mapping=", urls[1]);
            }
        }

        [Fact]
        public async Task SendTheIntroDbWithMappingFallback_DoesNotRetryWithoutFallbackUrl()
        {
            var statuses = new Queue<HttpStatusCode>(new[] { HttpStatusCode.BadRequest });
            var calls = 0;
            Task<HttpResponseMessage> Send(HttpRequestMessage request)
            {
                calls++;
                return Task.FromResult(new HttpResponseMessage(statuses.Dequeue()));
            }

            var result = await IntroDbApi.SendTheIntroDbWithMappingFallbackAsync(Send,
                "https://api.theintrodb.org/v4/media?tvdb_id=1&mapping=dvd", null, null, null,
                CancellationToken.None);
            using (result.Response)
            {
                Assert.False(result.UsedFallback);
                Assert.Equal(1, calls);
                Assert.Equal(HttpStatusCode.BadRequest, result.Response.StatusCode);
            }
        }

        [Fact]
        public async Task SendTheIntroDbWithMappingFallback_StopsAfterSecond400()
        {
            var statuses = new Queue<HttpStatusCode>(new[] { HttpStatusCode.BadRequest, HttpStatusCode.BadRequest });
            var calls = 0;
            Task<HttpResponseMessage> Send(HttpRequestMessage request)
            {
                calls++;
                return Task.FromResult(new HttpResponseMessage(statuses.Dequeue()));
            }

            var result = await IntroDbApi.SendTheIntroDbWithMappingFallbackAsync(Send,
                "https://api.theintrodb.org/v4/media?tvdb_id=1&mapping=dvd",
                "https://api.theintrodb.org/v4/media?tvdb_id=1", null, null, CancellationToken.None);
            using (result.Response)
            {
                Assert.True(result.UsedFallback);
                Assert.Equal(2, calls);
                Assert.Equal(HttpStatusCode.BadRequest, result.Response.StatusCode);
            }
        }

        [Fact]
        public void TheIntroDbBaseUrl_IsV4()
        {
            Assert.EndsWith("/v4", IntroDbApi.TheIntroDbBaseUrl);
        }

        [Fact]
        public void PickLongestSegment_UsesEndOnlySegment()
        {
            var segments = new List<IntroDbApi.IntroDbSegment>
            {
                new IntroDbApi.IntroDbSegment { start_ms = 0, end_ms = 40000 },
                new IntroDbApi.IntroDbSegment { start_ms = null, end_ms = 90000 }
            };

            var picked = ChapterApi.PickLongestSegment(segments);

            Assert.NotNull(picked);
            Assert.Null(picked.start_ms);
            Assert.Equal(90000, picked.end_ms);
        }

        [Fact]
        public void PickLongestSegment_DropsSegmentsWithoutAnyBoundary()
        {
            var segments = new List<IntroDbApi.IntroDbSegment>
            {
                new IntroDbApi.IntroDbSegment()
            };

            Assert.Null(ChapterApi.PickLongestSegment(segments));
        }

        [Fact]
        public void GetIntroMarkerTicks_UsesRuntimeWhenEndMissing()
        {
            var segment = new IntroDbApi.IntroDbSegment { start_ms = 1000, end_ms = null };

            var (start, end) = ChapterApi.GetIntroMarkerTicks(segment, 1_000_000_000);

            Assert.Equal(10_000_000, start);
            Assert.Equal(1_000_000_000, end);
        }

        [Fact]
        public void GetIntroMarkerTicks_ClampsEndToRuntime()
        {
            var segment = new IntroDbApi.IntroDbSegment { start_ms = 0, end_ms = 60000 };

            var (_, end) = ChapterApi.GetIntroMarkerTicks(segment, 50_000_000);

            Assert.Equal(50_000_000, end);
        }

        [Fact]
        public void GetIntroMarkerTicks_MovieEndOnlyStartsAtZero()
        {
            var segment = new IntroDbApi.IntroDbSegment { start_ms = null, end_ms = 90000 };

            var (start, end) = ChapterApi.GetIntroMarkerTicks(segment, null);

            Assert.Equal(0, start);
            Assert.Equal(900_000_000, end);
        }
    }
}
