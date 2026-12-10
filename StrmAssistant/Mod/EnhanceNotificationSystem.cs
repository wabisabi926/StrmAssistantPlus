using Emby.Notifications;
using HarmonyLib;
using MediaBrowser.Controller.Api;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using StrmAssistant.Common;
using StrmAssistant.Core;
using static StrmAssistant.Mod.PatchManager;

namespace StrmAssistant.Mod
{
    public class EnhanceNotificationSystem: PatchBase<EnhanceNotificationSystem>
    {
        private static MethodInfo _convertToGroups;
        private static MethodInfo _sendNotification;
        private static MethodInfo _queueNotification;
        private static MethodInfo _deleteItemsRequest;
        private static MethodInfo _getUserForRequest;
        private static List<MethodInfo> _getDeletePathsTargets;

        private static readonly DeepDeleteQueue PendingNotification = new DeepDeleteQueue();
        private static EventHandler<ItemChangeEventArgs> _itemRemovedHandler;

        private static readonly AsyncLocal<Dictionary<long, List<(int? IndexNumber, int? ParentIndexNumber)>>>
            GroupDetails = new AsyncLocal<Dictionary<long, List<(int? IndexNumber, int? ParentIndexNumber)>>>();
        private static readonly AsyncLocal<string> Description = new AsyncLocal<string>();
        private static readonly AsyncLocal<User> DeleteByUser = new AsyncLocal<User>();

        public EnhanceNotificationSystem()
        {
            var enabled = Plugin.Instance.ExperienceEnhanceStore.GetOptions().Notification.EnhanceNotificationSystem;
            PatchTracker.IsFeatureEnabled = enabled;

            Initialize();

            if (enabled)
            {
                Patch();
            }
        }

        protected override void OnInitialize()
        {
            var notificationsAssembly = Assembly.Load("Emby.Notifications");
            var notificationManager = notificationsAssembly.GetType("Emby.Notifications.NotificationManager");

            if (notificationManager != null)
            {
                // 4.11 私有方法名被混淆，按签名定位；4.9/4.10 名称匹配仍可用作兜底。
                _convertToGroups = EmbyTargetResolver.ResolveBySignature(notificationManager,
                    new[] { typeof(ItemChangeEventArgs[]) },
                    typeof(Dictionary<long, List<ItemChangeEventArgs>>), false).Method ??
                    notificationManager.GetMethod("ConvertToGroups",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                _sendNotification = EmbyTargetResolver.ResolveBySignature(notificationManager,
                    new[] { typeof(INotifier), typeof(NotificationInfo[]), typeof(NotificationRequest), typeof(bool) },
                    typeof(void), false).Method ??
                    notificationManager.GetMethod("SendNotification",
                        BindingFlags.NonPublic | BindingFlags.Instance, null,
                        new[] { typeof(INotifier), typeof(NotificationInfo[]), typeof(NotificationRequest), typeof(bool) },
                        null);
            }

            var notificationQueueManager = notificationsAssembly.GetType("Emby.Notifications.NotificationQueueManager");
            _queueNotification = notificationQueueManager?.GetMethod("QueueNotification",
                BindingFlags.Instance | BindingFlags.Public, null,
                new[] { typeof(INotifier), typeof(InternalNotificationRequest), typeof(int) }, null);

            var embyApi = Assembly.Load("Emby.Api");
            var libraryService = embyApi.GetType("Emby.Api.Library.LibraryService");
            _deleteItemsRequest =
                libraryService.GetMethod("Any", new[] { embyApi.GetType("Emby.Api.Library.DeleteItems") });
            _getUserForRequest = typeof(BaseApiService).GetMethod("GetUserForRequest",
                BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(string), typeof(bool) }, null);
            ReversePatch(PatchTracker, _getUserForRequest, nameof(GetUserForRequestStub));

            // 删除通知改钩未混淆的 BaseItem.GetDeletePaths，用 ItemRemoved 作为「删除已完成」信号。
            // LibraryManager.DeleteItem 在 4.11.0.24+ 因私有成员名被混淆成不可见字符而无法补丁。
            _getDeletePathsTargets = DeletePathTargetResolver.ResolveAll();
            if (_getDeletePathsTargets.Count == 0)
            {
                Require(TargetResolution.Missing("BaseItem.GetDeletePaths",
                    "no declaring type found in MediaBrowser.Controller"));
            }
        }
        protected override void Prepare(bool apply)
        {
            if (EmbyVersionAdapter.Instance.ApiVersion < EmbyApiVersion.V4_11)
            {
                if (_convertToGroups != null)
                    PatchUnpatch(PatchTracker, apply, _convertToGroups, postfix: nameof(ConvertToGroupsPostfix));
                if (_sendNotification != null)
                    PatchUnpatch(PatchTracker, apply, _sendNotification, prefix: nameof(SendNotificationPrefix));
                if (_queueNotification != null)
                    PatchUnpatch(PatchTracker, apply, _queueNotification, prefix: nameof(QueueNotificationPrefix));
            }
            else
            {
                Plugin.Instance.Logger.Info(
                    "EnhanceNotificationSystem - private series summary injection skipped; independent summary notifications active");
            }

            if (_deleteItemsRequest != null)
                PatchUnpatch(PatchTracker, apply, _deleteItemsRequest, prefix: nameof(DeleteItemsRequestPrefix),
                    postfix: nameof(DeleteItemsRequestPostfix));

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
                PendingNotification.Clear();
            }
        }

