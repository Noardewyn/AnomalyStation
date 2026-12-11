using System.IO;
using System.Threading.Tasks;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Client.Guidebook;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The guidebook (docs/ai/specs/guidebook.md) opened by a player in a round on a real server, through the code GuidebookWindow runs
/// (<see cref="GuidebookWiki"/>: its load, its "/tg/station wiki" panel, a page's own Download and the reload after each), with the made-up
/// wiki of <see cref="WikiFixture"/> in place of the network. Alice joins and gets tg's escape menu from the server, the window the Esc menu's
/// Guidebook row sits under; opened, the guidebook has the game's own pages (her controls, the maps, the settings) and the panel offers
/// "Get guides from the wiki", highlighted; it downloads the list and every guide's text, and the guidebook loads again with the wiki's pages
/// in its contents and their text searched at once; a page opened offers "Download pictures", shows its progress, and once loaded again has its
/// pictures; a link from it opens another page; "Delete the wiki", pressed twice, leaves the game's own pages.
/// Not driven here, because they are Godot scene code: the Esc menu's Guidebook row calling the window's Open (EscMenu.cs, GameScene.cs),
/// GameScene keeping the game's keys and the pointer while the window is open (GuidebookOpen in GameScene.cs, GameScene.Interaction.cs,
/// GameScene.SpeechToText.cs), drawing the panel and the pages (GuidebookWindow), and the pictures' Godot decoding (GuidebookWindow.ToPicture;
/// here WikiFixture.Picture takes its place).
/// </summary>
public class GuidebookGameplayTests
{
    private const int Second = 20;

