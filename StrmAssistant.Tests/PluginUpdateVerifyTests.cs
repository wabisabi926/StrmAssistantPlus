using System;
using System.IO;
using StrmAssistant.Common;
using StrmAssistant.ScheduledTask;
using Xunit;

namespace StrmAssistant.Tests
{
    /// <summary>
    /// 替换前的下载校验：大小 / SHA-256 / 程序集名 / 版本号，任一不符都必须拒绝。
    /// </summary>
    public class PluginUpdateVerifyTests : IDisposable
    {
        private readonly string _dir;
        private readonly string _temp;
        private readonly Version _version;
        private readonly long _size;
        private readonly string _sha;

        public PluginUpdateVerifyTests()
        {
            _dir = Path.Combine(Path.GetTempPath(), "strm-verify-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _temp = Path.Combine(_dir, "download.tmp");
            File.Copy(typeof(Plugin).Assembly.Location, _temp);
            _version = PluginUpdateService.ReadAssemblyVersion(_temp);
            _size = new FileInfo(_temp).Length;
            _sha = PluginUpdateService.ComputeSha256(_temp);
        }

        private PluginReleaseAsset ValidAsset() => new PluginReleaseAsset
        {
            Name = "StrmAssistantPlus_v" + _version + ".dll",
            DownloadUrl = "https://github.com/wabisabi926/StrmAssistantPlus/releases/download/v" + _version + "/x.dll",
            Digest = "sha256:" + _sha,
            Size = _size
        };

        [Fact]
        public void Verify_AcceptsMatchingAsset()
        {
            var ex = Record.Exception(() => PluginUpdateTask.VerifyDownload(
                ValidAsset(), _temp, new Version(0, 0, 0, 1), _version, "StrmAssistant"));

            Assert.Null(ex);
        }

        [Fact]
        public void Verify_RejectsMissingDigest()
        {
            var asset = ValidAsset();
            asset.Digest = null;

            Assert.Throws<InvalidOperationException>(() =>
                PluginUpdateTask.VerifyDownload(asset, _temp, new Version(0, 0, 0, 1), _version, "StrmAssistant"));
        }

        [Fact]
        public void Verify_RejectsSizeMismatch()
        {
            var asset = ValidAsset();
            asset.Size = _size + 1;

            Assert.Throws<InvalidOperationException>(() =>
                PluginUpdateTask.VerifyDownload(asset, _temp, new Version(0, 0, 0, 1), _version, "StrmAssistant"));
        }

        [Fact]
        public void Verify_RejectsDigestMismatch()
        {
            var asset = ValidAsset();
            asset.Digest = "sha256:" + new string('0', 64);

            Assert.Throws<InvalidOperationException>(() =>
                PluginUpdateTask.VerifyDownload(asset, _temp, new Version(0, 0, 0, 1), _version, "StrmAssistant"));
        }

        [Fact]
        public void Verify_RejectsWrongAssemblyName()
        {
            Assert.Throws<InvalidOperationException>(() =>
                PluginUpdateTask.VerifyDownload(ValidAsset(), _temp, new Version(0, 0, 0, 1), _version, "OtherPlugin"));
        }

        [Fact]
        public void Verify_RejectsVersionMismatch()
        {
            var wrongLatest = new Version(_version.Major, _version.Minor, _version.Build + 1, 0);

            Assert.Throws<InvalidOperationException>(() =>
                PluginUpdateTask.VerifyDownload(ValidAsset(), _temp, new Version(0, 0, 0, 1), wrongLatest,
                    "StrmAssistant"));
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
            }
            catch
            {
                // 临时目录清理失败不影响测试
            }
        }
    }
}
