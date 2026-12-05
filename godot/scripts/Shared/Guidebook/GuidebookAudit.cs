using System.Linq;
using System.Text.RegularExpressions;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>A kind of formatting defect <see cref="GuidebookAudit"/> looks for.</summary>
public enum GuidebookDefect
{
    /// <summary>
    /// Wiki or HTML markup left in the text: "{{", "}}", "[[", "]]", an HTML tag (of the elements a wiki page uses; "&lt;station name&gt;" is a
    /// page's own words), an undecoded entity, a magic word such as __TOC__. Code blocks are not looked at: they show markup on purpose.
    /// </summary>
    Markup,
    /// <summary>A section heading with no words.</summary>
    EmptyHeading,
    /// <summary>A heading with nothing under it, not even a deeper section.</summary>
    EmptySection,
    /// <summary>A table wider than the page at the window's default size: a list in a cell (drawn at its full unwrapped width) or columns whose longest words and pictures do not fit.</summary>
    WideTable,
    /// <summary>A drawn table with a column or a row empty in every cell.</summary>
    EmptyColumnOrRow,
    /// <summary>A picture whose file is not in the download.</summary>
    MissingImage,
    /// <summary>A link to a page the guidebook does not have.</summary>
    DeadLink,
    /// <summary>A link to an anchor its page has neither a section for nor the words of (<see cref="GuidebookFind.FindAnchor"/>), so it opens the page's top.</summary>
    MissingAnchor,
    /// <summary>A page whose HTML nests lists deeper than its BBCode does.</summary>
    ListNesting,
    /// <summary>Two or more blank lines in a row (outside code blocks).</summary>
    BlankLines,
}

/// <summary>One defect: its kind, the page and section, and a short excerpt of what is wrong.</summary>
public readonly record struct GuidebookFinding(GuidebookDefect Kind, string Page, string Section, string Detail);

/// <summary>
/// The guidebook's formatting check (docs/ai/specs/guidebook.md, "Formatting check"): every page as the window draws it (each section after
/// <see cref="GuidebookTables.Compact"/>) checked for the defects of <see cref="GuidebookDefect"/>. It reads only what a download wrote, so it
/// runs on a test's fixture and, as a measurement, on a real download. Engine-free.
/// </summary>
public static class GuidebookAudit
{
    private static readonly Regex MarkupLeft = new(@"\{\{|\}\}|\[\[|\]\]|</?(?:a|abbr|b|big|blockquote|br|center|code|dd|del|div|dl|dt|em|font|gallery|h[1-6]|hr|i|img|includeonly|ins|li|noinclude|nowiki|ol|onlyinclude|p|poem|pre|ref|references|s|small|span|strike|strong|sub|sup|tabber|table|td|th|tr|tt|u|ul)\b[^<>]*>|&(?:[A-Za-z][A-Za-z0-9]{1,7}|#[0-9]{1,7}|#[xX][0-9A-Fa-f]{1,6});|__[A-Z]{3,}__", RegexOptions.Compiled);
    private static readonly Regex Picture = new(@"\[img width=(\d+) height=\d+\]([^\[\]]*)\[/img\]", RegexOptions.Compiled);
    private static readonly Regex Link = new(@"\[url=(gb:[^\]]*)\]", RegexOptions.Compiled);
    private static readonly Regex Blank = new(@"\n[ \t]*\n[ \t]*\n", RegexOptions.Compiled);
    private static readonly Regex Code = new(@"\[code\].*?\[/code\]", RegexOptions.Compiled | RegexOptions.Singleline);

