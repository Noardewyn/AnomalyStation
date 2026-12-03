using System.Text;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Tools.Guidebook;

/// <summary>Where a link between wiki pages goes in the guidebook: a page title and an anchor (empty for the page's top).</summary>
public readonly record struct LinkTarget(string Title, string Anchor);

/// <summary>An image as the guidebook shows it: its resource path and its pixel size after the tool scaled it.</summary>
public readonly record struct ImageRef(string Path, int Width, int Height);

/// <summary>
/// Turns one rendered wiki page into the guidebook's sections of BBCode (GuidebookData.cs says what the BBCode holds).
/// The wiki's own styles, scripts, edit links, contents box and hidden text go; its words, emphasis, lists, tables,
/// images and links stay. A link to a guidebook page (redirects resolved by <c>resolveLink</c>) becomes a gb: link; a link
/// to anything else (a page left out, another site, a file) keeps only its text. An image <c>resolveImage</c> does not
/// know is left out with nothing in its place. The page is cut into sections at its h1 to h4 headings, except
/// headings inside a table or list, which stay in their place as bold lines.
/// </summary>
public sealed class PageConverter
{
    private static readonly HashSet<string> InternalNamespaces = new(StringComparer.OrdinalIgnoreCase)
        { "File", "Image", "Media", "Category", "Special", "Template", "User", "User talk", "TG13", "TGMC", "Talk", "MediaWiki", "Help" };

    private static readonly Regex Broken = new("ÿ?�", RegexOptions.Compiled);
    private static readonly Regex EmptyInline = new(@"\[(b|i|u|s|code)\](\s*)\[/\1\]", RegexOptions.Compiled);
    private static readonly Regex EmptyLink = new(@"\[url=[^\]]*\](\s*)\[/url\]", RegexOptions.Compiled);
    private static readonly Regex SpaceBeforeBreak = new(@"[ \t]+\n", RegexOptions.Compiled);

    private readonly string _title;
    private readonly Func<string, string, LinkTarget?> _resolveLink;
    private readonly Func<string, ImageRef?> _resolveImage;

    private readonly List<GuidebookSection> _sections = new();
    private GuidebookSection _section;
    private StringBuilder _sb;
    private bool _lineStart;
    private bool _pendingSpace;
    private int _containerDepth;
    private int _inlineDepth;
    private int _linkDepth;
    private bool _pre;

    /// <param name="title">The page's own title (its in-page links name it).</param>
    /// <param name="resolveLink">A wiki title and anchor to a guidebook page, null when the page is not in the guidebook.</param>
    /// <param name="resolveImage">A wiki file name (as in File:Name.png, spaces as underscores) to the image, null when it is left out.</param>
    public PageConverter(string title, Func<string, string, LinkTarget?> resolveLink, Func<string, ImageRef?> resolveImage)
    {
        _title = title;
        _resolveLink = resolveLink;
        _resolveImage = resolveImage;
    }

    /// <summary>The wiki's text has a few broken byte pairs (BYOND's "\improper" marker, shown as "ÿ" and U+FFFD); they go.</summary>
    public static string Fix(string html) => Broken.Replace(html, "");

    public List<GuidebookSection> Convert(string html)
    {
        _sections.Clear();
        StartSection("", 0, "");
        Children(HtmlParser.Parse(Fix(html)));
        EndSection();
        return new List<GuidebookSection>(_sections);
    }

    private void StartSection(string heading, int level, string anchor)
    {
        _section = new GuidebookSection { Heading = heading, Level = level, Anchor = anchor };
        _sb = new StringBuilder();
        _lineStart = true;
        _pendingSpace = false;
    }

    private void EndSection()
    {
        string text = _sb.ToString();
        string before;
        do
        {
            before = text;
            text = EmptyInline.Replace(text, "$2");
            text = EmptyLink.Replace(text, "$1");
        } while (text != before);
        text = SpaceBeforeBreak.Replace(text, "\n").Trim();
        _section.Text = text;
        if (_section.Heading.Length > 0 || text.Length > 0)
            _sections.Add(_section);
    }

    // ---- output

    private void Text(string t)
    {
        if (_pre)
        {
            _sb.Append(GuidebookData.Escape(t.Replace("\r", "")));
            _lineStart = t.EndsWith('\n');
            return;
        }
        foreach (char c in t)
        {
            if (c is ' ' or '\n' or '\t' or '\r' or '\f') // HTML's collapsible white space (a no-break space stays)
            {
                _pendingSpace = true;
                continue;
            }
            if (_pendingSpace && !_lineStart)
                _sb.Append(' ');
            _pendingSpace = false;
            _lineStart = false;
            if (c == '[') _sb.Append("[lb]");
            else _sb.Append(c);
        }
    }

