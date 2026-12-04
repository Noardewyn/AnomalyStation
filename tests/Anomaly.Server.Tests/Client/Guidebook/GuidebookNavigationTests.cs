using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook window's models (docs/ai/specs/guidebook.md, "The window" and "The search"): links between pages and Back
/// (<see cref="GuidebookNavigator"/>), the search palette's keyboard choice (<see cref="GuidebookPalette"/>) and the tables made drawable
/// (<see cref="GuidebookTables"/>).
/// </summary>
public class GuidebookNavigationTests
{
    private static GuidebookData Book()
    {
        var index = new GuidebookIndex { Groups = { "Guides" } };
        var pages = new List<GuidebookPage>();
        foreach ((string title, string[] anchors) in new[]
                 {
                     ("Crowbar", new[] { "Uses" }), ("Space Law", new[] { "Arresting_Procedure", "Sentencing" }), ("100% [Pure] Plasma", Array.Empty<string>()),
                 })
        {
            index.Pages.Add(new GuidebookPageInfo { Title = title, File = title, Group = "Guides" });
            var page = new GuidebookPage { Title = title };
            page.Sections.Add(new GuidebookSection { Text = "Opening text." });
            foreach (string anchor in anchors)
                page.Sections.Add(new GuidebookSection { Heading = anchor.Replace('_', ' '), Level = 2, Anchor = anchor, Text = "Text." });
            pages.Add(page);
        }
        return new GuidebookData(index, pages);
    }

    [Fact]
    public void A_link_opens_its_page_at_its_section_and_back_returns()
    {
        var nav = new GuidebookNavigator(Book());
        Assert.False(nav.CanGoBack);
        Assert.True(nav.Open(0));
        Assert.False(nav.CanGoBack); // nothing before the first page

        Assert.True(nav.Follow("gb:Space%20Law#Sentencing"));
        Assert.Equal((1, 2), (nav.Page, nav.Section));
        Assert.True(nav.CanGoBack);

        Assert.True(nav.Follow("gb:100%25 %5BPure%5D Plasma")); // the tool's percent-encoding of "%" and "["
        Assert.Equal((2, 0), (nav.Page, nav.Section));

        Assert.True(nav.Back());
        Assert.Equal((1, 0), (nav.Page, nav.Section)); // back at the top of the page before
        Assert.True(nav.Back());
        Assert.Equal(0, nav.Page);
        Assert.False(nav.Back());
        Assert.Equal(0, nav.Page);
    }

    [Fact]
    public void A_link_to_an_unknown_page_or_anchor_and_other_metas()
    {
        var nav = new GuidebookNavigator(Book());
        nav.Open(0);
        Assert.False(nav.Follow("gb:Wrench"));
        Assert.False(nav.Follow("https://wiki.tgstation13.org/Crowbar"));
        Assert.False(nav.Follow(null));
        Assert.Equal(0, nav.Page);
        Assert.False(nav.CanGoBack);

        Assert.True(nav.Follow("gb:space law#No_Such_Anchor")); // a title in another case; an anchor the page lacks opens its top
        Assert.Equal((1, 0), (nav.Page, nav.Section));
        Assert.True(nav.Follow("gb:Crowbar#uses")); // an anchor in another case finds its section
        Assert.Equal((0, 1), (nav.Page, nav.Section));
        Assert.False(nav.Open(7));
        Assert.False(nav.Open(-1));
        Assert.Equal(0, nav.Page); // still on the Crowbar page
    }

    [Fact]
    public void A_link_within_the_page_moves_to_the_section_without_a_back_step()
    {
        var nav = new GuidebookNavigator(Book());
        nav.Open(1);
        Assert.True(nav.Follow("gb:Space Law#Arresting_Procedure"));
        Assert.Equal((1, 1), (nav.Page, nav.Section));
        Assert.False(nav.CanGoBack);
    }

    [Fact]
    public void Back_remembers_a_bounded_number_of_pages()
    {
        var nav = new GuidebookNavigator(Book());
        nav.Open(0);
        for (int i = 0; i < GuidebookNavigator.MaxHistory + 20; i++)
            nav.Open(i % 2 == 0 ? 1 : 0);
        int steps = 0;
        while (nav.Back())
            steps++;
        Assert.Equal(GuidebookNavigator.MaxHistory, steps);
    }

    private static GuidebookHit Hit(int page) => new() { Page = page, Section = 0, Excerpt = "", Marks = Array.Empty<(int, int)>(), Terms = Array.Empty<string>() };

