using MediaBrowser.Controller.Persistence;
using MediaBrowser.Model.Entities;
using StrmAssistant.Common;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace StrmAssistant.Tests
{
    /// <summary>
    /// <see cref="ChapterSaveCompat"/> 的重载选择契约。
    ///
    /// 单测跑在 mediabrowser.server.core 4.9.1.90 上，该版本的 IItemRepository 只有
    /// 2 参和 3 参 SaveChapters，因此只能验证「找不到 4 参 → 回退」这一侧；
    /// 4.11 的命中路径用本地伪造类型验证选择逻辑本身。
    /// </summary>
    public class ChapterSaveCompatTests
    {
        private sealed class RepositoryWithoutScopedSave
        {
            public void SaveChapters(long itemId, List<ChapterInfo> chapters)
            {
            }

            public void SaveChapters(long itemId, bool clearExtractionFailureResult, List<ChapterInfo> chapters)
            {
            }
        }

        private sealed class RepositoryWithScopedSave
        {
            public void SaveChapters(long itemId, List<ChapterInfo> chapters)
            {
            }

            public void SaveChapters(long itemId, bool clearExtractionFailureResult, List<ChapterInfo> chapters)
            {
            }

            public void SaveChapters(long itemId, bool clearExtractionFailureResult, List<ChapterInfo> chapters,
                MarkerType[] updatedMarkerTypes)
            {
            }
        }

        private sealed class RepositoryWithWrongFourthParameter
        {
            public void SaveChapters(long itemId, bool clearExtractionFailureResult, List<ChapterInfo> chapters,
                int updatedMarkerTypes)
            {
            }
        }

        [Fact]
        public void SelectMarkerTypeScopedSave_ReturnsNullWhenOnlyLegacyOverloadsExist()
        {
            var methods = typeof(RepositoryWithoutScopedSave).GetMethods();

            Assert.Null(ChapterSaveCompat.SelectMarkerTypeScopedSave(methods));
        }

        [Fact]
        public void SelectMarkerTypeScopedSave_FindsFourArgumentOverload()
        {
            var methods = typeof(RepositoryWithScopedSave).GetMethods();

            var selected = ChapterSaveCompat.SelectMarkerTypeScopedSave(methods);

            Assert.NotNull(selected);
            Assert.Equal(4, selected.GetParameters().Length);
            Assert.Equal(typeof(MarkerType[]), selected.GetParameters()[3].ParameterType);
        }

        [Fact]
        public void SelectMarkerTypeScopedSave_RejectsOverloadWithWrongFourthParameter()
        {
            var methods = typeof(RepositoryWithWrongFourthParameter).GetMethods();

            Assert.Null(ChapterSaveCompat.SelectMarkerTypeScopedSave(methods));
        }

        [Fact]
        public void SelectMarkerTypeScopedSave_HandlesNullInput()
        {
            Assert.Null(ChapterSaveCompat.SelectMarkerTypeScopedSave(null));
        }

        [Fact]
        public void SelectMarkerTypeScopedSave_OnCompileSdkInterface_FallsBack()
        {
            // 4.9.1.90 的 IItemRepository 没有 MarkerType[] 重载。
            var methods = typeof(IItemRepository).GetMethods(BindingFlags.Public | BindingFlags.Instance);

            Assert.Null(ChapterSaveCompat.SelectMarkerTypeScopedSave(methods));
        }

        [Fact]
        public void IsMarkerTypeScopedSaveAvailable_MatchesCurrentRuntime()
        {
            ChapterSaveCompat.ResetForTests();

            var expected = typeof(IItemRepository).GetMethods()
                .Any(m =>
                {
                    var parameters = m.GetParameters();
                    return m.Name == nameof(IItemRepository.SaveChapters) &&
                           parameters.Length == 4 &&
                           parameters[3].ParameterType == typeof(MarkerType[]);
                });

            Assert.Equal(expected, ChapterSaveCompat.IsMarkerTypeScopedSaveAvailable);

            // 清掉缓存，避免影响其他用例对运行时状态的假设。
            ChapterSaveCompat.ResetForTests();
        }
    }
}
