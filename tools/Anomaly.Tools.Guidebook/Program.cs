using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Tools.Guidebook;

// Makes the in-game guidebook's data from a scrape of the /tg/station wiki (docs/ai/specs/guidebook.md):
//   dotnet run --project tools/Anomaly.Tools.Guidebook -- <wiki dump> [--out godot/assets/tg-wiki] [--godot <Godot exe>] [--no-images]
// Run from the repository root. Writes <out>/index.json, <out>/pages/*.json, <out>/images/*.png and *.webp, and <out>/LICENSE;
// earlier pages and images in <out> are replaced. Godot ($GODOT or --godot) scales the images; --no-images keeps the
// images already written and only remakes the pages (their image sizes then come from the plan).

const string Usage = "Usage: Anomaly.Tools.Guidebook <wiki dump folder> [--out DIR] [--godot EXE] [--no-images]";
string dumpRoot = null, output = Path.Combine("godot", "assets", GuidebookBuilder.AssetFolder), godot = Environment.GetEnvironmentVariable("GODOT");
bool images = true;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--out" when i + 1 < args.Length: output = args[++i]; break;
        case "--godot" when i + 1 < args.Length: godot = args[++i]; break;
        case "--no-images": images = false; break;
        case "-h": case "--help": Console.WriteLine(Usage); return 0;
        default:
            if (args[i].StartsWith('-') || dumpRoot != null) { Console.Error.WriteLine(Usage); return 2; }
            dumpRoot = args[i];
            break;
    }
}
if (dumpRoot == null || !File.Exists(Path.Combine(dumpRoot, "index.json")))
{
    Console.Error.WriteLine(Usage + "\n(the dump folder must hold index.json, redirects.json, curation.json, html/ and images/)");
    return 2;
}
dumpRoot = Path.GetFullPath(dumpRoot); // Godot reads the images from its own working folder: a relative path would find none of them
if (images && string.IsNullOrEmpty(godot))
{
    Console.Error.WriteLine("no Godot: set GODOT or pass --godot (or --no-images)");
    return 2;
}

string sourceNote = Path.Combine(dumpRoot, "LICENSE-SOURCE.md");
Match scrapedMatch = File.Exists(sourceNote) ? Regex.Match(File.ReadAllText(sourceNote), @"Scraped:\s*(\d{4}-\d{2}-\d{2})") : Match.Empty;
if (!scrapedMatch.Success)
{
    Console.Error.WriteLine("LICENSE-SOURCE.md in the dump must name the scrape date (\"Scraped: yyyy-mm-dd\")");
    return 2;
}
string scraped = scrapedMatch.Groups[1].Value;

var dump = new WikiDump(dumpRoot);
var builder = new GuidebookBuilder(dump);
List<ImagePlan> plans = builder.PlanImages();
Console.WriteLine($"pages {dump.Pages.Count}, images shown {plans.Count}");

string imageFolder = Path.Combine(output, "images");
string pageFolder = Path.Combine(output, "pages");
Directory.CreateDirectory(imageFolder);
Dictionary<string, ImageRef> written;
if (images)
{
    Replace(imageFolder, "*.png");
    Replace(imageFolder, "*.webp");
    written = ImageProcessor.Run(plans, imageFolder, godot, Console.Out);
}
else
{
    // the images already written: the planned name, as PNG or (a screenshot or photo) WebP
    written = new Dictionary<string, ImageRef>(StringComparer.Ordinal);
    foreach (ImagePlan p in plans)
        foreach (string name in new[] { p.Output, Path.ChangeExtension(p.Output, ".webp") })
            if (File.Exists(Path.Combine(imageFolder, name)))
                written[p.Name] = new ImageRef(GuidebookBuilder.ImageResPath + name, p.TargetWidth, p.TargetHeight);
}

(GuidebookIndex index, List<GuidebookPage> pages) = builder.BuildPages(written, scraped);
Replace(pageFolder, "*.json");
File.WriteAllText(Path.Combine(output, "index.json"), JsonSerializer.Serialize(index, GuidebookData.Json) + "\n");
for (int i = 0; i < pages.Count; i++)
    File.WriteAllText(Path.Combine(pageFolder, index.Pages[i].File + ".json"), JsonSerializer.Serialize(pages[i], GuidebookData.Json) + "\n");
File.WriteAllText(Path.Combine(output, "LICENSE"), GuidebookBuilder.LicenceText(scraped));
// Godot must not import thousands of pictures: the client reads the folder's files itself (as the tg icons' .gdignore)
File.WriteAllBytes(Path.Combine(output, ".gdignore"), Array.Empty<byte>());

Console.WriteLine($"wrote {pages.Count} pages, {pages.Sum(p => p.Sections.Count)} sections");
foreach (string ext in new[] { "*.png", "*.webp" })
{
    var files = Directory.EnumerateFiles(imageFolder, ext).Select(f => new FileInfo(f).Length).ToList();
    Console.WriteLine($"  images {ext}: {files.Count} ({files.Sum() / 1048576.0:0.0} MiB)");
}
foreach (var g in index.Pages.GroupBy(p => p.Group))
    Console.WriteLine($"  {g.Key}: {g.Count()}");
return 0;

// Empties a folder of the tool's own earlier output (only files matching the pattern).
static void Replace(string folder, string pattern)
{
    Directory.CreateDirectory(folder);
    foreach (string f in Directory.EnumerateFiles(folder, pattern))
        File.Delete(f);
}
