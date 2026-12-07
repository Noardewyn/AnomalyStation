using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// A page's tables as a browser lays them out (HtmlTables): the html cut into text and tables, the cells placed on the grid with their
/// spans, CSS's automatic column widths and the rows' heights; and a chat line's table cells with their spans and widths.
/// </summary>
public class HtmlTablesTests
{
    [Fact]
    public void Split_cuts_the_outermost_tables_out_and_reopens_the_tags_around_them()
    {
        List<HtmlSegment> segments = HtmlTables.Split("<center>Title<table align=right><tr><td>a<table><tr><td>inner</td></tr></table></td></tr></table>after</center> end");
        Assert.Equal(3, segments.Count);
        Assert.Equal("<center>Title", segments[0].Html);
        HtmlTable table = segments[1].Table;
        Assert.Equal(HtmlAlign.Right, table.Align); // its own align over the center around it
        Assert.Contains("<table><tr><td>inner</td></tr></table>", Assert.Single(table.Cells).Html); // a nested table stays in its cell
        Assert.Equal("<center>after</center> end", segments[2].Html); // the center still open is opened again
        Assert.Equal(HtmlAlign.Center, HtmlTables.Split("<center><table><tr><td>x</td></tr></table></center>")[1].Table.Align);
    }

    [Fact]
    public void Cells_are_placed_with_colspans_and_rowspans_and_unclosed_tags()
    {
        // tg's crew manifest heads each department with a th colspan=3 (manifest.dm); old html leaves cells and rows open
        HtmlTable table = HtmlTables.Split("<table border=1 cellpadding=3><tr><th colspan=3>Command<tr><td rowspan=2>A<td>B<td>C<tr><td>D<td>E</table>")[0].Table;
        Assert.Equal((3, 3, 1, 3), (table.Rows, table.Columns, table.Border, table.Padding));
        Assert.Equal(new[] { ("Command", 0, 0, 1, 3, true), ("A", 1, 0, 2, 1, false), ("B", 1, 1, 1, 1, false), ("C", 1, 2, 1, 1, false), ("D", 2, 1, 1, 1, false), ("E", 2, 2, 1, 1, false) },
            table.Cells.Select(c => (c.Html, c.Row, c.Column, c.RowSpan, c.ColSpan, c.Header)));
        Assert.Equal(HtmlAlign.Center, table.Cells[0].Align); // a th is centred
        Assert.Equal("middle", table.Cells[1].VAlign); // a browser's cell is vertically centred
    }

    [Fact]
    public void Cell_attributes_are_read()
    {
        HtmlTable table = HtmlTables.Split("<table width='100%' cellspacing=0><caption>Cap</caption><tr bgcolor='#ff0000' valign=top><td style='width:7em; text-align: right'>a</td><td bgcolor='#00ff00' width=50>b</td></tr></table>")[0].Table;
        Assert.Equal((100f, 0, "Cap"), (table.WidthPercent, table.Spacing, table.Caption));
        Assert.Equal((84f, HtmlAlign.Right, "top", 0xFF0000FFu), (table.Cells[0].WidthPx, table.Cells[0].Align, table.Cells[0].VAlign, table.Cells[0].Bg));
        Assert.Equal((50f, 0x00FF00FFu), (table.Cells[1].WidthPx, table.Cells[1].Bg));
    }

    private static HtmlTable Grid(string html) => HtmlTables.Split(html)[0].Table;

    [Fact]
    public void Columns_are_as_wide_as_their_content_wants_while_it_fits()
    {
        HtmlTable table = Grid("<table><tr><td>a</td><td>b</td></tr></table>");
        float[] widths = HtmlTables.ColumnWidths(table, new[] { (10f, 40f), (20f, 60f) }, 500, 0);
        Assert.Equal(new[] { 40f, 60f }, widths);
    }

