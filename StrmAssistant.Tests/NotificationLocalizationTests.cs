using StrmAssistant.Common;
using StrmAssistant.Options;
using StrmAssistant.Provider.Douban;
using System;
using System.Collections.Generic;
using System.Globalization;
using Xunit;

namespace StrmAssistant.Tests
{
    public class NotificationLocalizationTests
    {
        [Fact]
        public void EpisodeSummary_GroupsSeasonsAndCompressesRanges()
        {
            var episodes = new List<(int? Season, int? Episode)>
            {
                (1, 9), (1, 2), (1, 1), (1, 3), (2, 2), (1, 8), (1, 5), (1, 2)
            };

            var summary = NotificationApi.BuildEpisodeSummary(episodes, "12345");

            Assert.Equal("S01 E01-E03, E05, E08-E09 / S02 E02" + Environment.NewLine +
                         Environment.NewLine + "TmdbId: 12345", summary);
        }

        [Fact]
        public void EpisodeSummary_EmptyInputReturnsEmpty()
        {
            Assert.Equal(string.Empty, NotificationApi.BuildEpisodeSummary(null, null));
            Assert.Equal(string.Empty, NotificationApi.BuildEpisodeSummary(
                new[] { ((int?)null, (int?)1) }, null));
        }

        [Fact]
        public void CommunityRatingSummary_IsLocalized()
        {
            var original = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = new CultureInfo("zh-CN");
                var report = new CommunityRatingUnifyReport
                {
                    Applied = true,
                    Source = CommunityRatingSourceOption.Tmdb,
                    Total = 10,
                    Updated = 2,
                    Same = 7,
                    Failed = 1
                };

                var text = report.BuildUserSummary();

                Assert.Contains("社区评分", text);
                Assert.Contains("10", text);
                Assert.Contains("TMDB", text, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                CultureInfo.CurrentUICulture = original;
            }
        }

        [Fact]
        public void DoubanSummary_IsLocalized()
        {
            var original = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = new CultureInfo("zh-CN");
                var report = new DoubanUnifyReport
                {
                    Total = 10,
                    Updated = 2,
                    Same = 7,
                    Failed = 1
                };

                var text = report.BuildUserSummary();

                Assert.Contains("豆瓣评分", text);
                Assert.Contains("10", text);
            }
            finally
            {
                CultureInfo.CurrentUICulture = original;
            }
        }
    }
}