    private static string MapsFolder()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "AnomalyStation.sln")))
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("no AnomalyStation.sln above the tests");
        return GuidebookGenerated.FindMapsFolder(Path.Combine(dir, "godot"));
    }

    // what GuidebookWindow does each frame until the load is in (its _Process)
    private static async Task<GuidebookLoaded> Opened(GuidebookWiki wiki, KeyBindings keys)
    {
        _ = wiki.StartLoading(keys.Clone(), ControlPreset.Default, new List<GuidebookSetting> { new("Video", "", "Field of view", "50 to 110") }, MapsFolder());
        await wiki.Loading;
        return wiki.TakeLoaded();
    }

    [Fact]
    public async Task A_player_in_a_round_opens_the_guidebook_downloads_the_wiki_and_reads_and_searches_its_pages()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 3301, TimeoutSteps = 9000 });
        try
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            w.Run(4 * Second); // tg's initialize_escape_menu waits 3 s
            Assert.NotNull(alice.Session.Replica.UiWindows.GetValueOrDefault(Limits.EscapeMenuUiWindow));

            // Esc > Guidebook: the game's own pages, the first open, and the panel offering the list of guides
            var wiki = new GuidebookWiki(root, WikiFixture.Picture, () => new WikiClient(new WikiFixture { Delay = TimeSpan.FromMilliseconds(15) }, TimeSpan.Zero), WikiFixture.Titles);
            KeyBindings keys = KeyBindings.Defaults();
            GuidebookLoaded before = await Opened(wiki, keys);
            Assert.Null(before.WikiError);
            Assert.Equal(new[] { GuidebookGenerated.Group }, before.Data.Index.Groups);
            Assert.Equal(new[] { GuidebookGenerated.ControlsTitle, GuidebookGenerated.MapsTitle, GuidebookGenerated.SettingsTitle }, before.Data.Index.Pages.Select(p => p.Title));
            Assert.Contains("metastation", string.Concat(before.Data.Pages[1].Sections.Select(s => s.Text)), StringComparison.OrdinalIgnoreCase);
            var nav = new GuidebookNavigator(before.Data);
            Assert.True(nav.Open(0));
            WikiPanelView panel = wiki.Panel(before.Data);
            Assert.Equal((GuidebookWiki.DownloadButton, true, false, true, ""), (panel.Button, panel.ButtonEnabled, panel.ShowBar, panel.Highlight, panel.Text));
            Assert.Empty(before.Search.Search("theft"));

            // Get guides from the wiki: the list and every guide's text, its progress in the panel with Cancel, the round going on meanwhile
            Assert.True(wiki.StartDownload("2026-12-04"));
            Assert.False(wiki.StartDownload("2026-12-04")); // one at a time
            Assert.False(wiki.StartPageDownload("Space Law"));
            Assert.Null(panel.Delete); // nothing to delete yet
            WikiDownloadStep step;
            var lines = new List<string>();
            while ((step = wiki.StepDownload()) == WikiDownloadStep.Running)
            {
                panel = wiki.Panel(before.Data);
                Assert.Equal((GuidebookWiki.CancelButton, true, null), (panel.Button, panel.ShowBar, panel.Delete));
                if (lines.Count == 0 || lines[^1] != panel.Text)
                    lines.Add(panel.Text);
                w.Run(1);
                await Task.Delay(5);
            }
            Assert.Equal(WikiDownloadStep.Finished, step);
            Assert.Contains(lines, l => l.StartsWith("Downloading ", StringComparison.Ordinal) && l.EndsWith(" of 6 guides", StringComparison.Ordinal));

            // loaded again (the window does it on Finished): the wiki's pages listed before the game's own, their text searched at once
            GuidebookLoaded listed = await Opened(wiki, keys);
            GuidebookData data = listed.Data;
            Assert.Equal(GuidebookGenerated.Group, data.Index.Groups[^1]);
            Assert.Contains(data.Index.Pages, p => p.Title == "Space Law" && p.Group == "Guides");
            panel = wiki.Panel(data);
            Assert.Equal((GuidebookWiki.AgainButton, false, GuidebookWiki.DeleteButton), (panel.Button, panel.Highlight, panel.Delete));
            Assert.Equal("6 guides from wiki.tgstation13.org, downloaded on 2026-12-04.", panel.Text);
            Assert.StartsWith("3 guides were left out: Broken page: ", panel.Note);
            Assert.Contains("Gone page: not on the wiki", panel.Note);
            int law = data.Index.Pages.FindIndex(p => p.Title == "Space Law");
            Assert.Equal((false, 3), (data.Pages[law].NotDownloaded, data.Pages[law].MissingPictures));
            GuidebookHit theft = listed.Search.Search("theft")[0];
            Assert.Equal(("Space Law", "Major Crimes"), (data.Pages[theft.Page].Title, data.Pages[theft.Page].Sections[theft.Section].Heading));

            // the page opened offers its pictures' Download; pressed, it shows the page's progress and Cancel, and the panel waits
            WikiPanelView page = wiki.PageView("Space Law", data.Pages[law]);
            Assert.Equal((GuidebookWiki.PicturesButton, true, true, GuidebookWiki.PicturesText(3)), (page.Button, page.ButtonEnabled, page.Highlight, page.Text));
            GuidebookPage chemist = data.Pages[data.Index.Pages.FindIndex(p => p.Title == "Chemist")];
            Assert.True(wiki.StartPageDownload("Space Law"));
            lines.Clear();
            while ((step = wiki.StepDownload()) == WikiDownloadStep.Running)
            {
                page = wiki.PageView("Space Law", data.Pages[law]);
                Assert.Equal((GuidebookWiki.CancelButton, true), (page.Button, page.ShowBar));
                Assert.False(wiki.Panel(data).ButtonEnabled);
                Assert.Null(wiki.Panel(data).Delete);
                Assert.False(wiki.PageView("Chemist", chemist).ButtonEnabled); // one download at a time
                if (lines.Count == 0 || lines[^1] != page.Text)
                    lines.Add(page.Text);
                w.Run(1);
                await Task.Delay(5);
            }
            Assert.Equal(WikiDownloadStep.Finished, step);
            Assert.Contains(lines, l => l.StartsWith("Downloading ", StringComparison.Ordinal) && l.EndsWith(" pictures", StringComparison.Ordinal));

            // loaded again: the page has its pictures; a link from it opens another page
            GuidebookLoaded after = await Opened(wiki, keys);
            data = after.Data;
            law = data.Index.Pages.FindIndex(p => p.Title == "Space Law");
            Assert.Equal(0, data.Pages[law].MissingPictures);
            Assert.Contains("[img ", string.Concat(data.Pages[law].Sections.Select(s => s.Text)));
            nav = new GuidebookNavigator(data);
            Assert.True(nav.Open(law));
            Assert.True(nav.Follow("gb:Chemist"));
            Assert.False(data.Pages[nav.Page].NotDownloaded);
            Assert.False(nav.Follow("https://evil.example/"));
            Assert.True(nav.Back());
            Assert.Equal("Space Law", data.Pages[nav.Page].Title);
            Assert.Equal("Controls", data.Pages[after.Search.Search("controls")[0].Page].Title); // the game's own pages are still searched

            // Delete the wiki: the first press asks, the second deletes, and the guidebook loads again with the game's own pages
            Assert.False(wiki.PressDelete());
            panel = wiki.Panel(data);
            Assert.Equal((GuidebookWiki.DeleteAgainButton, GuidebookWiki.DeleteText, false), (panel.Delete, panel.Note, panel.NoteIsError));
            Assert.True(wiki.PressDelete());
            Assert.False(Directory.Exists(wiki.Folder));
            GuidebookLoaded gone = await Opened(wiki, keys);
            Assert.Equal(3, gone.Data.Pages.Count);
            panel = wiki.Panel(gone.Data);
            Assert.Equal((GuidebookWiki.DownloadButton, true, null), (panel.Button, panel.Highlight, panel.Delete));
            Assert.Empty(gone.Search.Search("theft"));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task A_cancelled_download_leaves_the_game_pages_and_says_so_in_the_panel()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        try
        {
            var fixture = new WikiFixture { Delay = TimeSpan.FromMilliseconds(200) };
            var wiki = new GuidebookWiki(root, WikiFixture.Picture, () => new WikiClient(fixture, TimeSpan.Zero), WikiFixture.Titles);
            GuidebookLoaded before = await Opened(wiki, KeyBindings.Defaults());
            Assert.True(wiki.StartDownload("2026-12-04"));
            wiki.Cancel();
            WikiDownloadStep step;
            while ((step = wiki.StepDownload()) == WikiDownloadStep.Running)
                await Task.Delay(5);
            Assert.Equal(WikiDownloadStep.Cancelled, step);
            WikiPanelView panel = wiki.Panel(before.Data);
            Assert.Equal((GuidebookWiki.DownloadButton, "The download was cancelled; the guides it downloaded so far are kept.", false), (panel.Button, panel.Note, panel.NoteIsError));
            Assert.Null(wiki.PageNote); // the panel's download, not a page's
            Assert.False(GuidebookData.Exists(wiki.Folder));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
