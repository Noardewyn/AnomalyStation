using System.Linq;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>One downloaded wiki page: its title, address, last edit (yyyy-MM-dd), rendered HTML and categories.</summary>
public sealed record WikiPage(string Title, string Url, string Modified, string Html, IReadOnlyList<string> Categories);

/// <summary>
/// Makes the guidebook's data from the downloaded wiki pages (docs/ai/specs/guidebook.md, "Content"): the contents groups, each
/// page's sections, the redirects as aliases, the links and images resolved, and the attribution line. Engine-free.
/// </summary>
public sealed class GuidebookBuilder
{
    public const int MaxImageSide = 1024;
    public const string Licence = "CC BY-NC-SA 4.0";
    public const string LicenceUrl = "https://creativecommons.org/licenses/by-nc-sa/4.0/";
    public const string Source = "https://wiki.tgstation13.org/";

    /// <summary>The contents groups in order (the mockup's, without the groups the curation emptied; the game's own pages come in the client).</summary>
    public static readonly string[] Groups =
        { "Guides", "Jobs", "Game modes and antagonists", "Chemistry", "Species", "Objects", "Locations", "More" };

    private readonly IReadOnlyList<WikiPage> _pages;
    private readonly IReadOnlyDictionary<string, string> _redirects;
    private readonly Dictionary<string, WikiPage> _byTitle = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LinkTarget> _aliases = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Per page, its aliases: the redirect's title and the anchor it points at.</summary>
    private readonly Dictionary<string, List<(string Alias, string Anchor)>> _aliasesOf = new(StringComparer.Ordinal);

