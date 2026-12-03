using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Tools.Guidebook;

/// <summary>An image to write: the wiki file, where it is read and written, its size and the size it is scaled to.</summary>
public sealed record ImagePlan(string Name, string Source, string Output, int Width, int Height, int TargetWidth, int TargetHeight);

/// <summary>
/// Makes the guidebook's data from the kept pages of a wiki dump (docs/ai/specs/guidebook.md, "Content"): the contents
/// groups, each page's sections, the redirects as aliases, the links and images resolved, and the licence line.
/// </summary>
public sealed class GuidebookBuilder
{
    public const string AssetFolder = "tg-wiki";
    public const string ImageResPath = "res://assets/" + AssetFolder + "/images/";
    public const int MaxImageSide = 1024;
    public const string Licence = "CC BY-NC-SA 4.0";
    public const string LicenceUrl = "https://creativecommons.org/licenses/by-nc-sa/4.0/";
    public const string Source = "https://wiki.tgstation13.org/";

    /// <summary>The contents groups in order (the mockup's, without the groups the curation emptied; the game's own pages come in the client).</summary>
    public static readonly string[] Groups =
        { "Guides", "Jobs", "Game modes and antagonists", "Chemistry", "Species", "Objects", "Locations", "More" };

    private readonly WikiDump _dump;
    private readonly Dictionary<string, WikiPage> _byTitle = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LinkTarget> _aliases = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Per page, its aliases: the redirect's title and the anchor it points at.</summary>
    private readonly Dictionary<string, List<(string Alias, string Anchor)>> _aliasesOf = new(StringComparer.Ordinal);

    public GuidebookBuilder(WikiDump dump)
    {
        _dump = dump;
        foreach (WikiPage p in dump.Pages)
            _byTitle[p.Title] = p;
        foreach ((string from, string to) in dump.Redirects.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            LinkTarget? t = FollowRedirect(to);
            if (t == null)
                continue;
            _aliases[from] = t.Value;
            if (!_aliasesOf.TryGetValue(t.Value.Title, out var list))
                _aliasesOf[t.Value.Title] = list = new List<(string, string)>();
            list.Add((from, t.Value.Anchor));
        }
    }

    /// <summary>The kept page a redirect's target names, following up to five redirects; null when it leads out of the guidebook.</summary>
    private LinkTarget? FollowRedirect(string to)
    {
        for (int hop = 0; hop < 5 && to != null; hop++)
        {
            int h = to.IndexOf('#');
            string title = (h < 0 ? to : to.Substring(0, h)).Replace('_', ' ').Trim();
            string anchor = h < 0 ? "" : to.Substring(h + 1).Replace(' ', '_');
            if (_byTitle.TryGetValue(title, out WikiPage page))
                return new LinkTarget(page.Title, anchor);
            to = _dump.Redirects.TryGetValue(title, out string next) ? next : null;
        }
        return null;
    }

    /// <summary>A link's target in the guidebook: the page itself, else the page a redirect of that name leads to.</summary>
    public LinkTarget? Resolve(string title, string anchor)
    {
        if (_byTitle.TryGetValue(title, out WikiPage page))
            return new LinkTarget(page.Title, anchor);
        if (_aliases.TryGetValue(title, out LinkTarget alias))
            return new LinkTarget(alias.Title, string.IsNullOrEmpty(anchor) ? alias.Anchor : anchor);
        return null;
    }

    public static string GroupOf(IReadOnlyList<string> categories)
    {
        if (categories.Contains("Guides")) return "Guides";
        if (categories.Contains("Jobs")) return "Jobs";
        if (categories.Contains("Game Modes")) return "Game modes and antagonists";
        if (categories.Contains("Chemistry")) return "Chemistry";
        if (categories.Contains("Races")) return "Species";
        if (categories.Contains("Objects")) return "Objects";
        if (categories.Contains("Locations")) return "Locations";
        return "More";
    }

    /// <summary>A file name made of letters, digits, ".", "_" and "-" only.</summary>
    public static string SafeName(string s) => Regex.Replace(s, @"[^A-Za-z0-9._-]", "_");

    public static string Foot(WikiPage page) =>
        $"From the /tg/station wiki: \"{page.Title}\" ({page.Url}). Licensed under {Licence} ({LicenceUrl}); wording unchanged, formatted for the game.";

