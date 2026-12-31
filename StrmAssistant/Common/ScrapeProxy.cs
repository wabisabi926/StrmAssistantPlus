using Emby.Web.GenericEdit.Elements;
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 插件「网络代理」设置的共享解析：Emby IHttpClient（EnableProxyServer 补丁）与
    /// IntroDbApi 自建 HttpClient / curl 子进程共用同一套路由判断（Global / ScrapeOnly + 白名单后缀）。
    /// </summary>
    internal static class ScrapeProxy
    {
        internal sealed class ProxySettings
        {
            public Uri ProxyUri { get; set; }
            public string Schema { get; set; }
            public string Host { get; set; }
            public int Port { get; set; }
            public string Username { get; set; }
            public string Password { get; set; }
            public NetworkOptions.ProxyRoutingMode Mode { get; set; }
            public string[] Whitelist { get; set; }

            public bool HasCredentials =>
                !string.IsNullOrEmpty(Username) && !string.IsNullOrEmpty(Password);

            /// <summary>curl 用的代理地址（不含凭据，凭据单独走 proxy-user）。</summary>
            public string CurlProxyUrl
            {
                get
                {
                    var host = Host ?? string.Empty;
                    if (host.Contains(":") && !host.StartsWith("[", StringComparison.Ordinal)) host = "[" + host + "]";
                    return $"{Schema}://{host}:{Port}";
                }
            }

            public string CurlProxyUser => HasCredentials ? Username + ":" + Password : null;
        }

        private static readonly string[] BypassHosts =
        {
            "localhost", "127.", "10.", "192.168.", "[::1]"
        };

        /// <summary>读取当前生效的插件代理设置；未启用/未通过探测/地址非法时返回 null。</summary>
        internal static ProxySettings GetSettings()
        {
            try
            {
                var options = Plugin.Instance?.NetworkProxyStore?.GetOptions()?.Network;
                return FromOptions(options);
            }
            catch
            {
                return null;
            }
        }

        internal static ProxySettings FromOptions(NetworkOptions options)
        {
            if (options == null || !options.EnableProxyServer) return null;
            if (options.ProxyServerStatus == null || options.ProxyServerStatus.Status != ItemStatus.Succeeded)
            {
                return null;
            }

            if (!Uri.TryCreate(options.ProxyServerUrl, UriKind.Absolute, out var proxyUri)) return null;
            if (!CommonUtility.TryParseProxyUrl(options.ProxyServerUrl, out var schema, out var host, out var port,
                    out var username, out var password)) return null;

            return new ProxySettings
            {
                ProxyUri = proxyUri,
                Schema = schema,
                Host = host,
                Port = port,
                Username = username,
                Password = password,
                Mode = options.ProxyMode,
                Whitelist = ParseWhitelist(options.ScrapeProxyWhitelist)
            };
        }

        /// <summary>
        /// 解析白名单后缀：去空白、小写、去掉前导 "*." / "."。
        /// 历史默认值（仅 TMDb/TVDB）自动升级为当前默认（含 IntroDB / TheOtherDB 等）。
        /// </summary>
        internal static string[] ParseWhitelist(string raw)
        {
            var value = (raw ?? string.Empty).Trim();
            if (value.Equals(NetworkOptions.LegacyDefaultScrapeProxyWhitelist, StringComparison.OrdinalIgnoreCase))
            {
                value = NetworkOptions.DefaultScrapeProxyWhitelist;
            }

            return value
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeSuffix)
                .Where(h => h.Length > 0)
                .ToArray();
        }

        private static string NormalizeSuffix(string entry)
        {
            var value = (entry ?? string.Empty).Trim().ToLowerInvariant();
            if (value.StartsWith("*.", StringComparison.Ordinal)) value = value.Substring(2);
            return value.TrimStart('.');
        }

        internal static bool ShouldProxy(ProxySettings settings, string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri) && ShouldProxy(settings, uri);
        }

        internal static bool ShouldProxy(ProxySettings settings, Uri destination)
        {
            if (settings == null || destination == null) return false;
            if (destination.IsLoopback) return false;

            var host = destination.Host.ToLowerInvariant();

            foreach (var bypass in BypassHosts)
            {
                if (host.StartsWith(bypass, StringComparison.Ordinal)) return false;
            }

            // 私网 IPv4 文本段（10.x/172.16-31.x/192.168.x）
            if (IPAddress.TryParse(host, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                var parts = host.Split('.');
                if (parts[0] == "10" || parts[0] == "192" && parts[1] == "168" ||
                    parts[0] == "172" && int.TryParse(parts[1], out var second) &&
                    second >= 16 && second <= 31)
                {
                    return false;
                }
            }

            if (settings.Mode == NetworkOptions.ProxyRoutingMode.Global) return true;

            var whitelist = settings.Whitelist ?? Array.Empty<string>();
            foreach (var suffix in whitelist)
            {
                if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal)) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// 按 ScrapeProxy 快照判断是否走代理的 IWebProxy（供 Emby CreateHttpClientHandler 补丁使用）。
    /// </summary>
    internal sealed class SelectiveWebProxy : IWebProxy
    {
        private readonly ScrapeProxy.ProxySettings _settings;

        public SelectiveWebProxy(ScrapeProxy.ProxySettings settings)
        {
            _settings = settings;
            Credentials = settings != null && settings.HasCredentials
                ? new NetworkCredential(settings.Username, settings.Password)
                : null;
        }

        public ICredentials Credentials { get; set; }

        public Uri GetProxy(Uri destination) =>
            ScrapeProxy.ShouldProxy(_settings, destination) ? _settings.ProxyUri : destination;

        public bool IsBypassed(Uri host) => !ScrapeProxy.ShouldProxy(_settings, host);
    }
}
