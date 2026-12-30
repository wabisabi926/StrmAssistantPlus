using System.Collections.Generic;
using System.IO;
using StrmAssistant.Mod;
using Xunit;

namespace StrmAssistant.Tests
{
    public class DeleteNotificationPolicyTests
    {
        [Fact]
        public void ShouldNotify_OnlyAfterSuccessfulRealDelete()
        {
            var state = new Dictionary<string, bool?> { ["movie.mkv"] = true };

            Assert.True(EnhanceNotificationSystem.ShouldNotifyDelete(null, state));
        }

        [Fact]
        public void ShouldNotNotify_WhenDeleteFailed()
        {
            var state = new Dictionary<string, bool?> { ["movie.mkv"] = true };

            Assert.False(EnhanceNotificationSystem.ShouldNotifyDelete(new IOException("failed"), state));
        }

        [Fact]
        public void ShouldNotNotify_WhenNoDeleteWasPrepared()
        {
            Assert.False(EnhanceNotificationSystem.ShouldNotifyDelete(null, null));
            Assert.False(EnhanceNotificationSystem.ShouldNotifyDelete(null,
                new Dictionary<string, bool?>()));
        }
    }
}
