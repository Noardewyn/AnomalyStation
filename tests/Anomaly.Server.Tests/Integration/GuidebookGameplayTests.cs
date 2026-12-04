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
/// (<see cref="GuidebookWiki"/>: its load, its "/tg/station wiki" panel, its download and the reload after it), with the made-up wiki of
/// <see cref="WikiFixture"/> in place of the network. Alice joins and gets tg's escape menu from the server, the window the Esc menu's
/// Guidebook row sits under; opened, the guidebook has the game's own pages (her controls, the maps, the settings) and the panel offers
/// "Download the wiki" with its IP-address notice; the download shows its progress in the panel, then the guidebook loads again with the
/// wiki's pages in its contents, the panel offers "Download again", the search finds a page's section and a link between pages opens it.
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

            // Esc > Guidebook: the game's own pages, the first open, and the panel offering the download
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
            Assert.Equal((GuidebookWiki.DownloadButton, true, false), (panel.Button, panel.ButtonEnabled, panel.ShowBar));
            Assert.Contains("sends your IP address", panel.Text);
            Assert.Empty(before.Search.Search("theft"));

            // Download the wiki: the panel shows the progress each frame and offers Cancel, the round goes on meanwhile
            Assert.True(wiki.StartDownload("2026-12-04"));
            Assert.False(wiki.StartDownload("2026-12-04")); // one at a time
            var lines = new List<string>();
            WikiDownloadStep step;
            while ((step = wiki.StepDownload()) == WikiDownloadStep.Running)
            {
                panel = wiki.Panel(before.Data);
                Assert.Equal((GuidebookWiki.CancelButton, true), (panel.Button, panel.ShowBar));
                if (lines.Count == 0 || lines[^1] != panel.Text)
                    lines.Add(panel.Text);
                w.Run(1);
                await Task.Delay(5);
            }
            Assert.Equal(WikiDownloadStep.Finished, step);
            Assert.Contains(lines, l => l.StartsWith("Downloading ", StringComparison.Ordinal) && l.EndsWith($" of {WikiFixture.Titles.Length} pages", StringComparison.Ordinal));
            Assert.Equal(4, wiki.LastResult.Pages);

            // loaded again (the window does it on Finished): the wiki's pages before the game's own, and the panel offers to download again
            GuidebookLoaded after = await Opened(wiki, keys);
            GuidebookData data = after.Data;
            Assert.Equal(GuidebookGenerated.Group, data.Index.Groups[^1]);
            Assert.Contains(data.Index.Pages, p => p.Title == "Space Law" && p.Group == "Guides");
            panel = wiki.Panel(data);
            Assert.Equal(GuidebookWiki.AgainButton, panel.Button);
            Assert.StartsWith("4 pages downloaded from wiki.tgstation13.org on 2026-12-04, under CC BY-NC-SA 4.0.", panel.Text);
            Assert.StartsWith("3 pages could not be downloaded: ", panel.Note); // the missing, the too large and the broken page
            Assert.False(panel.NoteIsError);

            // the search finds a section of a downloaded page; a link between pages opens it, Back returns
            GuidebookHit theft = after.Search.Search("theft")[0];
            Assert.Equal(("Space Law", "Major Crimes"), (data.Pages[theft.Page].Title, data.Pages[theft.Page].Sections[theft.Section].Heading));
            nav = new GuidebookNavigator(data);
            Assert.True(nav.Open(data.Index.Pages.FindIndex(p => p.Title == "Chemist")));
            Assert.True(nav.Follow("gb:Space Law#Major_Crimes"));
            Assert.Equal(("Space Law", "Major Crimes"), (data.Pages[nav.Page].Title, data.Pages[nav.Page].Sections[nav.Section].Heading));
            Assert.False(nav.Follow("https://evil.example/"));
            Assert.True(nav.Back());
            Assert.Equal("Chemist", data.Pages[nav.Page].Title);
            Assert.Equal("Controls", data.Pages[after.Search.Search("controls")[0].Page].Title); // the game's own pages are still searched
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
            Assert.Equal((GuidebookWiki.DownloadButton, "The download was cancelled; nothing was changed.", false), (panel.Button, panel.Note, panel.NoteIsError));
            Assert.False(GuidebookData.Exists(wiki.Folder));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
