using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's windows of the admin panels that tg backs with its database: the Player Ticket History and the Tracked Playtime.</summary>
public class AdminSqlWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_windows_are_registered()
    {
        foreach (string name in new[] { "PlayerTicketHistory", "TrackedPlaytime" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    [Fact]
    public void The_ticket_history_says_so_when_the_database_is_not_connected()
    {
        UiNode tree = PlayerTicketHistory.Render(Context("PlayerTicketHistory", "{\"db_connected\":0}"));
        Assert.Contains("The database is not connected.", tree.AllText());
    }

    [Fact]
    public void The_ticket_history_caches_a_key_lists_the_cached_ones_and_shows_the_tickets_newest_first()
    {
        const string cache = "{\"db_connected\":1,\"cached_ckeys\":[\"pleb\",\"bob\"]}";
        UiNode tree = PlayerTicketHistory.Render(Context("PlayerTicketHistory", cache));
        Assert.Contains("Query and cache:", tree.AllText());
        // the search needs a key; a typed one is kept in lower case and sent with the count
        Assert.True(ByKey(tree, "search").Disabled);
        ByKey(tree, "input").OnCommit("PLEB");
        ByKey(tree, "count").OnChange(7);
        tree = PlayerTicketHistory.Render(Context("PlayerTicketHistory", cache));
        Assert.False(ByKey(tree, "search").Disabled);
        ByKey(tree, "search").OnClick();
        Assert.Equal(("cache-user", "{\"target\":\"pleb\",\"amount\":7}"), _acts[0]);
        ByKey(tree, "ckey:bob").OnClick();
        Assert.Equal(("select-user", "{\"target\":\"bob\"}"), _acts[1]);

        // the second tab: nothing selected, then the tickets of the selection
        _local.Set("page", 2);
        Assert.Contains("No player selected.", PlayerTicketHistory.Render(Context("PlayerTicketHistory", cache)).AllText());
        const string history = "{\"db_connected\":1,\"cached_ckeys\":[\"pleb\"],\"target_ckey\":\"pleb\",\"ticket_cache\":["
            + "{\"ticket_number\":2,\"round_id\":4,\"ticket_log\":[{\"timestamp\":\"2026-12-08 10:00:02\",\"origin_ckey\":\"boss\",\"target_ckey\":\"pleb\",\"action\":\"Reply\",\"message\":\"On our way\"},"
            + "{\"timestamp\":\"2026-12-08 10:00:01\",\"origin_ckey\":\"pleb\",\"target_ckey\":\"\",\"action\":\"Ticket Opened\",\"message\":\"Help me\"}]},"
            + "{\"ticket_number\":9,\"round_id\":3,\"ticket_log\":[]}]}";
        TguiContext historyContext = Context("PlayerTicketHistory", history);
        tree = PlayerTicketHistory.Render(historyContext);
        string text = tree.AllText();
        Assert.Equal("Player Ticket History - pleb", historyContext.WindowTitle);
        Assert.Contains("No ticket selected.", text);
        // the newest round first
        List<string> buttons = tree.Walk().Where(n => n.Kind == UiKind.Button && n.Icon == "ticket").Select(n => n.Text).ToList();
        Assert.Equal(new[] { "4 #2", "3 #9" }, buttons);

        tree.Walk().First(n => n.Kind == UiKind.Button && n.Text == "4 #2").OnClick();
        tree = PlayerTicketHistory.Render(Context("PlayerTicketHistory", history));
        List<UiNode> entries = tree.Walk().Where(n => n.Kind == UiKind.Collapsible).ToList();
        // the entries by their time, the reply's target shown
        Assert.Equal(new[] { "Ticket Opened - pleb", "Reply - boss -> pleb" }, entries.Select(e => e.Title).ToArray());
        Assert.All(entries, e => Assert.False(e.Open));
        ByKey(tree, "expand").OnClick();
        tree = PlayerTicketHistory.Render(Context("PlayerTicketHistory", history));
        Assert.All(tree.Walk().Where(n => n.Kind == UiKind.Collapsible), e => Assert.True(e.Open));
        Assert.Contains("Help me", tree.AllText());
    }

    [Fact]
    public void The_playtime_window_lists_the_totals_and_the_jobs_by_their_time_and_gives_an_admin_the_exempt_checkbox()
    {
        const string json = "{\"exemptStatus\":1,\"isAdmin\":1,\"livingTime\":150,\"ghostTime\":30,\"adminTime\":0,"
            + "\"jobPlaytimes\":{\"Janitor\":15,\"Assistant\":600,\"Captain\":0},\"specialPlaytimes\":{}}";
        UiNode tree = TrackedPlaytime.Render(Context("TrackedPlaytime", json));
        string text = tree.AllText();
        Assert.Contains("Total", text);
        Assert.Contains("2.5h", text);
        Assert.Contains("10.0h", text);
        Assert.Contains("No recorded playtime hours for this section.", text);

        // the most played job first; a job with no time is left out
        List<string> jobs = ByKey(tree, "jobs").Walk().Where(n => n.Kind == UiKind.TableRow).Select(n => n.Key).ToList();
        Assert.Equal(new[] { "Assistant", "Janitor" }, jobs);
        UiNode exempt = tree.Walk().First(n => n.Kind == UiKind.Button && n.Text == "Job Playtime Exempt");
        Assert.True(exempt.Checkbox);
        exempt.OnClick();
        Assert.Equal("toggle_exempt", _acts[0].Action);

        // a player has no checkbox
        UiNode player = TrackedPlaytime.Render(Context("TrackedPlaytime", json.Replace("\"isAdmin\":1", "\"isAdmin\":0")));
        Assert.DoesNotContain(player.Walk(), n => n.Text == "Job Playtime Exempt");
    }

    [Fact]
    public void The_playtime_window_says_why_it_has_no_tally()
    {
        Assert.Contains("This server has disabled tracking.", TrackedPlaytime.Render(Context("TrackedPlaytime", "{\"failReason\":1}")).AllText());
        Assert.Contains("You have no records.", TrackedPlaytime.Render(Context("TrackedPlaytime", "{\"failReason\":2}")).AllText());
    }
}
