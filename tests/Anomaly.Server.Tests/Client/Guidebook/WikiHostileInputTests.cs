using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// Downloaded and cached content is untrusted (docs/ai/specs/guidebook.md, "Downloading"): a damaged cache leaves the game's own pages, file
/// names stay within their length whatever the title, hostile pages (thousands of headings and links, deeply nested lists) convert in time
/// linear in their size, a Cancel while the guidebook is written leaves the earlier download as it was, and a picture with no thumbnail is
/// left out rather than its original fetched.
/// </summary>
public class WikiHostileInputTests
{
    private static string NewFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    [Theory]
    [InlineData("{\"title\":\"A\",\"sections\":null}")]
    [InlineData("{\"title\":\"A\",\"sections\":[null]}")]
    [InlineData("{\"title\":\"A\",\"sections\":[{\"text\":\"x\",\"aliases\":null}]}")]
    [InlineData("{\"title\":null,\"sections\":[{\"text\":\"x\",\"aliases\":[]}]}")]
    [InlineData("{\"title\":\"A\",\"sections\":[{\"text\":null,\"aliases\":[]}]}")]
    [InlineData("{\"title\":\"A\",\"sections\":[{\"text\":\"x\",\"aliases\":[null]}]}")]
    [InlineData("null")]
    public void A_cache_with_missing_fields_leaves_the_games_own_pages_and_says_why(string page)
    {
        string folder = NewFolder();
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "pages"));
            File.WriteAllText(Path.Combine(folder, "index.json"), "{\"groups\":[\"Guides\"],\"pages\":[{\"title\":\"A\",\"file\":\"A\",\"group\":\"Guides\"}]}");
            File.WriteAllText(Path.Combine(folder, "pages", "A.json"), page);
            GuidebookLoaded loaded = GuidebookWiki.Load(folder, KeyBindings.Defaults(), ControlPreset.Default, new List<GuidebookSetting>(), null);
            Assert.NotNull(loaded.WikiError);
            Assert.Equal(new[] { GuidebookGenerated.Group }, loaded.Data.Index.Groups);
            Assert.Equal(GuidebookGenerated.ControlsTitle, loaded.Data.Pages[loaded.Search.Search("controls")[0].Page].Title);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public async Task The_panel_names_a_cache_that_could_not_be_read()
    {
        string root = NewFolder();
        try
        {
            string folder = WikiDownloader.WikiFolder(root);
            Directory.CreateDirectory(Path.Combine(folder, "pages"));
            File.WriteAllText(Path.Combine(folder, "index.json"), "{\"groups\":[\"Guides\"],\"pages\":[{\"title\":\"A\",\"file\":\"A\",\"group\":\"Guides\"}]}");
            File.WriteAllText(Path.Combine(folder, "pages", "A.json"), "{\"title\":\"A\",\"sections\":[null]}");
            var wiki = new GuidebookWiki(root, _ => null);
            _ = wiki.StartLoading(KeyBindings.Defaults(), ControlPreset.Default, new List<GuidebookSetting>(), null);
            await wiki.Loading;
            GuidebookLoaded loaded = wiki.TakeLoaded();
            WikiPanelView panel = wiki.Panel(loaded.Data);
            Assert.StartsWith("The downloaded wiki could not be read (", panel.Note);
            Assert.True(panel.NoteIsError);
            Assert.Equal(GuidebookWiki.DownloadButton, panel.Button);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Safe_names_are_at_most_100_long_and_the_same_when_made_safe_again()
    {
        var awkward = new List<string>
        {
            "", ".", "..", "...", "CON", "con", "CON.", "CON." + new string('a', 96), "CON." + new string('a', 200), "nul.png", "COM1.txt", "LPT9",
            new string('.', 100) + "a", new string('.', 150), "_", "_CON", "a/b\\c:d", "Space Law", new string('x', 100), new string('x', 101),
            "AUX" + new string('.', 120), "ÿ�ünïcödé", "PRN.", "  ", "a..b", "\0",
        };
        var random = new Random(11);
        const string alphabet = "CONULPTAXcon19._-/\\: a";
        for (int i = 0; i < 2000; i++)
            awkward.Add(new string(Enumerable.Range(0, random.Next(0, 130)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray()));
        foreach (string s in awkward)
        {
            string safe = GuidebookBuilder.SafeName(s);
            Assert.True(safe.Length is > 0 and <= GuidebookBuilder.MaxNameLength, $"{s} -> {safe} ({safe.Length})");
            Assert.Equal(safe, GuidebookBuilder.SafeName(safe));
            Assert.Matches("^[A-Za-z0-9._-]+$", safe);
            Assert.NotEqual(0, safe.Trim('.').Length);
            Assert.DoesNotMatch("^(?i:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", safe.Split('.')[0]);
        }
    }

    [Fact]
    public void A_page_of_thousands_of_headings_and_links_is_built_in_linear_time()
    {
        const int n = 20_000;
        var html = new System.Text.StringBuilder();
        for (int i = 0; i < n; i++)
            html.Append("<h2><span class=\"mw-headline\" id=\"H").Append(i).Append("\">H").Append(i).Append("</span></h2><p><a href=\"#nope").Append(i).Append("\">x</a></p>");
        var page = new WikiPage("Bomb", "u", "", html.ToString(), new[] { "Guides" });
        var clock = Stopwatch.StartNew();
        (_, List<GuidebookPage> built) = new GuidebookBuilder(new[] { page }, new Dictionary<string, string>()).BuildPages(new Dictionary<string, ImageRef>(), "2026-12-04");
        clock.Stop();
        Assert.Equal(n, built[0].Sections.Count); // one a heading (the page opens with one: no opening text)
        // 14.8 s before the anchors were looked up in a set; tens of milliseconds now (the bound leaves room for a loaded machine)
        Assert.True(clock.ElapsedMilliseconds < 5000, $"{clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Deeply_nested_lists_convert_in_linear_time()
    {
        // 60 lists deep, repeated to about 1.3 MB: 11.7 s a conversion before, when each list scanned its whole subtree
        string block = string.Concat(Enumerable.Repeat("<ul><li>", 60)) + "x" + string.Concat(Enumerable.Repeat("</li></ul>", 60));
        string html = string.Concat(Enumerable.Repeat(block, 1_300_000 / block.Length));
        var clock = Stopwatch.StartNew();
        List<GuidebookSection> sections = new PageConverter("Lists", (_, _) => null, _ => null).Convert(html);
        clock.Stop();
        Assert.Equal(1_300_000 / block.Length, System.Text.RegularExpressions.Regex.Matches(sections[0].Text, "x").Count);
        Assert.True(clock.ElapsedMilliseconds < 3000, $"{clock.ElapsedMilliseconds} ms");
    }

    private static Dictionary<string, string> Snapshot(string folder) =>
        Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(folder, f),
            f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))));

    [Fact]
    public async Task A_cancel_while_the_guidebook_is_written_leaves_the_earlier_download_byte_for_byte()
    {
        (_, string root) = WikiFixture.Download(titles: new[] { "Chemist" });
        try
        {
            Dictionary<string, string> before = Snapshot(root);
            var wiki = new GuidebookWiki(root, WikiFixture.Picture, () => new WikiClient(new WikiFixture { Delay = TimeSpan.FromMilliseconds(20) }, TimeSpan.Zero), WikiFixture.Titles);
            Assert.True(wiki.StartDownload("2026-12-05"));
            var stages = new List<WikiDownloadStage>();
            wiki.Progress.OnStage = stage =>
            {
                stages.Add(stage);
                if (stage == WikiDownloadStage.Writing)
                    wiki.Cancel(); // after every page and picture is in: only the writing is left
            };
            WikiDownloadStep step;
            while ((step = wiki.StepDownload()) == WikiDownloadStep.Running)
                await Task.Delay(5);
            Assert.Equal(WikiDownloadStep.Cancelled, step);
            Assert.Contains(WikiDownloadStage.Writing, stages);
            Assert.Equal(before, Snapshot(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task A_picture_with_no_thumbnail_is_left_out_and_its_original_never_fetched()
    {
        string root = NewFolder();
        var fixture = new WikiFixture();
        try
        {
            using (var client = new WikiClient(fixture, TimeSpan.Zero))
            {
                WikiDownloadResult result = await new WikiDownloader(client, WikiFixture.Picture, new[] { "No thumb page" }).RunAsync(root, "2026-12-05", CancellationToken.None);
                Assert.Equal((1, 0, 1), (result.Pages, result.Pictures, result.SkippedPictures));
            }
            Assert.DoesNotContain(fixture.Requests, r => r.Uri.AbsolutePath.Contains("Nothumb", StringComparison.Ordinal));
            Assert.Empty(Directory.GetFiles(Path.Combine(WikiDownloader.WikiFolder(root), "images")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // the removal of empty tag pairs as it was: one level a pass, rescanning the whole section each time
    private static string OldRemoveEmptyTags(string text)
    {
        var inline = new System.Text.RegularExpressions.Regex(@"\[(b|i|u|s|code)\](\s*)\[/\1\]");
        var link = new System.Text.RegularExpressions.Regex(@"\[url=[^\]]*\](\s*)\[/url\]");
        string before;
        do
        {
            before = text;
            text = inline.Replace(text, "$2");
            text = link.Replace(text, "$1");
        } while (text != before);
        return text;
    }

    [Fact]
    public void Empty_tag_pairs_go_in_one_pass_as_they_did_before()
    {
        foreach ((string input, string expected) in new[]
        {
            ("[b][i][/i][/b]x", "x"),
            ("[b] [/b]", " "),
            ("[b][i][/i] [/b]x", " x"),
            ("[url=gb:X][b]\n[/b][/url]y", "\ny"),
            ("[b]a[/b][i][/i]", "[b]a[/b]"),
            ("[b][i][/b][/i]", "[b][i][/b][/i]"), // crossed: left as it was
            ("[code]  [/code][s]t[/s]", "  [s]t[/s]"),
            ("[lb]b][/b]", "[lb]b][/b]"),
            ("[b][cell][/cell][/b]", "[b][cell][/cell][/b]"),
        })
        {
            Assert.Equal(expected, PageConverter.RemoveEmptyTags(input));
            Assert.Equal(OldRemoveEmptyTags(input), PageConverter.RemoveEmptyTags(input));
        }
        // random sequences of the tags, text, spaces and other BBCode, well nested or not: the same result as the old loop
        string[] tokens = { "[b]", "[/b]", "[i]", "[/i]", "[u]", "[/u]", "[code]", "[/code]", "[url=gb:A#b]", "[/url]", " ", "\n", "x", "[lb]", "[cell]", "[/cell]", "[s]", "[/s]" };
        var random = new Random(5);
        for (int round = 0; round < 20_000; round++)
        {
            string input = string.Concat(Enumerable.Range(0, random.Next(0, 16)).Select(_ => tokens[random.Next(tokens.Length)]));
            Assert.Equal(OldRemoveEmptyTags(input), PageConverter.RemoveEmptyTags(input));
        }
    }

    [Fact]
    public void Deeply_nested_empty_tags_are_removed_in_linear_time()
    {
        // 3,000,000 "[" (each written "[lb]") then 120 nested empty bold and italic tags: 10.3 s when one level went a pass
        string html = "<div><p>" + new string('[', 3_000_000) + string.Concat(Enumerable.Range(0, 120).Select(i => i % 2 == 0 ? "<b>" : "<i>"));
        var clock = Stopwatch.StartNew();
        List<GuidebookSection> sections = new PageConverter("P", (_, _) => null, _ => null).Convert(html);
        clock.Stop();
        string text = Assert.Single(sections).Text;
        Assert.DoesNotMatch(@"\[(b|i)\]\s*\[/\1\]", text);
        Assert.DoesNotContain("[b]", text);
        Assert.DoesNotContain("[i]", text);
        Assert.Equal(3_000_000 * 4, text.Length);
        Assert.True(clock.ElapsedMilliseconds < 5000, $"{clock.ElapsedMilliseconds} ms"); // about a fifth of a second unloaded; generous for a busy machine
    }
}