    /// <summary>
    /// The full-size station maps are left out (the game has its own minimap): a picture on a page of the wiki's Maps
    /// category (Maps, MetaStation, The North Star, Tramstation) whose both sides are 1,000 pixels or more. The logos and
    /// small reference pictures of those pages stay.
    /// </summary>
    public static bool IsStationMap(WikiImage image, IEnumerable<WikiPage> shownOn) =>
        Math.Min(image.Width, image.Height) >= 1000 && shownOn.Any(p => p.Categories.Contains("Maps"));

    /// <summary>The images the kept pages show (pass one over the pages), maps and files the dump lacks left out, each with its output name and size.</summary>
    public List<ImagePlan> PlanImages()
    {
        var shownOn = new Dictionary<string, List<WikiPage>>(StringComparer.Ordinal);
        foreach (WikiPage page in _dump.Pages)
        {
            var conv = new PageConverter(page.Title, Resolve, name =>
            {
                if (!shownOn.TryGetValue(name, out var list))
                    shownOn[name] = list = new List<WikiPage>();
                if (!list.Contains(page)) list.Add(page);
                return null;
            });
            conv.Convert(_dump.ReadHtml(page));
        }
        var plans = new List<ImagePlan>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in shownOn.Keys.OrderBy(n => n, StringComparer.Ordinal))
        {
            if (!_dump.Images.TryGetValue(name, out WikiImage img) || img.Width <= 0 || img.Height <= 0)
                continue;
            string source = Path.Combine(_dump.Root, img.File);
            if (!File.Exists(source) || IsStationMap(img, shownOn[name]))
                continue;
            string stem = SafeName(Path.GetFileNameWithoutExtension(name));
            string output = stem + ".png";
            for (int n = 2; !taken.Add(output); n++)
                output = $"{stem}_{n}.png";
            (int tw, int th) = TargetSize(img.Width, img.Height);
            plans.Add(new ImagePlan(name, source, output, img.Width, img.Height, tw, th));
        }
        return plans;
    }

    /// <summary>At most <see cref="MaxImageSide"/> on the long side, the shape kept.</summary>
    public static (int W, int H) TargetSize(int w, int h)
    {
        int longSide = Math.Max(w, h);
        if (longSide <= MaxImageSide)
            return (w, h);
        double scale = (double)MaxImageSide / longSide;
        return (Math.Max(1, (int)Math.Round(w * scale)), Math.Max(1, (int)Math.Round(h * scale)));
    }

    /// <summary>The contents and every page; <paramref name="images"/> maps a wiki file name to the written image.</summary>
    public (GuidebookIndex Index, List<GuidebookPage> Pages) BuildPages(IReadOnlyDictionary<string, ImageRef> images, string scraped)
    {
        var index = new GuidebookIndex
        {
            Source = Source,
            Licence = Licence,
            LicenceUrl = LicenceUrl,
            Scraped = scraped,
            Groups = Groups.ToList(),
        };
        var pages = new List<GuidebookPage>();
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WikiPage wiki in _dump.Pages)
        {
            string file = SafeName(wiki.Title);
            for (int n = 2; !files.Add(file); n++)
                file = SafeName(wiki.Title) + "_" + n;
            index.Pages.Add(new GuidebookPageInfo
            {
                Title = wiki.Title,
                File = file,
                Group = GroupOf(wiki.Categories),
                Url = wiki.Url,
                Modified = wiki.Modified,
            });
            var conv = new PageConverter(wiki.Title, Resolve, name => images.TryGetValue(name, out ImageRef r) ? r : null);
            var page = new GuidebookPage { Title = wiki.Title, Foot = Foot(wiki), Sections = conv.Convert(_dump.ReadHtml(wiki)) };
            if (page.Sections.Count == 0)
                page.Sections.Add(new GuidebookSection());
            if (_aliasesOf.TryGetValue(wiki.Title, out var aliases))
                foreach ((string alias, string anchor) in aliases)
                    SectionFor(page, anchor).Aliases.Add(alias);
            pages.Add(page);
        }
        FixAnchors(index, pages);
        return (index, pages);
    }

    private static readonly Regex LinkTag = new(@"\[url=(gb:[^\]]*)\]", RegexOptions.Compiled);

    /// <summary>
    /// A link's anchor as the section it names writes it, once every page is made: the anchor as written, else its MediaWiki legacy decoding
    /// (<see cref="PageConverter.DecodeLegacyAnchor"/>: "AI_Upload.2FCyborg_Upload" is "AI_Upload/Cyborg_Upload"), else either of those in
    /// another case. An anchor no section of the page has (a table row's, a list item's) is left as it is.
    /// </summary>
    public static void FixAnchors(GuidebookIndex index, IReadOnlyList<GuidebookPage> pages)
    {
        var anchors = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        for (int i = 0; i < pages.Count; i++)
            anchors[index.Pages[i].Title] = pages[i].Sections.Select(s => s.Anchor).Where(a => a.Length > 0).ToList();
        foreach (GuidebookSection section in pages.SelectMany(p => p.Sections))
        {
            section.Text = LinkTag.Replace(section.Text, m =>
            {
                if (!GuidebookData.TryParseLink(m.Groups[1].Value, out string title, out string anchor) || anchor.Length == 0
                    || !anchors.TryGetValue(title, out List<string> own))
                    return m.Value;
                string real = RealAnchor(own, anchor);
                return real == null || real == anchor ? m.Value : "[url=" + PageConverter.LinkValue(new LinkTarget(title, real)) + "]";
            });
        }
    }

    /// <summary>The page's own anchor that <paramref name="anchor"/> means (see <see cref="FixAnchors"/>); null when it names none of them.</summary>
    public static string RealAnchor(IReadOnlyList<string> own, string anchor)
    {
        string legacy = PageConverter.DecodeLegacyAnchor(anchor);
        foreach (string wanted in new[] { anchor, legacy })
            if (own.Contains(wanted, StringComparer.Ordinal))
                return wanted;
        foreach (string wanted in new[] { anchor, legacy })
            if (own.FirstOrDefault(a => string.Equals(a, wanted, StringComparison.OrdinalIgnoreCase)) is string found)
                return found;
        return null;
    }

    /// <summary>The section an alias names by its anchor (as <see cref="RealAnchor"/> finds it), else the page's first section.</summary>
    private static GuidebookSection SectionFor(GuidebookPage page, string anchor)
    {
        if (!string.IsNullOrEmpty(anchor) && RealAnchor(page.Sections.Select(s => s.Anchor).ToList(), anchor) is string real)
            return page.Sections.First(s => s.Anchor == real);
        return page.Sections[0];
    }

    /// <summary>The folder's licence notice (docs/ai/specs/guidebook.md: the wiki's text and images apart, under their own licence).</summary>
    public static string LicenceText(string scraped)
    {
        var sb = new StringBuilder();
        sb.AppendLine("The /tg/station wiki in the guidebook");
        sb.AppendLine();
        sb.AppendLine("Everything in this folder (index.json, pages/ and images/) is the text and the images of the /tg/station 13");
        sb.AppendLine($"wiki ({Source}), by the wiki's contributors, scraped on {scraped}. Each page names its wiki page and");
        sb.AppendLine("address at its foot; its authors are listed in that page's history on the wiki.");
        sb.AppendLine();
        sb.AppendLine($"Licence: Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International ({Licence}),");
        sb.AppendLine($"{LicenceUrl} (full legal code: https://creativecommons.org/licenses/by-nc-sa/4.0/legalcode).");
        sb.AppendLine("The wiki states this licence for all its content (https://wiki.tgstation13.org/TG13:Privacy_policy); it");
        sb.AppendLine("records no other licence for its images, which this licence covers here.");
        sb.AppendLine();
        sb.AppendLine("Changes made: the wording is unchanged. The pages were converted from the wiki's HTML to Godot BBCode (the");
        sb.AppendLine("wiki's styles, scripts and edit links removed; links to pages not in the guidebook shown as plain text), and");
        sb.AppendLine("the images were scaled down to at most 1,024 pixels on the long side, animated GIFs reduced to their first");
        sb.AppendLine("frame, sprites and pixel art saved as PNG and screenshots and photos as lossy WebP; full-size station maps");
        sb.AppendLine("were left out. The files are made by tools/Anomaly.Tools.Guidebook. When the game draws a table, it drops the");
        sb.AppendLine("columns that are empty in every row and shows a row with a single filled cell as a line of its own below");
        sb.AppendLine("the table.");
        sb.AppendLine();
        sb.AppendLine("This licence is not the licence of the rest of the repository (the code is under the GNU AGPL v3, see");
        sb.AppendLine("LICENSE; the art under CC BY-SA 3.0, see LICENSE-ASSETS). It forbids commercial use of this folder's");
        sb.AppendLine("content. No file outside this folder copies from it. Neither the /tg/station wiki nor its contributors");
        sb.AppendLine("endorse this project.");
        return sb.ToString();
    }
}
