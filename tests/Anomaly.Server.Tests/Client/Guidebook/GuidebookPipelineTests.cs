using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's converter (docs/ai/specs/guidebook.md "Content"), which runs on the player's machine after a download: the wiki's
/// HTML cleaned into BBCode sections, links and redirects resolved, missing links as plain text, images placed or left out, a few
/// downloaded pages built end to end, and hostile HTML parsed without harm.
/// </summary>
public class GuidebookPipelineTests
{
    private static readonly Dictionary<string, LinkTarget> Links = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Space Law"] = new LinkTarget("Space Law", ""),
        ["Security Officer"] = new LinkTarget("Security Officer", ""),
        ["Sec"] = new LinkTarget("Security Officer", "Gear"), // a redirect
    };

    private static List<GuidebookSection> Convert(string html, Dictionary<string, ImageRef> images = null) =>
        new PageConverter("Space Law",
            (title, anchor) => Links.TryGetValue(title, out LinkTarget t) ? new LinkTarget(t.Title, anchor.Length > 0 ? anchor : t.Anchor) : null,
            name => images != null && images.TryGetValue(name, out ImageRef r) ? r : null).Convert(html);

    private static string Body(string html, Dictionary<string, ImageRef> images = null) => Convert(html, images).Single().Text;

    [Fact]
    public void The_wikis_styles_scripts_and_hidden_parts_go_and_its_words_stay()
    {
        string text = Body(
            "<style>.x{color:red}</style><script>alert(1)</script>"
            + "<div class=\"toc\"><ul><li>1 Contents</li></ul></div>"
            + "<p style=\"color:red\" class=\"x\">Arrest the <b>clown</b>, then <i>book</i> him.</p>"
            + "<span style=\"display: none;\">a</span><p>Cost [5]  &amp;   more&nbsp;x</p><!-- a comment -->"
            + "<p>Broken ÿ�marker and lone � here</p>");
        Assert.Equal("Arrest the [b]clown[/b], then [i]book[/i] him.\nCost [lb]5] & more x\nBroken marker and lone here", text);
        Assert.DoesNotContain("�", text);
        Assert.DoesNotContain("color", text);
        Assert.DoesNotContain("Contents", text);
    }

    [Fact]
    public void Pages_split_into_sections_at_their_headings()
    {
        List<GuidebookSection> sections = Convert(
            "<p>Intro.</p><h2><span class=\"mw-headline\" id=\"Arresting_Procedure\">Arresting Procedure</span></h2><p>Cuff them.</p>"
            + "<h3><span class=\"mw-headline\" id=\"Step_1\">Step 1</span></h3><p>Shout.</p>"
            + "<table><tr><td><h3>In a table</h3>cell</td></tr></table>");
        Assert.Equal(new[] { "", "Arresting Procedure", "Step 1" }, sections.Select(s => s.Heading));
        Assert.Equal(new[] { 0, 2, 3 }, sections.Select(s => s.Level));
        Assert.Equal(new[] { "", "Arresting_Procedure", "Step_1" }, sections.Select(s => s.Anchor));
        Assert.Equal("Cuff them.", sections[1].Text);
        Assert.Equal("Shout.\n[table=1][cell][b]In a table[/b]\ncell[/cell][/table]", sections[2].Text); // a heading in a table stays in place
    }

    [Fact]
    public void Links_between_pages_resolve_and_the_others_become_text()
    {
        string text = Body(
            "<p><a href=\"/Space_Law#Arresting_Procedure\">law</a> "
            + "<a href=\"/Sec\" class=\"mw-redirect\">sec</a> "
            + "<a href=\"/Abductor\" title=\"Abductor\">gone</a> "
            + "<a href=\"/edit/Nope\" class=\"new\">red</a> "
            + "<a href=\"https://github.com/tgstation\">github</a> "
            + "<a href=\"https://tgstation13.org/wiki/Security_Officer\">absolute</a> "
            + "<a href=\"#Step_1\">below</a> "
            + "<a href=\"/Category:Jobs\">category</a> "
            + "<a href=\"/index.php?title=Special:Upload&amp;wpDestFile=X.png\" class=\"new\">File:X.png</a>end</p>");
        Assert.Equal(
            "[url=gb:Space Law#Arresting_Procedure]law[/url] [url=gb:Security Officer#Gear]sec[/url] gone red github "
            + "[url=gb:Security Officer]absolute[/url] [url=gb:Space Law#Step_1]below[/url] category end", text);
    }

    [Fact]
    public void Link_values_round_trip_their_special_characters()
    {
        string value = PageConverter.LinkValue(new LinkTarget("100% [Real] #1", "A#b"));
        Assert.DoesNotContain("[", value);
        Assert.DoesNotContain("]", value);
        Assert.True(GuidebookData.TryParseLink(value, out string title, out string anchor));
        Assert.Equal(("100% [Real] #1", "A#b"), (title, anchor));
        Assert.False(GuidebookData.TryParseLink("https://example.org", out _, out _));
        // a quote in a tag's value makes Godot's BBCode look for its closing quote past the tag ("Quartermaster's Office" broke the
        // locations navigation box's table): quotes are encoded too
        string quoted = PageConverter.LinkValue(new LinkTarget("Quartermaster's \"Office\"", "It's"));
        Assert.DoesNotContain("'", quoted);
        Assert.DoesNotContain("\"", quoted);
        Assert.True(GuidebookData.TryParseLink(quoted, out title, out anchor));
        Assert.Equal(("Quartermaster's \"Office\"", "It's"), (title, anchor));
    }

    [Fact]
    public void Legacy_anchors_and_anchors_in_another_case_name_their_sections()
    {
        Assert.Equal("AI_Upload/Cyborg_Upload", PageConverter.DecodeLegacyAnchor("AI_Upload.2FCyborg_Upload"));
        Assert.Equal("Captain's_Antique_Laser_Gun", PageConverter.DecodeLegacyAnchor("Captain.27s_Antique_Laser_Gun"));
        Assert.Equal("Soups_&_Stews", PageConverter.DecodeLegacyAnchor("Soups_.26_Stews"));
        Assert.Equal("Version_1.2", PageConverter.DecodeLegacyAnchor("Version_1.2"));
        Assert.Equal("100%_sure", PageConverter.DecodeLegacyAnchor("100%_sure"));

        var own = new List<string> { "Uses", "AI_Upload/Cyborg_Upload", "Room.20A" };
        Assert.Equal("AI_Upload/Cyborg_Upload", GuidebookBuilder.RealAnchor(own, "AI_Upload.2FCyborg_Upload"));
        Assert.Equal("Uses", GuidebookBuilder.RealAnchor(own, "uses"));
        Assert.Equal("Room.20A", GuidebookBuilder.RealAnchor(own, "Room.20A")); // as written first
        Assert.Null(GuidebookBuilder.RealAnchor(own, "APC")); // a table row's anchor: no section has it

        var index = new GuidebookIndex();
        index.Pages.Add(new GuidebookPageInfo { Title = "Computers" });
        index.Pages.Add(new GuidebookPageInfo { Title = "Guide" });
        var computers = new GuidebookPage { Title = "Computers" };
        computers.Sections.Add(new GuidebookSection());
        computers.Sections.Add(new GuidebookSection { Heading = "AI Upload/Cyborg Upload", Anchor = "AI_Upload/Cyborg_Upload" });
        var guide = new GuidebookPage { Title = "Guide" };
        guide.Sections.Add(new GuidebookSection { Text = "[url=gb:Computers#AI_Upload.2FCyborg_Upload]upload[/url] [url=gb:Computers#APC]apc[/url] [url=gb:Computers]top[/url]" });
        GuidebookBuilder.FixAnchors(index, new[] { computers, guide });
        Assert.Equal("[url=gb:Computers#AI_Upload/Cyborg_Upload]upload[/url] [url=gb:Computers#APC]apc[/url] [url=gb:Computers]top[/url]", guide.Sections[0].Text);
    }

    [Fact]
    public void Images_are_placed_where_known_and_left_out_otherwise()
    {
        var images = new Dictionary<string, ImageRef>
        {
            ["Gavel.png"] = new ImageRef(GuidebookImages.ResPrefix + "Gavel.png", 64, 64),
            ["Big_map.png"] = new ImageRef(GuidebookImages.ResPrefix + "Big_map.png", 1024, 512),
        };
        string text = Body(
            "<p><span typeof=\"mw:File\"><a href=\"/File:Gavel.png\"><img src=\"/images/9/97/Gavel.png\" width=\"32\" height=\"32\"/></a></span> Gavel "
            + "<img src=\"/images/thumb/a/ab/Big_map.png/300px-Big_map.png\" width=\"2048\"/> "
            + "<a href=\"/File:Missing.png\"><img src=\"/images/1/11/Missing.png\" width=\"32\" height=\"32\"/></a>after</p>", images);
        Assert.Equal(
            $"[img width=32 height=32]{GuidebookImages.ResPrefix}Gavel.png[/img] Gavel "
            + $"[img width=1024 height=512]{GuidebookImages.ResPrefix}Big_map.png[/img] after", text);
    }

    [Fact]
    public void Tables_keep_their_grid_with_spans_filled()
    {
        string text = Body(
            "<table class=\"wikitable\"><caption>Crimes</caption><tbody>"
            + "<tr><th colspan=\"2\">Name</th><th>Time</th></tr>"
            + "<tr><td rowspan=\"2\">A</td><td>b</td><td>c</td></tr>"
            + "<tr><td>d</td><td>e</td></tr></tbody></table>");
        Assert.Equal(
            "[b]Crimes[/b]\n[table=3][cell][b]Name[/b][/cell][cell][/cell][cell][b]Time[/b][/cell]"
            + "[cell]A[/cell][cell]b[/cell][cell]c[/cell]"
            + "[cell][/cell][cell]d[/cell][cell]e[/cell][/table]", text);
    }

    [Fact]
    public void Lists_become_bbcode_lists()
    {
        string text = Body("<ul><li>One</li><li>Two <b>bold</b><ol><li>Inner</li></ol></li></ul><dl><dt>Term</dt><dd>Meaning</dd></dl>");
        Assert.Equal("[ul]One\nTwo [b]bold[/b]\n[ol type=1]Inner[/ol][/ul]\n[b]Term[/b]\n[indent]Meaning[/indent]", text);
    }

    [Fact]
    public void Plain_text_of_a_section_drops_the_markup()
    {
        Assert.Equal("Cost [5] Name A b and also",
            GuidebookData.Plain("Cost [lb]5]\n[table=2][cell][b]Name[/b][/cell][cell]A[/cell][/table][url=gb:X]b[/url] [img width=1 height=1]res://x.png[/img]and [i]also[/i]"));
    }

    [Fact]
    public void Images_scale_to_1024_and_station_maps_are_left_out()
    {
        Assert.Equal((1024, 512), GuidebookBuilder.TargetSize(4096, 2048));
        Assert.Equal((300, 200), GuidebookBuilder.TargetSize(300, 200));
        Assert.Equal((477, 1024), GuidebookBuilder.TargetSize(1210, 2600)); // 476.6 rounds up
        var maps = new WikiPage("Maps", "u", "2026-01-01", "h", new[] { "Maps" });
        var guide = new WikiPage("Guide to Atmospherics", "u", "2026-01-01", "h", new[] { "Guides" });
        Assert.True(GuidebookBuilder.IsStationMap(8160, 8160, new[] { maps }));
        Assert.False(GuidebookBuilder.IsStationMap(1640, 240, new[] { maps }));
        Assert.False(GuidebookBuilder.IsStationMap(2834, 4483, new[] { guide }));
    }

    [Fact]
    public void A_few_downloaded_pages_are_built_with_groups_aliases_links_and_the_attribution_line()
    {
        var pages = new List<WikiPage>
        {
            new("Chemist", WikiDownloader.PageUrl("Chemist"), "2024-01-02", "<p>Mixes.</p>", new[] { "Jobs", "Chemistry" }),
            new("Space Law", WikiDownloader.PageUrl("Space Law"), "2026-04-10",
                "<p>See the <a href=\"/Chemist\">chemist</a>, <a href=\"/Abductor\">abductors</a> and <a href=\"/Laws\">laws</a>.</p>"
                + "<h2><span class=\"mw-headline\" id=\"Major_Crimes\">Major Crimes</span></h2><p>Murder.</p>", new[] { "Guides" }),
        };
        var redirects = new Dictionary<string, string> { ["Major Crimes"] = "Space Law#Major Crimes", ["Law"] = "Space Law", ["Laws"] = "Law", ["Abduction"] = "Abductor" };
        (GuidebookIndex index, List<GuidebookPage> built) = new GuidebookBuilder(pages, redirects).BuildPages(new Dictionary<string, ImageRef>(), "2026-12-04");

        Assert.Equal(new[] { "Chemist", "Space Law" }, index.Pages.Select(p => p.Title));
        Assert.Equal(new[] { "Jobs", "Guides" }, index.Pages.Select(p => p.Group));
        Assert.Equal(new[] { "Chemist", "Space_Law" }, index.Pages.Select(p => p.File));
        Assert.Equal("2026-04-10", index.Pages[1].Modified);
        Assert.Equal("2026-12-04", index.Scraped);
        GuidebookPage law = built[1];
        Assert.Equal("See the [url=gb:Chemist]chemist[/url], abductors and [url=gb:Space Law]laws[/url].", law.Sections[0].Text);
        Assert.Equal(new[] { "Law", "Laws" }, law.Sections[0].Aliases); // the chain Laws -> Law -> Space Law
        Assert.Equal(new[] { "Major Crimes" }, law.Sections[1].Aliases); // an alias with an anchor names its section
        Assert.All(built, p => Assert.Contains("Licensed under CC BY-NC-SA 4.0", p.Foot));
        Assert.Contains("https://wiki.tgstation13.org/Space_Law", law.Foot);
    }

    [Fact]
    public void Page_addresses_are_the_wikis()
    {
        Assert.Equal("https://wiki.tgstation13.org/Space_Law", WikiDownloader.PageUrl("Space Law"));
        Assert.Equal("https://wiki.tgstation13.org/Common_Core:Felinids", WikiDownloader.PageUrl("Common Core:Felinids"));
        Assert.Equal("https://wiki.tgstation13.org/Guide_to_food_%26_drinks", WikiDownloader.PageUrl("Guide to food & drinks"));
    }

    [Fact]
    public void File_names_made_from_titles_stay_plain_names_in_their_folder()
    {
        Assert.Equal("Space_Law", GuidebookBuilder.SafeName("Space Law"));
        Assert.Equal(".._.._etc_passwd", GuidebookBuilder.SafeName("../../etc/passwd"));
        Assert.Equal("C__Windows_win.ini", GuidebookBuilder.SafeName("C:\\Windows\\win.ini"));
        // nothing that is "." or "..", empty, or one of the names Windows keeps for devices (no file can be called CON.json)
        Assert.Equal("_..", GuidebookBuilder.SafeName(".."));
        Assert.Equal("_", GuidebookBuilder.SafeName(""));
        Assert.Equal("_Con", GuidebookBuilder.SafeName("Con"));
        Assert.Equal("_nul.png", GuidebookBuilder.SafeName("nul.png"));
        Assert.Equal("_COM1", GuidebookBuilder.SafeName("COM1"));
        Assert.Equal("Console", GuidebookBuilder.SafeName("Console"));
        Assert.Equal(100, GuidebookBuilder.SafeName(new string('a', 500)).Length);
    }

    [Fact]
    public void Deeply_nested_html_is_parsed_and_converted_without_running_out_of_stack()
    {
        // a hostile page: 100,000 nested elements; the parser stops nesting at MaxDepth, so every walk of the tree stays shallow
        string html = string.Concat(Enumerable.Repeat("<div><b>", 50_000)) + "deep" + string.Concat(Enumerable.Repeat("</b></div>", 50_000));
        HtmlNode root = HtmlParser.Parse(html);
        Assert.True(root.Descendants().Max(n => n.Depth) <= HtmlParser.MaxDepth);
        List<GuidebookSection> sections = new PageConverter("Deep", (_, _) => null, _ => null).Convert(html);
        Assert.Contains("deep", GuidebookData.Plain(Assert.Single(sections).Text));
    }

    [Fact]
    public void A_page_asking_for_a_huge_picture_gets_one_no_larger_than_the_cap()
    {
        var images = new Dictionary<string, ImageRef> { ["Gavel.png"] = new ImageRef(GuidebookImages.ResPrefix + "Gavel.png", 64, 64) };
        Assert.Equal($"[img width=64 height=64]{GuidebookImages.ResPrefix}Gavel.png[/img]",
            Body("<a href=\"/File:Gavel.png\"><img src=\"/images/Gavel.png\" width=\"99999999999\" height=\"99999\"/></a>", images));
        Assert.Equal($"[img width=1 height=4096]{GuidebookImages.ResPrefix}Gavel.png[/img]",
            Body("<a href=\"/File:Gavel.png\"><img src=\"/images/Gavel.png\" width=\"1\" height=\"99999\"/></a>", images));
    }

    [Fact]
    public void Tables_over_the_caps_are_written_as_text_not_laid_out()
    {
        // spans that would draw millions of cells from a few kilobytes
        string bomb = "<table>" + string.Concat(Enumerable.Repeat("<tr><td colspan=\"64\" rowspan=\"3000\">x</td></tr>", 3000)) + "</table>";
        string text = Body(bomb);
        Assert.DoesNotContain("[table=", text);
        Assert.Equal(3000, Regex.Matches(text, "x").Count);
        // too many rows, or too many columns
        Assert.DoesNotContain("[table=", Body("<table>" + string.Concat(Enumerable.Repeat("<tr><td>r</td></tr>", PageConverter.MaxTableRows + 1)) + "</table>"));
        Assert.DoesNotContain("[table=", Body("<table><tr>" + string.Concat(Enumerable.Repeat("<td>c</td>", PageConverter.MaxTableColumns + 1)) + "</tr></table>"));
        // a real-sized table is still a table, with its caption
        Assert.StartsWith("[b]Big[/b]\n[table=25]", Body("<table><caption>Big</caption>" + string.Concat(Enumerable.Repeat("<tr>" + string.Concat(Enumerable.Repeat("<td>c</td>", 25)) + "</tr>", 1000)) + "</table>"));
        // the page's budget: once its tables have drawn MaxPageCells cells, the next is text
        string table = "<table>" + string.Concat(Enumerable.Repeat("<tr>" + string.Concat(Enumerable.Repeat("<td>c</td>", 40)) + "</tr>", 1000)) + "</table>"; // 40,000 cells
        string page = Body(string.Concat(Enumerable.Repeat(table, PageConverter.MaxPageCells / 40_000 + 1)));
        Assert.Equal(PageConverter.MaxPageCells / 40_000, Regex.Matches(page, @"\[table=").Count);
    }

    [Fact]
    public void Duplicate_page_file_names_stay_within_the_name_length()
    {
        string a = new string('a', 150), b = a + "?"; // both SafeName to the same 100 characters
        var pages = new List<WikiPage> { new(a, "u", "", "<p>1</p>", new string[0]), new(b, "u", "", "<p>2</p>", new string[0]) };
        (GuidebookIndex index, _) = new GuidebookBuilder(pages, new Dictionary<string, string>()).BuildPages(new Dictionary<string, ImageRef>(), "2026-12-04");
        Assert.Equal(new[] { new string('a', 100), new string('a', 98) + "_2" }, index.Pages.Select(p => p.File));
        Assert.All(index.Pages, p => Assert.Equal(p.File, GuidebookBuilder.SafeName(p.File))); // GuidebookData.Load takes them
    }
}