        private static void SubscribeItemRemoved()
        {
            if (_itemRemovedHandler != null) return;

            var libraryManager = Plugin.LibraryManager;
            if (libraryManager == null) return;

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

        [HarmonyPostfix]
        private static void ConvertToGroupsPostfix(ItemChangeEventArgs[] __0,
            ref Dictionary<long, List<ItemChangeEventArgs>> __result)
        {
            var filteredItems = __0?.Where(i => i.Item.SeriesId != 0L).ToArray() ?? Array.Empty<ItemChangeEventArgs>();

            if (filteredItems.Length == 0) return;

            GroupDetails.Value = filteredItems.GroupBy(i => i.Item.SeriesId)
                .ToDictionary(g => g.Key, g => g.Select(i => (i.Item.IndexNumber, i.Item.ParentIndexNumber)).ToList());
        }

        [HarmonyPrefix]
        private static void SendNotificationPrefix(INotifier __0, NotificationInfo[] __1,
            NotificationRequest __2, bool __3)
        {
            var notifications = __1;
            var request = __2;
            if (notifications?.FirstOrDefault()?.GroupItems is true
                && request?.Item is Series series && GroupDetails.Value != null
                && GroupDetails.Value.TryGetValue(series.InternalId, out var groupDetails))
            {
                Description.Value = NotificationApi.BuildEpisodeSummary(
                    groupDetails.Select(e => (e.ParentIndexNumber, e.IndexNumber)),
                    series.GetProviderId(MetadataProviders.Tmdb));
            }
        }

        [HarmonyPrefix]
        private static void QueueNotificationPrefix(INotifier sender, InternalNotificationRequest request, int priority)
        {
            if (!string.IsNullOrEmpty(Description.Value))
            {
                request.Description = Description.Value;
                Description.Value = null;
            }
        }

        [HarmonyReversePatch]
        private static User GetUserForRequestStub(BaseApiService instance, string requestedUserId,
            bool autoRevertToLoggedInUser = true) => throw new NotImplementedException();

        [HarmonyPrefix]
        private static void DeleteItemsRequestPrefix(BaseApiService __instance, IReturnVoid request)
        {
            DeleteByUser.Value = GetUserForRequestStub(__instance, null);
        }

        [HarmonyPostfix]
        private static void DeleteItemsRequestPostfix(BaseApiService __instance, IReturnVoid request)
        {
            DeleteByUser.Value = null;
        }

        [HarmonyPostfix]
        private static void GetDeletePathsPostfix(BaseItem __instance, bool mediaFilesOnly,
            List<FileSystemMetadata> __result)
        {
            if (mediaFilesOnly || __instance == null || __result == null || __result.Count == 0) return;

            // 只有能追溯到操作人时才发通知；DeleteByUser 由 DeleteItems 请求的 Prefix 写入。
            var user = DeleteByUser.Value;
            if (user == null) return;

            try
            {
                var scope = __result.Select(i => i.FullName).ToArray();
                var mountPaths = Plugin.LibraryApi.PrepareDeepDelete(__instance, scope);

                if (mountPaths.Count > 0) PendingNotification.Capture(__instance.InternalId, mountPaths, user);
            }
            catch (Exception e)
            {
                Plugin.Instance.Logger.Error("EnhanceNotificationSystem - prepare delete notification failed: " + e.Message);
                if (Plugin.Instance.DebugMode) Plugin.Instance.Logger.Debug(e.StackTrace);
            }
        }

        internal static bool ShouldNotifyDelete(Exception exception, Dictionary<string, bool?> state, bool dryRun)
        {
            return !dryRun && exception is null && state != null && state.Count > 0;
        }

        private static void OnItemRemoved(object sender, ItemChangeEventArgs e)
        {
            try
            {
                var item = e?.Item;
                if (item == null) return;

                if (!PendingNotification.TryTake(item.InternalId, out var entry)) return;

                var user = entry.Payload as User;
                if (user == null) return;

                if (!ShouldNotifyDelete(null, entry.MountPaths, DryRunMode.Enabled)) return;

                BackgroundTaskRunner.Run("DeepDelete.Notify", () =>
                    Plugin.NotificationApi.DeepDeleteSendNotification(item, user,
                        new HashSet<string>(entry.MountPaths.Keys)));
            }
            catch (Exception ex)
            {
                Plugin.Instance.Logger.Error("EnhanceNotificationSystem - delete notification failed: " + ex.Message);
                if (Plugin.Instance.DebugMode) Plugin.Instance.Logger.Debug(ex.StackTrace);
            }
        }
    }
}
