using System.Linq;
using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

/// <summary>
/// tg's HTML in tg's dark chat colours (<see cref="HtmlText"/>'s plain text, styles and links) drawn into a RichTextLabel: the chat
/// window's lines and, M10x slice G6 (DV216), tg's browse() pages. A link is the label's meta, its href.
/// </summary>
public static class ChatText
{
    private static Font _bold, _italic, _boldItalic;
    private static Font _mono, _monoBold, _monoItalic, _monoBoldItalic;

    private static void LoadFonts()
    {
        if (_bold != null)
            return;
        Font font = ThemeDB.FallbackFont;
        var slant = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero);
        _bold = new FontVariation { BaseFont = font, VariationEmbolden = 0.6f };
        _italic = new FontVariation { BaseFont = font, VariationTransform = slant };
        _boldItalic = new FontVariation { BaseFont = font, VariationEmbolden = 0.6f, VariationTransform = slant };
        // a browser's monospace (code, pre, tt): the system's, as the browser's is
        var mono = new SystemFont { FontNames = new[] { "Consolas", "Courier New", "DejaVu Sans Mono", "Liberation Mono", "monospace" } };
        _mono = mono;
        _monoBold = new FontVariation { BaseFont = mono, VariationEmbolden = 0.6f };
        _monoItalic = new FontVariation { BaseFont = mono, VariationTransform = slant };
        _monoBoldItalic = new FontVariation { BaseFont = mono, VariationEmbolden = 0.6f, VariationTransform = slant };
    }

    // A style's font (null: the label's own) and its size in pixels.
    private static (Font Face, int Size) FontFor(ChatStyle style, int fontSize)
    {
        LoadFonts();
        Font face = style.Mono
            ? style.Bold && style.Italic ? _monoBoldItalic : style.Bold ? _monoBold : style.Italic ? _monoItalic : _mono
            : style.Bold && style.Italic ? _boldItalic : style.Bold ? _bold : style.Italic ? _italic : null;
        return (face, (int)MathF.Round(fontSize * style.Scale));
    }

    /// <summary>
    /// The width of <paramref name="plain"/> in its <paramref name="spans"/>' styles: its widest line unwrapped (Max) and its widest
    /// word (Min, the narrowest it wraps to), as a browser sizes a table cell.
    /// </summary>
    public static (float Min, float Max) Measure(string plain, IReadOnlyList<ChatSpan> spans, int fontSize)
    {
        float min = 0, max = 0, line = 0, word = 0;
        int at = 0;
        foreach (ChatSpan span in spans.Count > 0 ? spans : new[] { new ChatSpan(0, plain.Length, ChatStyles.Base) })
        {
            if (span.Start > at)
                Walk(plain.Substring(at, span.Start - at), ChatStyles.Base);
            Walk(plain.Substring(span.Start, Math.Min(span.Length, plain.Length - span.Start)), span.Style);
            at = span.Start + span.Length;
        }
        if (at < plain.Length)
            Walk(plain.Substring(at), ChatStyles.Base);
        return (Math.Max(min, word), Math.Max(max, line));

        void Walk(string text, ChatStyle style)
        {
            (Font face, int size) = FontFor(style, fontSize);
            face ??= ThemeDB.FallbackFont;
            foreach (string piece in SplitKeep(text))
            {
                if (piece == "\n")
                {
                    (max, line, min, word) = (Math.Max(max, line), 0, Math.Max(min, word), 0);
                    continue;
                }
                float width = face.GetStringSize(piece, HorizontalAlignment.Left, -1, size).X;
                line += width;
                if (piece == " ")
                    (min, word) = (Math.Max(min, word), 0);
                else
                    word += width;
            }
        }
    }

    // The text cut into words, single spaces and line ends, in order.
    private static IEnumerable<string> SplitKeep(string text)
    {
        int start = 0;
        for (int i = 0; i < text.Length; i++)
            if (text[i] is ' ' or '\n')
            {
                if (i > start)
                    yield return text.Substring(start, i - start);
                yield return text[i].ToString();
                start = i + 1;
            }
        if (start < text.Length)
            yield return text.Substring(start);
    }

    private static HorizontalAlignment Alignment(HtmlAlign align) => align switch
    {
        HtmlAlign.Center => HorizontalAlignment.Center,
        HtmlAlign.Right => HorizontalAlignment.Right,
        HtmlAlign.Fill => HorizontalAlignment.Fill,
        _ => HorizontalAlignment.Left,
    };

    /// <summary>
    /// The text's <paramref name="blocks"/> (<see cref="HtmlText.ToPage"/>, or a chat line's <see cref="HtmlText.ToPlain(string, List{ChatLink}, List{ChatSpan}, List{HtmlBlock})"/>):
    /// each run of lines a paragraph at its alignment and indent, a rule a line across, a table's rows paragraphs whose tab stops are its
    /// columns (each as wide as its widest cell; a spanning cell runs on over the columns it spans). A paragraph begins on a line of its
    /// own; text after a rule or a table gets its own line break.
    /// </summary>
    public static void AppendBlocks(RichTextLabel text, string plain, IReadOnlyList<ChatSpan> spans, IReadOnlyList<ChatLink> links, IReadOnlyList<HtmlBlock> blocks, int fontSize, Color ruleColor)
    {
        bool lineOpen = false, breakAfter = false;
        void Open()
        {
            if (breakAfter)
                text.AddText("\n");
            breakAfter = false;
        }
        for (int b = 0; b < blocks.Count;)
        {
            HtmlBlock block = blocks[b];
            if (block.Rule)
            {
                if (lineOpen || breakAfter)
                    text.AddText("\n");
                text.AddHr(100, 1, ruleColor, HorizontalAlignment.Center, true, false);
                (lineOpen, breakAfter) = (false, true);
                b++;
                continue;
            }
            if (block.Table < 0 || block.Column < 0)
            {
                var (part, partSpans, partLinks) = HtmlText.Slice(plain, spans, links, block.Start, block.Length, block.Table >= 0);
                b++;
                if (part.Length == 0)
                    continue;
                Open();
                if (block.Indent > 0)
                    text.PushIndent(block.Indent); // outside the paragraph: inside it the indent breaks the line a second time
                text.PushParagraph(Alignment(block.Align));
                Append(text, part, partSpans, partLinks, fontSize);
                text.Pop();
                if (block.Indent > 0)
                    text.Pop();
                lineOpen = !part.EndsWith('\n');
                continue;
            }
            int end = b;
            while (end < blocks.Count && blocks[end].Table == block.Table && !blocks[end].Rule)
                end++;
            AppendTableRows(text, plain, spans, links, blocks.Skip(b).Take(end - b).Where(t => t.Column >= 0).ToList(), fontSize, lineOpen || breakAfter);
            b = end;
            (lineOpen, breakAfter) = (false, true);
        }
    }

    // A chat table's rows: a paragraph each, its cells at the columns' tab stops (a cell's lines joined; rowspans are left empty below).
    private static void AppendTableRows(RichTextLabel text, string plain, IReadOnlyList<ChatSpan> spans, IReadOnlyList<ChatLink> links, List<HtmlBlock> blocks, int fontSize, bool breakFirst)
    {
        const float Gap = 8; // a cell's padding and spacing apart
        var cells = new List<(HtmlBlock Block, string Text, List<ChatSpan> Spans, List<ChatLink> Links, float Width)>();
        foreach (var group in blocks.GroupBy(t => (t.Row, t.Column)))
        {
            HtmlBlock first = group.First();
            HtmlBlock whole = first with { Length = group.Last().Start + group.Last().Length - first.Start };
            var (part, partSpans, partLinks) = HtmlText.Slice(plain, spans, links, whole.Start, whole.Length, true);
            part = part.Replace('\n', ' ');
            cells.Add((whole, part, partSpans, partLinks, Measure(part, partSpans, fontSize).Max));
        }
        if (cells.Count == 0)
            return;
        var table = new HtmlTable(cells.Max(c => c.Block.Row) + 1, cells.Max(c => c.Block.Column + c.Block.ColSpan),
            cells.Select(c => new HtmlTableCell(c.Block.Row, c.Block.Column, 1, c.Block.ColSpan, false, "", null, "middle", 0, c.Block.WidthPx + Gap)).ToList(), 0, 0, 0, 0, 0, HtmlAlign.Left, 0, null);
        float[] widths = HtmlTables.ColumnWidths(table, cells.Select(c => (c.Width + Gap, c.Width + Gap)).ToList(), float.MaxValue, 0);
        for (int c = 0; c < widths.Length; c++)
            widths[c] = Math.Max(widths[c], 1); // a column only a spanning cell reaches is 0 wide; a 0 tab stop drops the row's tabs
        var starts = new float[widths.Length + 1];
        for (int c = 0; c < widths.Length; c++)
            starts[c + 1] = starts[c] + widths[c];
        if (breakFirst)
            text.AddText("\n");
        foreach (var row in cells.GroupBy(c => c.Block.Row).OrderBy(g => g.Key))
        {
            text.PushParagraph(HorizontalAlignment.Left, tabStops: widths); // a tab stop is the width from the stop before
            float pen = 0;
            foreach (var cell in row.OrderBy(c => c.Block.Column))
            {
                // a tab moves to the next stop past the pen: as many as there are stops up to the cell's column
                int tabs = starts.Skip(1).Count(stop => stop > pen + 0.5f && stop <= starts[cell.Block.Column] + 0.5f);
                if (tabs > 0)
                    text.AddText(new string('\t', tabs));
                else if (cell.Block.Column > 0)
                    text.AddText(" "); // the cell before ran past this column's stop
                Append(text, cell.Text, cell.Spans, cell.Links, fontSize);
                pen = starts[cell.Block.Column] + cell.Width;
            }
            text.Pop();
        }
    }

    /// <summary>The label's look: the font sizes, tg's line height and its base colour.</summary>
    public static void Style(RichTextLabel text, int fontSize)
    {
        foreach (string name in new[] { "normal_font_size", "bold_font_size", "italics_font_size", "bold_italics_font_size" })
            text.AddThemeFontSizeOverride(name, fontSize);
        text.AddThemeConstantOverride("line_separation", 3); // tg's line height 1.2
        text.AddThemeColorOverride("default_color", ToColor(ChatStyles.Base.Rgba));
    }

    /// <summary>Adds <paramref name="plain"/> in its <paramref name="spans"/>' styles with its <paramref name="links"/> as metas.</summary>
    public static void Append(RichTextLabel text, string plain, IReadOnlyList<ChatSpan> spans, IReadOnlyList<ChatLink> links, int fontSize)
    {
        LoadFonts();
        spans ??= Array.Empty<ChatSpan>();
        links ??= Array.Empty<ChatLink>();
        int at = 0;
        while (at < plain.Length)
        {
            ChatSpan? span = null;
            ChatLink? link = null;
            int end = plain.Length;
            foreach (ChatSpan s in spans)
            {
                if (s.Start > at) end = Math.Min(end, s.Start);
                if (s.Start <= at && s.Start + s.Length > at) { end = Math.Min(end, s.Start + s.Length); span = s; }
            }
            foreach (ChatLink l in links)
            {
                if (l.Start > at) end = Math.Min(end, l.Start);
                if (l.Start <= at && l.Start + l.Length > at) { end = Math.Min(end, l.Start + l.Length); link = l; }
            }
            ChatStyle style = span?.Style ?? ChatStyles.Base;
            if (link is ChatLink l2)
            {
                text.PushMeta(l2.Href);
                text.PushUnderline();
            }
            (Font face, int size) = FontFor(style, fontSize);
            if (face != null)
                text.PushFont(face, size);
            else if (style.Scale != 1f)
                text.PushFontSize(size);
            if (style.Bg != 0)
                text.PushBgcolor(ToColor(style.Bg)); // tg's announcement box (ChatStyles.Announcement)
            text.PushColor(link != null ? new Color(0.55f, 0.8f, 1f) : ToColor(style.Rgba));
            bool underline = style.Underline && link == null; // a link is underlined already
            if (underline)
                text.PushUnderline();
            if (style.Strike)
                text.PushStrikethrough();
            text.AddText(plain.Substring(at, end - at));
            if (style.Strike)
                text.Pop();
            if (underline)
                text.Pop();
            text.Pop();
            if (style.Bg != 0)
                text.Pop();
            if (face != null || style.Scale != 1f)
                text.Pop();
            if (link != null)
            {
                text.Pop();
                text.Pop();
            }
            at = end;
        }
    }

    /// <summary>An RGBA colour (0xRRGGBBAA).</summary>
    public static Color ToColor(uint rgba) =>
        new(((rgba >> 24) & 0xFF) / 255f, ((rgba >> 16) & 0xFF) / 255f, ((rgba >> 8) & 0xFF) / 255f, (rgba & 0xFF) / 255f);
}
