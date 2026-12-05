using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's download (docs/ai/specs/guidebook.md, "Downloading") against the made-up wiki of <see cref="WikiFixture"/>: the pages are
/// downloaded, converted and written as the window reads them; everything downloaded is treated as untrusted (the host pinned, redirects off
/// it refused, size caps, links only to the guidebook's pages, file names inside the cache folder, bad pages and pictures skipped); the
/// wiki is asked politely (the API, thumbnails, a generic User-Agent, two requests at a time, spaced); a failed or cancelled download leaves
/// the earlier one as it was.
/// </summary>
public class WikiDownloaderTests
{
    private static (WikiDownloadResult Result, string Folder, GuidebookData Data) D => WikiFixture.Downloaded;

    private static GuidebookPage Page(string title) => D.Data.Pages.Single(p => p.Title == title);

    [Fact]
    public void The_listed_pages_are_downloaded_and_converted_with_their_groups_and_last_edits()
    {
        GuidebookData data = D.Data;
        Assert.Equal(new[] { "Chemist", "Evil page", "MetaStation", "Space Law" }, data.Index.Pages.Select(p => p.Title));
        Assert.Equal(new[] { "Jobs", "Guides", "More", "Guides" }, data.Index.Pages.Select(p => p.Group));
        Assert.Equal(new[] { "2026-07-26", "2024-01-01", "2025-02-01", "2026-04-10" }, data.Index.Pages.Select(p => p.Modified));
        Assert.Equal("2026-12-04", data.Index.Scraped);
        Assert.Equal("https://wiki.tgstation13.org/Space_Law", data.Index.Pages[3].Url);
        Assert.All(data.Pages, p => Assert.Contains("Licensed under CC BY-NC-SA 4.0", p.Foot));
        Assert.Contains("\"Space Law\" (https://wiki.tgstation13.org/Space_Law)", Page("Space Law").Foot);
        Assert.Equal(new[] { "", "Major Crimes", "Arresting Procedure" }, Page("Space Law").Sections.Select(s => s.Heading));
        Assert.Equal(4, D.Result.Pages);
    }

    [Fact]
    public void A_missing_page_one_too_large_and_one_the_wiki_answered_badly_are_skipped_and_reported()
    {
        IReadOnlyList<string> skipped = D.Result.SkippedPages;
        Assert.Equal(3, skipped.Count);
        Assert.Equal(skipped, D.Data.Index.Skipped); // the panel names them after a restart too
        Assert.Contains("Gone page: not on the wiki", skipped);
        Assert.Contains(skipped, s => s.StartsWith("Huge page: too large", StringComparison.Ordinal));
        Assert.Contains(skipped, s => s.StartsWith("Broken page: ", StringComparison.Ordinal));
    }

    [Fact]
    public void Redirects_become_aliases_and_links_resolve_only_to_guidebook_pages()
    {
        GuidebookPage law = Page("Space Law");
        Assert.Equal(new[] { "Law" }, law.Sections[0].Aliases);
        Assert.Equal(new[] { "Major Crimes" }, law.Sections[1].Aliases);
        Assert.Equal(new[] { "Sec" }, law.Sections[2].Aliases); // a listed title that is a redirect: its page once, the title an alias
        Assert.StartsWith("The rules of the station. Ask the [url=gb:Chemist]chemist[/url] or read about abductors and [url=gb:Space Law]the law[/url].",
            law.Sections[0].Text);
        Assert.Contains("[url=gb:Space Law#Major_Crimes]the crimes[/url]", Page("Chemist").Sections[0].Text);
        Assert.Contains("[url=gb:Space Law#Arresting_Procedure]security[/url]", Page("Chemist").Sections[0].Text);

        // the hostile page: its scripts, handlers and links off the wiki are text at most, its BBCode-looking text is escaped
        string evil = Page("Evil page").Sections[0].Text;
        Assert.DoesNotContain("steal", evil);
        Assert.DoesNotContain("evil.example", Regex.Replace(evil, @"\[lb\]url=https://evil\.example\]", ""));
        Assert.Contains("[lb]url=https://evil.example]bbcode[lb]/url]", evil);
        Assert.Equal(new[] { "gb:Space Law" }, Regex.Matches(evil, @"\[url=([^\]]*)\]").Select(m => m.Groups[1].Value));

        // every link of every page names a page of the guidebook; every tag is closed
        var titles = D.Data.Index.Pages.Select(p => p.Title).ToHashSet();
        foreach (GuidebookSection s in D.Data.Pages.SelectMany(p => p.Sections))
        {
            foreach (Match m in Regex.Matches(s.Text, @"\[url=([^\]]*)\]"))
            {
                Assert.True(GuidebookData.TryParseLink(m.Groups[1].Value, out string title, out _), m.Value);
                Assert.Contains(title, titles);
            }
            foreach (string tag in new[] { "b", "i", "u", "s", "code", "url", "ul", "ol", "indent", "table", "cell", "img" })
                Assert.Equal(Regex.Matches(s.Text, @"\[" + tag + @"(?=[\]= ])").Count, Regex.Matches(s.Text, @"\[/" + tag + @"\]").Count);
        }
    }

