using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Server.Tests.Replication.Bench;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// Measurements on a real download, which the repository never carries (docs/ai/specs/guidebook.md, "Formatting check" and "Find in the page"):
/// the formatting check of every page of a downloaded wiki as it is on disk (<c>ANOMALY_GUIDEBOOK_CACHE</c>: the folder with index.json), the
/// same pages converted again now from a local copy of their HTML (<c>ANOMALY_WIKI_DUMP</c>: a folder with index.json naming each page's html
/// file and redirects.json; nothing is downloaded), optionally written as a guidebook folder (<c>ANOMALY_GUIDEBOOK_REBUILD</c>) to look at, and
/// the find bar's timings on the largest page. Reports go to the test output and to <c>ANOMALY_GUIDEBOOK_AUDIT_OUT</c> when set, named with
/// <c>ANOMALY_GUIDEBOOK_AUDIT_LABEL</c>. Skipped unless <c>ANOMALY_BENCH=1</c>.
/// </summary>
[Trait("Category", "Bench")]
public class GuidebookAuditBench
{
    private readonly ITestOutputHelper _output;

    public GuidebookAuditBench(ITestOutputHelper output) => _output = output;

    private static string Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    // ANOMALY_GUIDEBOOK_AUDIT_LOOSE=0: links to anchors no section has counted as the window drew them before it looked for their words
    private static bool Loose => Env("ANOMALY_GUIDEBOOK_AUDIT_LOOSE") != "0";

    private static string Cache => Env("ANOMALY_GUIDEBOOK_CACHE") ?? throw new InvalidOperationException("set ANOMALY_GUIDEBOOK_CACHE to a downloaded wiki folder");

    [BenchFact]
    public void Formatting_of_the_download_on_disk()
    {
        GuidebookData data = GuidebookData.Load(Cache);
        List<GuidebookFinding> findings = GuidebookAudit.Check(data, path => GuidebookImages.FileOf(Cache, path) is string f && File.Exists(f), looseAnchors: Loose);
        Report("cache", data.Pages.Count, findings);
    }

