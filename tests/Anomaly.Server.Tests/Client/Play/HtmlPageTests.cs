using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// A tgui window's or a paper's html laid out as a browser lays out a page (HtmlText.ToPage): whitespace, margins, lists, alignment,
/// tables, rules and the page's own text styles.
/// </summary>
public class HtmlPageTests
{
    private static (string Text, List<ChatSpan> Spans, List<HtmlBlock> Blocks) Page(string html)
    {
        var spans = new List<ChatSpan>();
        var blocks = new List<HtmlBlock>();
        string text = HtmlText.ToPage(html, new List<ChatLink>(), spans, blocks);
        return (text, spans, blocks);
    }

    private static string TextOf(string text, HtmlBlock block) => text.Substring(block.Start, block.Length).Trim();

    [Fact]
    public void Whitespace_collapses_and_paragraphs_have_a_blank_line_between()
    {
        var (text, _, _) = Page("<p>One\n  two</p><p>Three</p>Four<pre>a\n  b</pre>x&nbsp;&nbsp;y");
        Assert.Equal("One two\n\nThree\n\nFour\n\na\n  b\n\nx  y", text);
    }

    [Fact]
    public void Lists_are_numbered_from_their_start_and_indented_by_depth()
    {
        var (text, _, blocks) = Page("Intro<ol start='3'><li>c</li><li>d<ul><li>inner</li></ul></li></ol>After");
        Assert.Equal("Intro\n\n3. c\n4. d\n• inner\n\nAfter", text);
        Assert.Equal(1, blocks.Single(b => TextOf(text, b).StartsWith("3. c", StringComparison.Ordinal)).Indent);
        Assert.Equal(2, blocks.Single(b => TextOf(text, b) == "• inner").Indent);
        Assert.Equal(0, blocks.Single(b => TextOf(text, b) == "After").Indent);
    }

    [Fact]
    public void Center_align_attributes_and_text_align_set_a_blocks_alignment()
    {
        // tg's Ripley manual opens with a centred title (manuals.dm)
        var (text, _, blocks) = Page("<center><b>Title</b><h1>Ripley</h1></center>Left<p align='right'>R</p><div style='text-align: center'>C</div>");
        Assert.Equal(HtmlAlign.Center, blocks.Single(b => TextOf(text, b).StartsWith("Title", StringComparison.Ordinal)).Align);
        Assert.Equal(HtmlAlign.Left, blocks.Single(b => TextOf(text, b) == "Left").Align);
        Assert.Equal(HtmlAlign.Right, blocks.Single(b => TextOf(text, b) == "R").Align);
        Assert.Equal(HtmlAlign.Center, blocks.Single(b => TextOf(text, b) == "C").Align);
    }

    [Fact]
    public void A_tables_cells_are_blocks_with_their_row_and_column()
    {
        var (text, spans, blocks) = Page("Before<table border=1><tr><th>Name</th><th>Qty</th></tr><tr><td>Iron<td align=right>5</tr></table>After");
        List<HtmlBlock> cells = blocks.Where(b => b.Table >= 0 && TextOf(text, b).Length > 0).ToList();
        Assert.Equal(new[] { ("Name", 0, 0), ("Qty", 0, 1), ("Iron", 1, 0), ("5", 1, 1) }, cells.Select(c => (TextOf(text, c), c.Row, c.Column)));
        Assert.All(cells, c => Assert.True(c.Border));
        Assert.Equal(HtmlAlign.Center, cells[0].Align); // a th is centred and bold
        Assert.Contains(spans, s => s.Style.Bold && text.Substring(s.Start, s.Length).Contains("Name", StringComparison.Ordinal));
        Assert.Equal(HtmlAlign.Right, cells[3].Align);
        Assert.Equal(-1, blocks.Single(b => TextOf(text, b) == "After").Table);
    }

    [Fact]
    public void A_rule_is_an_empty_block_of_its_own()
    {
        var (text, _, blocks) = Page("Above<hr>Below");
        Assert.Equal("Above\nBelow", text);
        HtmlBlock rule = Assert.Single(blocks, b => b.Rule);
        Assert.Equal((0, text.IndexOf("Below", StringComparison.Ordinal)), (rule.Length, rule.Start));
    }

    [Fact]
    public void A_pages_em_is_italic_and_underline_strike_and_sizes_are_read()
    {
        var (text, spans, _) = Page("<em>e</em><u>u</u><s>s</s><span style='font-size: 24px'>big</span><font size=1>tiny</font>");
        ChatStyle At(string word) => spans.Single(s => text.Substring(s.Start, s.Length) == word).Style;
        Assert.True(At("e").Italic && !At("e").Bold);
        Assert.True(At("u").Underline);
        Assert.True(At("s").Strike);
        Assert.Equal(2f, At("big").Scale);
        Assert.True(At("tiny").Scale < 1f);
        // the chat keeps tg's chat sheet: its em is bold and upright
        var chatSpans = new List<ChatSpan>();
        HtmlText.ToPlain("<em>e</em>", null, chatSpans);
        Assert.True(chatSpans.Single().Style.Bold && !chatSpans.Single().Style.Italic);
    }

    [Fact]
    public void Slice_cuts_a_range_with_its_spans_and_trims_a_cell()
    {
        var (text, spans, _) = Page("<b>bold</b> plain");
        var (part, partSpans, _) = HtmlText.Slice(text, spans, Array.Empty<ChatLink>(), 0, text.Length, true);
        Assert.Equal("bold plain", part);
        Assert.Equal((0, 4, true), (partSpans[0].Start, partSpans[0].Length, partSpans[0].Style.Bold));
    }

    [Fact]
    public void An_icon_picture_stays_in_its_line_and_a_page_picture_is_a_block()
    {
        // the round-end report's purchase (icon2base64html): "[" picture "(key)]" on one line, as in the chat
        const string recipe = "iconops:icons/obj/storage/toolbox.dmi|toolbox|1|106,1,1,d,2";
        string html = "<span>[<img class='icon icon-toolbox' src='" + recipe + "'>(bob)]</span><img src='" + recipe + "'>";
        List<HtmlPiece> pieces = HtmlImages.Split(html);
        Assert.Equal(2, pieces.Count); // the icon stays in the text; the classless picture is a block of its own
        Assert.Contains("icon-toolbox", pieces[0].Html, StringComparison.Ordinal);
        Assert.Equal(recipe, pieces[1].Source);

        var (text, spans, _) = Page(pieces[0].Html);
        Assert.Equal("[\uFFFC(bob)]", text);
        ChatStyle picture = Assert.Single(spans, s => s.Style.Image != null).Style;
        Assert.Equal(recipe, picture.Image);
        Assert.False(picture.IconSized); // a page's picture keeps its own size (common.css does not size img.icon)
        var chatSpans = new List<ChatSpan>();
        HtmlText.ToPlain(pieces[0].Html, new List<ChatLink>(), chatSpans);
        Assert.True(Assert.Single(chatSpans, s => s.Style.Image != null).Style.IconSized); // the chat's is the font's height (tgchat's .icon)
        Assert.False(HtmlImages.InLine("<img class='emojis' src='x'>"));
        Assert.True(HtmlImages.InLine("<IMG CLASS=\"emoji icon\" src='x'>"));
    }
}
