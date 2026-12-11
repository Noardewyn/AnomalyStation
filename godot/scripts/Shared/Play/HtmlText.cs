using System.Globalization;
using System.Linq;
using System.Text;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Owner: M2 P8 (client play). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// tg's chat HTML as plain lines for the console and the analyzer panel (the client shows no HTML in M2; windows are native
/// UI, D44). Block tags and line breaks become line breaks, the rest of the tags are dropped, the common entities are
/// decoded; the result is bounded.
/// </summary>
/// <summary>Protocol version 24 (D154): a link of a chat line, the plain text's <see cref="Length"/> characters from <see cref="Start"/>, and its href.</summary>
public readonly record struct ChatLink(int Start, int Length, string Href);

/// <summary>A run of the plain text, <see cref="Length"/> characters from <see cref="Start"/>, in tg's chat style <see cref="Style"/> (<see cref="ChatStyles"/>).</summary>
public readonly record struct ChatSpan(int Start, int Length, ChatStyle Style);

/// <summary>A browser's horizontal text alignment of a block.</summary>
public enum HtmlAlign { Left, Center, Right, Fill }

/// <summary>
/// A block of a page's plain text (<see cref="HtmlText.ToPage"/>), <see cref="Length"/> characters from <see cref="Start"/>: its lines'
/// alignment and indent (list and quote depth), the table cell it is in (<see cref="Table"/> -1 for none; <see cref="Row"/> and
/// <see cref="Column"/> from 0, -1 before the first one), whether that table has borders, or an empty horizontal rule.
/// </summary>
public readonly record struct HtmlBlock(int Start, int Length, HtmlAlign Align = HtmlAlign.Left, int Indent = 0, int Table = -1, int Row = -1, int Column = -1, bool Border = false, bool Rule = false, int ColSpan = 1, float WidthPx = 0);

public static class HtmlText
{
    /// <summary>The most characters of a result.</summary>
    public const int MaxChars = 8192;

    /// <summary>The most characters of a page (<see cref="ToPage"/>): a book or a newscaster story is longer than a chat line.</summary>
    public const int MaxPageChars = 65536;

    public static string ToPlain(string html) => ToPlain(html, null);

    /// <summary>
    /// Protocol version 24 (D154): <see cref="ToPlain(string)"/>, and the BYOND links of the HTML (<c>&lt;a href='byond://?...'&gt;</c> whose
    /// href fits <see cref="Limits.MaxTopicHrefBytes"/>) as spans of the plain text, in order, into <paramref name="links"/> (cleared first).
    /// </summary>
    public static string ToPlain(string html, List<ChatLink> links) => ToPlain(html, links, null);

    /// <summary>
    /// <see cref="ToPlain(string, List{ChatLink})"/>, and the text's runs in tg's chat styles into <paramref name="spans"/> (cleared first;
    /// together they cover the text): an element's <c>class</c> by tg's dark chat sheet (<see cref="ChatStyles"/>), its inline <c>color</c>,
    /// <c>font-weight</c> and <c>font-style</c>, <c>&lt;font color&gt;</c>, and b, strong, i and em (tg's sheet: em is bold, not italic).
    /// </summary>
    public static string ToPlain(string html, List<ChatLink> links, List<ChatSpan> spans) => Convert(html, links, spans, null, false);

    /// <summary>
    /// <see cref="ToPlain(string, List{ChatLink}, List{ChatSpan})"/> (a chat line keeps its text as it is) with the <paramref name="blocks"/>
    /// of its alignment and its table cells (the chat draws a table's rows at its columns).
    /// </summary>
    public static string ToPlain(string html, List<ChatLink> links, List<ChatSpan> spans, List<HtmlBlock> blocks)
        => Convert(html, links ?? new List<ChatLink>(), spans ?? new List<ChatSpan>(), blocks ?? new List<HtmlBlock>(), false);

    /// <summary>
    /// <see cref="ToPlain(string, List{ChatLink}, List{ChatSpan})"/> laid out as a browser lays out a page (a tgui window's html, a
    /// paper): whitespace collapses (but in a pre), paragraphs, headings, lists, quotes and pres have a blank line around them, an em is
    /// italic, and the text's <paramref name="blocks"/> (cleared first; together they cover the text) carry its alignment, indents,
    /// table cells and rules.
    /// </summary>
    public static string ToPage(string html, List<ChatLink> links, List<ChatSpan> spans, List<HtmlBlock> blocks)
        => Convert(html, links ?? new List<ChatLink>(), spans ?? new List<ChatSpan>(), blocks ?? new List<HtmlBlock>(), true);

