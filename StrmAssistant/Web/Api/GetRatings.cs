using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Services;

namespace StrmAssistant.Web.Api
{
    /// <summary>
    /// 只读聚合评分接口：按 Emby ItemId 返回 ProviderIds 中的多来源评分，
    /// 供 Kodi 皮肤助手、第三方工具或自定义脚本读取，不需要逐个解析 ProviderIds。
    /// </summary>
    [Route("/StrmAssistant/Ratings", "GET", IsHidden = true)]
    [Authenticated]
    public class GetRatings
    {
        [ApiMember(Name = "Ids", Description = "Comma separated Emby item ids", IsRequired = false,
            DataType = "string", ParameterType = "query")]
        public string Ids { get; set; }

        [ApiMember(Name = "Keys", Description = "Comma separated keys: tt... (IMDb), tmdb:123, douban:123",
            IsRequired = false, DataType = "string", ParameterType = "query")]
        public string Keys { get; set; }
    }
}
