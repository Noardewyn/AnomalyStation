using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared.Guidebook;
using Anomaly.Client.Shared.Icons;
using Anomaly.Tools.Guidebook;

namespace Anomaly.Core.Tests.Tools.Guidebook;

/// <summary>
/// The guidebook's content pipeline (tools/Anomaly.Tools.Guidebook, docs/ai/specs/guidebook.md "Content"): the wiki's
/// HTML cleaned into BBCode sections, links and redirects resolved, missing links as plain text, images placed or left
/// out, the GIF first frame, and a small dump built end to end.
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
            ["Gavel.png"] = new ImageRef(GuidebookBuilder.ImageResPath + "Gavel.png", 64, 64),
            ["Big_map.png"] = new ImageRef(GuidebookBuilder.ImageResPath + "Big_map.png", 1024, 512),
        };
        string text = Body(
            "<p><span typeof=\"mw:File\"><a href=\"/File:Gavel.png\"><img src=\"/images/9/97/Gavel.png\" width=\"32\" height=\"32\"/></a></span> Gavel "
            + "<img src=\"/images/thumb/a/ab/Big_map.png/300px-Big_map.png\" width=\"2048\"/> "
            + "<a href=\"/File:Missing.png\"><img src=\"/images/1/11/Missing.png\" width=\"32\" height=\"32\"/></a>after</p>", images);
        Assert.Equal(
            "[img width=32 height=32]res://assets/tg-wiki/images/Gavel.png[/img] Gavel "
            + "[img width=1024 height=512]res://assets/tg-wiki/images/Big_map.png[/img] after", text);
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
    public void A_gifs_first_frame_becomes_a_png()
    {
        byte[] gif = TwoFrameGif();
        Raster frame = PngDecoder.Decode(ImageProcessor.FirstFrame(gif));
        Assert.Equal((3, 1), (frame.Width, frame.Height));
        // first frame: red, green, transparent (index 3); the second frame (all blue) is not taken
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 0 }, frame.Pixels);
    }

    // A 3x1 GIF89a: palette red, green, blue, black; frame 1 is red, green, transparent; frame 2 is all blue. LZW codes of 3
    // bits, each pixel after a clear code so the table never grows.
    private static byte[] TwoFrameGif()
    {
        var b = new List<byte>();
        b.AddRange("GIF89a"u8.ToArray());
        b.AddRange(new byte[] { 3, 0, 1, 0, 0x81, 0, 0 }); // 3x1, global table of 4
        b.AddRange(new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0 });
        void Frame(int[] pixels, int transparent)
        {
            b.AddRange(new byte[] { 0x21, 0xF9, 4, (byte)(transparent >= 0 ? 1 : 0), 10, 0, (byte)Math.Max(0, transparent), 0 });
            b.AddRange(new byte[] { 0x2C, 0, 0, 0, 0, 3, 0, 1, 0, 0 });
            var codes = new List<int>();
            foreach (int p in pixels) { codes.Add(4); codes.Add(p); }
            codes.Add(5);
            var data = new List<byte>();
            int acc = 0, bits = 0;
            foreach (int c in codes)
            {
                acc |= c << bits;
                bits += 3;
                while (bits >= 8) { data.Add((byte)acc); acc >>= 8; bits -= 8; }
            }
            if (bits > 0) data.Add((byte)acc);
            b.Add(2); // min code size
            b.Add((byte)data.Count);
            b.AddRange(data);
            b.Add(0);
        }
        Frame(new[] { 0, 1, 3 }, 3);
        Frame(new[] { 2, 2, 2 }, -1);
        b.Add(0x3B);
        return b.ToArray();
    }

    [Fact]
    public void Images_scale_to_1024_and_station_maps_are_left_out()
    {
        Assert.Equal((1024, 512), GuidebookBuilder.TargetSize(4096, 2048));
        Assert.Equal((300, 200), GuidebookBuilder.TargetSize(300, 200));
        Assert.Equal((477, 1024), GuidebookBuilder.TargetSize(1210, 2600)); // 476.6 rounds up
        var maps = new WikiPage("Maps", "u", "2026-01-01", "h", new[] { "Maps" });
        var guide = new WikiPage("Guide to Atmospherics", "u", "2026-01-01", "h", new[] { "Guides" });
        Assert.True(GuidebookBuilder.IsStationMap(new WikiImage("Box.png", "f", 8160, 8160, "image/png"), new[] { maps }));
        Assert.False(GuidebookBuilder.IsStationMap(new WikiImage("Meta_Logo.png", "f", 1640, 240, "image/png"), new[] { maps }));
        Assert.False(GuidebookBuilder.IsStationMap(new WikiImage("Atmos.png", "f", 2834, 4483, "image/png"), new[] { guide }));
    }

    [Fact]
    public void A_small_dump_is_built_with_groups_aliases_links_and_the_licence_line()
    {
        string root = Path.Combine(Path.GetTempPath(), "guidebook-dump-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "html"));
        try
        {
            File.WriteAllText(Path.Combine(root, "index.json"), """
                [
                 {"title":"Space Law","url":"https://wiki.tgstation13.org/Space_Law","last_modified":"2026-04-10T07:03:12Z","categories":["Guides"],"html":"html/Space_Law.html"},
                 {"title":"Chemist","url":"https://wiki.tgstation13.org/Chemist","last_modified":"2024-01-02T00:00:00Z","categories":["Jobs","Chemistry"],"html":"html/Chemist.html"},
                 {"title":"Abductor","url":"https://wiki.tgstation13.org/Abductor","last_modified":"2024-01-02T00:00:00Z","categories":["Game Modes"],"html":"html/Abductor.html"}
                ]
                """);
            File.WriteAllText(Path.Combine(root, "curation.json"), """
                [{"title":"Space Law","verdict":"keep"},{"title":"Chemist","verdict":"keep"},{"title":"Abductor","verdict":"drop"}]
                """);
            File.WriteAllText(Path.Combine(root, "redirects.json"), """
                {"Major Crimes":"Space Law#Major Crimes","Law":"Space Law","Laws":"Law","Abduction":"Abductor"}
                """);
            File.WriteAllText(Path.Combine(root, "html", "Space_Law.html"),
                "<p>See the <a href=\"/Chemist\">chemist</a>, <a href=\"/Abductor\">abductors</a> and <a href=\"/Laws\">laws</a>.</p>"
                + "<h2><span class=\"mw-headline\" id=\"Major_Crimes\">Major Crimes</span></h2><p>Murder.</p>");
            File.WriteAllText(Path.Combine(root, "html", "Chemist.html"), "<p>Mixes.</p>");
            File.WriteAllText(Path.Combine(root, "html", "Abductor.html"), "<p>Gone.</p>");

            var dump = new WikiDump(root);
            var builder = new GuidebookBuilder(dump);
            (GuidebookIndex index, List<GuidebookPage> pages) = builder.BuildPages(new Dictionary<string, ImageRef>(), "2026-12-03");

            Assert.Equal(new[] { "Chemist", "Space Law" }, index.Pages.Select(p => p.Title)); // the dropped page is not there
            Assert.Equal(new[] { "Jobs", "Guides" }, index.Pages.Select(p => p.Group));
            Assert.Equal(new[] { "Chemist", "Space_Law" }, index.Pages.Select(p => p.File));
            Assert.Equal("2026-04-10", index.Pages[1].Modified);
            GuidebookPage law = pages[1];
            Assert.Equal("See the [url=gb:Chemist]chemist[/url], abductors and [url=gb:Space Law]laws[/url].", law.Sections[0].Text);
            Assert.Equal(new[] { "Law", "Laws" }, law.Sections[0].Aliases); // the chain Laws -> Law -> Space Law
            Assert.Equal(new[] { "Major Crimes" }, law.Sections[1].Aliases); // an alias with an anchor names its section
            Assert.All(pages, p => Assert.Contains("Licensed under CC BY-NC-SA 4.0", p.Foot));
            Assert.Contains("https://wiki.tgstation13.org/Space_Law", law.Foot);
            Assert.Contains("2026-12-03", GuidebookBuilder.LicenceText("2026-12-03"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- the committed data (godot/assets/tg-wiki)

    private static string DataFolder => Path.Combine(Anomaly.Core.Tests.Tg.M3Maps.P2.MapFixtures.RepoRoot(), "godot", "assets", GuidebookBuilder.AssetFolder);

    private static readonly Lazy<GuidebookData> Data = new(() => GuidebookData.Load(DataFolder));

    [Fact]
    public void The_written_guidebook_has_the_kept_pages_each_with_its_licence_line()
    {
        GuidebookData data = Data.Value;
        Assert.Equal(324, data.Pages.Count);
        Assert.All(data.Index.Pages, p => Assert.Contains(p.Group, GuidebookBuilder.Groups));
        Assert.Equal("2026-12-03", data.Index.Scraped);
        for (int i = 0; i < data.Pages.Count; i++)
        {
            GuidebookPage page = data.Pages[i];
            Assert.Equal(data.Index.Pages[i].Title, page.Title);
            Assert.Contains("Licensed under CC BY-NC-SA 4.0", page.Foot);
            Assert.Contains(data.Index.Pages[i].Url, page.Foot);
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", data.Index.Pages[i].Modified);
            Assert.NotEmpty(page.Sections);
            Assert.All(page.Sections, s => Assert.DoesNotContain("�", s.Text + s.Heading));
        }
        string licence = File.ReadAllText(Path.Combine(DataFolder, "LICENSE"));
        Assert.Contains("CC BY-NC-SA 4.0", licence);
        Assert.Contains("2026-12-03", licence);
        // the folder's LICENSE is the tool's own text, which lists the tables tidied when drawn among the changes made
        Assert.Equal(GuidebookBuilder.LicenceText("2026-12-03").ReplaceLineEndings("\n"), licence.ReplaceLineEndings("\n"));
        Assert.Contains("drops the\ncolumns that are empty in every row", licence.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Every_written_link_and_image_resolves()
    {
        GuidebookData data = Data.Value;
        var titles = data.Index.Pages.Select(p => p.Title).ToHashSet(StringComparer.Ordinal);
        int links = 0, images = 0;
        foreach (GuidebookSection s in data.Pages.SelectMany(p => p.Sections))
        {
            foreach (Match m in Regex.Matches(s.Text, @"\[url=([^\]]*)\]"))
            {
                Assert.True(GuidebookData.TryParseLink(m.Groups[1].Value, out string title, out _), m.Value);
                Assert.DoesNotContain("'", m.Groups[1].Value); // Godot would read it as a quoted value's start
                // an anchor that means one of the page's sections is written as that section's own anchor (FixAnchors)
                GuidebookData.TryParseLink(m.Groups[1].Value, out string linked, out string anchor);
                if (anchor.Length > 0)
                {
                    List<string> own = data.Pages[data.Index.Pages.FindIndex(p => p.Title == linked)].Sections.Select(x => x.Anchor).ToList();
                    string real = GuidebookBuilder.RealAnchor(own, anchor);
                    Assert.True(real == null || real == anchor, m.Value);
                }
                Assert.DoesNotContain("\"", m.Groups[1].Value);
                Assert.Contains(title, titles);
                links++;
            }
            foreach (Match m in Regex.Matches(s.Text, @"\[img width=(\d+) height=(\d+)\]res://assets/tg-wiki/images/([^\[]+)\[/img\]"))
            {
                Assert.True(File.Exists(Path.Combine(DataFolder, "images", m.Groups[3].Value)), m.Value);
                images++;
            }
            Assert.Equal(Regex.Matches(s.Text, @"\[img").Count, Regex.Matches(s.Text, @"\[img width=\d+ height=\d+\]res://assets/tg-wiki/images/[^\[]+\[/img\]").Count);
        }
        Assert.True(links > 1000, $"{links} links");
        Assert.True(images > 1000, $"{images} images");
    }

    [Fact]
    public void The_written_bbcode_is_balanced_and_has_no_entities_left()
    {
        var problems = new List<string>();
        GuidebookData data = Data.Value;
        foreach (GuidebookPage page in data.Pages)
            foreach (GuidebookSection s in page.Sections)
            {
                foreach (string tag in new[] { "b", "i", "u", "s", "code", "url", "ul", "ol", "indent", "table", "cell", "img" })
                {
                    int open = Regex.Matches(s.Text, @"\[" + tag + @"(?=[\]= ])").Count, close = Regex.Matches(s.Text, @"\[/" + tag + @"\]").Count;
                    if (open != close)
                        problems.Add($"{page.Title} / {s.Heading}: [{tag}] {open} open, {close} closed");
                }
                // (markup as words stays: Paper Markdown shows "<center>" literally, as the wiki does)
                if (Regex.IsMatch(s.Text, "&(?:amp|lt|gt|quot|nbsp|#\\d+);"))
                    problems.Add($"{page.Title} / {s.Heading}: an entity left");
            }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
    }

    [Fact]
    public void The_written_images_are_png_sprites_and_webp_screenshots_within_1024_pixels_and_25_mb()
    {
        string folder = Path.Combine(DataFolder, "images");
        string[] files = Directory.GetFiles(folder);
        Assert.NotEmpty(files);
        long total = 0;
        int png = 0, webp = 0;
        foreach (string f in files)
        {
            byte[] bytes = File.ReadAllBytes(f);
            total += bytes.Length;
            (int w, int h) = Path.GetExtension(f) switch
            {
                ".png" => PngSize(bytes),
                ".webp" => WebpSize(bytes),
                _ => throw new Xunit.Sdk.XunitException("not a PNG or WebP: " + f),
            };
            if (f.EndsWith(".png")) png++; else webp++;
            Assert.True(w > 0 && h > 0 && Math.Max(w, h) <= GuidebookBuilder.MaxImageSide, $"{Path.GetFileName(f)} is {w}x{h}");
        }
        Assert.True(total <= 25L * 1024 * 1024, $"{total / 1048576.0:0.0} MiB of images");
        Assert.True(png > 3000 && webp > 200, $"{png} PNG, {webp} WebP");
        // a sprite stays PNG, a screenshot of the station becomes WebP
        Assert.True(File.Exists(Path.Combine(folder, "Gavel.png")));
        Assert.True(File.Exists(Path.Combine(folder, "MedbayMETA.webp")));
        Assert.False(File.Exists(Path.Combine(folder, "MedbayMETA.png")));
        foreach (string map in new[] { "MetaStation", "Boxstation", "Deltastation", "Tramtopfull", "Metastation_atmos_pipes" })
            Assert.Empty(Directory.GetFiles(folder, map + ".*"));
    }

    private static (int, int) PngSize(byte[] b)
    {
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, b[..4]);
        return ((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
    }

    // RIFF....WEBP, then a VP8 (lossy), VP8L (lossless) or VP8X (extended) chunk with the picture's size.
    private static (int, int) WebpSize(byte[] b)
    {
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal("WEBP", System.Text.Encoding.ASCII.GetString(b, 8, 4));
        string chunk = System.Text.Encoding.ASCII.GetString(b, 12, 4);
        return chunk switch
        {
            "VP8 " => ((b[26] | (b[27] << 8)) & 0x3FFF, (b[28] | (b[29] << 8)) & 0x3FFF),
            "VP8L" => (1 + (b[21] | ((b[22] & 0x3F) << 8)), 1 + ((b[22] >> 6) | (b[23] << 2) | ((b[24] & 0x0F) << 10))),
            "VP8X" => (1 + (b[24] | (b[25] << 8) | (b[26] << 16)), 1 + (b[27] | (b[28] << 8) | (b[29] << 16))),
            _ => throw new Xunit.Sdk.XunitException("unknown WebP chunk " + chunk),
        };
    }
}
