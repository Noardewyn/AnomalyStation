using System.Diagnostics;
using System.IO;
using Anomaly.Client.Shared.Guidebook;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Client.Guidebook;

/// <summary>
/// The guidebook's search (docs/ai/specs/guidebook.md, "The search"): the mockup's ranking rules on small made-up pages,
/// and the spec's examples on the real data in godot/assets/tg-wiki.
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

    // ---- the real data

    internal static string DataFolder
    {
        get
        {
            string dir = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(dir, "AnomalyStation.sln")))
                dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("no AnomalyStation.sln above the tests");
            return Path.Combine(dir, "godot", "assets", "tg-wiki");
        }
    }

    private static readonly Lazy<(GuidebookData Data, GuidebookSearch Search)> Real = new(() =>
    {
        GuidebookData data = GuidebookData.Load(DataFolder);
        return (data, new GuidebookSearch(data));
    });

    private List<string> RealTitles(string query)
    {
        (GuidebookData data, GuidebookSearch search) = Real.Value;
        List<string> titles = Titles(data, search.Search(query));
        _out.WriteLine($"{query}: {string.Join(" | ", titles.Take(6))}");
        return titles;
    }

    [Fact]
    public void Wiki_a_misspelt_supermatter_setup_finds_the_supermatter_guide_first()
    {
        Assert.StartsWith("Guide to the Supermatter", RealTitles("suprmatter setup")[0]);
    }

    [Fact]
    public void Wiki_how_do_i_arrest_someone_finds_the_arresting_procedures_first()
    {
        // only "arrest" is searched; the two arresting procedures lead, the security guide's ahead of Space Law's (as
        // MiniSearch 6.3.0 ranks them on the kept pages)
        List<string> titles = RealTitles("how do i arrest someone");
        Assert.Equal(new[] { "Guide to security > Arrest Procedure", "Space Law > Arresting Procedure" }, titles.Take(2));
    }

    [Fact]
    public void Wiki_a_page_without_opening_text_is_first_for_its_title()
    {
        Assert.StartsWith("Autolathe", RealTitles("autolathe")[0]);
        Assert.StartsWith("Hacking", RealTitles("hacking")[0]);
    }

    // a pasted paragraph: about 200 words, most of them long enough for the typo search
    private const string Paragraph =
        "The supermatter crystal is the primary source of power in most stations. It generates power through emitting electrical arcs that are "
        + "harnessed by tesla coils and used to power the station. Its primary features are radiation emission, which causes anyone who sees it "
        + "without proper protection to hallucinate, releasing hot plasma and oxygen, and potentially delaminating, exploding, or creating a "
        + "singularity or tesla ball. The supermatter begins inert, but being hit by an object or a projectile like a laser beam from an emitter "
        + "will activate it, making it exhibit nearly all of the aforementioned properties. A supermatter shard can be ordered from cargo, which "
        + "works the same way but can be moved around. Engineers should set up the cooling loop before activating the crystal, filling the pipes "
        + "with nitrogen and turning on the freezers, then configure the filters to scrub plasma and oxygen into the waste line. Atmospheric "
        + "technicians may help with gas mixtures, while the chief engineer supervises the whole procedure and keeps the station powered through "
        + "solars and the backup generators when anything goes wrong during the shift, including a cascade or a tesla delamination event nearby.";

    [Fact]
    public void Wiki_a_pasted_paragraph_is_searched_quickly()
    {
        (GuidebookData _, GuidebookSearch search) = Real.Value;
        Assert.True(Paragraph.Split(' ').Length >= 150);
        search.Search(Paragraph); // the first run warms the code up
        // each search's own cost is the thread's processor time (ThreadClock), the fastest of a few runs; its wall time only has to stay clear
        // of a stall
        (long Cpu, long Wall) Measure(string query)
        {
            (long cpu, long wall) = (long.MaxValue, 0);
            for (int i = 0; i < 5; i++)
            {
                long before = ThreadClock.CpuMs();
                var clock = Stopwatch.StartNew();
                Assert.NotEmpty(search.Search(query));
                (cpu, wall) = (Math.Min(cpu, ThreadClock.CpuMs() - before), Math.Max(wall, clock.ElapsedMilliseconds));
            }
            return (cpu, wall);
        }
        (long paragraphCpu, long paragraphWall) = Measure(Paragraph);
        (long tenCpu, long tenWall) = Measure("how do i set up the supermatter engine cooling loop with freezers");
        _out.WriteLine($"paragraph: {paragraphCpu} ms of processor time a search (wall up to {paragraphWall} ms); ten words: {tenCpu} ms ({tenWall} ms)");
        // about 45 ms on the development PC in a Debug build (it took 2.7 to 4.7 s before the query was capped and the typo search narrowed);
        // the bound leaves room for a slow CI machine
        const long bound = 300;
        Assert.True(paragraphCpu < bound, $"a pasted paragraph took {paragraphCpu} ms of processor time, over {bound}");
        Assert.True(paragraphWall < ThreadClock.WallBound(bound), $"a pasted paragraph took {paragraphWall} ms of wall time, over {ThreadClock.WallBound(bound)}");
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
    public void Wiki_redirects_find_their_pages()
    {
        (GuidebookData data, GuidebookSearch search) = Real.Value;
        GuidebookHit minisat = search.Search("minisat").Single();
        Assert.Equal("AI Satellite", data.Pages[minisat.Page].Title); // the wiki's redirect "AI Minisat"
        Assert.Equal("AI Minisat", minisat.Via);
        Assert.Contains(search.Search("beepsky"), h => data.Pages[h.Page].Title == "Security items" && h.Via == "Beepsky");
        Assert.Equal("Terminology > SM", RealTitles("SM")[0]); // the wiki's glossary entry of the supermatter
    }

    [Fact]
    public void Wiki_typos_and_prefixes_find_their_pages()
    {
        (_, GuidebookSearch search) = Real.Value;
        Assert.StartsWith("Guide to hydroponics", RealTitles("botny")[0]);
        Assert.All(search.Search("handcufs").Take(6), h => Assert.Contains(h.Terms, t => t is "handcuff" or "handcuffs"));
        Assert.StartsWith("Chemist", RealTitles("chemis")[0]);
        Assert.StartsWith("Guide to the Supermatter", RealTitles("suprmatter")[0]);
    }

    [Fact]
    public void Wiki_every_result_list_keeps_two_per_page()
    {
        (GuidebookData data, GuidebookSearch search) = Real.Value;
        foreach (string q in new[] { "supermatter", "plasma", "security", "the engine" })
        {
            List<GuidebookHit> hits = search.Search(q);
            Assert.NotEmpty(hits);
            Assert.True(hits.Count <= GuidebookSearch.MaxResults);
            Assert.All(hits.GroupBy(h => h.Page), g => Assert.True(g.Count() <= GuidebookSearch.PerPage));
            Assert.Equal(hits.OrderByDescending(h => h.Score).Select(h => h.Score), hits.Select(h => h.Score));
        }
    }

    [Fact]
    public void Wiki_loads_and_answers_quickly()
    {
        // the work's own cost is the thread's processor time (ThreadClock: the loading, the indexing and the search all run on this thread);
        // the wall time only has to stay clear of a stall (a test run beside a server and a client measured 5354 ms of wall time to index)
        long cpu = ThreadClock.CpuMs();
        var watch = Stopwatch.StartNew();
        GuidebookData data = GuidebookData.Load(DataFolder);
        long load = ThreadClock.CpuMs() - cpu;
        var search = new GuidebookSearch(data);
        long index = ThreadClock.CpuMs() - cpu - load, buildWall = watch.ElapsedMilliseconds;
        cpu = ThreadClock.CpuMs();
        watch.Restart();
        const int rounds = 20;
        for (int i = 0; i < rounds; i++)
            search.Search("suprmatter setup");
        double query = (ThreadClock.CpuMs() - cpu) / (double)rounds, queryWall = watch.Elapsed.TotalMilliseconds / rounds;
        _out.WriteLine($"load {load} ms, index {index} ms of processor time ({buildWall} ms of wall time, {search.DocumentCount} sections), "
            + $"query {query:0.0} ms ({queryWall:0.0} ms)");
        // generous bounds: a frame-rate stall, not a benchmark
        const long build = 5000, answer = 250;
        Assert.True(load + index < build, $"load {load} ms + index {index} ms of processor time, over {build}");
        Assert.True(buildWall < ThreadClock.WallBound(build), $"load and index took {buildWall} ms of wall time, over {ThreadClock.WallBound(build)}");
        Assert.True(query < answer, $"query {query:0.0} ms of processor time, over {answer}");
        Assert.True(queryWall < ThreadClock.WallBound(answer), $"query {queryWall:0.0} ms of wall time, over {ThreadClock.WallBound(answer)}");
    }
}
