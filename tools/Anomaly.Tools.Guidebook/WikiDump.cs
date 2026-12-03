using System.IO;
using System.Text.Json;

namespace Anomaly.Tools.Guidebook;

/// <summary>One page of the dump's index.json.</summary>
public sealed record WikiPage(string Title, string Url, string Modified, string HtmlFile, IReadOnlyList<string> Categories);

/// <summary>One file of the dump's images-index.json.</summary>
public sealed record WikiImage(string Name, string File, int Width, int Height, string Mime);

/// <summary>
/// The scraped wiki (tg-wiki-dump, outside the repository): index.json (pages, categories, last edit), redirects.json,
/// curation.json (only the pages marked keep are used), html/*.html (the rendered pages) and images/ with
/// images-index.json.
/// </summary>
public sealed class WikiDump
{
    public string Root { get; }
    /// <summary>The kept pages, sorted by title.</summary>
    public List<WikiPage> Pages { get; } = new();
    /// <summary>Redirect title to its target ("Title" or "Title#Anchor").</summary>
    public Dictionary<string, string> Redirects { get; } = new(StringComparer.Ordinal);
    /// <summary>Image file name to its entry.</summary>
    public Dictionary<string, WikiImage> Images { get; } = new(StringComparer.Ordinal);

    public WikiDump(string root)
    {
        Root = root;
        var keep = new HashSet<string>(StringComparer.Ordinal);
        using (JsonDocument cur = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "curation.json"))))
            foreach (JsonElement e in cur.RootElement.EnumerateArray())
                if (Str(e, "verdict") == "keep")
                    keep.Add(Str(e, "title"));

        using (JsonDocument ix = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "index.json"))))
            foreach (JsonElement e in ix.RootElement.EnumerateArray())
            {
                string title = Str(e, "title");
                string html = Str(e, "html");
                if (!keep.Contains(title) || string.IsNullOrEmpty(html))
                    continue;
                var cats = new List<string>();
                if (e.TryGetProperty("categories", out JsonElement c) && c.ValueKind == JsonValueKind.Array)
                    cats.AddRange(c.EnumerateArray().Select(x => x.GetString()));
                string modified = Str(e, "last_modified") ?? "";
                Pages.Add(new WikiPage(title, Str(e, "url"), modified.Length >= 10 ? modified.Substring(0, 10) : "", html, cats));
            }
        Pages.Sort((a, b) => string.CompareOrdinal(a.Title, b.Title));

        using (JsonDocument rd = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "redirects.json"))))
            foreach (JsonProperty p in rd.RootElement.EnumerateObject())
                Redirects[p.Name] = p.Value.GetString();

        string imagesIndex = Path.Combine(root, "images-index.json");
        if (File.Exists(imagesIndex))
            using (JsonDocument im = JsonDocument.Parse(File.ReadAllText(imagesIndex)))
                foreach (JsonElement e in im.RootElement.EnumerateArray())
                {
                    string name = Str(e, "name");
                    Images[name] = new WikiImage(name, Str(e, "file"), Num(e, "width"), Num(e, "height"), Str(e, "mime") ?? "");
                }
    }

    public string ReadHtml(WikiPage page) => File.ReadAllText(Path.Combine(Root, page.HtmlFile));

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
}
