using Emby.Media.Common.Extensions;
using Emby.Web.GenericEdit.Elements;
using Emby.Web.GenericEdit.Elements.List;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI.Views;
using StrmAssistant.Options.Store;
using StrmAssistant.Options.UIBaseClasses.Views;
using StrmAssistant.Properties;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StrmAssistant.Options.View
{
    internal class IntroSkipPageView : PluginPageView
    {
        private readonly IntroSkipOptionsStore _store;

        public IntroSkipPageView(PluginInfo pluginInfo, ILibraryManager libraryManager,
            IntroSkipOptionsStore store)
            : base(pluginInfo.Id)
        {
            _store = store;
            ContentData = store.GetOptions();
            IntroSkipOptions.Initialize(libraryManager);
        }

        public IntroSkipOptions IntroSkipOptions => ContentData as IntroSkipOptions;

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            if (ContentData is IntroSkipOptions options)
            {
                options.ValidateOrThrow();
            }

            _store.SetOptions(IntroSkipOptions);
            return base.OnSaveCommand(itemId, commandId, data);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            switch (commandId)
            {
                case "ClearIntroCreditsMarkers":
                    Task.Run(HandleClearIntroButton).FireAndForget(Plugin.Instance.Logger);
                    return Task.FromResult<IPluginUIView>(this);
            }

            return base.RunCommand(itemId, commandId, data);
        }

        private async Task HandleClearIntroButton()
        {
            var playback = IntroSkipOptions.Playback;
            playback.ClearIntroButton.IsEnabled = false;

            var status = new StatusItem(
                Resources.ClearChapterMarkersTask_Description_Clears_behavior_based_intro_and_credits_markers,
                "0%", ItemStatus.InProgress);
            playback.ClearIntroStatus = status;
            RaiseUIViewInfoChanged();
            await Task.Delay(10.ms());

            var episodes = Plugin.ChapterApi.FetchClearTaskItems(new List<BaseItem>());
            var total = episodes.Count;
            var current = 0;

            foreach (var item in episodes)
            {
                Plugin.ChapterApi.RemoveIntroCreditsMarkers(item);
                current++;
                var percentDone = total > 0 ? current * 100 / total : 100;
                status.StatusText = $"{current}/{total} ({percentDone}%)";
                Plugin.Instance.Logger.Info("IntroSkipClear - Task " + current + "/" + total + " - " + item.Path);
                RaiseUIViewInfoChanged();
                await Task.Delay(10.ms());
            }

            playback.ClearIntroButton.IsEnabled = true;
            status.StatusText = Resources.Operation_Success;
            status.Status = ItemStatus.Succeeded;
            RaiseUIViewInfoChanged();
            await Task.Delay(2000);
            playback.ClearIntroStatus = new StatusItem();
            RaiseUIViewInfoChanged();
        }
    }
}