    private void TrimEnd()
    {
        int n = _sb.Length;
        while (n > 0 && (_sb[n - 1] == ' ' || _sb[n - 1] == '\n')) n--;
        _sb.Length = n;
    }

    private void Break()
    {
        _pendingSpace = false;
        if (_lineStart)
            return;
        while (_sb.Length > 0 && _sb[^1] == ' ') _sb.Length--;
        _sb.Append('\n');
        _lineStart = true;
    }

    private void Raw(string tag) => _sb.Append(tag);

    private void OpenContainer(string tag)
    {
        Break();
        _sb.Append(tag);
        _lineStart = true;
        _containerDepth++;
    }

    private void CloseContainer(string tag)
    {
        TrimEnd();
        _sb.Append(tag);
        _containerDepth--;
        _lineStart = false;
        Break();
    }

    // ---- walking

    private void Children(HtmlNode n)
    {
        foreach (HtmlNode c in n.Children)
            Node(c);
    }

    private void Wrap(HtmlNode n, string open, string close)
    {
        if (_pendingSpace && !_lineStart)
        {
            _sb.Append(' ');
            _pendingSpace = false;
        }
        Raw(open);
        _inlineDepth++;
        Children(n);
        _inlineDepth--;
        Raw(close);
    }

    private static bool Hidden(HtmlNode n)
    {
        string style = n.Attr("style");
        if (style != null && Regex.IsMatch(style, @"display\s*:\s*none", RegexOptions.IgnoreCase))
            return true;
        return n.HasClass("toc") || n.HasClass("mw-editsection");
    }

    private void Node(HtmlNode n)
    {
        if (n.IsText)
        {
            Text(n.Text);
            return;
        }
        if (Hidden(n))
            return;
        switch (n.Tag)
        {
            case "input": case "wbr": case "noscript": case "meta": case "link":
                return;
            case "br":
                if (_pre) { Raw("\n"); _lineStart = true; }
                else Break();
                return;
            case "hr":
                Break();
                return;
            case "h1": case "h2": case "h3": case "h4":
                Heading(n, n.Tag[1] - '0');
                return;
            case "h5": case "h6": case "label":
                Break();
                Wrap(n, "[b]", "[/b]");
                Break();
                return;
            case "p": case "div": case "center": case "figure": case "section": case "article": case "caption": case "nav": case "aside":
                Break();
                Children(n);
                Break();
                return;
            case "figcaption":
                Break();
                Wrap(n, "[i]", "[/i]");
                Break();
                return;
            case "b": case "strong":
                Wrap(n, "[b]", "[/b]");
                return;
            case "i": case "em": case "cite": case "var": case "dfn":
                Wrap(n, "[i]", "[/i]");
                return;
            case "u": case "ins":
                Wrap(n, "[u]", "[/u]");
                return;
            case "s": case "strike": case "del":
                Wrap(n, "[s]", "[/s]");
                return;
            case "code": case "tt": case "kbd": case "samp":
                Wrap(n, "[code]", "[/code]");
                return;
            case "pre":
                Break();
                Raw("[code]");
                bool wasPre = _pre;
                _pre = true;
                _inlineDepth++;
                Children(n);
                _inlineDepth--;
                _pre = wasPre;
                TrimEnd();
                Raw("[/code]");
                _lineStart = false;
                Break();
                return;
            case "ul":
                List(n, "[ul]", "[/ul]");
                return;
            case "ol":
                List(n, "[ol type=1]", "[/ol]");
                return;
            case "li":
                Break();
                Children(n);
                Break();
                return;
            case "dl":
                Break();
                Children(n);
                Break();
                return;
            case "dt":
                Break();
                Wrap(n, "[b]", "[/b]");
                Break();
                return;
            case "dd": case "blockquote":
                OpenContainer("[indent]");
                Children(n);
                CloseContainer("[/indent]");
                return;
            case "table":
                Table(n);
                return;
            case "img":
                Image(n);
                return;
            case "a":
                Link(n);
                return;
            default:
                Children(n); // span, font, abbr, small, big, sub, sup, bdi, form, tbody and the like: their content only
                return;
        }
    }

    private void List(HtmlNode n, string open, string close)
    {
        if (!n.Descendants().Any(d => d.IsText && d.Text.Trim().Length > 0 || d.Tag == "img"))
            return;
        OpenContainer(open);
        Children(n);
        CloseContainer(close);
    }

