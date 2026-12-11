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

    /// <summary>The picture of an <c>&lt;img&gt;</c>'s source in a chat line (icon2html's chat icons; the tgui windows' icon textures), null
    /// when there is none yet.</summary>
    public static Func<string, Texture2D> Pictures;

    private static readonly Dictionary<(string Family, bool Bold, bool Italic), Font> Families = new();

    // A family of the chat sheet (Comic Sans MS, Papyrus, Courier New, Trebuchet MS, Georgia) in its weight and slant: the system's, as
    // the browser's is, else its fallback (tg's cursive, sans-serif).
    internal static Font FamilyFont(string family, bool bold, bool italic)
    {
        if (Families.TryGetValue((family, bold, italic), out Font font))
            return font;
        var system = new SystemFont { FontNames = new[] { family, "sans-serif" } };
        var slant = new Transform2D(new Vector2(1, 0), new Vector2(0.2f, 1), Vector2.Zero);
        font = bold || italic ? new FontVariation { BaseFont = system, VariationEmbolden = bold ? 0.6f : 0, VariationTransform = italic ? slant : Transform2D.Identity } : system;
        Families[(family, bold, italic)] = font;
        return font;
    }

    /// <summary>The face of a style of its own family or monospace (the chat sheet's fonts, code), null for the chat's own font.</summary>
    public static Font OwnFace(ChatStyle style)
    {
        LoadFonts();
        if (style.Font != null)
            return FamilyFont(style.Font, style.Bold, style.Italic);
        if (!style.Mono)
            return null;
        return style.Bold && style.Italic ? _monoBoldItalic : style.Bold ? _monoBold : style.Italic ? _monoItalic : _mono;
    }

    // A style's font (null: the label's own) and its size in pixels.
    private static (Font Face, int Size) FontFor(ChatStyle style, int fontSize)
    {
        LoadFonts();
        if (style.Font != null)
            return (FamilyFont(style.Font, style.Bold, style.Italic), (int)MathF.Round(fontSize * style.Scale));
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
            if (style.Image != null)
            {
                AppendPicture(text, style, fontSize);
                at = end;
                continue;
            }
            if (style.Hidden)
            {
                at = end;
                continue;
            }
            if (link is ChatLink l2)
            {
                text.PushMeta(l2.Href);
                text.PushUnderline();
            }
            if (style.Tip != null)
                text.PushHint(style.Tip); // tg's span_tooltip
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
            if (style.Glow != 0)
            {
                // text-shadow: 0 0 6px (mansus, cyan): a soft outline of the glow's colour
                text.PushOutlineSize(4);
                text.PushOutlineColor(ToColor(style.Glow) with { A = 0.45f });
            }
            bool animated = style.Effect is ChatStyles.Hypnocolor or ChatStyles.Phobia;
            if (animated)
                text.PushCustomfx(new ChatColorFx(style.Effect), new Godot.Collections.Dictionary());
            string run = plain.Substring(at, end - at);
            bool separatorStart = style.Separator && StyleAt(spans, at - 1) is not { Separator: true };
            bool separatorEnd = style.Separator && StyleAt(spans, end) is not { Separator: true };
            if (separatorStart)
                AddSeparatorLine(text, " ", true);
            text.AddText(style.Effect == ChatStyles.UpsideDown ? ChatStyles.TurnUpsideDown(run) : run);
            if (separatorEnd)
                AddSeparatorLine(text, " ", false);
            if (animated)
                text.Pop();
            if (style.Glow != 0)
            {
                text.Pop();
                text.Pop();
            }
            if (style.Strike)
                text.Pop();
            if (underline)
                text.Pop();
            text.Pop();
            if (style.Bg != 0)
                text.Pop();
            if (face != null || style.Scale != 1f)
                text.Pop();
            if (style.Tip != null)
                text.Pop();
            if (link != null)
            {
                text.Pop();
                text.Pop();
            }
            at = end;
        }
    }

    // The style at a position of the text, null past its ends or outside every span.
    private static ChatStyle? StyleAt(IReadOnlyList<ChatSpan> spans, int at)
    {
        foreach (ChatSpan s in spans)
            if (s.Start <= at && s.Start + s.Length > at)
                return s.Style;
        return null;
    }

    // A separator's line beside its text (chat-dark.scss:1071 .separator: a 1px line of hsl(213.6, 37.9%, 74.1%) on each side, 0.25em off).
    private static void AddSeparatorLine(RichTextLabel text, string gap, bool before)
    {
        text.PushColor(ToColor(ChatStyles.Hsl(213.6, 37.9, 74.1)));
        text.AddText(before ? new string('\u2500', 12) + gap : gap + new string('\u2500', 12));
        text.Pop();
    }

    // A picture of the line (tg's img.icon: the font's height, at least 16 px, its width as its proportions say, on the text's bottom;
    // another picture at its own size).
    private static void AppendPicture(RichTextLabel text, ChatStyle style, int fontSize)
    {
        if (Pictures?.Invoke(style.Image) is not Texture2D picture || picture.GetWidth() <= 0 || picture.GetHeight() <= 0)
            return;
        float height = style.IconSized ? Math.Max(16, fontSize * style.Scale) : picture.GetHeight();
        float width = Math.Max(style.IconSized ? 16 : 1, height * picture.GetWidth() / picture.GetHeight());
        text.AddImage(picture, (int)MathF.Round(width), (int)MathF.Round(height), inlineAlign: InlineAlignment.Bottom);
    }

    /// <summary>An RGBA colour (0xRRGGBBAA).</summary>
    public static Color ToColor(uint rgba) =>
        new(((rgba >> 24) & 0xFF) / 255f, ((rgba >> 16) & 0xFF) / 255f, ((rgba >> 8) & 0xFF) / 255f, (rgba & 0xFF) / 255f);
}

/// <summary>tg's chat animations of a colour (<see cref="ChatStyles.Keyframes"/>: the hypnophrase's and the phobia's) on a run of text.</summary>
public partial class ChatColorFx : RichTextEffect
{
    private readonly string _effect;

    public ChatColorFx() { }

    public ChatColorFx(string effect) => _effect = effect;

    public override bool _ProcessCustomFX(CharFXTransform charFX)
    {
        charFX.Color = ChatText.ToColor(ChatStyles.AnimatedColor(_effect, charFX.ElapsedTime)) with { A = charFX.Color.A };
        return true;
    }
}
