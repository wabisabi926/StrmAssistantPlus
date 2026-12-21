using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using StrmAssistant.Core;
using StrmAssistant.Mod;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    public class ChineseSearchCompatibilityTests
    {
        [Theory]
        [InlineData("\"多段300\"*", "多段300")]
        [InlineData("^\"死侍與金剛狼\"*$", "死侍與金剛狼")]
        [InlineData("\"deadpool\" \"wolverine\"*", "deadpool wolverine")]
        [InlineData("duoduan", "duoduan")]
        [InlineData(null, null)]
        public void StripFtsExpressionWrappers_RemovesOnlyFtsSyntax(string input, string expected)
        {
            Assert.Equal(expected, EnhanceChineseSearch.StripFtsExpressionWrappers(input));
        }

        [Theory]
        [InlineData("tmdb=550", "tmdb", "550")]
        [InlineData("tmdbid=550", "tmdb", "550")]
        [InlineData("tvdbid=12345", "tvdb", "12345")]
        [InlineData("tt0137523", "imdb", "tt0137523")]
        public void ProviderIdQuery_RewritesRecognizedPrefixes(string input, string provider, string expectedId)
        {
            var query = new InternalItemsQuery { SearchTerm = input };

            var changed = ProviderIdQueryRewriter.TryApply(query, false);

            Assert.True(changed);
            Assert.Null(query.SearchTerm);
            var filter = Assert.Single(query.AnyProviderIdEquals);
            Assert.Equal(provider, filter.Key);
            Assert.Equal(expectedId, filter.Value);
        }

        [Fact]
        public void ProviderIdQuery_DigitsFollowOption()
        {
            var enabled = new InternalItemsQuery { SearchTerm = "550" };
            var disabled = new InternalItemsQuery { SearchTerm = "550" };

            Assert.True(ProviderIdQueryRewriter.TryApply(enabled, true));
            Assert.False(ProviderIdQueryRewriter.TryApply(disabled, false));

            Assert.Equal("tmdb", Assert.Single(enabled.AnyProviderIdEquals).Key);
            Assert.Equal("550", Assert.Single(enabled.AnyProviderIdEquals).Value);
            Assert.Null(enabled.SearchTerm);
            Assert.Equal("550", disabled.SearchTerm);
            Assert.Empty(disabled.AnyProviderIdEquals);
        }

        [Fact]
        public void ProviderIdQuery_PreservesExistingFiltersAndPersonQueries()
        {
            var existing = new InternalItemsQuery
            {
                SearchTerm = "tmdb=550",
                AnyProviderIdEquals = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("tvdb", "123")
                }
            };
            var person = new InternalItemsQuery { SearchTerm = "550", PersonTypes = new[] { PersonType.Actor } };

            Assert.False(ProviderIdQueryRewriter.TryApply(existing, true));
            Assert.False(ProviderIdQueryRewriter.TryApply(person, true));
            Assert.Equal("tmdb=550", existing.SearchTerm);
            Assert.Equal("tvdb", Assert.Single(existing.AnyProviderIdEquals).Key);
            Assert.Equal("550", person.SearchTerm);
        }

        [Fact]
        public void ProviderIdQuery_SupportsNameStartsWithWithoutChangingNormalText()
        {
            var idQuery = new InternalItemsQuery { NameStartsWith = "tvdb=123" };
            var textQuery = new InternalItemsQuery { NameStartsWith = "1917年" };

            Assert.True(ProviderIdQueryRewriter.TryApply(idQuery, false));
            Assert.False(ProviderIdQueryRewriter.TryApply(textQuery, true));
            Assert.Null(idQuery.NameStartsWith);
            Assert.Equal("tvdb", Assert.Single(idQuery.AnyProviderIdEquals).Key);
            Assert.Equal("1917年", textQuery.NameStartsWith);
        }

        [Fact]
        public void ProviderIdQuery_411UsesCacheEntryPoint()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Mod/EnhanceChineseSearch.cs"));

            Assert.Contains("prefix: nameof(CacheIdsFromTextParamsPrefix411)", source);
            Assert.DoesNotContain("GetJoinCommandTextPrefix411", source);
        }

        [Fact]
        public void ResolveJoinCommandText_Covers411027SevenParameterVariant()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Mod/EnhanceChineseSearch.cs"));

            // 4.11.0.27 把 GetJoinCommandText 从 5 参改成 7 参（追加两个 bool）。
            // 变体必须覆盖 7 参，否则模块降级 NotSupported、simple 分词器不注册，搜索全部 500。
            Assert.Contains("typeof(string), typeof(bool), typeof(bool), typeof(bool)", source);

            // 4.11 一律用位置参数 postfix（__0/__1/__result），与参数个数无关。
            Assert.Contains("? nameof(GetJoinCommandTextPostfix411)", source);
        }

        [Fact]
        public void ResolveByNameOrSignature_FindsTwoArgumentCreateSearchTerm()
        {
            var target = EmbyTargetResolver.ResolveByNameOrSignature(
                typeof(ChineseSearchCompatibilityTests),
                nameof(CreateSearchTerm),
                new[] { typeof(string), typeof(bool) },
                typeof(string),
                true);

            Assert.True(target.IsFound);
            Assert.Equal(2, target.Method.GetParameters().Length);
        }

        [Fact]
        public void SimplifiedSweepFailure_IsReportedAsAlternativeAndRecoversOnSuccess()
        {
            var tracker = new PatchTracker(typeof(EnhanceChineseSearch), PatchApproach.Harmony);
            try
            {
                EnhanceChineseSearch.SetSimplifiedSweepStatus(tracker, false);

                Assert.Equal(PatchStatus.AlternativeActive, tracker.Status);
                Assert.Equal(EnhanceChineseSearch.SimplifiedSweepDegradedReason, tracker.AlternativeReason);
                Assert.True(tracker.IsHealthy);

                EnhanceChineseSearch.SetSimplifiedSweepStatus(tracker, true);

                Assert.Equal(PatchStatus.Applied, tracker.Status);
                Assert.Null(tracker.AlternativeReason);
            }
            finally
            {
                PatchManager.PatchTrackerList.Remove(tracker);
            }
        }

        [Fact]
        public void SimplifiedSweepSuccess_DoesNotClearOtherAlternativeReason()
        {
            var tracker = new PatchTracker(typeof(EnhanceChineseSearch), PatchApproach.Harmony);
            try
            {
                tracker.MarkAlternativeActive("another active alternative");
                EnhanceChineseSearch.SetSimplifiedSweepStatus(tracker, true);

                Assert.Equal(PatchStatus.AlternativeActive, tracker.Status);
                Assert.Equal("another active alternative", tracker.AlternativeReason);
            }
            finally
            {
                PatchManager.PatchTrackerList.Remove(tracker);
            }
        }

        private static string CreateSearchTerm(string searchTerm, bool matchAnyWord) => searchTerm;
    }
}