    private void Heading(HtmlNode n, int level)
    {
        if (_containerDepth > 0 || _inlineDepth > 0 || _linkDepth > 0)
        {
            Break();
            Wrap(n, "[b]", "[/b]");
            Break();
            return;
        }
        HtmlNode headline = n.Descendants().FirstOrDefault(d => d.HasClass("mw-headline"));
        string text = n.InnerText();
        string anchor = headline?.Attr("id") ?? n.Attr("id") ?? text.Replace(' ', '_');
        EndSection();
        StartSection(text, level, anchor);
    }

    // ---- links

    private void Link(HtmlNode n)
    {
        string href = n.Attr("href");
        if (href != null && href.Contains("Special:Upload", StringComparison.OrdinalIgnoreCase))
            return; // a file the wiki does not have: nothing in its place
        LinkTarget? target = _linkDepth == 0 && href != null ? Target(href) : null;
        if (target == null)
        {
            Children(n);
            return;
        }
        _linkDepth++;
        Wrap(n, "[url=" + LinkValue(target.Value) + "]", "[/url]");
        _linkDepth--;
    }

    /// <summary>
    /// The link's meta value: gb:Title#Anchor, with "%", "#", "[", "]" and the quotes percent-encoded inside each part (Godot's BBCode reads a
    /// quote in a tag as the start of a quoted value and looks for its end in the text after it, which breaks the tags that follow).
    /// </summary>
    public static string LinkValue(LinkTarget t) =>
        GuidebookData.LinkPrefix + EncodePart(t.Title) + (string.IsNullOrEmpty(t.Anchor) ? "" : "#" + EncodePart(t.Anchor));

    private static string EncodePart(string s) =>
        s.Replace("%", "%25").Replace("#", "%23").Replace("[", "%5B").Replace("]", "%5D").Replace("'", "%27").Replace("\"", "%22");

    private LinkTarget? Target(string href)
    {
        if (href.StartsWith('#'))
            return href.Length > 1 ? new LinkTarget(_title, Anchor(href.Substring(1))) : null;
        string path;
        Match m = Regex.Match(href, @"^https?://(?:wiki\.)?tgstation13\.org(?:/wiki)?/(.+)$", RegexOptions.IgnoreCase);
        if (m.Success)
            path = m.Groups[1].Value;
        else if (href.StartsWith('/') && !href.StartsWith("//", StringComparison.Ordinal))
            path = href.StartsWith("/wiki/", StringComparison.OrdinalIgnoreCase) ? href.Substring(6) : href.Substring(1);
        else
            return null; // another site
        if (path.Length == 0 || path.StartsWith("index.php", StringComparison.OrdinalIgnoreCase) || path.StartsWith("images/", StringComparison.OrdinalIgnoreCase))
            return null;
        int q = path.IndexOf('?');
        if (q >= 0) path = path.Substring(0, q);
        string anchor = "";
        int h = path.IndexOf('#');
        if (h >= 0)
        {
            anchor = Anchor(path.Substring(h + 1));
            path = path.Substring(0, h);
        }
        string title = Decode(path).Replace('_', ' ').Trim();
        int colon = title.IndexOf(':');
        if (colon > 0 && InternalNamespaces.Contains(title.Substring(0, colon)))
            return null;
        return _resolveLink(title, anchor);
    }

    private static string Anchor(string a) => Decode(a).Replace(' ', '_');

    /// <summary>
    /// MediaWiki's legacy anchor encoding decoded: ".XX" is the byte XX in hex ("Captain.27s" is "Captain's", "Soups_.26_Stews" is
    /// "Soups_&amp;_Stews"); text that is no such sequence stays. The builder tries it only when the anchor as written names no section.
    /// </summary>
    public static string DecodeLegacyAnchor(string anchor)
    {
        if (string.IsNullOrEmpty(anchor) || !Regex.IsMatch(anchor, @"\.[0-9A-Fa-f]{2}"))
            return anchor;
        string percent = Regex.Replace(anchor.Replace("%", "%25"), @"\.([0-9A-Fa-f]{2})", "%$1");
        return Decode(percent);
    }

    private static string Decode(string s)
    {
        try { return Uri.UnescapeDataString(s); }
        catch (UriFormatException) { return s; }
    }

    // ---- images

