using HarmonyLib;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.IO;
using StrmAssistant.Common;
using StrmAssistant.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using static StrmAssistant.Mod.PatchManager;

namespace StrmAssistant.Mod
{
    /// <summary>
    /// 深度删除：删除条目时连带删掉 strm / symlink 背后的真实文件。
    ///
    /// 补丁点选择说明（重要）：
    /// Emby 4.11.0.24 起 <c>LibraryManager</c> 的私有成员名被混淆成不可见 Unicode 控制符
    /// （零宽空格 / RTL override），MonoMod 拷 IL 时按名字解析成员引用会返回 null，
    /// 于是 <c>_DMDEmit</c> 抛 <c>Unexpected null ... @ IL_xxxx: call ...</c>，
    /// 该类里的<b>任何方法</b>（三个 DeleteItem 重载、DeleteItems）都无法补丁。
    ///
    /// 因此改钩 <see cref="BaseItem.GetDeletePaths"/>：它在未混淆的 MediaBrowser.Controller 里，
    /// 且 Emby 只在 <c>DeleteOptions.DeleteFileLocation == true</c> 时于删文件前调用它一次
    /// （插件自身调用传的是 <c>mediaFilesOnly = true</c>，可据此区分）。
    /// 真正的删除动作放到 <c>ILibraryManager.ItemRemoved</c>（删除流程最后一步）之后再执行。
    /// </summary>
    public class EnableDeepDelete : PatchBase<EnableDeepDelete>
    {
        private static List<MethodInfo> _getDeletePathsTargets;
        private static readonly DeepDeleteQueue Pending = new DeepDeleteQueue();
        private static EventHandler<ItemChangeEventArgs> _itemRemovedHandler;

        public EnableDeepDelete()
        {
            var enabled = Plugin.Instance.ExperienceEnhanceStore.GetOptions().Playback.EnableDeepDelete;
            PatchTracker.IsFeatureEnabled = enabled;

            Initialize();

            if (enabled)
            {
                Patch();
            }
        }

        protected override void OnInitialize()
        {
            _getDeletePathsTargets = DeletePathTargetResolver.ResolveAll();

            if (PatchTracker.IsFeatureEnabled)
            {
                Plugin.Instance.Logger.Info(
                    $"EnableDeepDelete - hooking {_getDeletePathsTargets.Count} GetDeletePaths implementation(s): " +
                    string.Join(", ", _getDeletePathsTargets.Select(m => m.DeclaringType?.Name)));
            }

            if (_getDeletePathsTargets.Count == 0)
            {
                Require(TargetResolution.Missing("BaseItem.GetDeletePaths",
                    "no declaring type found in MediaBrowser.Controller"));
            }
        }

        protected override void Prepare(bool apply)
        {
            foreach (var target in _getDeletePathsTargets ?? new List<MethodInfo>())
            {
                PatchUnpatch(PatchTracker, apply, target, postfix: nameof(GetDeletePathsPostfix));
            }

            if (apply)
            {
                SubscribeItemRemoved();
            }
            else
            {
                UnsubscribeItemRemoved();
                Pending.Clear();
            }
        }

        private static void SubscribeItemRemoved()
        {
            if (_itemRemovedHandler != null) return;

            var libraryManager = Plugin.LibraryManager;
            if (libraryManager == null)
            {
                Plugin.Instance.Logger.Warn("EnableDeepDelete - ILibraryManager unavailable, deep delete will not run");
                return;
            }

            _itemRemovedHandler = OnItemRemoved;
            libraryManager.ItemRemoved += _itemRemovedHandler;
        }

        private static void UnsubscribeItemRemoved()
        {
            if (_itemRemovedHandler == null) return;

            var libraryManager = Plugin.LibraryManager;
            if (libraryManager != null) libraryManager.ItemRemoved -= _itemRemovedHandler;

            _itemRemovedHandler = null;
        }

        /// <summary>
        /// Emby 删除流程里 <c>GetDeletePaths(false, collectionFolders)</c> 只调用一次，
        /// 此时条目还在库里，PrepareDeepDelete 需要的媒体源 / 库选项都取得到。
        /// </summary>
        [HarmonyPostfix]
        private static void GetDeletePathsPostfix(BaseItem __instance, bool mediaFilesOnly,
            List<FileSystemMetadata> __result)
        {
            if (mediaFilesOnly || __instance == null || __result == null || __result.Count == 0) return;

            try
            {
                var scope = __result.Select(p => p.FullName).ToArray();
                var mountPaths = Plugin.LibraryApi.PrepareDeepDelete(__instance, scope);

                if (mountPaths.Count > 0) Pending.Capture(__instance.InternalId, mountPaths);
            }
            catch (Exception e)
            {
                Plugin.Instance.Logger.Error("EnableDeepDelete - prepare failed: " + e.Message);
                if (Plugin.Instance.DebugMode) Plugin.Instance.Logger.Debug(e.StackTrace);
            }
        }

        private static void OnItemRemoved(object sender, ItemChangeEventArgs e)
        {
            try
            {
                var item = e?.Item;
                if (item == null) return;

                if (!Pending.TryTake(item.InternalId, out var entry)) return;

                var localMountPaths = entry.LocalMountPaths();
                if (localMountPaths.Count == 0) return;

                BackgroundTaskRunner.Run("DeepDelete", () => Plugin.LibraryApi.ExecuteDeepDelete(localMountPaths));
            }
            catch (Exception ex)
            {
                Plugin.Instance.Logger.Error("EnableDeepDelete - deep delete failed: " + ex.Message);
                if (Plugin.Instance.DebugMode) Plugin.Instance.Logger.Debug(ex.StackTrace);
            }
        }
    }
}
