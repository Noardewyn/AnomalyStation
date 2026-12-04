using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Guidebook;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's search (docs/ai/specs/guidebook.md, "The search"): the mockup's ranking rules on small made-up pages, and a
/// downloaded wiki searched as the window searches it (the wiki itself is never in the repository, so its own pages are not tested here).
/// </summary>
public class GuidebookSearchTests
{
    private readonly ITestOutputHelper _out;

    public GuidebookSearchTests(ITestOutputHelper output) => _out = output;

    // ---- made-up pages

    private static GuidebookData Book(params (string Title, string Group, string Modified, (string Heading, string Text, string[] Aliases)[] Sections)[] pages)
    {
        var index = new GuidebookIndex { Scraped = "2026-12-03", Groups = { "Guides", "More" } };
        var list = new List<GuidebookPage>();
        foreach (var p in pages)
        {
            index.Pages.Add(new GuidebookPageInfo { Title = p.Title, File = p.Title, Group = p.Group, Modified = p.Modified });
            var page = new GuidebookPage { Title = p.Title };
            foreach (var s in p.Sections)
                page.Sections.Add(new GuidebookSection
                {
                    Heading = s.Heading, Level = s.Heading == "" ? 0 : 2, Anchor = s.Heading.Replace(' ', '_'), Text = s.Text,
                    Aliases = (s.Aliases ?? Array.Empty<string>()).ToList(),
                });
            list.Add(page);
        }
        return new GuidebookData(index, list);
    }

    private static (string Heading, string Text, string[] Aliases) S(string heading, string text, params string[] aliases) => (heading, text, aliases);

    private static GuidebookData Tools() => Book(
        ("Crowbar", "Guides", "2026-01-01", new[] { S("", "A tool that opens doors when unpowered.") }),
        ("Toolbox", "Guides", "2026-01-01", new[] { S("", "It holds a crowbar, a wrench and a screwdriver."), S("Uses", "Hit people with it.") }),
        ("Securitron", "Guides", "2026-01-01", new[] { S("", "A robot that stuns criminals.", "Beepsky") }),
        ("Plasma", "Guides", "2026-01-01", new[]
        {
            S("", "Plasma is a gas."), S("Fires", "Plasma burns."), S("Mining", "Plasma ore is mined."), S("Research", "Plasma is studied."),
        }));

    private static List<string> Titles(GuidebookData book, List<GuidebookHit> hits) =>
        hits.Select(h => book.Pages[h.Page].Title + (h.Section > 0 ? " > " + book.Pages[h.Page].Sections[h.Section].Heading : "")).ToList();

    [Fact]
    public void A_title_match_ranks_above_a_text_match()
    {
        GuidebookData book = Tools();
        List<string> hits = Titles(book, new GuidebookSearch(book).Search("crowbar"));
        Assert.Equal(new[] { "Crowbar", "Toolbox" }, hits);
    }

    [Fact]
    public void All_words_must_match_and_any_word_when_none_matches_all()
    {
        GuidebookData book = Tools();
        var search = new GuidebookSearch(book);
        // AND: only the toolbox has both words
        Assert.Equal(new[] { "Toolbox" }, Titles(book, search.Search("crowbar wrench")));
        // nothing has "zebra": OR finds the crowbar's pages
        Assert.Equal(new[] { "Crowbar", "Toolbox" }, Titles(book, search.Search("crowbar zebra")));
    }

    [Fact]
    public void Typos_are_tolerated_from_five_letters_and_prefixes_from_three()
    {
        GuidebookData book = Tools();
        var search = new GuidebookSearch(book);
        Assert.Equal("Crowbar", Titles(book, search.Search("crowbr"))[0]);    // 6 letters, one missing
        Assert.Equal("Toolbox", Titles(book, search.Search("wrnch"))[0]);     // 5 letters, one missing
        Assert.Empty(search.Search("crwb"));                                  // 4 letters: no typo allowance, and no word begins so
        Assert.Equal("Crowbar", Titles(book, search.Search("cro"))[0]);       // a prefix of 3 letters
        Assert.Empty(search.Search("cr"));                                    // 2 letters: whole words only
        Assert.Equal(new[] { "crowbar" }, search.Search("cro")[0].Terms);     // the word it matched
    }

    [Fact]
    public void Common_words_are_ignored()
    {
        GuidebookData book = Tools();
        var search = new GuidebookSearch(book);
        Assert.Empty(search.Search("the"));
        Assert.Empty(search.Search("how do I"));
        Assert.Empty(search.Search(""));
        Assert.Equal(new[] { "crowbar" }, GuidebookSearch.QueryTerms("How do I use the CROWBAR?"));
        Assert.Equal(Titles(book, search.Search("crowbar")), Titles(book, search.Search("where is the crowbar")));
    }

    [Fact]
    public void At_most_two_sections_of_a_page_are_listed()
    {
        GuidebookData book = Tools();
        List<GuidebookHit> hits = new GuidebookSearch(book).Search("plasma");
        Assert.Equal(2, hits.Count);
        Assert.All(hits, h => Assert.Equal("Plasma", book.Pages[h.Page].Title));
        Assert.Equal(0, hits[0].Section); // the opening section has the page's title
    }

    [Fact]
    public void A_redirect_finds_its_page_and_is_named()
    {
        GuidebookData book = Tools();
        GuidebookHit hit = new GuidebookSearch(book).Search("beepsky").Single();
        Assert.Equal("Securitron", book.Pages[hit.Page].Title);
        Assert.Equal("Beepsky", hit.Via);
        Assert.Null(new GuidebookSearch(book).Search("robot").Single().Via);
    }