    private void Image(HtmlNode n)
    {
        string name = ImageName(n);
        if (name == null)
            return;
        ImageRef? found = _resolveImage(name);
        if (found == null)
            return;
        ImageRef img = found.Value;
        int w = Int(n.Attr("width")), h = Int(n.Attr("height"));
        if (w <= 0 && h <= 0) { w = img.Width; h = img.Height; }
        else if (w <= 0) w = Math.Max(1, (int)Math.Round((double)h * img.Width / img.Height));
        else if (h <= 0) h = Math.Max(1, (int)Math.Round((double)w * img.Height / img.Width));
        if (w > img.Width) // shown no larger than the scaled-down picture
        {
            h = Math.Max(1, (int)Math.Round((double)h * img.Width / w));
            w = img.Width;
        }
        if (_pendingSpace && !_lineStart)
        {
            _sb.Append(' ');
            _pendingSpace = false;
        }
        Raw($"[img width={w} height={h}]{img.Path}[/img]");
        _lineStart = false;
    }

    private static int Int(string s) => int.TryParse(s, out int v) ? v : 0;

    /// <summary>The wiki file an img shows: the File: link around it, else its src (a thumbnail's src names the file before its size).</summary>
    public static string ImageName(HtmlNode img)
    {
        for (HtmlNode p = img.Parent; p != null && p.Tag != "#root"; p = p.Parent)
        {
            if (p.Tag != "a") continue;
            string href = p.Attr("href") ?? "";
            int f = href.IndexOf("/File:", StringComparison.OrdinalIgnoreCase);
            if (f >= 0)
                return NormalizeFileName(href.Substring(f + 6));
            break;
        }
        string src = img.Attr("src");
        if (string.IsNullOrEmpty(src))
            return null;
        int qs = src.IndexOf('?');
        if (qs >= 0) src = src.Substring(0, qs);
        string[] parts = src.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return null;
        int thumb = Array.IndexOf(parts, "thumb");
        string file = thumb >= 0 && parts.Length >= thumb + 5 ? parts[thumb + 3] : parts[^1];
        return NormalizeFileName(file);
    }

    /// <summary>A wiki file name as the image index has it: decoded, spaces as underscores, the first letter upper case.</summary>
    public static string NormalizeFileName(string name)
    {
        int h = name.IndexOfAny(new[] { '#', '?' });
        if (h >= 0) name = name.Substring(0, h);
        name = Decode(name).Replace(' ', '_');
        return name.Length == 0 ? null : char.ToUpperInvariant(name[0]) + name.Substring(1);
    }

    // ---- tables

    private sealed class Cell
    {
        public HtmlNode Node;
        public bool Header;
    }

    private void Table(HtmlNode table)
    {
        // rows of this table (not of tables inside it) and the caption
        var rows = new List<HtmlNode>();
        HtmlNode caption = null;
        foreach (HtmlNode c in table.Children)
        {
            if (c.IsText || Hidden(c)) continue;
            if (c.Tag == "tr") rows.Add(c);
            else if (c.Tag == "caption") caption = c;
            else if (c.Tag is "tbody" or "thead" or "tfoot")
                rows.AddRange(c.Children.Where(r => r.Tag == "tr" && !Hidden(r)));
        }
        // the grid: a cell that spans rows or columns keeps its content in its first place, the others stay empty
        var grid = new Dictionary<(int, int), Cell>();
        var taken = new HashSet<(int, int)>();
        int columns = 0;
        for (int r = 0; r < rows.Count; r++)
        {
            int col = 0;
            foreach (HtmlNode cell in rows[r].Children)
            {
                if (cell.Tag != "td" && cell.Tag != "th") continue;
                if (Hidden(cell)) continue;
                while (taken.Contains((r, col))) col++;
                int cs = Math.Clamp(Int(cell.Attr("colspan")), 1, 64);
                int rs = Math.Clamp(Int(cell.Attr("rowspan")), 1, Math.Max(1, rows.Count - r));
                grid[(r, col)] = new Cell { Node = cell, Header = cell.Tag == "th" };
                for (int dr = 0; dr < rs; dr++)
                    for (int dc = 0; dc < cs; dc++)
                        taken.Add((r + dr, col + dc));
                col += cs;
                columns = Math.Max(columns, col);
            }
        }
        if (grid.Count == 0)
            return;
        if (caption != null)
        {
            Break();
            Wrap(caption, "[b]", "[/b]");
            Break();
        }
        OpenContainer($"[table={columns}]");
        for (int r = 0; r < rows.Count; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                Raw("[cell]");
                if (grid.TryGetValue((r, c), out Cell cell))
                {
                    _lineStart = true;
                    _pendingSpace = false;
                    if (cell.Header) Wrap(cell.Node, "[b]", "[/b]");
                    else Children(cell.Node);
                    TrimEnd();
                }
                Raw("[/cell]");
            }
        }
        CloseContainer("[/table]");
    }
}