    [Fact]
    public void Pictures_are_kept_in_the_cache_folder_and_the_bad_ones_and_station_maps_are_left_out()
    {
        string images = Path.Combine(D.Folder, "images");
        Assert.Equal(new[] { ".._.._escape.png", "Gavel.png", "Meta_Logo.png", "Spinner.png", "_Con.png" },
            Directory.GetFiles(images).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(5, D.Result.Pictures);
        Assert.Equal(4, D.Result.SkippedPictures); // the station map, the one that is no picture, the one off the wiki, the one redirected off it
        // nothing was written outside the download's folder (the climbing file name stayed a plain name)
        string root = Path.GetDirectoryName(D.Folder);
        Assert.Equal(new[] { WikiDownloader.WikiFolderName }, Directory.GetDirectories(root).Select(Path.GetFileName));
        Assert.Empty(Directory.GetFiles(root));

        // the GIF's first frame, as a PNG
        Raster spinner = PngDecoder.Decode(File.ReadAllBytes(Path.Combine(images, "Spinner.png")));
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 0 }, spinner.Pixels);

        // every [img] a page has is one of those files, read through the window's own check, at a size no larger than the picture
        int shown = 0;
        foreach (GuidebookSection s in D.Data.Pages.SelectMany(p => p.Sections))
            foreach (Match m in Regex.Matches(s.Text, @"\[img width=(\d+) height=(\d+)\]([^\[]+)\[/img\]"))
            {
                string file = GuidebookImages.FileOf(D.Folder, m.Groups[3].Value);
                Assert.NotNull(file);
                Assert.Equal(images, Path.GetDirectoryName(file));
                Assert.True(File.Exists(file), m.Value);
                Assert.True(int.Parse(m.Groups[1].Value) <= PageConverter.MaxDrawnSide && int.Parse(m.Groups[2].Value) <= PageConverter.MaxDrawnSide);
                shown++;
            }
        Assert.Equal(6, shown); // Space Law's two (the bad one gone), Chemist's, MetaStation's logo (its map gone), the hostile page's two on the wiki
        Assert.DoesNotContain("MetaStation.png", string.Concat(Page("MetaStation").Sections.Select(s => s.Text)));
        Assert.Contains($"[img width=800 height=117]{GuidebookImages.ResPrefix}Meta_Logo.png[/img]", Page("MetaStation").Sections[0].Text);
    }

    [Fact]
    public void Only_the_wiki_is_asked_through_its_api_with_a_generic_user_agent_and_for_thumbnails()
    {
        var wiki = new WikiFixture();
        (_, string root) = WikiFixture.Download(wiki);
        Directory.Delete(root, true);
        var requests = wiki.Requests.ToList();
        Assert.All(requests, r => Assert.Equal("https://wiki.tgstation13.org", r.Uri.GetLeftPart(UriPartial.Authority)));
        Assert.All(requests, r => Assert.Equal("AnomalyStation-Guidebook/1.0", r.Agent));
        // the station map and the picture off the wiki are never fetched, nor is any original: only the thumbnails the API named
        Assert.DoesNotContain(requests, r => r.Uri.AbsolutePath.Contains("MetaStation.png", StringComparison.Ordinal) || r.Uri.AbsolutePath.Contains("/originals/", StringComparison.Ordinal));
        Assert.Contains(requests, r => r.Uri.AbsolutePath == "/images/thumb/3/33/Meta_Logo.png/1024px-Meta_Logo.png");
        var api = requests.Where(r => r.Uri.AbsolutePath == "/api.php").Select(r => Uri.UnescapeDataString(r.Uri.Query)).ToList();
        Assert.Single(api, q => q.Contains("action=query", StringComparison.Ordinal) && q.Contains("prop=revisions|redirects", StringComparison.Ordinal));
        Assert.Single(api, q => q.Contains("prop=imageinfo", StringComparison.Ordinal) && q.Contains("iiurlwidth=1024", StringComparison.Ordinal) && q.Contains("iiurlheight=1024", StringComparison.Ordinal));
        Assert.Equal(7, api.Count(q => q.Contains("action=parse", StringComparison.Ordinal))); // the listed pages the wiki has, Space Law once for itself and once as Sec
        Assert.All(api, q => Assert.Contains("format=json", q));
    }

    [Fact]
    public async Task At_most_two_requests_are_in_flight_and_their_starts_are_spaced()
    {
        var wiki = new WikiFixture { Delay = TimeSpan.FromMilliseconds(100) };
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var spacing = TimeSpan.FromMilliseconds(40);
        using (var client = new WikiClient(wiki, spacing))
            await new WikiDownloader(client, WikiFixture.Picture, WikiFixture.Titles).RunAsync(root, "2026-12-04", CancellationToken.None);
        Directory.Delete(root, true);
        Assert.Equal(WikiClient.MaxInFlight, wiki.MaxInFlight); // two at a time were asked for, never more
        List<DateTime> starts = wiki.Requests.Select(r => r.At).Order().ToList();
        // the starts are scheduled at least the spacing apart, so the last comes at least (n - 1) spacings after the first: a lower bound only, a
        // busy machine makes it longer, never shorter (a few ms of clock grain allowed)
        TimeSpan span = starts[^1] - starts[0];
        Assert.True(span >= (starts.Count - 1) * spacing - TimeSpan.FromMilliseconds(5), $"{starts.Count} requests in {span.TotalMilliseconds} ms");
        Assert.Equal(TimeSpan.FromMilliseconds(250), WikiClient.Spacing); // the real download: at most 4 a second
        Assert.Equal(2, WikiClient.MaxInFlight);
    }

    [Fact]
    public async Task Addresses_off_the_wiki_are_refused_before_any_request()
    {
        Assert.True(WikiClient.Allowed(new Uri("https://wiki.tgstation13.org/api.php")));
        Assert.True(WikiClient.Allowed(new Uri("https://WIKI.tgstation13.org/images/a.png")));
        foreach (string url in new[] { "http://wiki.tgstation13.org/api.php", "https://tgstation13.org/wiki/api.php", "https://wiki.tgstation13.org.evil.example/",
                     "https://evil.example/?wiki.tgstation13.org", "https://wiki.tgstation13.org:8443/api.php", "https://user@wiki.tgstation13.org/", "file:///C:/x.png" })
            Assert.False(WikiClient.Allowed(new Uri(url)), url);
        var wiki = new WikiFixture();
        using var client = new WikiClient(wiki, TimeSpan.Zero);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("http://wiki.tgstation13.org/x"), 100, CancellationToken.None));
        Assert.Empty(wiki.Requests);
        // a redirect off the wiki: the first request is made, the one it points to is not
        HttpRequestException e = await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("https://wiki.tgstation13.org/images/b/bb/Bounce.png"), 100, CancellationToken.None));
        Assert.Contains("redirect off the wiki", e.Message);
        Assert.Single(wiki.Requests);
    }

    private sealed class Redirecting : HttpMessageHandler
    {
        public readonly List<Uri> Asked = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            Asked.Add(request.RequestUri);
            if (request.RequestUri.AbsolutePath == "/big")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[1000]) });
            var moved = new HttpResponseMessage(HttpStatusCode.MovedPermanently);
            moved.Headers.Location = new Uri(request.RequestUri.AbsolutePath == "/loop" ? "/loop" : "/big", UriKind.Relative);
            return Task.FromResult(moved);
        }
    }

    [Fact]
    public async Task A_redirect_on_the_wiki_is_followed_a_few_times_and_every_answer_is_capped()
    {
        var handler = new Redirecting();
        using (var client = new WikiClient(handler, TimeSpan.Zero))
        {
            Assert.Equal(1000, (await client.GetAsync(new Uri("https://wiki.tgstation13.org/moved"), 1000, CancellationToken.None)).Length);
            Assert.Equal(new[] { "/moved", "/big" }, handler.Asked.Select(u => u.AbsolutePath));
            await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("https://wiki.tgstation13.org/big"), 999, CancellationToken.None));
            handler.Asked.Clear();
            await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("https://wiki.tgstation13.org/loop"), 1000, CancellationToken.None));
            Assert.Equal(WikiClient.MaxRedirects + 1, handler.Asked.Count);
        }
        // the cap on the whole download stops it
        using (var client = new WikiClient(handler, TimeSpan.Zero, totalCap: 2500))
        {
            await client.GetAsync(new Uri("https://wiki.tgstation13.org/big"), 1000, CancellationToken.None);
            await client.GetAsync(new Uri("https://wiki.tgstation13.org/big"), 1000, CancellationToken.None);
            await Assert.ThrowsAsync<WikiStopException>(() => client.GetAsync(new Uri("https://wiki.tgstation13.org/big"), 1000, CancellationToken.None));
        }
    }

    // headers at once, then a body that never comes (a stalled server)
    private sealed class Stalling : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new WikiFixture.StalledStream()) });
    }

    [Fact]
    public async Task A_body_that_stalls_after_the_headers_times_out_and_frees_its_slot()
    {
        var timeout = TimeSpan.FromMilliseconds(300);
        using var client = new WikiClient(new Stalling(), TimeSpan.Zero, timeout: timeout);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // more stalled requests than slots: each times out in turn, none holds its slot for good
        for (int i = 0; i < WikiClient.MaxInFlight + 1; i++)
        {
            TimeoutException e = await Assert.ThrowsAsync<TimeoutException>(() => client.GetAsync(new Uri("https://wiki.tgstation13.org/slow"), 1000, CancellationToken.None));
            Assert.Contains("timed out", e.Message);
        }
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"{clock.Elapsed.TotalSeconds} s"); // the deadline, not a hang (generous for a busy machine)
        Assert.Equal(TimeSpan.FromSeconds(30), WikiClient.Timeout); // the real deadline

        // the player's Cancel is a cancel, not a timeout
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        using var patient = new WikiClient(new Stalling(), TimeSpan.Zero, timeout: TimeSpan.FromMinutes(5));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => patient.GetAsync(new Uri("https://wiki.tgstation13.org/slow"), 1000, cancel.Token));
    }

    [Fact]
    public async Task A_download_whose_pages_stall_skips_them_as_timed_out()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var wiki = new WikiFixture { StallParse = "Chemist" };
        using (var client = new WikiClient(wiki, TimeSpan.Zero, timeout: TimeSpan.FromMilliseconds(300)))
        {
            WikiDownloadResult result = await new WikiDownloader(client, WikiFixture.Picture, new[] { "Chemist", "Space Law" }).RunAsync(root, "2026-12-05", CancellationToken.None);
            Assert.Equal(new[] { "Chemist: timed out" }, result.SkippedPages);
            Assert.Equal(1, result.Pages);
        }
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task A_hostile_table_is_written_as_text_and_the_page_stays_small()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using (var client = new WikiClient(new WikiFixture(), TimeSpan.Zero))
        {
            WikiDownloadResult result = await new WikiDownloader(client, WikiFixture.Picture, new[] { "Table bomb" }).RunAsync(root, "2026-12-05", CancellationToken.None);
            Assert.Equal(1, result.Pages);
        }
        GuidebookData data = GuidebookData.Load(WikiDownloader.WikiFolder(root));
        string text = string.Concat(data.Pages[0].Sections.Select(s => s.Text));
        Assert.DoesNotContain("[table=", text);
        Assert.Contains("boom", text);
        Assert.True(text.Length < 200_000, $"{text.Length} characters");
        Directory.Delete(root, true);
    }

    // an earlier download, to see that a failed or cancelled one leaves it
    private static string WithEarlierDownload()
    {
        (_, string root) = WikiFixture.Download(titles: new[] { "Chemist" });
        Assert.Equal(new[] { "Chemist" }, GuidebookData.Load(WikiDownloader.WikiFolder(root)).Index.Pages.Select(p => p.Title));
        return root;
    }

    private static void AssertEarlierKept(string root)
    {
        Assert.Equal(new[] { "Chemist" }, GuidebookData.Load(WikiDownloader.WikiFolder(root)).Index.Pages.Select(p => p.Title));
        Assert.Equal(new[] { WikiDownloader.WikiFolderName }, Directory.GetDirectories(root).Select(Path.GetFileName)); // no half-written download beside it
    }

    [Fact]
    public async Task When_the_wiki_asks_to_slow_down_the_download_stops_and_the_earlier_one_stays()
    {
        string root = WithEarlierDownload();
        var wiki = new WikiFixture { ApiStatus = (HttpStatusCode)429 };
        using (var client = new WikiClient(wiki, TimeSpan.Zero))
        {
            var e = await Assert.ThrowsAsync<WikiStopException>(() => new WikiDownloader(client, WikiFixture.Picture, WikiFixture.Titles).RunAsync(root, "2026-12-05", CancellationToken.None));
            Assert.Contains("slow down", e.Message);
        }
        Assert.Single(wiki.Requests); // nothing more was asked
        AssertEarlierKept(root);
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task A_cancelled_download_leaves_the_earlier_one()
    {
        string root = WithEarlierDownload();
        using var cancel = new CancellationTokenSource();
        var wiki = new WikiFixture();
        wiki.OnRequest = uri =>
        {
            if (uri.Query.Contains("action=parse", StringComparison.Ordinal))
                cancel.Cancel(); // the first page
        };
        using (var client = new WikiClient(wiki, TimeSpan.Zero))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new WikiDownloader(client, WikiFixture.Picture, WikiFixture.Titles).RunAsync(root, "2026-12-05", cancel.Token));
        AssertEarlierKept(root);
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task A_download_again_replaces_the_earlier_one()
    {
        string root = WithEarlierDownload();
        using (var client = new WikiClient(new WikiFixture(), TimeSpan.Zero))
            await new WikiDownloader(client, WikiFixture.Picture, new[] { "Space Law" }).RunAsync(root, "2026-12-05", CancellationToken.None);
        GuidebookData data = GuidebookData.Load(WikiDownloader.WikiFolder(root));
        Assert.Equal(new[] { "Space Law" }, data.Index.Pages.Select(p => p.Title));
        Assert.Equal("2026-12-05", data.Index.Scraped);
        Assert.Equal(new[] { WikiDownloader.WikiFolderName }, Directory.GetDirectories(root).Select(Path.GetFileName));
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task A_wiki_that_cannot_be_reached_stops_the_download_with_a_reason()
    {
        string root = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        using (var client = new WikiClient(new WikiFixture { ApiStatus = HttpStatusCode.Forbidden }, TimeSpan.Zero))
        {
            var e = await Assert.ThrowsAsync<WikiStopException>(() => new WikiDownloader(client, WikiFixture.Picture, WikiFixture.Titles).RunAsync(root, "2026-12-05", CancellationToken.None));
            Assert.Contains("could not read the wiki's page list (HTTP 403)", e.Message);
        }
        Assert.Empty(Directory.GetFileSystemEntries(root));
        Directory.Delete(root, true);
    }

    [Fact]
    public void A_downloaded_folder_whose_index_names_files_outside_it_is_refused()
    {
        string folder = Path.Combine(Path.GetTempPath(), "anomaly-guidebook-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "pages"));
        try
        {
            foreach (string file in new[] { "../../secret", "..", "a/b", "C:\\x" })
            {
                File.WriteAllText(Path.Combine(folder, "index.json"), "{\"groups\":[],\"pages\":[{\"title\":\"X\",\"file\":" + System.Text.Json.JsonSerializer.Serialize(file) + "}]}");
                Assert.Throws<FormatException>(() => GuidebookData.Load(folder));
            }
            File.WriteAllText(Path.Combine(folder, "index.json"), "{\"groups\":null,\"pages\":[]}");
            Assert.Throws<FormatException>(() => GuidebookData.Load(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void The_shipped_page_list_is_the_curated_324_titles()
    {
        Assert.Equal(324, GuidebookWikiPages.Titles.Length);
        Assert.Equal(GuidebookWikiPages.Titles.Distinct().Count(), GuidebookWikiPages.Titles.Length);
        Assert.Equal(GuidebookWikiPages.Titles.Order(StringComparer.Ordinal), GuidebookWikiPages.Titles);
        Assert.Contains("Space Law", GuidebookWikiPages.Titles);
        Assert.Contains("Guide to the Supermatter", GuidebookWikiPages.Titles);
        // the pages that teach tg's 2D interface and tg's server rules are left out
        foreach (string dropped in new[] { "HUD", "Keyboard Shortcuts", "Combat Mode", "Starter guide", "Frequently Asked Questions", "What is SS13", "Rules" })
            Assert.DoesNotContain(dropped, GuidebookWikiPages.Titles);
        Assert.All(GuidebookWikiPages.Titles, t => Assert.True(t.Length is > 0 and <= 255 && t.Trim() == t, t));
    }
}