    private static string Convert(string html, List<ChatLink> links, List<ChatSpan> spans, List<HtmlBlock> blocks, bool full)
    {
        links?.Clear();
        spans?.Clear();
        blocks?.Clear();
        if (string.IsNullOrEmpty(html))
            return string.Empty;
        var hrefs = links == null && spans == null ? null : new List<string>();
        var styles = spans == null ? null : new List<ChatStyle> { ChatStyles.Base };
        var open = spans == null ? null : new List<(string Name, int Style)>();
        var lists = new List<int>(); // the open lists, innermost last: an ol's items so far, -1 for a ul
        PageState page = blocks == null ? null : new PageState { Full = full };
        int cap = page == null ? MaxChars : MaxPageChars;
        bool inLink = false;
        var sb = new StringBuilder(Math.Min(html.Length, cap));
        int i = 0;
        while (i < html.Length && sb.Length < cap)
        {
            char ch = html[i];
            if (ch == '<' && string.CompareOrdinal(html, i, "<!--", 0, 4) == 0)
            {
                // a comment (the MOTD file's note to its host) shows nothing, as in a browser
                int end = html.IndexOf("-->", i + 4, StringComparison.Ordinal);
                i = end < 0 ? html.Length : end + 3;
                continue;
            }
            if (ch == '<')
            {
                int close = html.IndexOf('>', i + 1);
                if (close < 0)
                    break; // an unfinished tag at the end: drop the rest
                string raw = html.Substring(i + 1, close - i - 1).Trim();
                string tag = raw.ToLowerInvariant();
                if (IsBreak(tag))
                    NewLine(sb);
                else if ((tag == "td" || tag.StartsWith("td ", StringComparison.Ordinal)) && sb.Length > 0 && !char.IsWhiteSpace(sb[^1]))
                    sb.Append(' '); // a table's cells (a health scan's limb and organ tables) apart
                int listsBefore = lists.Count;
                string marker = ListTag(tag, lists);
                if (page != null)
                    PageTag(sb, raw, tag, page, lists.Count, listsBefore);
                sb.Append(marker);
                if (styles != null)
                    StyleTag(sb, raw, tag, styles, open, page is { Full: true });
                if (hrefs != null)
                {
                    // a link's text is marked with two private-use characters, taken out again below with its span
                    string href = tag.StartsWith("a ", StringComparison.Ordinal) ? HrefOf(raw) : null;
                    if (href != null && !inLink)
                    {
                        hrefs.Add(href);
                        sb.Append(LinkOpen);
                        inLink = true;
                    }
                    else if (inLink && (tag == "/a" || tag.StartsWith("/a ", StringComparison.Ordinal)))
                    {
                        sb.Append(LinkClose);
                        inLink = false;
                    }
                }
                i = close + 1;
            }
            else if (styles != null && open.Count > 0 && styles[open[^1].Style].Hidden)
                i++; // display: none (span_hidden)
            else if (ch == '&')
            {
                int semi = html.IndexOf(';', i + 1, Math.Min(10, html.Length - i - 1));
                if (semi > 0 && TryDecodeEntity(html.AsSpan(i + 1, semi - i - 1), out string decoded))
                {
                    // on a page a no-break space stays one (a plain space would collapse)
                    sb.Append(page is { Full: true } && html.AsSpan(i + 1, semi - i - 1) is "nbsp" ? "\u00A0" : decoded);
                    i = semi + 1;
                }
                else
                {
                    sb.Append(ch);
                    i++;
                }
            }
            else if (page is { Full: true, PreDepth: 0 } && ch is ' ' or '\n' or '\r' or '\t')
            {
                // a browser's whitespace: a run of it is one space, none at a line's start
                char last = LastText(sb);
                if (last != '\0' && last != ' ' && last != '\n')
                    sb.Append(' ');
                i++;
            }
            else
            {
                sb.Append(ch == '\r' || ch == '\t' ? ' ' : ch);
                i++;
            }
        }
        // Lines are trimmed, runs of blank lines collapse to one (the marks stay: a dropped line's go to the next line).
        var lines = new List<string>();
        string carried = string.Empty;
        foreach (string line in sb.ToString().Split('\n'))
        {
            string trimmed = carried + (page is { Full: true } ? line : TrimMarked(line)); // a page's lines hold no stray whitespace, but a pre's
            carried = string.Empty;
            if (IsBlank(trimmed) && (lines.Count == 0 || IsBlank(lines[^1])))
            {
                carried = Marks(trimmed);
                continue;
            }
            lines.Add(trimmed);
        }
        while (lines.Count > 0 && IsBlank(lines[^1]))
            lines.RemoveAt(lines.Count - 1);
        string plain = string.Join('\n', lines);
        if (hrefs == null)
            return plain;
        plain = TakeLinks(plain, hrefs, links, styles, spans, page?.Layouts, blocks);
        if (links != null && spans != null)
            Linkify(plain, links, spans);
        return plain;
    }

