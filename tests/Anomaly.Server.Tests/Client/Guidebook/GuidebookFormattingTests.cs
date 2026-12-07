using System.IO;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The fixes of the guidebook's formatting check (docs/ai/specs/guidebook.md, "Tables" and "Formatting check"): a wiki tooltip's text left out
/// (the chemistry tables' formulas), a list in a table cell drawn as bullet lines (Godot measured it unwrapped and squeezed every other column),
/// and the check itself finding each kind of defect, and none in the downloaded fixture.
/// </summary>
public class GuidebookFormattingTests
{
    private static List<GuidebookSection> Convert(string html) =>
        new PageConverter("Chemist", (title, anchor) => new LinkTarget(title, anchor), _ => null).Convert(html);

    [Fact]
    public void A_tooltips_text_is_left_out_and_the_formula_keeps_its_own_lines()
    {
        string text = Convert("<table><tr><td>3 parts <span class=\"tooltip\"><a href=\"#Phenol\">Phenol</a><div class=\"tooltiptext\">1 part Oil<br/>"
            + "<p>1 part <span class=\"tooltip\">Carbon<div class=\"tooltiptext\">nested recipe</div></span></p></div></span><br/>"
            + "<p>2 parts Nitrogen<br/></p>PURITY buffer: 5 parts Sodium</td></tr></table>").Single().Text;
        Assert.Equal("[table=1][cell]3 parts [url=gb:Chemist#Phenol]Phenol[/url]\n2 parts Nitrogen\nPURITY buffer: 5 parts Sodium[/cell][/table]", text);
    }

    [Fact]
    public void The_downloaded_reagent_table_reads_as_on_the_wiki()
    {
        GuidebookData data = WikiFixture.Downloaded.Data;
        GuidebookPage chemist = data.Pages[data.Index.Pages.FindIndex(p => p.Title == "Chemist")];
        GuidebookSection medicines = chemist.Sections.Single(s => s.Anchor == "Medicines");
        Assert.DoesNotContain("Ash", medicines.Text); // the hover-only recipe of an ingredient
        Assert.Contains("1 part [url=gb:Chemist#Carbon]Carbon[/url]\n1 part Water", medicines.Text);
        string drawn = GuidebookTables.Compact(medicines.Text);
        Assert.DoesNotContain("[ul]", drawn);
        Assert.Contains("[cell]Heals bruises, unlike [url=gb:Chemist#Bicaridine]Bicaridine[/url]'s cousin.\n•\u00a0Fast at first\n•\u00a0Slower later\n[indent]◦\u00a0never on the dead[/indent][/cell]",
            drawn);
    }

    [Fact]
    public void A_list_in_a_cell_becomes_bullet_lines_and_tidying_twice_changes_nothing()
    {
        string table = "[table=2][cell][b]Name[/b][/cell][cell]Notes[/cell][cell]Helbital[/cell][cell]Heals.\n[ul]If not in crit: [b]heals[/b]\n"
            + "[url=gb:Crit]If in crit[/url][/ul]\n[ol type=1]First\nSecond[ul]Inner[/ul]\n[/ol]\nDone.[/cell][/table]";
        string drawn = GuidebookTables.Compact(table);
        Assert.Equal("[table=2][cell][b]Name[/b][/cell][cell]Notes[/cell][cell]Helbital[/cell][cell]Heals.\n•\u00a0If not in crit: [b]heals[/b]\n"
            + "•\u00a0[url=gb:Crit]If in crit[/url]\n1.\u00a0First\n2.\u00a0Second[indent]◦\u00a0Inner[/indent]\n\nDone.[/cell][/table]", drawn);
        Assert.Equal(drawn, GuidebookTables.Compact(drawn));
        Assert.Equal("[ul]a\nb[/ul]", GuidebookTables.Compact("[ul]a\nb[/ul]")); // a list outside a table stays a list

        // a table inside a list's cell keeps its own cells (they were tidied with it) and gets no bullet
        string nested = "[table=1][cell][ul]Item\n[table=2][cell]x[/cell][cell]y[/cell][/table][/ul][/cell][/table]";
        Assert.Equal("[table=1][cell]•\u00a0Item\n[table=2][cell]x[/cell][cell]y[/cell][/table][/cell][/table]", GuidebookTables.Compact(nested));
    }

