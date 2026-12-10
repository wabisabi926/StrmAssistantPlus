using System;
using System.Collections.Generic;
using StrmAssistant.Common;
using Xunit;

namespace StrmAssistant.Tests
{
    /// <summary>
    /// 深删改为「GetDeletePaths 记录 + ItemRemoved 消费」后，队列本身是可脱离 Emby 单测的纯逻辑。
    /// 重点覆盖：正常取出、同条目覆盖、TTL 过期、空路径忽略。
    /// </summary>
    public class DeepDeleteQueueTests
    {
        private static Dictionary<string, bool?> Paths(params string[] values)
        {
            var map = new Dictionary<string, bool?>();
            foreach (var value in values) map[value] = true;
            return map;
        }

        [Fact]
        public void CaptureThenTake_ReturnsEntryOnce()
        {
            var queue = new DeepDeleteQueue();
            var paths = Paths(@"D:\media\movie.iso");

            Assert.True(queue.Capture(1001, paths));
            Assert.Equal(1, queue.Count);

            Assert.True(queue.TryTake(1001, out var entry));
            Assert.Equal(1001, entry.ItemId);
            Assert.Equal(@"D:\media\movie.iso", Assert.Single(entry.LocalMountPaths()));
            Assert.Equal(0, queue.Count);

            Assert.False(queue.TryTake(1001, out _));
        }

        [Fact]
        public void Capture_IgnoresEmptyInput()
        {
            var queue = new DeepDeleteQueue();

            Assert.False(queue.Capture(0, Paths("a")));
            Assert.False(queue.Capture(7, null));
            Assert.False(queue.Capture(7, new Dictionary<string, bool?>()));
            Assert.Equal(0, queue.Count);
        }

        [Fact]
        public void LocalMountPaths_KeepsOnlyLocalTargets()
        {
            var queue = new DeepDeleteQueue();
            queue.Capture(11, new Dictionary<string, bool?>
            {
                [@"D:\local\a.mkv"] = true,
                ["https://example.com/b.mkv"] = null,
                [@"D:\remote\c.mkv"] = false
            });

            Assert.True(queue.TryTake(11, out var entry));
            Assert.Equal(@"D:\local\a.mkv", Assert.Single(entry.LocalMountPaths()));
            Assert.Equal(3, entry.MountPaths.Count);
        }

        [Fact]
        public void Capture_SameItemOverwritesPreviousEntry()
        {
            var queue = new DeepDeleteQueue();

            queue.Capture(42, Paths("first"));
            queue.Capture(42, Paths("second"));

            Assert.Equal(1, queue.Count);
            Assert.True(queue.TryTake(42, out var entry));
            Assert.Equal("second", Assert.Single(entry.LocalMountPaths()));
        }

        [Fact]
        public void Expire_DropsEntriesOlderThanTtl()
        {
            var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            var queue = new DeepDeleteQueue(TimeSpan.FromMinutes(5), () => now);

            queue.Capture(1, Paths("old"));
            now = now.AddMinutes(2);
            queue.Capture(2, Paths("fresh"));

            now = now.AddMinutes(4); // 条目 1 已 6 分钟，条目 2 才 4 分钟

            Assert.Equal(1, queue.Expire());
            Assert.Equal(1, queue.Count);
            Assert.False(queue.TryTake(1, out _));
            Assert.True(queue.TryTake(2, out _));
        }

        [Fact]
        public void Capture_ExpiresStaleEntriesBeforeAdding()
        {
            var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            var queue = new DeepDeleteQueue(TimeSpan.FromMinutes(5), () => now);

            queue.Capture(1, Paths("stale"));
            now = now.AddMinutes(30);
            queue.Capture(2, Paths("fresh"));

            Assert.Equal(1, queue.Count);
            Assert.False(queue.TryTake(1, out _));
        }

        [Fact]
        public void Payload_RoundTripsForNotificationConsumers()
        {
            var queue = new DeepDeleteQueue();
            var payload = new object();

            queue.Capture(5, Paths("x"), payload);

            Assert.True(queue.TryTake(5, out var entry));
            Assert.Same(payload, entry.Payload);
        }

        [Fact]
        public void Clear_RemovesEverything()
        {
            var queue = new DeepDeleteQueue();
            queue.Capture(1, Paths("a"));
            queue.Capture(2, Paths("b"));

            queue.Clear();

            Assert.Equal(0, queue.Count);
        }
    }
}
