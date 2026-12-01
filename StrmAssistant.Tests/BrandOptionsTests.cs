using StrmAssistant.Options;
using System;
using System.Globalization;
using Xunit;

namespace StrmAssistant.Tests
{
    public class BrandOptionsTests
    {
        // 基线版本直接引用常量，升级 Emby 适配版本时只需改 Plugin.AdvertisedEmbyVersion。
        private const string Baseline = StrmAssistant.Plugin.AdvertisedEmbyVersion;

        [Theory]
        [InlineData("zh-CN", "插件版本：v{0}；Emby 适配基线：" + Baseline)]
        [InlineData("zh-Hant", "外掛版本：v{0}；Emby 適配基準：" + Baseline)]
        [InlineData("en-US", "Plugin: v{0}; Emby compatibility baseline: " + Baseline)]
        public void BrandLine_UsesLocalizedProfessionalFormat(string cultureName, string template)
        {
            var original = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo.CurrentUICulture = new CultureInfo(cultureName);
                var text = new BrandOptions().PluginVersion.Text;

                Assert.Equal(string.Format(template, AboutOptions.GetVersion()), text);
                Assert.DoesNotContain("💎", text);
                Assert.DoesNotContain("｜", text);
                Assert.DoesNotContain(" | ", text);
                Assert.DoesNotContain("+", text);
            }
            finally
            {
                CultureInfo.CurrentUICulture = original;
            }
        }

        [Fact]
        public void DisplayVersion_KeepsFourSegments()
        {
            // 4.0.1.0 曾因旧版「砍结尾 .0」逻辑被显示成 4.0.1，
            // 与 tag/CHANGELOG/Release 名称不一致（见 issue 截图）。
            var version = AboutOptions.GetVersion();

            Assert.Equal(4, version.Split('.').Length);
            Assert.DoesNotContain(" ", version);
        }

        [Fact]
        public void BrandLine_VersionMatchesAssemblyFourSegments()
        {
            var text = new BrandOptions().PluginVersion.Text;
            var version = AboutOptions.GetVersion();

            Assert.Contains("v" + version, text);
        }
    }
}