    [Fact]
    public void A_short_table_too_wide_for_its_words_is_cut_into_groups_of_columns_and_a_long_one_is_not()
    {
        // a navigation box: eight departments, each heading over a cell of room names (each column needs about 15 letters, 120 px)
        string[] heads = { "General", "Service", "Medical", "Supply", "Research", "Engineering", "Security", "Command" };
        string Navbox(int rows)
        {
            var sb = new System.Text.StringBuilder("[table=8]");
            foreach (string head in heads)
                sb.Append("[cell][b]").Append(head).Append("[/b][/cell]");
            for (int r = 1; r < rows; r++)
                foreach (string head in heads)
                    sb.Append("[cell]").Append(head).Append("Department ").Append(r).Append("[/cell]");
            return sb.Append("[/table]").ToString();
        }
        Assert.True(heads.Sum(h => GuidebookTables.MinWidth(h + "Department")) > GuidebookTables.PaneWidth);

        string drawn = GuidebookTables.Compact(Navbox(2));
        List<(int Columns, List<string> Cells)> tables = GuidebookTables.Tables(drawn);
        Assert.True(tables.Count > 1);
        Assert.Equal(heads.Length, tables.Sum(t => t.Columns)); // every column once
        Assert.All(tables, t => Assert.Equal(2 * t.Columns, t.Cells.Count)); // each with its heading and its row
        Assert.Equal(new[] { "General", "GeneralDepartment 1" }, tables[0].Cells.Where((_, i) => i % tables[0].Columns == 0).Select(GuidebookData.Plain));
        Assert.All(tables, t => Assert.True(Enumerable.Range(0, t.Columns).Sum(c => GuidebookTables.MinWidth(t.Cells[t.Columns + c]))
            + (t.Columns - 1) * GuidebookTables.ColumnGap <= GuidebookTables.PaneWidth));
        Assert.Equal(drawn, GuidebookTables.Compact(drawn)); // tidying again changes nothing

        // a data table of many rows stays whole: cutting it would part each row's cells
        Assert.Single(GuidebookTables.Tables(GuidebookTables.Compact(Navbox(GuidebookTables.MaxSplitRows + 1))));
    }

    [Fact]
    public void Column_groups_hold_only_their_rows_and_tidying_them_again_changes_nothing()
    {
        string a = new('a', 40), b = new('b', 40), c = new('c', 40);
        // three columns too wide together; the second row has text only in the first two
        string t1 = $"[table=3][cell]H0[/cell][cell]H1[/cell][cell]{c}[/cell][cell]{a}[/cell][cell]{b}[/cell][cell][/cell][/table]";
        // a navigation box of eight columns, its second row filling the first four, its third row the last four
        var nav = new System.Text.StringBuilder("[table=8]");
        for (int col = 0; col < 8; col++)
            nav.Append("[cell][b]Department").Append(col).Append("[/b][/cell]");
        for (int col = 0; col < 8; col++)
            nav.Append("[cell]").Append(col < 4 ? "• Engineering Office Storage" : "").Append("[/cell]");
        for (int col = 0; col < 8; col++)
            nav.Append("[cell]").Append(col >= 4 ? "• Telecommunications Satellite" : "").Append("[/cell]");
        string t2 = nav.Append("[/table]").ToString();

        foreach (string table in new[] { t1, t2 })
        {
            string drawn = GuidebookTables.Compact(table);
            Assert.True(GuidebookTables.Tables(drawn).Count > 1); // it was cut
            Assert.Equal(drawn, GuidebookTables.Compact(drawn));
            Assert.Equal(drawn, GuidebookTables.Compact(GuidebookTables.Compact(drawn)));
            foreach ((int columns, List<string> cells) in GuidebookTables.Tables(drawn))
                for (int r = 0; r < cells.Count / columns; r++)
                    Assert.Contains(cells.Skip(r * columns).Take(columns), cell => !string.IsNullOrWhiteSpace(cell)); // no empty row
            var page = new GuidebookPage { Title = "Box" };
            page.Sections.Add(new GuidebookSection { Text = table });
            var data = new GuidebookData(new GuidebookIndex { Pages = { new GuidebookPageInfo { Title = "Box", File = "Box" } } }, new List<GuidebookPage> { page });
            Assert.Equal(0, GuidebookAudit.Count(GuidebookAudit.Check(data, _ => true))[GuidebookDefect.EmptyColumnOrRow]);
        }
        Assert.Contains("[table=1][cell]" + c + "[/cell][/table]", GuidebookTables.Compact(t1)); // the third column alone, without the row empty in it
    }

    [Fact]
    public void A_picture_claiming_a_huge_width_does_not_overflow_the_measure()
    {
        string cell = "[img width=2000000000 height=1]res://guidebook-wiki/images/x.png[/img]";
        string table = $"[table=3][cell]{cell}[/cell][cell]{cell}[/cell][cell]{cell}[/cell][cell]a[/cell][cell]b[/cell][cell]c[/cell][/table]";
        string drawn = GuidebookTables.Compact(table); // each column is its own group, nothing throws
        Assert.Equal(3, GuidebookTables.Tables(drawn).Count);
        var page = new GuidebookPage { Title = "Huge" };
        page.Sections.Add(new GuidebookSection { Text = table });
        var data = new GuidebookData(new GuidebookIndex { Pages = { new GuidebookPageInfo { Title = "Huge", File = "Huge" } } }, new List<GuidebookPage> { page });
        Assert.Contains(GuidebookAudit.Check(data, _ => true), f => f.Kind == GuidebookDefect.WideTable);
    }

