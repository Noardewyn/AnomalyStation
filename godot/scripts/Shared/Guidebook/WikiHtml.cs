using System.Linq;
using System.Net;
using System.Text;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>An element or a text run of a parsed page.</summary>
public sealed class HtmlNode
{
    /// <summary>The lower-case tag name; null for text.</summary>
    public string Tag;
    /// <summary>The decoded text of a text node.</summary>
    public string Text;
    public readonly Dictionary<string, string> Attributes = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<HtmlNode> Children = new();
    public HtmlNode Parent;
    /// <summary>How deep below the root (its children are 1).</summary>
    public int Depth;

    public bool IsText => Tag == null;

    public string Attr(string name) => Attributes.TryGetValue(name, out string v) ? v : null;

    public bool HasClass(string cls)
    {
        string c = Attr("class");
        return c != null && c.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(cls);
    }

    /// <summary>The text inside, whitespace collapsed.</summary>
    public string InnerText()
    {
        var sb = new StringBuilder();
        Collect(this, sb);
        return string.Join(' ', sb.ToString().Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static void Collect(HtmlNode n, StringBuilder sb)
    {
        if (n.IsText) { sb.Append(n.Text); return; }
        if (n.Tag == "br") { sb.Append(' '); return; }
        foreach (HtmlNode c in n.Children) Collect(c, sb);
    }

    public IEnumerable<HtmlNode> Descendants()
    {
        foreach (HtmlNode c in Children)
        {
            yield return c;
            foreach (HtmlNode d in c.Descendants()) yield return d;
        }
    }
}

/// <summary>
/// A tolerant HTML parser for the wiki's rendered pages (MediaWiki's parser output): elements, attributes, text with
/// entities decoded; comments, doctype and the bodies of script and style dropped; void elements; an end tag closes up
/// to its open element and a stray one is ignored; a new p, li, dt, dd, tr, td or th closes the open one of its kind.
/// The pages are downloaded, so nothing in them is trusted: elements nest at most <see cref="MaxDepth"/> deep (a deeper one is
/// kept but its content goes beside it), which bounds the recursion of everything that walks the tree.
/// </summary>
public static class HtmlParser
{
    public const int MaxDepth = 128;

    private static readonly HashSet<string> Void = new(StringComparer.Ordinal)
        { "br", "img", "hr", "input", "wbr", "meta", "link", "col", "source", "area", "base", "embed", "param", "track" };

    private static readonly HashSet<string> RawText = new(StringComparer.Ordinal) { "script", "style" };

    // The block elements whose start ends an open paragraph.
    private static readonly HashSet<string> ClosesP = new(StringComparer.Ordinal)
        { "p", "div", "table", "ul", "ol", "dl", "h1", "h2", "h3", "h4", "h5", "h6", "pre", "blockquote", "figure", "hr", "center" };

    public static HtmlNode Parse(string html)
    {
        var root = new HtmlNode { Tag = "#root" };
        HtmlNode current = root;
        int i = 0, n = html.Length;
        var text = new StringBuilder();

        void FlushText()
        {
            if (text.Length == 0) return;
            current.Children.Add(new HtmlNode { Text = WebUtility.HtmlDecode(text.ToString()), Parent = current });
            text.Clear();
        }

        while (i < n)
        {
            char c = html[i];
            if (c != '<')
            {
                text.Append(c);
                i++;
                continue;
            }
            if (string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                FlushText();
                int end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = end < 0 ? n : end + 3;
                continue;
            }
            if (i + 1 < n && html[i + 1] == '!')
            {
                FlushText();
                int end = html.IndexOf('>', i);
                i = end < 0 ? n : end + 1;
                continue;
            }
            bool closing = i + 1 < n && html[i + 1] == '/';
            int nameStart = i + (closing ? 2 : 1);
            int p = nameStart;
            while (p < n && (char.IsLetterOrDigit(html[p]) || html[p] == '-' || html[p] == ':')) p++;
            if (p == nameStart)
            {
                text.Append(c); // a lone "<" is text
                i++;
                continue;
            }
            string tag = html.Substring(nameStart, p - nameStart).ToLowerInvariant();
            var attrs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool selfClosing = false;
            // attributes
            while (p < n && html[p] != '>')
            {
                char a = html[p];
                if (char.IsWhiteSpace(a)) { p++; continue; }
                if (a == '/') { selfClosing = true; p++; continue; }
                int an = p;
                while (p < n && !char.IsWhiteSpace(html[p]) && html[p] != '=' && html[p] != '>' && html[p] != '/') p++;
                string name = html.Substring(an, p - an);
                if (name.Length == 0) { p++; continue; }
                string value = "";
                while (p < n && char.IsWhiteSpace(html[p])) p++;
                if (p < n && html[p] == '=')
                {
                    p++;
                    while (p < n && char.IsWhiteSpace(html[p])) p++;
                    if (p < n && (html[p] == '"' || html[p] == '\''))
                    {
                        char q = html[p++];
                        int vs = p;
                        while (p < n && html[p] != q) p++;
                        value = html.Substring(vs, p - vs);
                        if (p < n) p++;
                    }
                    else
                    {
                        int vs = p;
                        while (p < n && !char.IsWhiteSpace(html[p]) && html[p] != '>') p++;
                        value = html.Substring(vs, p - vs);
                    }
                }
                attrs[name] = WebUtility.HtmlDecode(value);
            }
            i = p < n ? p + 1 : n;
            FlushText();

            if (closing)
            {
                for (HtmlNode open = current; open != root; open = open.Parent)
                {
                    if (open.Tag == tag)
                    {
                        current = open.Parent;
                        break;
                    }
                }
                continue;
            }

            if (RawText.Contains(tag))
            {
                int end = html.IndexOf("</" + tag, i, StringComparison.OrdinalIgnoreCase);
                end = end < 0 ? n : end;
                int close = html.IndexOf('>', end);
                i = close < 0 ? n : close + 1;
                continue;
            }

            ImplicitClose(ref current, root, tag);
            var node = new HtmlNode { Tag = tag, Parent = current, Depth = current.Depth + 1 };
            foreach ((string k, string v) in attrs) node.Attributes[k] = v;
            current.Children.Add(node);
            if (!selfClosing && !Void.Contains(tag) && node.Depth < MaxDepth)
                current = node;
        }
        FlushText();
        return root;
    }

    private static void ImplicitClose(ref HtmlNode current, HtmlNode root, string tag)
    {
        string[] same;
        string[] stop;
        if (ClosesP.Contains(tag)) { same = new[] { "p" }; stop = new[] { "div", "td", "th", "li", "dd", "dt", "blockquote", "table", "figure" }; }
        else if (tag == "li") { same = new[] { "li" }; stop = new[] { "ul", "ol" }; }
        else if (tag == "dt" || tag == "dd") { same = new[] { "dt", "dd" }; stop = new[] { "dl" }; }
        else if (tag == "tr") { same = new[] { "tr" }; stop = new[] { "table", "tbody", "thead", "tfoot" }; }
        else if (tag == "td" || tag == "th") { same = new[] { "td", "th" }; stop = new[] { "tr", "table" }; }
        else return;
        for (HtmlNode open = current; open != root; open = open.Parent)
        {
            if (stop.Contains(open.Tag)) return;
            if (same.Contains(open.Tag))
            {
                current = open.Parent;
                return;
            }
        }
    }
}
