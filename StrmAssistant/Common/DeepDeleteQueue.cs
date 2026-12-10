using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 一次删除流程中暂存的深删上下文。
    /// </summary>
    public sealed class PendingDeepDelete
    {
        public PendingDeepDelete(long itemId, Dictionary<string, bool?> mountPaths, object payload,
            DateTime capturedAtUtc)
        {
            ItemId = itemId;
            MountPaths = mountPaths ?? new Dictionary<string, bool?>();
            Payload = payload;
            CapturedAtUtc = capturedAtUtc;
        }

        public long ItemId { get; }

        /// <summary>路径 → 是否本机可删（true 才由深删负责删除）。</summary>
        public Dictionary<string, bool?> MountPaths { get; }

        /// <summary>调用方自定义负载，例如触发删除的用户。</summary>
        public object Payload { get; }

        public DateTime CapturedAtUtc { get; }

        public HashSet<string> LocalMountPaths() =>
            new HashSet<string>(MountPaths.Where(kv => kv.Value is true).Select(kv => kv.Key));
    }

    /// <summary>
    /// 删除流程的中间状态：在 <c>BaseItem.GetDeletePaths</c> 时记录，在
    /// <c>ILibraryManager.ItemRemoved</c> 时取走。
    ///
    /// 之所以不用 <c>LibraryManager.DeleteItem</c> 的 Prefix/Finalizer：Emby 4.11.0.24 起
    /// 该类的私有成员名被混淆成不可见 Unicode 字符，MonoMod 拷 IL 时按名字解析成员失败
    /// （Unexpected null），整个类都无法 Harmony 补丁。
    ///
    /// 删除中途抛异常时 ItemRemoved 不会触发，条目会残留，因此带 TTL 惰性过期。
    /// </summary>
    public sealed class DeepDeleteQueue
    {
        public static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(10);

        private readonly ConcurrentDictionary<long, PendingDeepDelete> _pending =
            new ConcurrentDictionary<long, PendingDeepDelete>();

        private readonly TimeSpan _ttl;
        private readonly Func<DateTime> _utcNow;

        public DeepDeleteQueue(TimeSpan? ttl = null, Func<DateTime> utcNow = null)
        {
            _ttl = ttl ?? DefaultTtl;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        public int Count => _pending.Count;

        public bool Capture(long itemId, Dictionary<string, bool?> mountPaths, object payload = null)
        {
            if (itemId == 0L || mountPaths == null || mountPaths.Count == 0) return false;

            Expire();
            _pending[itemId] = new PendingDeepDelete(itemId, mountPaths, payload, _utcNow());
            return true;
        }

        public bool TryTake(long itemId, out PendingDeepDelete entry)
        {
            entry = null;
            return itemId != 0L && _pending.TryRemove(itemId, out entry);
        }

        /// <summary>清掉超时未消费的条目，返回清理数量。</summary>
        public int Expire()
        {
            var deadline = _utcNow() - _ttl;
            var removed = 0;

            foreach (var pair in _pending)
            {
                if (pair.Value.CapturedAtUtc > deadline) continue;
                if (_pending.TryRemove(pair.Key, out _)) removed++;
            }

            return removed;
        }

        public void Clear() => _pending.Clear();
    }
}