    [BenchFact]
    public void Formatting_of_the_pages_converted_again_from_their_html()
    {
        string dump = Env("ANOMALY_WIKI_DUMP") ?? throw new InvalidOperationException("set ANOMALY_WIKI_DUMP");
        GuidebookData cache = GuidebookData.Load(Cache);
        var entries = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonElement e in JsonDocument.Parse(File.ReadAllText(Path.Combine(dump, "index.json"))).RootElement.EnumerateArray())
            entries[e.GetProperty("title").GetString()] = e;
        var pages = new List<WikiPage>();
        var html = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (GuidebookPageInfo info in cache.Index.Pages.Where(p => !GuidebookGenerated.IsGenerated(p)))
        {
            JsonElement e = entries[info.Title];
            string text = File.ReadAllText(Path.Combine(dump, e.GetProperty("html").GetString()));
            html[info.Title] = text;
            var categories = e.GetProperty("categories").EnumerateArray().Select(c => c.GetString()).ToList();
            pages.Add(new WikiPage(info.Title, WikiDownloader.PageUrl(info.Title), info.Modified, text, categories));
        }
        pages.Sort((a, b) => string.CompareOrdinal(a.Title, b.Title));
        var redirects = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(dump, "redirects.json")));

        // the download's pictures, found by the names the download gave them
        var images = new Dictionary<string, ImageRef>(StringComparer.Ordinal);
        string folder = Path.Combine(Cache, "images");
        foreach (WikiPage page in pages)
            foreach (string name in GuidebookBuilder.ImagesOf(page))
            {
                if (images.ContainsKey(name))
                    continue;
                string stem = Path.GetFileNameWithoutExtension(GuidebookBuilder.SafeName(name));
                foreach (string file in new[] { stem + ".png", stem + ".webp" })
                {
                    string path = Path.Combine(folder, file);
                    if (!File.Exists(path))
                        continue;
                    byte[] head = new byte[4096];
                    using (FileStream s = File.OpenRead(path))
                        Array.Resize(ref head, s.Read(head, 0, head.Length));
                    if (WikiPictures.Sniff(head) is (_, int w, int h))
                        images[name] = new ImageRef(GuidebookImages.ResPrefix + file, w, h);
                    break;
                }
            }
        var watch = Stopwatch.StartNew();
        (GuidebookIndex index, List<GuidebookPage> built) = new GuidebookBuilder(pages, redirects).BuildPages(images, cache.Index.Scraped);
        long ms = watch.ElapsedMilliseconds;
        var data = new GuidebookData(index, built);
        List<GuidebookFinding> findings = GuidebookAudit.Check(data, path => GuidebookImages.FileOf(Cache, path) is string f && File.Exists(f), html, Loose);
        _output.WriteLine($"converted {built.Count} pages in {ms} ms");
        Report("dump", built.Count, findings);

        if (Env("ANOMALY_GUIDEBOOK_REBUILD") is string rebuild)
        {
            string wiki = Path.Combine(rebuild, "wiki");
            Directory.CreateDirectory(Path.Combine(wiki, "pages"));
            File.WriteAllText(Path.Combine(wiki, "index.json"), JsonSerializer.Serialize(index, GuidebookData.Json));
            for (int i = 0; i < built.Count; i++)
                File.WriteAllText(Path.Combine(wiki, "pages", index.Pages[i].File + ".json"), JsonSerializer.Serialize(built[i], GuidebookData.Json));
        }
    }

    [BenchFact]
    public void Find_on_the_largest_page()
    {
        GuidebookData data = GuidebookData.Load(Cache);
        int largest = Enumerable.Range(0, data.Pages.Count).MaxBy(i => data.Pages[i].Sections.Sum(s => s.Text.Length));
        GuidebookPage page = data.Pages[largest];
        var report = new BenchReport(_output, "guidebook-find");
        report.Add("page", $"{page.Title}, {page.Sections.Sum(s => s.Text.Length)} characters of BBCode in {page.Sections.Count} sections");
        var blocks = new List<string>();
        foreach (GuidebookSection s in page.Sections)
        {
            blocks.Add(GuidebookData.Escape(s.Heading ?? ""));
            blocks.Add(GuidebookTables.Compact(s.Text));
        }
        var watch = Stopwatch.StartNew();
        var find = new GuidebookFind(blocks);
        report.Add("plain text made once, ms", watch.Elapsed.TotalMilliseconds.ToString("0.0"));
        foreach (string query in new[] { "a", "fl", "flour", "salt and pepper", "no such words here" })
        {
            var times = new List<double>();
            for (int run = 0; run < 20; run++)
            {
                watch.Restart();
                find.Search(query);
                times.Add(watch.Elapsed.TotalMilliseconds);
            }
            watch.Restart();
            int marked = 0;
            for (int b = 0; b < blocks.Count; b++)
                marked += find.Marked(b, "ffe08a", "ff9632", "101010").Length;
            double mark = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            for (int n = 0; n < 1000; n++)
                find.Next();
            double next = watch.Elapsed.TotalMilliseconds / 1000;
            report.Add($"\"{query}\"", $"{find.Matches.Count}{(find.Capped ? "+" : "")} matches; search {Dist.Of(times)} ms; marking the page {mark:0.0} ms ({marked} chars); next {next * 1000:0.0} us");
        }
        report.Save(); // to ANOMALY_BENCH_OUT, when set
    }

    private void Report(string what, int pages, List<GuidebookFinding> findings)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{what}: {pages} pages, {findings.Count} findings");
        foreach ((GuidebookDefect kind, int count) in GuidebookAudit.Count(findings))
            sb.AppendLine($"  {kind}: {count}");
        foreach (IGrouping<GuidebookDefect, GuidebookFinding> group in findings.GroupBy(f => f.Kind))
        {
            sb.AppendLine($"== {group.Key}: by page");
            foreach (var byPage in group.GroupBy(f => f.Page).OrderByDescending(g => g.Count()).Take(15))
                sb.AppendLine($"  {byPage.Count(),5}  {byPage.Key}");
            foreach (var reason in group.GroupBy(f => f.Detail.Split(':')[0].Length < 40 ? f.Detail.Split(':')[0] : "other").OrderByDescending(g => g.Count()).Take(8))
                sb.AppendLine($"  reason {reason.Count(),5}  {reason.Key}");
            // the first findings of each page (so one page's many do not hide the others)
            foreach (GuidebookFinding f in group.GroupBy(f => f.Page).SelectMany(g => g.Take(2)).Take(40))
                sb.AppendLine($"    {f.Page} / {f.Section}: {f.Detail}");
        }
        _output.WriteLine(sb.ToString());
        if (Env("ANOMALY_GUIDEBOOK_AUDIT_OUT") is string dir)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"audit-{what}-{Env("ANOMALY_GUIDEBOOK_AUDIT_LABEL") ?? "now"}.txt"), sb.ToString());
        }
    }
}
