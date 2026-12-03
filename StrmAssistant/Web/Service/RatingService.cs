using MediaBrowser.Controller.Api;
using MediaBrowser.Model.Entities;
using StrmAssistant.Common;
using StrmAssistant.Provider.Douban;
using StrmAssistant.Web.Api;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StrmAssistant.Web.Service
{
    /// <summary>
    /// 只读聚合评分：把 ProviderIds 里的多来源评分整理成稳定 JSON，
    /// 方便皮肤助手、第三方工具和脚本直接消费。
    /// </summary>
    public class RatingService : BaseApiService
    {
        public class ItemRatings
        {
            public string ItemId { get; set; }
            public string Name { get; set; }
            public string Imdb { get; set; }
            public string Tmdb { get; set; }
            public string Douban { get; set; }
            public double? CommunityRating { get; set; }
            public string CommunityRatingSource { get; set; }
            public Dictionary<string, double> Ratings { get; set; } = new Dictionary<string, double>();
        }

        public class RatingsResponse
        {
            public bool Enabled { get; set; }
            public List<ItemRatings> Ratings { get; set; } = new List<ItemRatings>();
        }

        public object Get(GetRatings request)
        {
            var response = new RatingsResponse();

            if (!Plugin.IsPluginEnabled) return response;

            response.Enabled = true;

            if (string.IsNullOrWhiteSpace(request?.Ids) && string.IsNullOrWhiteSpace(request?.Keys))
            {
                return response;
            }

            var user = GetUserForRequest(null, true);
            var ids = new List<long>();

            if (!string.IsNullOrWhiteSpace(request.Ids))
            {
                ids.AddRange(request.Ids
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => value.Trim())
                    .Where(value => long.TryParse(value, out _))
                    .Select(long.Parse));
            }

            // 外部键（IMDb / TMDb / 豆瓣）复用豆瓣索引定位条目，方便皮肤助手直接传 tt...
            if (!string.IsNullOrWhiteSpace(request.Keys) && Plugin.DoubanAssist != null)
            {
                var keys = request.Keys
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(value => value.Trim())
                    .Where(value => !string.IsNullOrEmpty(value))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(80);

                foreach (var mapped in Plugin.DoubanAssist.GetRatingsByKeys(keys, user))
                {
                    if (long.TryParse(mapped.ItemId, out var itemId)) ids.Add(itemId);
                }
            }

            foreach (var itemId in ids.Distinct().Take(80))
            {
                var item = Plugin.LibraryManager.GetItemById(itemId);
                if (item == null) continue;
                if (user != null && !item.IsVisible(user)) continue;

                var info = new ItemRatings
                {
                    ItemId = item.InternalId.ToString(CultureInfo.InvariantCulture),
                    Name = item.Name,
                    Imdb = item.GetProviderId(MetadataProviders.Imdb),
                    Tmdb = item.GetProviderId(MetadataProviders.Tmdb),
                    Douban = item.GetProviderId(DoubanConstants.ProviderId),
                    CommunityRating = item.CommunityRating,
                    CommunityRatingSource = item.GetProviderId(CommunityRatingService.SourceProviderId)
                };

                AddRating(info.Ratings, "douban", item.GetProviderId(DoubanConstants.RatingProviderId));
                AddRating(info.Ratings, "imdb", item.GetProviderId(CommunityRatingService.ImdbRatingProviderId));
                AddRating(info.Ratings, "tmdb", item.GetProviderId(CommunityRatingService.TmdbRatingProviderId));
                AddRating(info.Ratings, "metacritic",
                    item.GetProviderId(CommunityRatingService.MetacriticRatingProviderId));
                AddRating(info.Ratings, "metacriticuser",
                    item.GetProviderId(CommunityRatingService.MetacriticUserRatingProviderId));
                AddRating(info.Ratings, "tomatoes",
                    item.GetProviderId(CommunityRatingService.TomatoesRatingProviderId));
                AddRating(info.Ratings, "popcorn",
                    item.GetProviderId(CommunityRatingService.PopcornRatingProviderId));
                AddRating(info.Ratings, "trakt", item.GetProviderId(CommunityRatingService.TraktRatingProviderId));
                AddRating(info.Ratings, "letterboxd",
                    item.GetProviderId(CommunityRatingService.LetterboxdRatingProviderId));
                AddRating(info.Ratings, "rogerebert",
                    item.GetProviderId(CommunityRatingService.RogerEbertRatingProviderId));
                AddRating(info.Ratings, "myanimelist",
                    item.GetProviderId(CommunityRatingService.MyAnimeListRatingProviderId));

                // 兼容只开了「更新影评人评分」、没有写 TomatoesRating 的旧数据。
                if (!info.Ratings.ContainsKey("tomatoes") && item.CriticRating.HasValue)
                {
                    var critic = item.CriticRating.Value / 10.0;
                    if (critic > 0 && critic <= 10)
                    {
                        info.Ratings["tomatoes"] = Math.Round(critic, 1);
                    }
                }

                response.Ratings.Add(info);
            }

            return response;
        }

        private static void AddRating(IDictionary<string, double> ratings, string name, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;

            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return;
            if (value <= 0 || value > 10) return;

            ratings[name] = Math.Round(value, 1);
        }
    }
}
