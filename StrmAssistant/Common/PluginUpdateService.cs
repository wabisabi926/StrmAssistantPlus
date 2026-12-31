using StrmAssistant.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace StrmAssistant.Common
{
    internal sealed class PluginReleaseAsset
    {
        public string Name { get; set; }
        public string DownloadUrl { get; set; }
        public string Digest { get; set; }
        public long? Size { get; set; }
    }

    internal sealed class PluginReleaseInfo
    {
        public string TagName { get; set; }
        public List<PluginReleaseAsset> Assets { get; set; } = new List<PluginReleaseAsset>();
        /// <summary>API 限流时回退到 releases 页面：只有版本号，没有资产校验信息。</summary>
        public bool FromPageFallback { get; set; }
    }

    /// <summary>
    /// 插件在线更新：固定更新源、版本/资产匹配、下载校验与最低 Emby 版本读取。
    /// 只做纯逻辑；网络下载与文件替换在 PluginUpdateTask 中。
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
        private const string PluginTypeNamespace = "StrmAssistant";
        private const string PluginTypeName = "Plugin";
        private const string MinEmbyVersionFieldName = "MinRequiredEmbyVersion";

        private static readonly Regex AssetPattern = new Regex(
            @"^StrmAssistantPlus_v(?<version>\d+(?:\.\d+){1,3})\.dll$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
        /// 只接受本仓库版本化命名的正式资产（StrmAssistantPlus_v&lt;版本&gt;.dll），
        /// 避免误取其它插件（如 Lite）或无关文件。
        /// </summary>
        internal static PluginReleaseAsset SelectAsset(IEnumerable<PluginReleaseAsset> assets, Version version)
        {
            if (assets == null || version == null) return null;

            return assets.FirstOrDefault(asset =>
            {
                if (asset == null || string.IsNullOrWhiteSpace(asset.DownloadUrl)) return false;

                var match = AssetPattern.Match(asset.Name ?? string.Empty);
                if (!match.Success) return false;

                var assetVersion = ParseVersion(match.Groups["version"].Value);
                return assetVersion != null && assetVersion == version &&
                       Uri.IsWellFormedUriString(asset.DownloadUrl, UriKind.Absolute);
            });
        }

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

        internal static string BuildReleaseAssetUrl(string tag, Version version)
        {
            if (string.IsNullOrWhiteSpace(tag) || version == null) return null;

            return RepoWebUrl + "/releases/download/" + Uri.EscapeDataString(tag) +
                   "/StrmAssistantPlus_v" + version + ".dll";
        }

        /// <summary>把 GitHub/网络失败翻译成可直接展示的说明；403 区分检查与下载两个阶段。</summary>
        internal static string DescribeGitHubHttpError(HttpStatusCode? status) =>
            DescribeGitHubHttpError(status, false);

        internal static string DescribeGitHubHttpError(HttpStatusCode? status, bool downloading)
        {
            switch (status)
            {
                case HttpStatusCode.Unauthorized:
                    return Resources.PluginUpdate_Error_Unauthorized;
                case HttpStatusCode.Forbidden:
                case HttpStatusCode.TooManyRequests:
                    return downloading
                        ? Resources.PluginUpdate_Error_DownloadForbidden
                        : Resources.PluginUpdate_Error_ApiForbidden;
                case HttpStatusCode.NotFound:
                    return downloading
                        ? Resources.PluginUpdate_Error_DownloadNotFound
                        : Resources.PluginUpdate_Error_ApiNotFound;
                case null:
                    return Resources.PluginUpdate_Error_Network;
                default:
                    return string.Format(Resources.PluginUpdate_Error_HttpStatus, (int)status.Value);
            }
        }

        internal static string ComputeSha256(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
        }

        internal static string RequireSha256Digest(PluginReleaseAsset asset)
        {
            var expected = asset == null ? null : GetDigestHex(asset.Digest);
            if (string.IsNullOrEmpty(expected))
            {
                throw new InvalidOperationException(Resources.PluginUpdate_Error_MissingDigest);
            }

            return expected;
        }

        internal static string GetDigestHex(string digest)
        {
            if (string.IsNullOrWhiteSpace(digest)) return null;

            var text = digest.Trim();
            var separator = text.IndexOf(':');
            if (separator >= 0)
            {
                var algorithm = text.Substring(0, separator);
                if (!string.Equals(algorithm, "sha256", StringComparison.OrdinalIgnoreCase)) return null;
                text = text.Substring(separator + 1);
            }

            return Regex.IsMatch(text, "^[0-9a-fA-F]{64}$") ? text.ToLowerInvariant() : null;
        }

        /// <summary>读取磁盘上 DLL 的程序集版本；文件不存在或不是托管程序集时返回 null。</summary>
        internal static Version ReadAssemblyVersion(string dllPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dllPath) || !File.Exists(dllPath)) return null;
                return AssemblyName.GetAssemblyName(dllPath).Version;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 只读元数据方式读取目标 DLL 中 Plugin.MinRequiredEmbyVersion 常量，
        /// 不加载程序集、不执行任何代码（依赖 Emby 类型无法在插件外加载）。
        /// </summary>
        internal static bool TryReadMinEmbyVersion(string dllPath, out Version minVersion)
        {
            minVersion = null;

            try
            {
                if (string.IsNullOrWhiteSpace(dllPath) || !File.Exists(dllPath)) return false;

                using var stream = File.OpenRead(dllPath);
                using var peReader = new PEReader(stream);
                if (!peReader.HasMetadata) return false;

                var reader = peReader.GetMetadataReader();
                foreach (var typeHandle in reader.TypeDefinitions)
                {
                    var type = reader.GetTypeDefinition(typeHandle);
                    if (!string.Equals(reader.GetString(type.Namespace), PluginTypeNamespace, StringComparison.Ordinal) ||
                        !string.Equals(reader.GetString(type.Name), PluginTypeName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    foreach (var fieldHandle in type.GetFields())
                    {
                        var field = reader.GetFieldDefinition(fieldHandle);
                        if (!string.Equals(reader.GetString(field.Name), MinEmbyVersionFieldName,
                                StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var constantHandle = field.GetDefaultValue();
                        if (constantHandle.IsNil) continue;

                        var constant = reader.GetConstant(constantHandle);
                        if (constant.TypeCode != ConstantTypeCode.String) continue;

                        var blob = reader.GetBlobReader(constant.Value);
                        var text = blob.ReadUTF16(blob.Length);
                        minVersion = ParseVersion(text);
                        return minVersion != null;
                    }
                }
            }
            catch
            {
                // 读取失败按“无法确认兼容性”处理，由调用方降级为只通知
            }

            return false;
        }
    }
}
