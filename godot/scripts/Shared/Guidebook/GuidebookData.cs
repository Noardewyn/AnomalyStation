using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared.Guidebook;

// The guidebook's data (docs/ai/specs/guidebook.md). Engine-free: compiled into the client and into tests/Anomaly.Server.Tests.
//
// The /tg/station wiki's pages are downloaded by the player's game when the player asks (WikiDownloader) into the guidebook's cache
// folder in the user data folder: wiki/index.json (a GuidebookIndex: the contents, downloaded first) and wiki/pages/<file>.json (one
// GuidebookPage each, downloaded when the player opens the page and asks for it), with the pictures in wiki/images/. A page is its sections, each a RichTextLabel's BBCode: [b] [i] [u] [s] [code], [ul]/[ol type=1]
// lists, [indent], [table=N] with [cell]s, images as [img width=W height=H]<GuidebookImages.ResPrefix><name>.png[/img] (.webp for
// screenshots and photos) and links between pages as [url=gb:<page title>#<anchor>]; a literal "[" is [lb].

/// <summary>The contents: the source, the licence and every page in its group.</summary>
public sealed class GuidebookIndex
{
    public string Source { get; set; }
    public string Licence { get; set; }
    public string LicenceUrl { get; set; }
    /// <summary>The day the wiki was downloaded, yyyy-MM-dd.</summary>
    public string Scraped { get; set; }
    /// <summary>The pages the download could not read, each "Title: why".</summary>
    public List<string> Skipped { get; set; } = new();
    /// <summary>The contents groups in their order.</summary>
    public List<string> Groups { get; set; } = new();
    /// <summary>Every page, sorted by title.</summary>
    public List<GuidebookPageInfo> Pages { get; set; } = new();
    /// <summary>The wiki's redirects to the listed pages (title to "Title" or "Title#Anchor"): a page downloaded later resolves its links and aliases with them.</summary>
    public Dictionary<string, string> Redirects { get; set; } = new();
}

/// <summary>One page of the contents.</summary>
public sealed class GuidebookPageInfo
{
    public string Title { get; set; }
    /// <summary>The page's file name under pages/, without ".json".</summary>
    public string File { get; set; }
    public string Group { get; set; }
    /// <summary>The page on the wiki.</summary>
    public string Url { get; set; }
    /// <summary>The page's last edit on the wiki, yyyy-MM-dd.</summary>
    public string Modified { get; set; }
}

/// <summary>One page: its sections and its foot (the source and licence line).</summary>
public sealed class GuidebookPage
{
    public string Title { get; set; }
    /// <summary>The attribution: the wiki page, its address and the licence.</summary>
    public string Foot { get; set; }
    public List<GuidebookSection> Sections { get; set; } = new();
    /// <summary>How many pictures the page shows that are not downloaded yet: its text is downloaded first, its pictures when the player asks on it.</summary>
    public int MissingPictures { get; set; }
    /// <summary>A page the contents list whose text is not downloaded yet (one empty section, so its title is still searched).</summary>
    [JsonIgnore]
    public bool NotDownloaded { get; set; }
}

/// <summary>One section: the text before the first heading (no heading, level 0) or a heading and the text up to the next.</summary>
public sealed class GuidebookSection
{
    public string Heading { get; set; } = "";
    /// <summary>1 to 4 as the wiki's h1 to h4; 0 for the page's opening text.</summary>
    public int Level { get; set; }
    /// <summary>The wiki's anchor of the heading (links name it after "#"), empty for the opening text.</summary>
    public string Anchor { get; set; } = "";
    /// <summary>The section's body as BBCode.</summary>
    public string Text { get; set; } = "";
    /// <summary>The wiki's redirects to this section (to the page, on the opening section).</summary>
    public List<string> Aliases { get; set; } = new();
}

/// <summary>The loaded guidebook: the contents and every page.</summary>
public sealed class GuidebookData
{
    public const string LinkPrefix = "gb:";

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // the wiki's text stays readable in the files (no \u escapes); the files are data, never put into HTML
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public GuidebookIndex Index { get; }
    /// <summary>The pages in the index's order.</summary>
    public IReadOnlyList<GuidebookPage> Pages { get; }

    public GuidebookData(GuidebookIndex index, IReadOnlyList<GuidebookPage> pages)
    {
        if (index.Pages.Count != pages.Count)
            throw new ArgumentException("one page per index entry");
        Index = index;
        Pages = pages;
    }