    [Fact]
    public void The_palette_chooses_with_up_and_down_and_enter_takes_the_choice()
    {
        var asked = new List<string>();
        var palette = new GuidebookPalette(q =>
        {
            asked.Add(q);
            return q == "plasma" ? new List<GuidebookHit> { Hit(4), Hit(5), Hit(6) } : new List<GuidebookHit>();
        });
        Assert.True(palette.ShowsSuggestions);
        Assert.Null(palette.Chosen);
        Assert.NotEmpty(GuidebookPalette.Suggestions);

        palette.SetQuery("  plasma ");
        Assert.Equal(new[] { "plasma" }, asked); // trimmed
        Assert.False(palette.ShowsSuggestions);
        Assert.Equal(4, palette.Chosen.Page);
        palette.Move(-1);
        Assert.Equal(0, palette.Selected); // stays on the first
        palette.Move(1);
        palette.Move(1);
        palette.Move(1);
        Assert.Equal(2, palette.Selected); // stays on the last
        Assert.Equal(6, palette.Chosen.Page);
        palette.Move(-1);
        Assert.Equal(5, palette.Chosen.Page);

        palette.SetQuery("plasma");
        Assert.Equal(0, palette.Selected); // a new search chooses its first result
        Assert.True(palette.Choose(2));
        Assert.Equal(6, palette.Chosen.Page);
        Assert.False(palette.Choose(3));
        Assert.Equal(6, palette.Chosen.Page);

        palette.SetQuery("nothing");
        Assert.Null(palette.Chosen);
        palette.Move(1);
        Assert.Equal(0, palette.Selected);
        palette.SetQuery("   ");
        Assert.True(palette.ShowsSuggestions);
        Assert.Equal(3, asked.Count); // an empty search is not run

        // results found off the main thread are shown as they are
        palette.Show(" plasma ", new List<GuidebookHit> { Hit(8), Hit(9) });
        Assert.Equal(("plasma", 8, 0), (palette.Query, palette.Chosen.Page, palette.Selected));
        palette.Show("", new List<GuidebookHit> { Hit(8) });
        Assert.True(palette.ShowsSuggestions);
        Assert.Null(palette.Chosen);
        Assert.Equal(3, asked.Count);
    }

    [Fact]
    public void Tables_lose_columns_empty_in_every_row_and_rows_with_one_filled_cell()
    {
        // a wiki navigation box: "Portal" spans three columns, the infobox the whole table
        string spans = "[table=4][cell]Portal[/cell][cell][/cell][cell][/cell][cell]Guides[/cell]"
            + "[cell]A[/cell][cell][/cell][cell]B[/cell][cell]C[/cell]"
            + "[cell][table=2][cell]x[/cell][cell][/cell][cell]y[/cell][cell][/cell][/table][/cell][cell][/cell][cell][/cell][cell][/cell][/table]after";
        Assert.Equal("[table=3][cell]Portal[/cell][cell][/cell][cell]Guides[/cell][cell]A[/cell][cell]B[/cell][cell]C[/cell][/table]\n"
            + "[table=1][cell]x[/cell][cell]y[/cell][/table]\nafter", GuidebookTables.Compact(spans));
    }

    [Fact]
    public void A_column_filled_only_by_a_row_taken_out_is_dropped()
    {
        string table = "[table=3][cell]Header[/cell][cell][/cell][cell][/cell][cell][/cell][cell]a[/cell][cell]b[/cell][cell][/cell][cell]c[/cell][cell]d[/cell][/table]";
        Assert.Equal("Header\n[table=2][cell]a[/cell][cell]b[/cell][cell]c[/cell][cell]d[/cell][/table]", GuidebookTables.Compact(table));
    }

    [Fact]
    public void Tidying_a_tidied_page_changes_nothing()
    {
        GuidebookData data = WikiFixture.Downloaded.Data; // pages as a download converts them
        int tables = 0;
        foreach (GuidebookSection section in data.Pages.SelectMany(p => p.Sections))
        {
            string once = GuidebookTables.Compact(section.Text);
            Assert.Equal(once, GuidebookTables.Compact(once));
            tables += section.Text.Contains("[table=", StringComparison.Ordinal) ? 1 : 0;
        }
        Assert.True(tables > 0);
    }

    [Fact]
    public void A_data_table_with_blank_cells_keeps_its_columns()
    {
        string data = "before [table=3][cell][b]Gas[/b][/cell][cell][b]Colour[/b][/cell][cell][b]Note[/b][/cell]"
            + "[cell]Plasma[/cell][cell]purple[/cell][cell][/cell][cell]N2O[/cell][cell][/cell][cell]sleepy[/cell][/table] after";
        Assert.Equal(data, GuidebookTables.Compact(data));
        Assert.Equal("no tables", GuidebookTables.Compact("no tables"));
        Assert.Equal("[table=x][cell]a[/cell][/table]", GuidebookTables.Compact("[table=x][cell]a[/cell][/table]")); // not a table it knows: left alone
        Assert.Equal("[table=2][cell]a[/cell]", GuidebookTables.Compact("[table=2][cell]a[/cell]")); // unclosed
    }
}
