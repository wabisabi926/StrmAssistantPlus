using StrmAssistant.Properties;
using System;
using System.Net;
using System.Text.RegularExpressions;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 插件在线更新检查：固定更新源、版本解析与错误说明。
    /// 只做纯逻辑；网络请求与通知在 PluginUpdateTask 中。
    /// </summary>
    internal static class PluginUpdateService
    {
        public const string RepoOwner = "wabisabi926";
        public const string RepoName = "StrmAssistantPlus";
        public const string RepoWebUrl = "https://github.com/" + RepoOwner + "/" + RepoName;
        public const string LatestReleaseUrl =
            "https://api.github.com/repos/" + RepoOwner + "/" + RepoName + "/releases/latest";
        public const string LatestReleasePageUrl = RepoWebUrl + "/releases/latest";

        private const string ReleaseTagPathMarker = "/releases/tag/";

        internal static Version ParseVersion(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var text = value.Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase)) text = text.Substring(1);
            if (text.Split('.').Length < 3) return null;
            if (!Version.TryParse(text, out var version)) return null;

            return version.Revision >= 0
                ? version
                : new Version(version.Major, version.Minor, Math.Max(version.Build, 0), 0);
        }

        internal static bool IsNewer(Version current, Version latest) =>
            current != null && latest != null && latest > current;

        internal static bool IsSameMajor(Version current, Version latest) =>
            current != null && latest != null && current.Major == latest.Major;

        /// <summary>
        /// 从 releases/tag/&lt;tag&gt; 的最终 URL 解析版本标签；releases/latest 的 302 不占 API 额度。
        /// </summary>
        internal static bool TryParseTagFromReleaseUrl(string url, out string tag)
        {
            tag = null;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;

            var path = uri.AbsolutePath;
            var markerIndex = path.IndexOf(ReleaseTagPathMarker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0) return false;

            var candidate = Uri.UnescapeDataString(
                path.Substring(markerIndex + ReleaseTagPathMarker.Length).Trim('/'));
            if (string.IsNullOrWhiteSpace(candidate) || ParseVersion(candidate) == null) return false;

            tag = candidate;
            return true;
        }

        /// <summary>把 GitHub/网络失败翻译成可直接展示的说明。</summary>
        internal static string DescribeGitHubHttpError(HttpStatusCode? status)
        {
            switch (status)
            {
                case HttpStatusCode.Unauthorized:
                    return Resources.PluginUpdate_Error_Unauthorized;
                case HttpStatusCode.Forbidden:
                case HttpStatusCode.TooManyRequests:
                    return Resources.PluginUpdate_Error_ApiForbidden;
                case HttpStatusCode.NotFound:
                    return Resources.PluginUpdate_Error_ApiNotFound;
                case null:
                    return Resources.PluginUpdate_Error_Network;
                default:
                    return string.Format(Resources.PluginUpdate_Error_HttpStatus, (int)status.Value);
            }
        }
    }
}
