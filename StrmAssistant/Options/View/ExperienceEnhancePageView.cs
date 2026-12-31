using Emby.Media.Common.Extensions;
using Emby.Web.GenericEdit.Elements;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Tasks;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Plugins.UI.Views;
using StrmAssistant.Common;
using StrmAssistant.Options.Store;
using StrmAssistant.Options.UIBaseClasses.Views;
using StrmAssistant.Properties;
using System.Threading.Tasks;

namespace StrmAssistant.Options.View
{
    internal class ExperienceEnhancePageView : PluginPageView
    {
        private readonly ILibraryManager _libraryManager;
        private readonly ExperienceEnhanceOptionsStore _store;

        public ExperienceEnhancePageView(PluginInfo pluginInfo, ILibraryManager libraryManager,
            ExperienceEnhanceOptionsStore store) : base(pluginInfo.Id)
        {
            _libraryManager = libraryManager;
            _store = store;
            ContentData = store.GetOptions();
            ExperienceEnhanceOptions.ItemDisplay.Initialize();
            ExperienceEnhanceOptions.LibraryOrder.Initialize();
        }

        public ExperienceEnhanceOptions ExperienceEnhanceOptions => ContentData as ExperienceEnhanceOptions;

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            _store.SetOptions(ExperienceEnhanceOptions);
            return base.OnSaveCommand(itemId, commandId, data);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            switch (commandId)
            {
                case "SplitMovies":
                    Task.Run(HandleSplitMovieButton).FireAndForget(Plugin.Instance.Logger);
                    return Task.FromResult<IPluginUIView>(this);
            }

            return base.RunCommand(itemId, commandId, data);
        }

        private async Task HandleSplitMovieButton()
        {
            var merge = ExperienceEnhanceOptions.Merge;
            merge.SplitMoviesButton.IsEnabled = false;

            var status = new StatusItem(
                Resources.ExperienceEnhanceOptions_SplitMovieButton_Split_multi_version_movies_in_all_libraries,
                "0%", ItemStatus.InProgress);
            merge.SplitMoviesStatus = status;
            RaiseUIViewInfoChanged();
            await Task.Delay(10.ms());

            var movies = Plugin.LibraryApi.FetchSplitMovieItems();
            var total = movies.Count;
            var current = 0;

            foreach (var item in movies)
            {
                _libraryManager.SplitItems(item);
                current++;
                var percentDone = total > 0 ? current * 100 / total : 100;
                status.StatusText = $"{current}/{total} ({percentDone}%)";
                Plugin.Instance.Logger.Info(
                    $"MergeMovie - Split group " +
                    $"{current}/{total} - {item.Path}");
                RaiseUIViewInfoChanged();
                await Task.Delay(10.ms());
            }

            merge.SplitMoviesButton.IsEnabled = true;
            status.StatusText = Resources.Operation_Success;
            status.Status = ItemStatus.Succeeded;
            RaiseUIViewInfoChanged();
            await Task.Delay(2000);
            merge.SplitMoviesStatus = new StatusItem();
            RaiseUIViewInfoChanged();
        }
    }
}
