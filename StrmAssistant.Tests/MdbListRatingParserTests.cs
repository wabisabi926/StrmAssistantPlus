using StrmAssistant.Common;
using Xunit;

namespace StrmAssistant.Tests
{
    public class MdbListRatingParserTests
    {
        [Theory]
        [InlineData("imdb", 9.3, 93.0, 9.3)]
        [InlineData("tomatoes", 89.0, 89.0, 8.9)]
        [InlineData("popcorn", 98.0, 98.0, 9.8)]
        [InlineData("letterboxd", 4.6, 92.0, 9.2)]
        [InlineData("metacritic", 82.0, null, 8.2)]
        [InlineData("rogerebert", 3.5, null, 8.8)]
        public void Normalize_UsesScoreOrKnownScale(string source, double value, double? score, double expected)
        {
            var rating = new MdbListRatingData { source = source, value = value, score = score };

            Assert.Equal(expected, MdbListRatingParser.Normalize(rating));
        }

        [Theory]
        [InlineData("imdb", 0, null)]
        [InlineData("imdb", 11, null)]
        [InlineData("unknown", 50, null)]
        public void Normalize_DropsOutOfRangeOrUnknownScale(string source, double value, double? expected)
        {
            var rating = new MdbListRatingData { source = source, value = value };

            Assert.Equal(expected, MdbListRatingParser.Normalize(rating));
        }

        [Theory]
        [InlineData("tomatometerallcritics", "tomatoes")]
        [InlineData("tomatometerallaudience", "popcorn")]
        [InlineData("mcuser", "metacriticuser")]
        [InlineData("mal", "myanimelist")]
        public void CanonicalSource_NormalizesAliases(string raw, string expected)
        {
            Assert.Equal(expected, MdbListRatingParser.CanonicalSource(raw));
        }

        [Fact]
        public void Index_KeepsOneValuePerCanonicalSource()
        {
            var ratings = new[]
            {
                new MdbListRatingData { source = "tomatoes", value = 89 },
                new MdbListRatingData { source = "tomatometerallcritics", value = 90 },
                new MdbListRatingData { source = "imdb", value = 9.3 }
            };

            var index = MdbListRatingParser.Index(ratings);

            Assert.Equal(2, index.Count);
            Assert.Equal(89, index["tomatoes"].value);
            Assert.Equal(9.3, index["imdb"].value);
        }
    }
}
