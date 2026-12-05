using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's reading aids (docs/ai/specs/guidebook.md, "Reading comfort"): Forward beside Back, a link to an anchor that names no section,
/// the text size's steps and keys, bookmarks, the place the window was left at kept in the options file, and pictures made clickable.
/// </summary>
public class GuidebookReadingTests
{
    private static GuidebookData Book(params string[] titles)
    {
        var index = new GuidebookIndex { Groups = { "Guides" } };
        var pages = new List<GuidebookPage>();
        foreach (string title in titles)
        {
            index.Pages.Add(new GuidebookPageInfo { Title = title, File = title, Group = "Guides" });
            var page = new GuidebookPage { Title = title };
            page.Sections.Add(new GuidebookSection { Text = "Top of " + title });
            page.Sections.Add(new GuidebookSection { Heading = "Uses", Level = 2, Anchor = "Uses", Text = "Row names here." });
            pages.Add(page);
        }
        return new GuidebookData(index, pages);
    }

    [Fact]
    public void Forward_returns_to_the_pages_gone_back_from_until_another_page_opens()
    {
        var nav = new GuidebookNavigator(Book("A", "B", "C"));
        nav.Open(0);
        nav.Open(1);
        nav.Open(2);
        Assert.False(nav.CanGoForward);
        Assert.False(nav.Forward());
        Assert.True(nav.Back());
        Assert.True(nav.Back());
        Assert.Equal(0, nav.Page);
        Assert.True(nav.CanGoForward);
        Assert.True(nav.Forward());
        Assert.Equal(1, nav.Page);
        Assert.True(nav.CanGoBack);
        Assert.True(nav.Forward());
        Assert.Equal(2, nav.Page);
        Assert.False(nav.Forward());

        nav.Back();
        nav.Open(0); // another page: what was ahead is gone
        Assert.False(nav.CanGoForward);
        Assert.True(nav.Back());
        Assert.Equal(1, nav.Page);
        nav.Open(1, 1); // the same page at a section: Forward is kept as it was (nothing), Back too
        Assert.Equal(1, nav.Section);
    }

    [Fact]
    public void The_history_both_ways_is_bounded()
    {
        var titles = Enumerable.Range(0, GuidebookNavigator.MaxHistory + 20).Select(i => "P" + i).ToArray();
        var nav = new GuidebookNavigator(Book(titles));
        for (int i = 0; i < titles.Length; i++)
            nav.Open(i);
        int back = 0;
        while (nav.Back())
            back++;
        Assert.Equal(GuidebookNavigator.MaxHistory, back);
        int forward = 0;
        while (nav.Forward())
            forward++;
        Assert.Equal(GuidebookNavigator.MaxHistory, forward);
        Assert.Equal(titles.Length - 1, nav.Page);
    }

    [Fact]
    public void A_link_to_an_anchor_no_section_has_keeps_the_anchor_for_its_words()
    {
        var nav = new GuidebookNavigator(Book("A", "B"));
        nav.Open(0);
        Assert.True(nav.Follow("gb:B#Row_names"));
        Assert.Equal((1, 0), (nav.Page, nav.Section));
        Assert.Equal("Row_names", nav.LooseAnchor);
        Assert.Equal(new GuidebookFindMatch(3, 0, 9), new GuidebookFind(GuidebookFind.BlocksOf(Book("A", "B").Pages[1])).FindAnchor(nav.LooseAnchor));
        Assert.True(nav.Follow("gb:B#uses")); // a section's anchor: no loose anchor
        Assert.Equal(1, nav.Section);
        Assert.Null(nav.LooseAnchor);
        Assert.True(nav.Follow("gb:A#Row_names"));
        Assert.True(nav.Back());
        Assert.Null(nav.LooseAnchor); // going back opens the page's top
    }

    [Fact]
    public void The_text_size_steps_within_its_range_and_its_keys()
    {
        Assert.Equal(110, GuidebookOptions.TextSizeAfter(100, 1));
        Assert.Equal(GuidebookOptions.MaxTextSize, GuidebookOptions.TextSizeAfter(195, 3));
        Assert.Equal(GuidebookOptions.MinTextSize, GuidebookOptions.TextSizeAfter(80, -5));
        Assert.Equal(130, GuidebookOptions.TextSizeAfterKey("Equal", 120));
        Assert.Equal(130, GuidebookOptions.TextSizeAfterKey("KpAdd", 120));
        Assert.Equal(110, GuidebookOptions.TextSizeAfterKey("Minus", 120));
        Assert.Equal(100, GuidebookOptions.TextSizeAfterKey("Key0", 170));
        Assert.Equal(-1, GuidebookOptions.TextSizeAfterKey("K", 120));
        var options = new GuidebookOptions { TextSizePercent = 150 };
        Assert.Equal(22, options.Scaled(15)); // 22.5, rounded to even
        Assert.Equal(36, options.Scaled(24));
    }