    /// <param name="data">The pages.</param>
    /// <param name="pictureExists">Whether a picture's [img] path names a file of the download.</param>
    /// <param name="html">Each page's HTML by title, when known, for the list nesting check; null to skip it.</param>
    /// <param name="looseAnchors">Whether an anchor no section has counts as found when the page has its words (the window looks for them); false measures the window before it did.</param>
    public static List<GuidebookFinding> Check(GuidebookData data, Func<string, bool> pictureExists, IReadOnlyDictionary<string, string> html = null, bool looseAnchors = true)
    {
        var findings = new List<GuidebookFinding>();
        var nav = new GuidebookNavigator(data);
        var finds = new Dictionary<int, GuidebookFind>();
        GuidebookFind FindOf(int page) => finds.TryGetValue(page, out GuidebookFind f) ? f : finds[page] = new GuidebookFind(GuidebookFind.BlocksOf(data.Pages[page]));
        for (int p = 0; p < data.Pages.Count; p++)
        {
            GuidebookPage page = data.Pages[p];
            string title = data.Index.Pages[p].Title;
            int deepestList = 0;
            for (int s = 0; s < page.Sections.Count; s++)
            {
                GuidebookSection section = page.Sections[s];
                string where = section.Heading ?? "";
                void Add(GuidebookDefect kind, string detail) => findings.Add(new GuidebookFinding(kind, title, where, detail));
                string drawn = GuidebookTables.Compact(section.Text ?? "");
                bool headed = section.Level > 0;
                if (headed && string.IsNullOrWhiteSpace(section.Heading))
                    Add(GuidebookDefect.EmptyHeading, "");
                if (headed && !string.IsNullOrWhiteSpace(section.Heading) && string.IsNullOrWhiteSpace(drawn)
                    && (s + 1 >= page.Sections.Count || page.Sections[s + 1].Level <= section.Level))
                    Add(GuidebookDefect.EmptySection, section.Heading);
                string prose = Code.Replace(drawn, " ");
                foreach (Match m in MarkupLeft.Matches(GuidebookData.Plain(prose) + " " + (section.Heading ?? "")))
                    Add(GuidebookDefect.Markup, m.Value);
                foreach (Match m in Blank.Matches(prose))
                    Add(GuidebookDefect.BlankLines, Excerpt(prose, m.Index));
                foreach (Match m in Picture.Matches(drawn))
                    if (!pictureExists(m.Groups[2].Value))
                        Add(GuidebookDefect.MissingImage, m.Groups[2].Value);
                foreach (Match m in Link.Matches(drawn))
                {
                    if (!GuidebookData.TryParseLink(m.Groups[1].Value, out string target, out string anchor))
                        continue;
                    int to = nav.FindPage(target);
                    if (to < 0)
                        Add(GuidebookDefect.DeadLink, target);
                    else if (anchor.Length > 0 && !data.Pages[to].Sections.Any(x => string.Equals(x.Anchor, anchor, StringComparison.OrdinalIgnoreCase))
                             && (!looseAnchors || FindOf(to).FindAnchor(anchor) == null))
                        Add(GuidebookDefect.MissingAnchor, target + "#" + anchor);
                }
                foreach ((int columns, List<string> cells) in GuidebookTables.Tables(drawn))
                    CheckTable(columns, cells, detail => Add(GuidebookDefect.WideTable, detail), detail => Add(GuidebookDefect.EmptyColumnOrRow, detail));
                deepestList = Math.Max(deepestList, ListDepth(drawn));
            }
            if (html != null && html.TryGetValue(title, out string source) && source != null)
            {
                int htmlDepth = HtmlListDepth(HtmlParser.Parse(source));
                if (htmlDepth > deepestList)
                    findings.Add(new GuidebookFinding(GuidebookDefect.ListNesting, title, "", $"HTML {htmlDepth} deep, drawn {deepestList}"));
            }
        }
        return findings;
    }

    private static void CheckTable(int columns, List<string> cells, Action<string> wide, Action<string> empty)
    {
        int rows = (cells.Count + columns - 1) / columns;
        string Cell(int r, int c) => r * columns + c < cells.Count ? cells[r * columns + c] : "";
        string first = GuidebookData.Plain(string.Join(" | ", Enumerable.Range(0, Math.Min(columns, cells.Count)).Select(c => Cell(0, c))));
        first = first.Length > 60 ? first.Substring(0, 60) : first;
        if (cells.Any(c => c.Contains("[ul]", StringComparison.Ordinal) || c.Contains("[ol", StringComparison.Ordinal)))
            wide($"a list in a cell: {first}");
        else
        {
            // each column at least its longest word or its widest picture (GuidebookTables.MinWidth, which also cuts a short table to fit)
            long width = (columns - 1) * GuidebookTables.ColumnGap; // long: a damaged cache may claim huge pictures
            for (int c = 0; c < columns; c++)
                width += Enumerable.Range(0, rows).Max(r => GuidebookTables.MinWidth(Cell(r, c)));
            if (width > GuidebookTables.PaneWidth)
                wide($"{columns} columns at least {width} px: {first}");
        }
        for (int c = 0; c < columns; c++)
            if (Enumerable.Range(0, rows).All(r => string.IsNullOrWhiteSpace(Cell(r, c))))
                empty($"column {c + 1} of {columns}: {first}");
        for (int r = 0; r < rows; r++)
            if (Enumerable.Range(0, columns).All(c => string.IsNullOrWhiteSpace(Cell(r, c))))
                empty($"row {r + 1} of {rows}: {first}");
    }