    [Fact]
    public void Old_pages_and_the_large_groups_rank_lower()
    {
        GuidebookData book = Book(
            ("Old", "Guides", "2019-06-01", new[] { S("", "Welding fuel.") }),
            ("New", "Guides", "2025-06-01", new[] { S("", "Welding fuel.") }),
            ("Elsewhere", "More", "2025-06-01", new[] { S("", "Welding fuel.") }));
        List<GuidebookHit> hits = new GuidebookSearch(book).Search("welding");
        Assert.Equal(new[] { "New", "Elsewhere", "Old" }, Titles(book, hits));
        Assert.Equal(0.85, hits[1].Score / hits[0].Score, 6);
        Assert.Equal(0.7, hits[2].Score / hits[0].Score, 6);
    }

    [Fact]
    public void The_excerpt_marks_the_matched_words()
    {
        string text = new string('x', 100) + " The Supermatter crystal and its supermatter shard glow.";
        (string excerpt, List<(int Start, int Length)> marks) = GuidebookSearch.Excerpt(text, new[] { "supermatter", "glow" });
        Assert.StartsWith("…", excerpt);
        Assert.Equal(new[] { "Supermatter", "supermatter", "glow" }, marks.Select(m => excerpt.Substring(m.Start, m.Length)));
        (_, List<(int, int)> none) = GuidebookSearch.Excerpt("an ox", new[] { "ox" }); // words under 3 letters are not marked
        Assert.Empty(none);
    }

    [Fact]
    public void Levenshtein_stops_once_past_the_limit()
    {
        Assert.Equal(1, GuidebookSearch.Levenshtein("suprmatter", "supermatter", 2));
        Assert.Equal(2, GuidebookSearch.Levenshtein("flaw", "lawn", 2));
        Assert.Equal(3, GuidebookSearch.Levenshtein("abcdef", "uvwxyz", 2)); // more than 2: reported as 3
    }

    [Fact]
    public void A_page_with_no_opening_text_still_gets_the_title_boost()
    {
        // the Autolathe page starts with a heading: its first section carries the title field (10) all the same, which puts it above a
        // section of another page that has the word as its heading (3), a redirect (7) and in its text (1); with the page title alone (4) it
        // would come second
        GuidebookData book = Book(
            ("Autolathe", "Guides", "2026-01-01", new[] { S("Use", "It prints things."), S("Hacking", "Pulse a wire.") }),
            ("Machines", "Guides", "2026-01-01", new[] { S("", "Machines of the station."), S("Autolathe", "The autolathe prints things.", "Autolathe") }));
        List<GuidebookHit> hits = new GuidebookSearch(book).Search("autolathe");
        Assert.Equal(("Autolathe", 0), (book.Pages[hits[0].Page].Title, hits[0].Section));
    }

    // ---- a downloaded wiki (WikiFixture: made-up pages in the real API's shape, downloaded and converted as the game does)

    private static readonly Lazy<(GuidebookData Data, GuidebookSearch Search)> Downloaded = new(() =>
    {
        GuidebookData data = GuidebookGenerated.Add(WikiFixture.Downloaded.Data, new[] { GuidebookGenerated.Controls(KeyBindings.Defaults(), ControlPreset.Default) });
        return (data, new GuidebookSearch(data));
    });

    private List<string> DownloadedTitles(string query)
    {
        (GuidebookData data, GuidebookSearch search) = Downloaded.Value;
        List<string> titles = Titles(data, search.Search(query));
        _out.WriteLine($"{query}: {string.Join(" | ", titles.Take(6))}");
        return titles;
    }

    [Fact]
    public void Downloaded_pages_are_searched_by_their_text_tables_and_headings()
    {
        Assert.Equal("Space Law > Major Crimes", DownloadedTitles("theft")[0]); // a table's cell
        Assert.Equal("Space Law > Arresting Procedure", DownloadedTitles("arresting procedure")[0]);
        Assert.Equal("Chemist", DownloadedTitles("chemis")[0]); // a prefix
        Assert.Equal("Chemist", DownloadedTitles("medicnie")[0]); // a typo
        Assert.Equal("Controls", DownloadedTitles("controls")[0]); // the game's own pages beside them
    }

    [Fact]
    public void Downloaded_redirects_find_their_pages_and_sections()
    {
        (GuidebookData data, GuidebookSearch search) = Downloaded.Value;
        GuidebookHit sec = search.Search("sec").First();
        Assert.Equal(("Space Law", "Arresting Procedure", "Sec"), (data.Pages[sec.Page].Title, data.Pages[sec.Page].Sections[sec.Section].Heading, sec.Via));
    }

    [Fact]
    public void A_query_searches_its_first_twelve_distinct_words()
    {
        List<string> terms = GuidebookSearch.QueryTerms("plasma plasma " + string.Join(" ", Enumerable.Range(0, 30).Select(i => "word" + i)));
        Assert.Equal(GuidebookSearch.MaxQueryTerms, terms.Count);
        Assert.Equal("plasma", terms[0]);
        Assert.Equal("word10", terms[^1]);
    }

    [Fact]
    public void Every_result_list_keeps_two_per_page_in_score_order()
    {
        (GuidebookData _, GuidebookSearch search) = Downloaded.Value;
        foreach (string q in new[] { "law", "the station", "crimes", "key" })
        {
            List<GuidebookHit> hits = search.Search(q);
            Assert.NotEmpty(hits);
            Assert.True(hits.Count <= GuidebookSearch.MaxResults);
            Assert.All(hits.GroupBy(h => h.Page), g => Assert.True(g.Count() <= GuidebookSearch.PerPage));
            Assert.Equal(hits.OrderByDescending(h => h.Score).Select(h => h.Score), hits.Select(h => h.Score));
        }
    }
}