    // tg's replaceInTextNode.ts URL_REGEX
    private static readonly System.Text.RegularExpressions.Regex WebAddress = new(@"(?:(?:https?:\/\/)|(?:www\.))(?:[^ ]*?\.[^ ]*?)+[-A-Za-z0-9+&@#/%?=~_|$!:,.;(){}]+",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // tg's linkifyNode: the web addresses in a .linkify element's text become links (opened in the browser, never sent to the server)
    private static void Linkify(string plain, List<ChatLink> links, List<ChatSpan> spans)
    {
        foreach (System.Text.RegularExpressions.Match match in WebAddress.Matches(plain))
        {
            int start = match.Index, end = match.Index + match.Length;
            if (!spans.Any(s => s.Style.Linkify && s.Start <= start && s.Start + s.Length > start))
                continue;
            if (links.Any(l => l.Start < end && l.Start + l.Length > start))
                continue;
            string href = match.Value.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "http://" + match.Value : match.Value;
            links.Add(new ChatLink(start, match.Length, href));
        }
    }

    /// <summary>Whether a chat link is a web address that tg's linkify made (opened in the browser, not sent to the server).</summary>
    public static bool IsWebLink(string href) => href != null && (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    // The last character of the text so far that is no mark, or \0.
    private static char LastText(StringBuilder sb)
    {
        for (int at = sb.Length - 1; at >= 0; at--)
            if (!IsMark(sb[at]))
                return sb[at];
        return '\0';
    }

    // The layout marks: BlockMark + the layout's index in the page's layout list (a mark sets the layout of what follows).
    private const char BlockMark = '\uE900'; // after the style marks, before ChatHighlights' own (U+F100 on)
    private const int MaxBlocks = 0x800;

    private sealed class PageState
    {
        public readonly List<HtmlBlock> Layouts = new() { new HtmlBlock(0, 0) };
        public readonly List<(string Name, HtmlAlign Align)> Aligns = new();
        public int Current, QuoteDepth, PreDepth, TableDepth, Tables = -1, Table = -1, Row, Column, ColSpan = 1;
        public float CellWidth; // the cell's width attribute or style in pixels (tg's health scan columns: width:7em)
        public bool Full; // a page's layout (margins, whitespace, a page's em), not a chat line's
        public readonly HashSet<(int Row, int Column)> Taken = new(); // the cells a rowspan from above holds
        public bool Border;
    }

    // The block elements whose align attribute, text-align style (and center's and th's own centring) align their lines.
    private static readonly HashSet<string> AlignTags = new(StringComparer.Ordinal) { "p", "div", "center", "h1", "h2", "h3", "h4", "h5", "h6", "td", "th", "tr", "li", "blockquote", "pre" };

    // The block elements that close an open p before them, as a browser's parser does.
    private static readonly HashSet<string> ClosesP = new(StringComparer.Ordinal) { "p", "div", "center", "h1", "h2", "h3", "h4", "h5", "h6", "ol", "ul", "table", "blockquote", "pre", "hr" };

    // One tag of a page for its layout: the blank lines of its margins, then its alignment, indent, table cell or rule.
    private static void PageTag(StringBuilder sb, string raw, string tag, PageState page, int lists, int listsBefore)
    {
        bool closing = tag.StartsWith('/');
        string name = TagName(closing ? tag.Substring(1) : tag);
        if (name.Length == 0)
            return;
        // a browser's default margins (collapsing: runs of blank lines are one, ToPlain's lines)
        if (page.Full && (name is "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "blockquote" or "pre" || (name is "ol" or "ul" && (closing ? lists : listsBefore) == 0)))
        {
            NewLine(sb);
            sb.Append('\n');
        }
        switch (name)
        {
            case "blockquote":
                page.QuoteDepth = Math.Max(0, page.QuoteDepth + (closing ? -1 : 1));
                break;
            case "pre":
                page.PreDepth = Math.Max(0, page.PreDepth + (closing ? -1 : 1));
                break;
            case "table" when !closing:
                if (page.TableDepth++ == 0)
                {
                    (page.Table, page.Row, page.Column, page.ColSpan) = (++page.Tables, -1, -1, 1);
                    page.Taken.Clear();
                    page.Border = int.TryParse(AttrOf(raw, "border"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int border) && border > 0
                        || (AttrOf(raw, "style")?.Contains("border", StringComparison.OrdinalIgnoreCase) ?? false);
                }
                break;
            case "table":
                if (page.TableDepth > 0 && --page.TableDepth == 0)
                    page.Table = -1;
                break;
            case "tr" when !closing && page.TableDepth == 1:
                (page.Row, page.Column, page.ColSpan) = (page.Row + 1, -1, 1);
                break;
            case "td" or "th" when !closing && page.TableDepth == 1:
                page.Row = Math.Max(page.Row, 0);
                // a browser's grid: the next column no rowspan from above holds; a rowspan holds the columns below for the rows after
                page.Column += page.ColSpan;
                while (page.Taken.Contains((page.Row, page.Column)))
                    page.Column++;
                page.CellWidth = HtmlTables.WidthOf(raw).Px;
                page.ColSpan = Math.Clamp(int.TryParse(AttrOf(raw, "colspan"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int colSpan) ? colSpan : 1, 1, 100);
                int rowSpan = Math.Clamp(int.TryParse(AttrOf(raw, "rowspan"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int rows) ? rows : 1, 1, 100);
                for (int dr = 1; dr < rowSpan; dr++)
                    for (int dc = 0; dc < page.ColSpan; dc++)
                        page.Taken.Add((page.Row + dr, page.Column + dc));
                break;
        }
        if (closing)
        {
            int at = page.Aligns.FindLastIndex(e => e.Name == name);
            if (at >= 0)
                page.Aligns.RemoveRange(at, page.Aligns.Count - at);
        }
        else
        {
            // a cell or row closes the open cells (and rows) before it, a block an open p: old html leaves them open
            if (name is "td" or "th" or "tr")
                while (page.Aligns.Count > 0 && (page.Aligns[^1].Name is "td" or "th" or "p" || (name == "tr" && page.Aligns[^1].Name == "tr")))
                    page.Aligns.RemoveAt(page.Aligns.Count - 1);
            else if (ClosesP.Contains(name) && page.Aligns.Count > 0 && page.Aligns[^1].Name == "p")
                page.Aligns.RemoveAt(page.Aligns.Count - 1);
            if (AlignTags.Contains(name) && !tag.EndsWith('/'))
                page.Aligns.Add((name, AlignOf(name, raw, page.Aligns.Count > 0 ? page.Aligns[^1].Align : HtmlAlign.Left)));
        }
        bool inTable = page.TableDepth > 0;
        var layout = new HtmlBlock(0, 0, page.Aligns.Count > 0 ? page.Aligns[^1].Align : HtmlAlign.Left, lists + page.QuoteDepth,
            inTable ? page.Table : -1, inTable ? page.Row : -1, inTable ? page.Column : -1, inTable && page.Border, ColSpan: inTable ? page.ColSpan : 1, WidthPx: inTable ? page.CellWidth : 0);
        if (name == "hr" && !closing)
        {
            Mark(sb, page, layout with { Rule = true });
            page.Current = -1; // the layout after the rule is marked again
        }
        if (page.Current < 0 || page.Layouts[page.Current] != layout)
            Mark(sb, page, layout);
    }

    private static void Mark(StringBuilder sb, PageState page, HtmlBlock layout)
    {
        int index = page.Layouts.IndexOf(layout);
        if (index < 0 && page.Layouts.Count < MaxBlocks)
        {
            page.Layouts.Add(layout);
            index = page.Layouts.Count - 1;
        }
        if (index < 0)
            return;
        sb.Append((char)(BlockMark + index));
        page.Current = index;
    }

    // An element's alignment: its align attribute, then its text-align style, then center's and th's own centring, else its parent's.
    private static HtmlAlign AlignOf(string name, string raw, HtmlAlign parent)
    {
        string value = AttrOf(raw, "align");
        string inline = AttrOf(raw, "style");
        if (inline != null)
            foreach (string declaration in inline.Split(';'))
            {
                int colon = declaration.IndexOf(':');
                if (colon > 0 && declaration.Substring(0, colon).Trim().Equals("text-align", StringComparison.OrdinalIgnoreCase))
                    value = declaration.Substring(colon + 1).Trim();
            }
        return value?.ToLowerInvariant() switch
        {
            "center" or "middle" => HtmlAlign.Center,
            "right" => HtmlAlign.Right,
            "left" => HtmlAlign.Left,
            "justify" => HtmlAlign.Fill,
            _ => name is "center" or "th" || ChatStyles.Centred(AttrOf(raw, "class")) ? HtmlAlign.Center : parent,
        };
    }

    /// <summary>
    /// The text <paramref name="length"/> characters from <paramref name="start"/> of a converted text with its spans and links in it
    /// (from 0), its whitespace at the ends taken off when <paramref name="trim"/> (a table cell).
    /// </summary>
    public static (string Text, List<ChatSpan> Spans, List<ChatLink> Links) Slice(string plain, IReadOnlyList<ChatSpan> spans, IReadOnlyList<ChatLink> links, int start, int length, bool trim)
    {
        int end = start + length;
        if (trim)
        {
            while (start < end && char.IsWhiteSpace(plain[start])) start++;
            while (end > start && char.IsWhiteSpace(plain[end - 1])) end--;
        }
        var outSpans = new List<ChatSpan>();
        foreach (ChatSpan s in spans)
        {
            int a = Math.Max(s.Start, start), b = Math.Min(s.Start + s.Length, end);
            if (b > a)
                outSpans.Add(s with { Start = a - start, Length = b - a });
        }
        var outLinks = new List<ChatLink>();
        foreach (ChatLink l in links)
        {
            int a = Math.Max(l.Start, start), b = Math.Min(l.Start + l.Length, end);
            if (b > a)
                outLinks.Add(l with { Start = a - start, Length = b - a });
        }
        return (plain.Substring(start, end - start), outSpans, outLinks);
    }

    // The style marks: StyleMark + the style's index in the line's style list (a mark sets the style of what follows).
    private const char StyleMark = '\uE100';
    private const int MaxStyles = 0x800;

    private static bool IsMark(char ch) => ch is LinkOpen or LinkClose || (ch >= StyleMark && ch < StyleMark + MaxStyles) || (ch >= BlockMark && ch < BlockMark + MaxBlocks);

    private static bool IsBlank(string line) => line.All(ch => IsMark(ch) || char.IsWhiteSpace(ch));

    private static string Marks(string line) => new(line.Where(IsMark).ToArray());

    // Trim's whitespace at the ends, the marks there kept (a mark is no character of the text).
    private static string TrimMarked(string line)
    {
        int first = 0, last = line.Length - 1;
        while (first <= last && (IsMark(line[first]) || (char.IsWhiteSpace(line[first]) && line[first] is not ('\u2003' or '\u2002')))) first++; // a margin's em spaces stay
        while (last >= first && (IsMark(line[last]) || char.IsWhiteSpace(line[last]))) last--;
        if (first > last)
            return Marks(line);
        return Marks(line.Substring(0, first)) + line.Substring(first, last - first + 1) + Marks(line.Substring(last + 1));
    }

    private static readonly HashSet<string> VoidTags = new(StringComparer.Ordinal) { "br", "img", "hr", "input", "meta", "link", "wbr", "col", "area", "base", "source" };

    // One tag of the HTML for the styles: an opening one pushes its element's style, a closing one pops back to its element's parent.
    private static void StyleTag(StringBuilder sb, string raw, string tag, List<ChatStyle> styles, List<(string Name, int Style)> open, bool page)
    {
        bool closing = tag.StartsWith('/');
        string name = TagName(closing ? tag.Substring(1) : tag);
        if (name.Length == 0)
            return;
        int before = open.Count > 0 ? open[^1].Style : 0;
        if (closing)
        {
            int at = open.FindLastIndex(e => e.Name == name);
            if (at < 0)
                return;
            open.RemoveRange(at, open.Count - at);
        }
        else
        {
            if (name == "img" && (!page || HtmlImages.InLine(raw)) && AttrOf(raw, "src") is string source && HtmlImages.Drawn(source))
            {
                // a picture in the line (icon2html's chat icons): one object character in its own style, its source the style's. The chat's
                // sheet sizes an img.icon to the font (tgchat's .icon); a page has only common.css, which does not, so there a picture keeps
                // its own size (the round-end report's 32 px purchases, as the browser shows icon2base64html's picture)
                ChatStyle own = ElementStyle(styles[before], name, raw, page);
                int picture = StyleIndex(styles, own with { Image = source, IconSized = own.IconSized && !page });
                if (picture >= 0)
                    sb.Append((char)(StyleMark + picture)).Append('\uFFFC').Append((char)(StyleMark + before));
                return;
            }
            if (VoidTags.Contains(name) || tag.EndsWith('/'))
                return;
            ChatStyle style = ElementStyle(styles[before], name, raw, page);
            int index = StyleIndex(styles, style);
            open.Add((name, index < 0 ? before : index));
        }
        int now = open.Count > 0 ? open[^1].Style : 0;
        if (now != before)
            sb.Append((char)(StyleMark + now));
        if (!closing)
            sb.Append(ChatStyles.Margin(AttrOf(raw, "class"))); // a class's left margin (the scanners' ml-1) in em spaces
    }

    // The style's index in the line's styles, added when new; -1 past the cap.
    private static int StyleIndex(List<ChatStyle> styles, ChatStyle style)
    {
        int index = styles.IndexOf(style);
        if (index < 0 && styles.Count < MaxStyles)
        {
            styles.Add(style);
            index = styles.Count - 1;
        }
        return index;
    }

    // A browser's list markers: an ol's items numbered, a ul's (or a stray li's) bulleted; the marker to write, or "".
    private static string ListTag(string tag, List<int> lists)
    {
        bool closing = tag.StartsWith('/');
        string name = TagName(closing ? tag.Substring(1) : tag);
        if (name is "ol" or "ul")
        {
            if (!closing)
                lists.Add(name != "ol" ? -1 : int.TryParse(AttrOf(tag, "start"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int first) ? first - 1 : 0);
            else if (lists.Count > 0)
                lists.RemoveAt(lists.Count - 1);
        }
        else if (name == "li" && !closing)
            return lists.Count == 0 || lists[^1] < 0 ? "• " : (++lists[^1]).ToString(CultureInfo.InvariantCulture) + ". ";
        return "";
    }

    internal static string TagName(string tag)
    {
        int end = 0;
        while (end < tag.Length && char.IsAsciiLetterOrDigit(tag[end]))
            end++;
        return tag.Substring(0, end);
    }

    // An element's style inside its parent's: the tag's own (tg's chat sheet: em bold and upright; a page's em is a browser's, italic),
    // its classes, then its inline style.
    private static ChatStyle ElementStyle(ChatStyle parent, string name, string raw, bool page)
    {
        ChatStyle style = name switch
        {
            "b" or "strong" or "th" => parent with { Bold = true },
            "code" or "pre" or "tt" or "kbd" or "samp" => parent with { Mono = true },
            "i" or "cite" or "var" => parent with { Italic = true },
            "em" => page ? parent with { Italic = true } : parent with { Bold = true, Italic = false },
            "u" or "ins" => parent with { Underline = true },
            "s" or "strike" or "del" => parent with { Strike = true },
            // a browser's default heading and small/big sizes
            "h1" => parent with { Bold = true, Scale = parent.Scale * 2f },
            "h2" => parent with { Bold = true, Scale = parent.Scale * 1.5f },
            "h3" => parent with { Bold = true, Scale = parent.Scale * 1.17f },
            "h4" => parent with { Bold = true },
            "h5" => parent with { Bold = true, Scale = parent.Scale * 0.83f },
            "h6" => parent with { Bold = true, Scale = parent.Scale * 0.67f },
            "small" => parent with { Scale = parent.Scale * 0.83f },
            "big" => parent with { Scale = parent.Scale * 1.2f },
            _ => parent,
        };
        if (!page && name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6")
            style = style with { Font = "Georgia" }; // the chat sheet's headings (chat-dark.scss:262)
        style = ChatStyles.Apply(style, AttrOf(raw, "class"));
        // tg's renderer: a span_tooltip's text shows its data-content on hover; a .linkify element's web addresses become links
        if (AttrOf(raw, "data-component") == "Tooltip" && AttrOf(raw, "data-content") is string tip)
            style = style with { Tip = System.Net.WebUtility.HtmlDecode(tip) };
        if (AttrOf(raw, "class") is string linkClass && linkClass.Split(' ').Contains("linkify"))
            style = style with { Linkify = true };
        if (name == "font" && Maptext.MaptextMarkup.TryColor(AttrOf(raw, "color"), out uint fontColour))
            style = style with { Rgba = fontColour };
        if (name == "font" && FontSizeScale(AttrOf(raw, "size")) is float fontScale)
            style = style with { Scale = fontScale };
        string inline = AttrOf(raw, "style");
        if (inline != null)
        {
            foreach (string declaration in inline.Split(';'))
            {
                int colon = declaration.IndexOf(':');
                if (colon < 0)
                    continue;
                string property = declaration.Substring(0, colon).Trim().ToLowerInvariant();
                string value = declaration.Substring(colon + 1).Trim().ToLowerInvariant();
                if (property == "color" && Maptext.MaptextMarkup.TryColor(value, out uint colour))
                    style = style with { Rgba = colour };
                else if (property == "font-weight")
                    style = style with { Bold = value is "bold" or "bolder" or "700" or "800" or "900" };
                else if (property == "font-style")
                    style = style with { Italic = value is "italic" or "oblique" };
                else if (property == "text-decoration" || property == "text-decoration-line")
                    style = style with { Underline = value.Contains("underline", StringComparison.Ordinal), Strike = value.Contains("line-through", StringComparison.Ordinal) };
                else if (property == "font-size" && CssSizeScale(value, style.Scale) is float scale)
                    style = style with { Scale = scale };
            }
        }
        return style;
    }

    // The browser's base text size in pixels (tgui's 12px) that a CSS size in px is a scale of.
    private const float BasePx = 12f;

    // A CSS font-size as a text scale (px of the base size; em and % of the parent's), clamped to a readable range; or null.
    private static float? CssSizeScale(string value, float parent)
    {
        static float? Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : null;
        float? scale = value.EndsWith("px", StringComparison.Ordinal) ? Number(value[..^2]) / BasePx
            : value.EndsWith("pt", StringComparison.Ordinal) ? Number(value[..^2]) * (4f / 3f) / BasePx
            : value.EndsWith("em", StringComparison.Ordinal) ? Number(value[..^2]) * parent
            : value.EndsWith('%') ? Number(value[..^1]) / 100f * parent
            : value switch { "small" => 0.83f, "large" => 1.2f, "x-large" => 1.5f, "xx-large" => 2f, "smaller" => parent * 0.83f, "larger" => parent * 1.2f, _ => null };
        return scale is float s ? Math.Clamp(s, 0.5f, 3f) : null;
    }

    // An html font size (1 to 7, or +n/-n of 3) as a text scale: the browser's 10, 13, 16, 18, 24, 32 and 48 px of its 16 px.
    private static float? FontSizeScale(string value)
    {
        if (string.IsNullOrEmpty(value) || !int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int size))
            return null;
        if (value[0] is '+' or '-')
            size += 3;
        float[] px = { 10, 13, 16, 18, 24, 32, 48 };
        return px[Math.Clamp(size, 1, 7) - 1] / 16f;
    }

    // An attribute's value (quoted with ' or ", or bare), or null.
    internal static string AttrOf(string raw, string attribute)
    {
        int at = 0;
        while ((at = raw.IndexOf(attribute, at, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            int end = at + attribute.Length;
            bool starts = at > 0 && char.IsWhiteSpace(raw[at - 1]);
            int eq = end;
            while (eq < raw.Length && raw[eq] == ' ') eq++;
            if (!starts || eq >= raw.Length || raw[eq] != '=')
            {
                at = end;
                continue;
            }
            int v = eq + 1;
            while (v < raw.Length && raw[v] == ' ') v++;
            if (v >= raw.Length)
                return null;
            char quote = raw[v];
            if (quote is '\'' or '"')
            {
                int close = raw.IndexOf(quote, v + 1);
                return close < 0 ? raw.Substring(v + 1) : raw.Substring(v + 1, close - v - 1);
            }
            int stop = v;
            while (stop < raw.Length && !char.IsWhiteSpace(raw[stop]) && raw[stop] != '/') stop++;
            return raw.Substring(v, stop - v);
        }
        return null;
    }

    private const char LinkOpen = '\uE000', LinkClose = '\uE001';

    // The marks out of the text, each marked run a link of the next href (an unclosed one runs to the end; an empty one is no link),
    // and the runs of the styles (each from its mark to the next).
    private static string TakeLinks(string marked, List<string> hrefs, List<ChatLink> links, List<ChatStyle> styles, List<ChatSpan> spans, List<HtmlBlock> layouts, List<HtmlBlock> blocks)
    {
        var sb = new StringBuilder(marked.Length);
        int next = 0, start = -1;
        int style = 0, styleStart = 0;
        int block = 0, blockStart = 0;
        foreach (char ch in marked)
        {
            if (ch >= BlockMark && ch < BlockMark + MaxBlocks)
            {
                if (blocks != null && (sb.Length > blockStart || layouts[block].Rule))
                    blocks.Add(layouts[block] with { Start = blockStart, Length = sb.Length - blockStart });
                block = ch - BlockMark;
                blockStart = sb.Length;
            }
            else if (ch >= StyleMark && ch < StyleMark + MaxStyles)
            {
                if (sb.Length > styleStart)
                    spans?.Add(new ChatSpan(styleStart, sb.Length - styleStart, styles[style]));
                style = ch - StyleMark;
                styleStart = sb.Length;
            }
            else if (ch == LinkOpen)
                start = sb.Length;
            else if (ch == LinkClose)
            {
                if (start >= 0 && next < hrefs.Count && sb.Length > start)
                    links?.Add(new ChatLink(start, sb.Length - start, hrefs[next]));
                next++;
                start = -1;
            }
            else
                sb.Append(ch);
        }
        if (start >= 0 && next < hrefs.Count && sb.Length > start)
            links?.Add(new ChatLink(start, sb.Length - start, hrefs[next]));
        if (spans != null && sb.Length > styleStart)
            spans.Add(new ChatSpan(styleStart, sb.Length - styleStart, styles[style]));
        if (blocks != null && (sb.Length > blockStart || layouts[block].Rule))
            blocks.Add(layouts[block] with { Start = blockStart, Length = sb.Length - blockStart });
        return sb.ToString();
    }

    // The href of an <a> tag when it is a BYOND link the client may send back (protocol.md section 33): byond://? and within the cap.
    private static string HrefOf(string tag)
    {
        int at = tag.IndexOf("href=", StringComparison.OrdinalIgnoreCase);
        if (at < 0 || at + 5 >= tag.Length)
            return null;
        char quote = tag[at + 5];
        string href;
        if (quote != '\'' && quote != '"')
        {
            // M10x slice C: an unquoted value (tg's FOLLOW_LINK and TURF_LINK, __DEFINES/say.dm) runs to a space or the tag's end, as HTML's
            int stop = tag.IndexOfAny(UnquotedEnd, at + 5);
            href = tag.Substring(at + 5, (stop < 0 ? tag.Length : stop) - at - 5);
        }
        else
        {
            int end = tag.IndexOf(quote, at + 6);
            if (end < 0)
                return null;
            href = tag.Substring(at + 6, end - at - 6);
        }
        return IsLink(href) && Encoding.UTF8.GetByteCount(href) <= Limits.MaxTopicHrefBytes ? href : null;
    }

    private static readonly char[] UnquotedEnd = { ' ', '\t', '\n', '\r', '>' };

    /// <summary>The start of a BYOND link's href that the client offers as a link.</summary>
    public const string TopicPrefix = "byond://?";

    /// <summary>DV364: the start of BYOND's client command link (<c>byond://winset?command=vote</c>), which the server runs as the verb.</summary>
    public const string WinsetPrefix = "byond://winset?";

    /// <summary>tg's vote verb as a client command link (the Esc menu's and the lobby's Vote button, DV364).</summary>
    public const string VoteCommand = WinsetPrefix + "command=vote";

    /// <summary>Whether <paramref name="href"/> is a BYOND link the client sends back: a Topic link or a winset command link.</summary>
    public static bool IsLink(string href) => href != null && (href.StartsWith(TopicPrefix, StringComparison.Ordinal) || href.StartsWith(WinsetPrefix, StringComparison.Ordinal));

    private static void NewLine(StringBuilder sb)
    {
        char last = LastText(sb); // a mark at the end is no text: a line of marks alone is not ended again
        if (last != '\0' && last != '\n')
            sb.Append('\n');
    }

    // tg's announcement parts are blocks (chat-dark.scss: .announcement_header is a flex column, the texts have padding and width 100%).
    private static readonly string[] BlockClasses = { "major_announcement_title", "subheader_announcement_text", "major_announcement_text", "minor_announcement_title", "minor_announcement_text" };

    private static bool IsBreak(string tag)
    {
        if (!tag.StartsWith('/') && tag.StartsWith("span", StringComparison.Ordinal) && BlockClasses.Any(c => tag.Contains(c, StringComparison.Ordinal)))
            return true;
        if (tag.StartsWith('/'))
            tag = tag.Substring(1);
        int end = 0;
        while (end < tag.Length && char.IsAsciiLetterOrDigit(tag[end]))
            end++;
        switch (tag.Substring(0, end))
        {
            case "br" or "p" or "div" or "li" or "tr" or "hr" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "table" or "ul" or "ol" or "center" or "blockquote" or "pre":
                return true;
        }
        return false;
    }

    private static bool TryDecodeEntity(ReadOnlySpan<char> name, out string decoded)
    {
        decoded = null;
        if (name.Length == 0)
            return false;
        if (name[0] == '#')
        {
            bool hex = name.Length > 1 && (name[1] == 'x' || name[1] == 'X');
            ReadOnlySpan<char> digits = name.Slice(hex ? 2 : 1);
            if (digits.Length == 0 || !int.TryParse(digits, hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out int code))
                return false;
            if (code <= 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF))
                return false;
            decoded = char.ConvertFromUtf32(code);
            return true;
        }
        switch (name.ToString())
        {
            case "amp": decoded = "&"; return true;
            case "lt": decoded = "<"; return true;
            case "gt": decoded = ">"; return true;
            case "quot": decoded = "\""; return true;
            case "apos": decoded = "'"; return true;
            case "nbsp": decoded = " "; return true;
            case "bull": decoded = "*"; return true;
            case "rdsh": decoded = "\u21B3"; return true; // tg's self-check and analyzer rows
            case "deg": decoded = "\u00B0"; return true;
        }
        return false;
    }
}