    [Fact]
    public void Bookmarks_toggle_and_refuse_what_the_file_cannot_keep()
    {
        var options = new GuidebookOptions();
        Assert.True(options.Toggle("Space Law"));
        Assert.True(options.Toggle("Chemistry/Medicines"));
        Assert.True(options.IsBookmarked("Space Law"));
        Assert.False(options.Toggle("Space Law")); // taken away
        Assert.False(options.IsBookmarked("Space Law"));
        Assert.Equal(new[] { "Chemistry/Medicines" }, options.Bookmarks);
        foreach (string bad in new[] { "", " ", "A|B", "Line\nbreak", " padded", new string('x', GuidebookOptions.MaxTitle + 1) })
            Assert.False(options.Toggle(bad));
        Assert.Single(options.Bookmarks);
        for (int i = 0; i < GuidebookOptions.MaxBookmarks + 5; i++)
            options.Toggle("Page " + i);
        Assert.Equal(GuidebookOptions.MaxBookmarks, options.Bookmarks.Count);
    }

    [Fact]
    public void The_options_file_keeps_the_text_size_the_place_and_the_bookmarks()
    {
        var options = new PlayOptions();
        Assert.DoesNotContain("guidebook.", options.ToText()); // nothing at the defaults
        options.Guidebook.TextSizePercent = 130;
        options.Guidebook.LastPage = "Guide to drinks";
        options.Guidebook.LastLine = 42;
        options.Guidebook.Toggle("Space Law");
        options.Guidebook.Toggle("Chemistry/Medicines");
        var errors = new List<string>();
        PlayOptions again = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(130, again.Guidebook.TextSizePercent);
        Assert.Equal("Guide to drinks", again.Guidebook.LastPage);
        Assert.Equal(42, again.Guidebook.LastLine);
        Assert.Equal(new[] { "Space Law", "Chemistry/Medicines" }, again.Guidebook.Bookmarks);

        // a hand-edited or damaged file: wrong values are refused and named, bad bookmarks skipped
        PlayOptions damaged = PlayOptions.Parse("guidebook.text_size=900\nguidebook.last_line=-3\nguidebook.bookmarks=A||A|B\nguidebook.nope=1\n", errors);
        Assert.Equal(3, errors.Count);
        Assert.Equal(100, damaged.Guidebook.TextSizePercent);
        Assert.Equal(new[] { "A", "B" }, damaged.Guidebook.Bookmarks);
        Assert.True(new PlayOptions().TrySet("guidebook.text_size", "80", out _)); // the --option form
    }

    [Fact]
    public void A_picture_outside_a_link_becomes_a_link_to_itself()
    {
        const string P = GuidebookImages.ResPrefix;
        string bbcode = $"A [img width=32 height=32]{P}Cup.png[/img] and [url=gb:Bar][img width=8 height=8]{P}Bar.png[/img] bar[/url] [lb]img] end";
        Assert.Equal($"A [url={GuidebookImages.PictureLink}{P}Cup.png][img width=32 height=32]{P}Cup.png[/img][/url] and "
            + $"[url=gb:Bar][img width=8 height=8]{P}Bar.png[/img] bar[/url] [lb]img] end", GuidebookImages.Clickable(bbcode));
        Assert.Equal("no pictures", GuidebookImages.Clickable("no pictures"));
        Assert.Equal($"[img width=1 height=1]{P}x.png", GuidebookImages.Clickable($"[img width=1 height=1]{P}x.png")); // not closed: left as it is
    }

    [Fact]
    public void A_clicked_picture_fills_the_view_pixel_art_by_whole_numbers()
    {
        // a 32 px sprite in a 900 x 600 room: 18 times (576 px), sharp
        Assert.Equal((576, 576, false), GuidebookImages.ViewSize(32, 32, 900, 600, photo: false));
        // a 64 x 20 sprite: the width allows 14 times, the height 30: 14 times
        Assert.Equal((896, 280, false), GuidebookImages.ViewSize(64, 20, 900, 600, photo: false));
        // pixel art up to 256 px still steps by whole numbers: 256 in 600 is twice
        Assert.Equal((512, 512, false), GuidebookImages.ViewSize(256, 256, 900, 600, photo: false));
        // a larger PNG grows smoothly to fit
        Assert.Equal((600, 600, true), GuidebookImages.ViewSize(300, 300, 900, 600, photo: false));
        // a screenshot grows smoothly to fit, its shape kept
        Assert.Equal((900, 506, true), GuidebookImages.ViewSize(640, 360, 900, 600, photo: true));
        // a picture larger than the room is made smaller
        Assert.Equal((508, 600, true), GuidebookImages.ViewSize(862, 1018, 900, 600, photo: false));
        Assert.Equal((450, 300, true), GuidebookImages.ViewSize(1024, 683, 450, 300, photo: true));
        // a sprite wider than a tiny room is made smaller, still sharp
        Assert.Equal((20, 20, false), GuidebookImages.ViewSize(32, 32, 20, 40, photo: false));
        // nothing to fit in, or a broken size: the picture's own size
        Assert.Equal((32, 32, false), GuidebookImages.ViewSize(32, 32, 0, 0, photo: false));
        Assert.Equal((1, 1, false), GuidebookImages.ViewSize(0, -5, 900, 600, photo: false));
    }
}