    [Fact]
    public void Narrower_than_its_content_the_columns_grow_from_their_narrowest_by_what_they_lack()
    {
        HtmlTable table = Grid("<table><tr><td>a</td><td>b</td></tr></table>");
        float[] widths = HtmlTables.ColumnWidths(table, new[] { (10f, 40f), (20f, 120f) }, 60, 0);
        // 30 of room over the narrowest 30: column 0 lacks 30 of 130 wanted, column 1 100
        Assert.Equal(60f, widths.Sum(), 3);
        Assert.Equal(10f + 30f * 30f / 130f, widths[0], 3);
        Assert.Equal(new[] { 10f, 20f }, HtmlTables.ColumnWidths(table, new[] { (10f, 40f), (20f, 120f) }, 5, 0)); // never under the narrowest
    }

    [Fact]
    public void A_full_width_table_spreads_the_extra_and_a_spanning_cell_widens_its_columns()
    {
        HtmlTable wide = Grid("<table width='100%'><tr><td>a</td><td>b</td></tr></table>");
        Assert.Equal(new[] { 100f, 300f }, HtmlTables.ColumnWidths(wide, new[] { (10f, 10f), (30f, 30f) }, 400, 0));
        HtmlTable spanned = Grid("<table cellspacing=0><tr><td colspan=2>a long header</td></tr><tr><td>a</td><td>b</td></tr></table>");
        float[] widths = HtmlTables.ColumnWidths(spanned, new[] { (100f, 100f), (10f, 10f), (30f, 30f) }, 400, 0);
        Assert.Equal(100f, widths.Sum(), 3);
        Assert.Equal(25f, widths[0], 3); // the header's 100 spread by the columns' widths 10:30
    }

    [Fact]
    public void Rows_are_as_tall_as_their_cells_and_a_rowspan_adds_to_its_last_row()
    {
        HtmlTable table = Grid("<table cellspacing=0><tr><td rowspan=2>tall</td><td>a</td></tr><tr><td>b</td></tr></table>");
        float[] heights = HtmlTables.RowHeights(table, new[] { 50f, 10f, 15f });
        Assert.Equal(new[] { 10f, 40f }, heights);
    }

    [Fact]
    public void A_chat_lines_cells_carry_their_spans_widths_and_grid_places()
    {
        // tg's health analyzer: columns sized in ems, a trauma row spanning all six (health_analyzer.dm)
        var blocks = new List<HtmlBlock>();
        string text = HtmlText.ToPlain("<table><tr><td style='width:7em;'>Damage:</td><td style='width:5em;'>Brute</td></tr><tr><td rowspan=2>Arm:</td><td>12</td></tr><tr><td>3</td></tr><tr><td colspan=6>Trauma</td></tr></table>", null, null, blocks);
        HtmlBlock Cell(string word) => blocks.Single(b => text.Substring(b.Start, b.Length).Trim() == word);
        Assert.Equal((0, 0, 84f), (Cell("Damage:").Row, Cell("Damage:").Column, Cell("Damage:").WidthPx));
        Assert.Equal((1, 1), (Cell("12").Row, Cell("12").Column));
        Assert.Equal((2, 1), (Cell("3").Row, Cell("3").Column)); // the rowspan above holds column 0
        Assert.Equal((3, 0, 6), (Cell("Trauma").Row, Cell("Trauma").Column, Cell("Trauma").ColSpan));
        Assert.Equal("Damage: Brute\nArm: 12\n3\nTrauma", text); // the chat line's text is as before
    }

    [Fact]
    public void Code_pre_and_their_kin_are_monospace()
    {
        var spans = new List<ChatSpan>();
        string text = HtmlText.ToPage("a <code>b</code> <kbd>c</kbd>", null, spans, null);
        Assert.True(spans.Single(s => text.Substring(s.Start, s.Length) == "b").Style.Mono);
        Assert.True(spans.Single(s => text.Substring(s.Start, s.Length) == "c").Style.Mono);
        Assert.False(spans.First().Style.Mono);
    }
}
