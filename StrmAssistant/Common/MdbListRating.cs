using System;
using System.Collections.Generic;
using System.Linq;

namespace StrmAssistant.Common
{
    /// <summary>MdbList /imdb/{type}/{id} 响应里的单条评分。</summary>
    public sealed class MdbListRatingData
    {
        public string source { get; set; }
        public double? value { get; set; }
        public double? score { get; set; }
        public int? votes { get; set; }
    }

    public sealed class MdbListRatingPayload
    {
        public List<MdbListRatingData> ratings { get; set; }
    }

    /// <summary>
    /// MdbList 评分的纯逻辑处理：来源别名归一、0–10 换算、按来源索引。
    /// 不依赖 Emby，方便单测。
    /// </summary>
    public static class MdbListRatingParser
    {
        /// <summary>把 MdbList 的来源别名统一成内部规范名。</summary>
        public static string CanonicalSource(string source)
        {
            var value = (source ?? string.Empty).Trim().ToLowerInvariant();

            switch (value)
            {
                case "tomatoes":
                case "rottentomatoes":
                case "rotten_tomatoes":
                case "tomatometerallcritics":
                    return "tomatoes";
                case "popcorn":
                case "popcornmeter":
                case "tomatometerallaudience":
                case "audience":
                    return "popcorn";
                case "metacriticuser":
                case "mcuser":
                    return "metacriticuser";
                case "myanimelist":
                case "mal":
                    return "myanimelist";
                default:
                    return value;
            }
        }

        /// <summary>
        /// 统一换算到 0–10。优先用 MdbList 的 <c>score</c>（0–100）；
        /// 缺失时按来源原始量纲换算。Kodi 会丢弃 0 和 &gt;10，所以这里也做 clamp。
        /// </summary>
        public static double? Normalize(MdbListRatingData rating)
        {
            if (rating == null) return null;

            double? normalized = null;

            if (rating.score.HasValue && rating.score.Value > 0)
            {
                normalized = rating.score.Value / 10.0;
            }
            else if (rating.value.HasValue)
            {
                normalized = ConvertValue(rating.value.Value, CanonicalSource(rating.source));
            }

            if (!normalized.HasValue) return null;

            var value = Math.Round(normalized.Value, 1);
            return value > 0 && value <= 10 ? value : (double?)null;
        }

        private static double? ConvertValue(double value, string source)
        {
            switch (source)
            {
                case "imdb":
                case "metacriticuser":
                    return value; // 0–10
                case "letterboxd":
                    return value * 2.0; // 0–5
                case "rogerebert":
                    return value * 2.5; // 0–4
                case "metacritic":
                case "trakt":
                case "tomatoes":
                case "popcorn":
                case "tmdb":
                    return value / 10.0; // 0–100
                default:
                    return null;
            }
        }

        /// <summary>按规范来源建索引；同一来源重复时优先保留有 value 的一条。</summary>
        public static IReadOnlyDictionary<string, MdbListRatingData> Index(
            IEnumerable<MdbListRatingData> ratings)
        {
            var result = new Dictionary<string, MdbListRatingData>(StringComparer.OrdinalIgnoreCase);

            foreach (var rating in ratings ?? Enumerable.Empty<MdbListRatingData>())
            {
                var source = CanonicalSource(rating?.source);
                if (string.IsNullOrEmpty(source)) continue;

                if (!result.TryGetValue(source, out var existing) ||
                    (!existing.value.HasValue && rating.value.HasValue))
                {
                    result[source] = rating;
                }
            }

            return result;
        }
    }
}
