using System;
using System.IO;
using Xunit;

namespace StrmAssistant.Tests
{
    public class MusicMenuContractTests
    {
        [Fact]
        public void ShortcutMenu_IncludesMusicMediaInfoActions()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Web/Helper/ShortcutMenuHelper.cs"));

            Assert.Contains("'Audio', 'MusicAlbum', 'MusicArtist', 'MusicGenre'", source);
            Assert.Contains("const allMediaScope = types.every", source);
            Assert.DoesNotContain("const allIntroClearScope = types.every(t => ['Series', 'Season', 'Episode', 'Movie', 'Audio'", source);
        }

        [Fact]
        public void ItemService_ExpandsMusicContainersToAudio()
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
                "..", "..", "..", ".."));
            var source = File.ReadAllText(Path.Combine(root, "StrmAssistant/Web/Service/ItemService.cs"));

            Assert.Contains("item is Audio audio && audio.ExtraType == null", source);
            Assert.Contains("item is MusicAlbum || item is MusicArtist || item is MusicGenre", source);
            Assert.Contains("MediaTypes = new[] { MediaType.Audio }", source);
            Assert.Contains("IncludeItemTypes = new[] { \"Audio\" }", source);
            Assert.Contains("query.GenreIds = new[] { item.InternalId }", source);
        }
    }
}