    // how deep the drawn lists nest: [ul] and [ol] inside one another, and a cell's bullet lines ("• ", "◦ "), one deeper per [indent] around
    // them (GuidebookTables writes a list in a cell so)
    private static int ListDepth(string bbcode)
    {
        int depth = 0, deepest = 0, indents = 0;
        for (int i = 0; i < bbcode.Length; i++)
        {
            char c = bbcode[i];
            if (c is '•' or '◦' || NumberedItem(bbcode, i))
                deepest = Math.Max(deepest, indents + 1);
            if (c != '[')
                continue;
            if (string.CompareOrdinal(bbcode, i, "[ul]", 0, 4) == 0 || string.CompareOrdinal(bbcode, i, "[ol", 0, 3) == 0)
                deepest = Math.Max(deepest, ++depth);
            else if (string.CompareOrdinal(bbcode, i, "[/ul]", 0, 5) == 0 || string.CompareOrdinal(bbcode, i, "[/ol]", 0, 5) == 0)
                depth = Math.Max(0, depth - 1);
            else if (string.CompareOrdinal(bbcode, i, "[indent]", 0, 8) == 0)
                indents++;
            else if (string.CompareOrdinal(bbcode, i, "[/indent]", 0, 9) == 0)
                indents = Math.Max(0, indents - 1);
        }
        return deepest;
    }

    // "12. " at a line's or a cell's start: a numbered item GuidebookTables wrote for an [ol] in a cell
    private static bool NumberedItem(string s, int i)
    {
        if (!char.IsAsciiDigit(s[i]) || i > 0 && s[i - 1] != '\n' && s[i - 1] != ']')
            return false;
        int j = i;
        while (j < s.Length && char.IsAsciiDigit(s[j]))
            j++;
        return j + 1 < s.Length && s[j] == '.' && s[j + 1] is ' ' or '\u00a0';
    }

    // how deep the page's lists with text nest (ul and ol inside each other; the contents box and hidden parts are not drawn)
    private static int HtmlListDepth(HtmlNode root)
    {
        int deepest = 0;
        var stack = new Stack<(HtmlNode Node, int Depth)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            (HtmlNode node, int depth) = stack.Pop();
            if (node.IsText || node.HasClass("toc") || node.HasClass("tooltiptext") || node.HasClass("mw-editsection")
                || (node.Attr("style") ?? "").Replace(" ", "").Contains("display:none", StringComparison.OrdinalIgnoreCase))
                continue;
            int here = depth;
            if (node.Tag is "ul" or "ol" && node.InnerText().Length > 0)
                deepest = Math.Max(deepest, here = depth + 1);
            foreach (HtmlNode child in node.Children)
                stack.Push((child, here));
        }
        return deepest;
    }

    private static string Excerpt(string text, int at)
    {
        int from = Math.Max(0, at - 30);
        return GuidebookData.Plain(text.Substring(from, Math.Min(60, text.Length - from)));
    }

    /// <summary>The findings counted by kind, every kind listed.</summary>
    public static Dictionary<GuidebookDefect, int> Count(IEnumerable<GuidebookFinding> findings)
    {
        var counts = Enum.GetValues<GuidebookDefect>().ToDictionary(k => k, _ => 0);
        foreach (GuidebookFinding f in findings)
            counts[f.Kind]++;
        return counts;
    }
}
