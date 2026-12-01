using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace StrmAssistant.Common
{
    /// <summary>
    /// 按标记类型保存章节的兼容封装。
    ///
    /// Emby 4.11 的 <see cref="IItemRepository"/> 新增 4 参重载：
    /// <code>
    /// SaveChapters(long itemId, bool clearExtractionFailureResult,
    ///              List&lt;ChapterInfo&gt; chapters, MarkerType[] updatedMarkerTypes)
    /// </code>
    /// 反编译 4.11.0.21 可见其实现为「<c>delete from Chapters3 where ItemId=?</c> 后整表重写」，
    /// 章节行与 <c>updatedMarkerTypes</c> 无关；该参数只决定清理哪张检测 extradata 表：
    /// <list type="bullet">
    /// <item>含 <see cref="MarkerType.IntroStart"/> / <see cref="MarkerType.IntroEnd"/> → 清 IntroDetectionExtradata</item>
    /// <item>含 <see cref="MarkerType.CreditsStart"/> / <see cref="MarkerType.CreditsEnd"/> → 清 CreditsDetectionExtradata</item>
    /// </list>
    /// 3 参重载把 <c>updatedMarkerTypes</c> 硬编码成 <c>[IntroStart, IntroEnd]</c>，因此插件写片尾
    /// 标记时若走 2/3 参，会误清片头「检测失败」记录、并漏清片尾「检测失败」记录，造成检测调度错位。
    ///
    /// 编译 SDK <c>mediabrowser.server.core 4.9.1.90</c> 没有这个重载，只能反射；找不到时回退 3 参，
    /// 行为与旧版一致（4.10 及以前）。
    /// </summary>
    internal static class ChapterSaveCompat
    {
        private static readonly object Sync = new object();
        private static MethodInfo _saveWithMarkerTypes;
        private static bool _resolved;

        /// <summary>当前运行时是否支持按标记类型限定保存（4.11+）。</summary>
        public static bool IsMarkerTypeScopedSaveAvailable
        {
            get
            {
                EnsureResolved();
                return _saveWithMarkerTypes != null;
            }
        }

        /// <summary>
        /// 写入章节，并声明本次更新了哪些标记类型。未指定类型时回退到原生 3 参语义。
        /// </summary>
        public static void Save(IItemRepository repository, long itemId, List<ChapterInfo> chapters,
            params MarkerType[] updatedMarkerTypes)
        {
            Save(repository, itemId, false, chapters, updatedMarkerTypes);
        }

        /// <summary>
        /// 写入章节，并声明本次更新了哪些标记类型。
        /// </summary>
        public static void Save(IItemRepository repository, long itemId, bool clearExtractionFailureResult,
            List<ChapterInfo> chapters, params MarkerType[] updatedMarkerTypes)
        {
            if (repository == null) throw new ArgumentNullException(nameof(repository));
            if (chapters == null) throw new ArgumentNullException(nameof(chapters));

            // 未声明标记类型：保持原生 3 参行为，不做任何推断。
            if (updatedMarkerTypes == null || updatedMarkerTypes.Length == 0)
            {
                repository.SaveChapters(itemId, clearExtractionFailureResult, chapters);
                return;
            }

            EnsureResolved();

            if (_saveWithMarkerTypes == null)
            {
                repository.SaveChapters(itemId, clearExtractionFailureResult, chapters);
                return;
            }

            try
            {
                _saveWithMarkerTypes.Invoke(repository,
                    new object[] { itemId, clearExtractionFailureResult, chapters, updatedMarkerTypes });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw ex.InnerException;
            }
        }

        /// <summary>
        /// 从给定方法集合里挑选 4 参 <c>SaveChapters</c> 重载；不存在时返回 null。
        /// 抽成纯函数便于单测（4.9.1.90 的接口没有该重载，无法在测试里直接命中）。
        /// </summary>
        internal static MethodInfo SelectMarkerTypeScopedSave(IEnumerable<MethodInfo> methods)
        {
            if (methods == null) return null;

            return methods
                .Where(m => m != null && m.Name == nameof(IItemRepository.SaveChapters))
                .FirstOrDefault(m =>
                {
                    var parameters = m.GetParameters();
                    return parameters.Length == 4 &&
                           parameters[3].ParameterType == typeof(MarkerType[]);
                });
        }

        private static void EnsureResolved()
        {
            if (_resolved) return;

            lock (Sync)
            {
                if (_resolved) return;

                try
                {
                    _saveWithMarkerTypes = SelectMarkerTypeScopedSave(
                        typeof(IItemRepository).GetMethods(BindingFlags.Public | BindingFlags.Instance));
                }
                catch
                {
                    _saveWithMarkerTypes = null;
                }

                _resolved = true;
            }
        }

        /// <summary>测试用：清空解析缓存。</summary>
        internal static void ResetForTests()
        {
            lock (Sync)
            {
                _saveWithMarkerTypes = null;
                _resolved = false;
            }
        }
    }
}
