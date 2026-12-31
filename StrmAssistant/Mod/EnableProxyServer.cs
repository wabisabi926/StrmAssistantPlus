using HarmonyLib;
using StrmAssistant.Common;
using System.Net;
using System.Net.Http;
using System.Reflection;
using static StrmAssistant.Mod.PatchManager;

namespace StrmAssistant.Mod
{
    public class EnableProxyServer : PatchBase<EnableProxyServer>
    {
        private static MethodInfo _createHttpClientHandler;

        public EnableProxyServer()
        {
            Initialize();

            if (Plugin.Instance.NetworkProxyStore.GetOptions().Network.EnableProxyServer)
            {
                Patch();
            }
        }

        protected override void OnInitialize()
        {
            var embyServerImplementationsAssembly = Assembly.Load("Emby.Server.Implementations");
            var applicationHost =
                embyServerImplementationsAssembly.GetType("Emby.Server.Implementations.ApplicationHost");
            _createHttpClientHandler = applicationHost.GetMethod("CreateHttpClientHandler",
                BindingFlags.NonPublic | BindingFlags.Instance);
        }

        protected override void Prepare(bool apply)
        {
            PatchUnpatch(PatchTracker, apply, _createHttpClientHandler,
                postfix: nameof(CreateHttpClientHandlerPostfix));
        }

        [HarmonyPostfix]
        private static void CreateHttpClientHandlerPostfix(ref HttpMessageHandler __result)
        {
            var options = Plugin.Instance.NetworkProxyStore.GetOptions().Network;
            var ignoreCertificateValidation = options.IgnoreCertificateValidation;
            var settings = ScrapeProxy.FromOptions(options);
            if (settings == null) return;

            var proxy = new SelectiveWebProxy(settings);

            if (__result is HttpClientHandler httpClientHandler)
            {
                httpClientHandler.Proxy = proxy;
                httpClientHandler.UseProxy = true;
                if (ignoreCertificateValidation)
                {
                    httpClientHandler.ServerCertificateCustomValidationCallback =
                        (httpRequestMessage, cert, chain, sslErrors) => true;
                }
            }
            else if (__result is SocketsHttpHandler socketsHttpHandler)
            {
                socketsHttpHandler.Proxy = proxy;
                socketsHttpHandler.UseProxy = true;
                if (ignoreCertificateValidation)
                {
                    socketsHttpHandler.SslOptions.RemoteCertificateValidationCallback =
                        (sender, cert, chain, sslErrors) => true;
                }
            }
        }
    }
}