    /// <param name="pages">The downloaded pages, sorted by title.</param>
    /// <param name="redirects">Redirect title to its target ("Title" or "Title#Anchor").</param>
    public GuidebookBuilder(IReadOnlyList<WikiPage> pages, IReadOnlyDictionary<string, string> redirects)
    {
        _pages = pages;
        _redirects = redirects;
        foreach (WikiPage p in pages)
            _byTitle[p.Title] = p;
        foreach ((string from, string to) in redirects.OrderBy(kv => kv.Key, StringComparer.Ordinal))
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
            to = _redirects.TryGetValue(title, out string next) ? next : null;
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

    public const int MaxNameLength = 100;

    private static readonly Regex Reserved = new(@"^(?:CON|PRN|AUX|NUL|COM\d|LPT\d)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// A file name stem made of letters, digits, ".", "_" and "-" only, at most 100 long, never "." or ".." or a name Windows keeps for a
    /// device ("CON", "NUL" and the like, which no file can have): the cache's files are named after downloaded titles.
    /// </summary>
    public static string SafeName(string s)
    {
        string name = Regex.Replace(s ?? "", @"[^A-Za-z0-9._-]", "_");
        if (name.Length > MaxNameLength)
            name = name.Substring(0, MaxNameLength);
        // checked on the cut name, and the "_" kept within the length: SafeName of its own result changes nothing
        bool unsafeName = name.Length == 0 || name.Trim('.').Length == 0 || Reserved.IsMatch(name.Split('.')[0]);
        return unsafeName ? "_" + name.Substring(0, Math.Min(name.Length, MaxNameLength - 1)) : name;
    }

    public static string Foot(WikiPage page) =>
        $"From the /tg/station wiki: \"{page.Title}\" ({page.Url}). Licensed under {Licence} ({LicenceUrl}); wording unchanged, formatted for the game.";

    /// <summary>
    /// The full-size station maps are left out (the game has its own minimap): a picture on a page of the wiki's Maps
    /// category (Maps, MetaStation, The North Star, Tramstation) whose both sides are 1,000 pixels or more. The logos and
    /// small reference pictures of those pages stay.
    /// </summary>
    public static bool IsStationMap(int width, int height, IEnumerable<WikiPage> shownOn) =>
        Math.Min(width, height) >= 1000 && shownOn.Any(p => p.Categories.Contains("Maps"));

    /// <summary>The wiki files a page shows (its file names as the converter reads them). Throws as the converter does on a page it cannot read.</summary>
    public static HashSet<string> ImagesOf(WikiPage page)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        new PageConverter(page.Title, (_, _) => null, name =>
        {
            names.Add(name);
            return null;
        }).Convert(page.Html);
        return names;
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
    /// <param name="downloaded">The day the pages were downloaded, yyyy-MM-dd.</param>
    /// <param name="cancel">Checked before each page (the download's Cancel while it writes).</param>
    public (GuidebookIndex Index, List<GuidebookPage> Pages) BuildPages(IReadOnlyDictionary<string, ImageRef> images, string downloaded,
        System.Threading.CancellationToken cancel = default)
    {
        GuidebookIndex index = BuildIndex(downloaded);
        var pages = new List<GuidebookPage>();
        foreach (WikiPage wiki in _pages)
        {
            cancel.ThrowIfCancellationRequested();
            pages.Add(BuildPage(wiki, images));
        }
        FixAnchors(index, pages, cancel);
        return (index, pages);
    }

    /// <summary>The contents: every page's title, file name, group, address and last edit (the pages need no text for it), and the redirects.</summary>
    /// <param name="downloaded">The day the contents were downloaded, yyyy-MM-dd.</param>
    public GuidebookIndex BuildIndex(string downloaded)
    {
        var index = new GuidebookIndex
        {
            Source = Source,
            Licence = Licence,
            LicenceUrl = LicenceUrl,
            Scraped = downloaded,
            Groups = Groups.ToList(),
            Redirects = new Dictionary<string, string>(_redirects, StringComparer.Ordinal),
        };
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WikiPage wiki in _pages)
        {
            string stem = SafeName(wiki.Title), file = stem;
            for (int n = 2; !files.Add(file); n++)
            {
                string suffix = "_" + n; // within the name's length, so GuidebookData.Load takes it
                file = stem.Substring(0, Math.Min(stem.Length, MaxNameLength - suffix.Length)) + suffix;
            }
            index.Pages.Add(new GuidebookPageInfo
            {
                Title = wiki.Title,
                File = file,
                Group = GroupOf(wiki.Categories),
                Url = wiki.Url,
                Modified = wiki.Modified,
            });
        }
        return index;
    }

    /// <summary>One page converted: its sections with links and pictures resolved, the redirects to it as aliases, and its attribution.</summary>
    public GuidebookPage BuildPage(WikiPage wiki, IReadOnlyDictionary<string, ImageRef> images)
    {
        var conv = new PageConverter(wiki.Title, Resolve, name => images.TryGetValue(name, out ImageRef r) ? r : null);
        var page = new GuidebookPage { Title = wiki.Title, Foot = Foot(wiki), Sections = conv.Convert(wiki.Html) };
        if (page.Sections.Count == 0)
            page.Sections.Add(new GuidebookSection());
        if (_aliasesOf.TryGetValue(wiki.Title, out var aliases))
        {
            var anchors = new Anchors(page.Sections.Select(x => x.Anchor));
            var sectionOf = new Dictionary<string, GuidebookSection>(StringComparer.Ordinal);
            foreach (GuidebookSection section in page.Sections)
                sectionOf.TryAdd(section.Anchor, section);
            foreach ((string alias, string anchor) in aliases)
            {
                // the section the alias names by its anchor (as Anchors finds it), else the page's first section
                string real = string.IsNullOrEmpty(anchor) ? null : anchors.Real(anchor);
                (real != null ? sectionOf[real] : page.Sections[0]).Aliases.Add(alias);
            }
        }
        return page;
    }

    private static readonly Regex LinkTag = new(@"\[url=(gb:[^\]]*)\]", RegexOptions.Compiled);

    /// <summary>
    /// A link's anchor as the section it names writes it, once every page is made: the anchor as written, else its MediaWiki legacy decoding
    /// (<see cref="PageConverter.DecodeLegacyAnchor"/>: "AI_Upload.2FCyborg_Upload" is "AI_Upload/Cyborg_Upload"), else either of those in
    /// another case. An anchor no section of the page has (a table row's, a list item's) is left as it is.
    /// </summary>
    public static void FixAnchors(GuidebookIndex index, IReadOnlyList<GuidebookPage> pages, System.Threading.CancellationToken cancel = default)
    {
        // each page's anchors looked up once (a set and a dictionary), so links times headings is never scanned
        var anchors = new Dictionary<string, Anchors>(StringComparer.Ordinal);
        for (int i = 0; i < pages.Count; i++)
            anchors[index.Pages[i].Title] = new Anchors(pages[i].Sections.Select(s => s.Anchor));
        foreach (GuidebookPage page in pages)
        {
            cancel.ThrowIfCancellationRequested();
            foreach (GuidebookSection section in page.Sections)
            {
                section.Text = LinkTag.Replace(section.Text, m =>
                {
                    if (!GuidebookData.TryParseLink(m.Groups[1].Value, out string title, out string anchor) || anchor.Length == 0
                        || !anchors.TryGetValue(title, out Anchors own))
                        return m.Value;
                    string real = own.Real(anchor);
                    return real == null || real == anchor ? m.Value : "[url=" + PageConverter.LinkValue(new LinkTarget(title, real)) + "]";
                });
            }
        }
    }

    /// <summary>The page's own anchor that <paramref name="anchor"/> means (see <see cref="FixAnchors"/>); null when it names none of them.</summary>
    public static string RealAnchor(IReadOnlyList<string> own, string anchor) => new Anchors(own).Real(anchor);

    /// <summary>A page's section anchors, to find the one a link's anchor means in constant time (see <see cref="FixAnchors"/>).</summary>
    public sealed class Anchors
    {
        private readonly HashSet<string> _exact = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _anyCase = new(StringComparer.OrdinalIgnoreCase); // the first anchor of each spelling

        public Anchors(IEnumerable<string> own)
        {
            foreach (string a in own)
                if (!string.IsNullOrEmpty(a))
                {
                    _exact.Add(a);
                    _anyCase.TryAdd(a, a);
                }
        }

        /// <summary>The anchor as written, else its legacy decoding, else either in another case; null when none of the page's.</summary>
        public string Real(string anchor)
        {
            string legacy = PageConverter.DecodeLegacyAnchor(anchor);
            foreach (string wanted in new[] { anchor, legacy })
                if (wanted != null && _exact.Contains(wanted))
                    return wanted;
            foreach (string wanted in new[] { anchor, legacy })
                if (wanted != null && _anyCase.TryGetValue(wanted, out string found))
                    return found;
            return null;
        }
    }
}