    /// <summary>Reads index.json's text and each page's file through <paramref name="readPage"/> (given the page's file name; null: not downloaded yet).</summary>
    public static GuidebookData Parse(string indexJson, Func<string, string> readPage)
    {
        GuidebookIndex index = ParseIndex(indexJson);
        var pages = new List<GuidebookPage>(index.Pages.Count);
        foreach (GuidebookPageInfo info in index.Pages)
        {
            if (readPage(info.File) is not string text)
            {
                pages.Add(new GuidebookPage { Title = info.Title, Foot = "", NotDownloaded = true, Sections = { new GuidebookSection() } });
                continue;
            }
            GuidebookPage page = JsonSerializer.Deserialize<GuidebookPage>(text, Json);
            // a file on disk: every field the window and the search read must be there (JSON's null for a list or a text is not)
            if (page?.Title == null || page.Sections == null || page.Sections.Any(s => s?.Heading == null || s.Anchor == null || s.Text == null
                    || s.Aliases == null || s.Aliases.Any(a => a == null)))
                throw new FormatException("a page with missing fields: " + info.File);
            pages.Add(page);
        }
        return new GuidebookData(index, pages);
    }

    /// <summary>index.json's text, checked: every field the window reads is there, at most <see cref="MaxPages"/> pages, each named by a plain file name.</summary>
    public static GuidebookIndex ParseIndex(string indexJson)
    {
        GuidebookIndex index = JsonSerializer.Deserialize<GuidebookIndex>(indexJson, Json) ?? throw new FormatException("empty index");
        if (index.Pages == null || index.Groups == null || index.Groups.Any(g => g == null) || index.Pages.Count > MaxPages
            || index.Pages.Any(p => p == null || p.Title == null || p.Group == null))
            throw new FormatException("not a guidebook index");
        foreach (GuidebookPageInfo info in index.Pages)
            if (string.IsNullOrEmpty(info.File) || info.File != GuidebookBuilder.SafeName(info.File) || info.File.Trim('.').Length == 0)
                throw new FormatException("a page file name that is not one of the download's: " + info.File);
        index.Skipped ??= new List<string>();
        index.Redirects ??= new Dictionary<string, string>();
        return index;
    }

    /// <summary>Whether the folder holds downloaded wiki pages.</summary>
    public static bool Exists(string folder) => !string.IsNullOrEmpty(folder) && System.IO.File.Exists(System.IO.Path.Combine(folder, "index.json"));

    /// <summary>A guidebook with no wiki pages (the game's own pages are added to it).</summary>
    public static GuidebookData Empty() => new(new GuidebookIndex(), new List<GuidebookPage>());

    /// <summary>The most pages a folder may list (the contents list 324).</summary>
    public const int MaxPages = 2000;

    /// <summary>
    /// Reads a folder a download wrote: the contents and the pages downloaded so far. The files are on the player's disk, so they are read as
    /// carefully as the download wrote them (<see cref="ParseIndex"/>); anything else is a <see cref="FormatException"/>.
    /// </summary>
    public static GuidebookData Load(string folder) =>
        Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "index.json")), file =>
        {
            string path = PageFile(folder, file);
            return System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null;
        });

    /// <summary>A page's file in a download's folder (its name checked by <see cref="ParseIndex"/>).</summary>
    public static string PageFile(string folder, string file) => System.IO.Path.Combine(folder, "pages", file + ".json");

    private static readonly Regex Image = new(@"\[img[^\]]*\].*?\[/img\]", RegexOptions.Compiled);
    private static readonly Regex InlineTag = new(@"\[/?(?:b|i|u|s|code)\]", RegexOptions.Compiled);
    private static readonly Regex OtherTag = new(@"\[/?(?:url|ul|ol|indent|table|cell)(?:[= ][^\]]*)?\]", RegexOptions.Compiled);
    private static readonly Regex Space = new(@"\s+", RegexOptions.Compiled);

    /// <summary>The words of a section's BBCode: images and tags taken out, cells and lines become spaces.</summary>
    public static string Plain(string bbcode)
    {
        if (string.IsNullOrEmpty(bbcode))
            return "";
        string s = Image.Replace(bbcode, " ");
        s = InlineTag.Replace(s, "");
        s = OtherTag.Replace(s, " ");
        s = s.Replace("[lb]", "[");
        return Space.Replace(s, " ").Trim();
    }

    /// <summary>A [url] value the tool wrote (gb:Title#Anchor, each part with "%", "#", "[", "]" and quotes percent-encoded) as its page title and anchor; false for any other value.</summary>
    public static bool TryParseLink(string meta, out string title, out string anchor)
    {
        title = anchor = "";
        if (meta == null || !meta.StartsWith(LinkPrefix, StringComparison.Ordinal))
            return false;
        string rest = meta.Substring(LinkPrefix.Length);
        int hash = rest.IndexOf('#');
        title = Uri.UnescapeDataString(hash < 0 ? rest : rest.Substring(0, hash));
        anchor = hash < 0 ? "" : Uri.UnescapeDataString(rest.Substring(hash + 1));
        return title.Length > 0;
    }

    /// <summary>A literal text as BBCode: "[" becomes [lb].</summary>
    public static string Escape(string text)
    {
        if (text.IndexOf('[') < 0)
            return text;
        var sb = new StringBuilder(text.Length + 8);
        foreach (char c in text)
        {
            if (c == '[') sb.Append("[lb]");
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
