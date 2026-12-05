using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The find bar's model (docs/ai/specs/guidebook.md, "Find in the page"): plain-text, case-insensitive matching over the page as drawn (tables and
/// lists included, tags and pictures not), next and previous wrapping, where a match is drawn, its marks nested inside the tags around it, and
/// the words of a link's anchor that names no section.
/// </summary>
public class GuidebookFindTests
{
    private static readonly string[] Page =
    {
        "", // the top section's heading
        "Mix [b]Vodka[/b] with [url=gb:Ice]ice[/url].\nA second line about vodka.",
        "Drinks [lb]VODKA] list",
        "[table=2][cell][b]Name[/b][/cell][cell]Recipe[/cell][cell]Screwdriver[/cell][cell]• 1 part Vodka\n• 1 part Orange[/cell][/table]\nAfter the table: [img width=32 height=32]res://guidebook-wiki/images/Vodka.png[/img] done",
    };

    [Fact]
    public void Every_match_is_found_in_page_order_ignoring_case_tags_and_pictures()
    {
        var find = new GuidebookFind(Page);
        find.Search("vodka");
        Assert.Equal(new[] { (1, 4), (1, 40), (2, 8), (3, 38) }, find.Matches.Select(m => (m.Block, m.Start)));
        Assert.All(find.Matches, m => Assert.Equal("vodka", find.PlainOf(m.Block).Substring(m.Start, m.Length), ignoreCase: true));
        Assert.Equal("1 of 4", find.Status); // the picture's file name is no text
        Assert.Equal("Mix Vodka with ice.\nA second line about vodka.", find.PlainOf(1));
        Assert.Equal("Drinks [VODKA] list", find.PlainOf(2)); // "[lb]" is the "[" it draws

        find.Search("[vodka]");
        Assert.Single(find.Matches);
        find.Search("screwdriver");
        Assert.Single(find.Matches); // inside a table cell
        // cells are apart: the end of one cell and the start of the next, which would run together without the break between them, match nothing
        foreach (string across in new[] { "driver• 1", "NameRecipe", "ameRec" })
        {
            find.Search(across);
            Assert.Empty(find.Matches);
            Assert.Equal("No matches", find.Status);
        }
        // the same words in one cell's text do match (the query itself is fine)
        var joined = new GuidebookFind(new[] { "[table=1][cell]Screwdriver• 1 part[/cell][cell]NameRecipe[/cell][/table]" });
        joined.Search("driver• 1");
        Assert.Single(joined.Matches);
        joined.Search("ameRec");
        Assert.Single(joined.Matches);
        find.Search("   ");
        Assert.Empty(find.Matches);
        Assert.Equal("", find.Status);
        Assert.Equal(-1, find.Current);
    }

    [Fact]
    public void Next_and_previous_wrap_and_a_search_starts_at_the_block_in_view()
    {
        var find = new GuidebookFind(Page);
        find.Search("vodka", fromBlock: 2);
        Assert.Equal(2, find.Current); // the first match in the block in view or after it
        Assert.True(find.Next());
        Assert.Equal(3, find.Current);
        Assert.True(find.Next());
        Assert.Equal(0, find.Current); // after the last: the first
        Assert.True(find.Previous());
        Assert.Equal(3, find.Current); // before the first: the last
        Assert.Equal("4 of 4", find.Status);

        find.Search("vodka", fromBlock: 99);
        Assert.Equal(0, find.Current); // nothing after the view: the page's first
        find.Search("gin");
        Assert.False(find.Next());
        Assert.False(find.Previous());
        Assert.Equal(-1, find.Current);
    }