    [Fact]
    public void The_check_finds_each_kind_of_defect()
    {
        var index = new GuidebookIndex { Groups = { "Guides" } };
        var page = new GuidebookPage { Title = "Bad" };
        page.Sections.Add(new GuidebookSection { Text = "Left {{Template}} and <span class=\"x\">tags</span> and &amp;nbsp; and __NOTOC__.\n\n\nGap. [code]<b>shown on purpose</b>[/code]" });
        page.Sections.Add(new GuidebookSection { Heading = " ", Level = 2, Anchor = "_", Text = "x" });
        page.Sections.Add(new GuidebookSection { Heading = "Nothing here", Level = 2, Anchor = "Nothing_here", Text = "" });
        page.Sections.Add(new GuidebookSection
        {
            Heading = "Tables", Level = 2, Anchor = "Tables",
            Text = "[table=2][cell]a[/cell][cell][ul]long item[/ul][/cell][cell]b[/cell][cell]c[/cell][/table]\n"
                + "[table=1][cell][img width=900 height=10]res://guidebook-wiki/images/Wide.png[/img][/cell][/table]\n"
                + "[url=gb:Nowhere]x[/url] [url=gb:Good#No_such_words]y[/url] [url=gb:Good#Real_words]z[/url] [url=gb:Good#Top]w[/url]",
        });
        var good = new GuidebookPage { Title = "Good" };
        good.Sections.Add(new GuidebookSection { Text = "Real words here." });
        good.Sections.Add(new GuidebookSection { Heading = "Top", Level = 2, Anchor = "Top", Text = "t" });
        index.Pages.Add(new GuidebookPageInfo { Title = "Bad", File = "Bad", Group = "Guides" });
        index.Pages.Add(new GuidebookPageInfo { Title = "Good", File = "Good", Group = "Guides" });
        var data = new GuidebookData(index, new List<GuidebookPage> { page, good });
        var html = new Dictionary<string, string> { ["Bad"] = "<ul><li>a<ul><li>b<ol><li>c</li></ol></li></ul></li></ul>" };

        List<GuidebookFinding> found = GuidebookAudit.Check(data, path => !path.EndsWith("Wide.png", StringComparison.Ordinal), html);
        Dictionary<GuidebookDefect, int> counts = GuidebookAudit.Count(found);
        Assert.Equal(new[] { "{{", "}}", "<span class=\"x\">", "</span>", "&amp;", "__NOTOC__" },
            found.Where(f => f.Kind == GuidebookDefect.Markup).Select(f => f.Detail)); // not the code block's tags
        Assert.Equal(1, counts[GuidebookDefect.BlankLines]);
        Assert.Equal(1, counts[GuidebookDefect.EmptyHeading]);
        Assert.Equal(1, counts[GuidebookDefect.EmptySection]);
        // the picture wider than the page; the list in a cell is drawn as bullet lines, which fit
        Assert.Equal(new[] { "1 columns at least 1800 px" }, found.Where(f => f.Kind == GuidebookDefect.WideTable).Select(f => f.Detail.Split(':')[0]));
        Assert.Equal(1, counts[GuidebookDefect.MissingImage]);
        Assert.Equal(new[] { "Nowhere" }, found.Where(f => f.Kind == GuidebookDefect.DeadLink).Select(f => f.Detail));
        Assert.Equal(new[] { "Good#No_such_words" }, found.Where(f => f.Kind == GuidebookDefect.MissingAnchor).Select(f => f.Detail));
        Assert.Equal(1, counts[GuidebookDefect.ListNesting]); // the HTML nests three deep, the BBCode not at all
        Assert.Equal(0, counts[GuidebookDefect.EmptyColumnOrRow]); // drawn tables are tidied first

        // before the window looked for an anchor's words, every anchor no section has opened the page's top
        Assert.Equal(2, GuidebookAudit.Count(GuidebookAudit.Check(data, _ => true, looseAnchors: false))[GuidebookDefect.MissingAnchor]);
    }

    [Fact]
    public void The_downloaded_fixture_has_no_formatting_defects_but_the_left_out_station_map()
    {
        (_, string folder, GuidebookData data) = WikiFixture.Downloaded;
        List<GuidebookFinding> found = GuidebookAudit.Check(data, path => GuidebookImages.FileOf(folder, path) is string f && File.Exists(f));
        // the Map section held only the full-size station map, which is left out on purpose (the game has its own minimap)
        Assert.Equal(new[] { new GuidebookFinding(GuidebookDefect.EmptySection, "MetaStation", "Map", "Map") }, found);
    }
}