    [Fact]
    public void Marks_nest_inside_the_tags_around_them_and_the_current_one_is_stronger()
    {
        var find = new GuidebookFind(Page);
        find.Search("vodka with ice");
        Assert.Single(find.Matches);
        // a match over bold text and a link's start is marked in pieces, each inside the tags around it
        Assert.Equal("Mix [b][bgcolor=#cur][color=#ink]Vodka[/color][/bgcolor][/b][bgcolor=#cur][color=#ink] with [/color][/bgcolor]"
            + "[url=gb:Ice][bgcolor=#cur][color=#ink]ice[/color][/bgcolor][/url].\nA second line about vodka.",
            find.Marked(1, "all", "cur", "ink"));

        find.Search("vodka");
        string marked = find.Marked(2, "all", "cur", "ink");
        Assert.Equal("Drinks [lb][bgcolor=#all][color=#ink]VODKA[/color][/bgcolor]] list", marked); // not the current one
        find.Search("[vodka");
        Assert.Equal("Drinks [bgcolor=#cur][color=#ink][lb]VODKA[/color][/bgcolor]] list", find.Marked(2, "all", "cur", "ink")); // "[lb]" whole
        Assert.Equal(Page[1], find.Marked(1, "all", "cur", "ink")); // a block without matches is left as it is
    }

    [Fact]
    public void A_match_is_placed_in_its_paragraph_and_a_table_counts_as_one()
    {
        var find = new GuidebookFind(Page);
        find.Search("a second line");
        Assert.Equal((1, 0.0), find.Place(0)); // the second paragraph of block 1, at its start
        find.Search("vodka");
        (int paragraph, double fraction) = find.Place(0);
        Assert.Equal(0, paragraph);
        Assert.InRange(fraction, 0.1, 0.3); // "Mix Vodka with ice." : 4 of 20 characters in
        (paragraph, fraction) = find.Place(3);
        Assert.Equal(0, paragraph); // the line breaks inside a table's cells are no paragraphs of the page
        Assert.InRange(fraction, 0.5, 0.95);
        find.Search("done");
        Assert.Equal(1, find.Place(0).Paragraph); // the line after the table
    }

    [Fact]
    public void A_query_is_cut_and_the_matches_are_capped()
    {
        var find = new GuidebookFind(new[] { new string('a', GuidebookFind.MaxMatches * 2 + 10) });
        find.Search("a");
        Assert.Equal(GuidebookFind.MaxMatches, find.Matches.Count);
        Assert.True(find.Capped);
        Assert.Equal($"1 of {GuidebookFind.MaxMatches}+", find.Status);
        find.Search(new string('a', GuidebookFind.MaxQuery + 50));
        Assert.Equal(GuidebookFind.MaxQuery, find.Query.Length);
        find.Search("aaa");
        Assert.False(find.Capped);
        Assert.Equal(1336, find.Matches.Count); // 4,010 a's hold 1,336 runs of three that do not overlap
    }

    [Fact]
    public void A_loose_anchor_finds_its_words_best_where_they_name_a_row()
    {
        var find = new GuidebookFind(new[]
        {
            "", "Mix with Bicaridine first.",
            "", "[table=2][cell]Bicaridines[/cell][cell]x[/cell][cell][b]Bicaridine[/b]▮\nInverse: none[/cell][cell]y[/cell][/table]",
            "", "Captain's office",
        });
        GuidebookFindMatch? row = find.FindAnchor("Bicaridine");
        Assert.Equal(new GuidebookFindMatch(3, 18, 10), row); // the cell that starts with the whole word, not the mention or the longer word before it
        Assert.Equal(new GuidebookFindMatch(5, 0, 16), find.FindAnchor("Captain.27s_office")); // the wiki's legacy ".27" is "'"
        Assert.Null(find.FindAnchor("Nowhere"));
        Assert.Null(find.FindAnchor(""));
        Assert.Equal(-1, find.Current); // the find bar's state is left alone
    }

    [Fact]
    public void The_page_blocks_are_headings_then_tidied_text()
    {
        var page = new GuidebookPage();
        page.Sections.Add(new GuidebookSection { Text = "Top" });
        page.Sections.Add(new GuidebookSection { Heading = "Use [x]", Level = 2, Anchor = "Use", Text = "[table=2][cell]a[/cell][cell][/cell][/table]" });
        List<string> blocks = GuidebookFind.BlocksOf(page);
        Assert.Equal(new[] { "", "Top", "Use [lb]x]", "[table=1][cell]a[/cell][/table]" }, blocks);
    }
}
