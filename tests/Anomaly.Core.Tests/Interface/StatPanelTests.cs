using System.Text.Json;
using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Gaps;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's stat panel (statpanel.dm, client_procs.dm, verbs/stat_panel.dm): each client gets its "statbrowser" window at login, the
/// stat panel subsystem sends it the Status tab (the map, the round id, the times, the mob's own lines), tells a player without
/// admin rights to drop the admin tabs and an admin to add them, and sends the MC tab (every subsystem's line) to an admin who
/// opens it; the Toggle Stat Panel verb flips the panel's preference. The verb tabs list the verbs of the client, its mob and the
/// mob's things that have a category, and a verb runs by its name as BYOND's command.
/// </summary>
public class StatPanelTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        mob_living_carbon_human bob;
        try { bob = r.Join(5, 5, "Bob"); }
        catch (Exception e) { throw new Exception(string.Join(" || ", r.Room.RuntimeText), e); }
        // the page loads and asks for its verbs (statbrowser.js window.onload), which marks the window ready
        r.In(() => ClientSeam.TguiMessage(bob.client, "statbrowser", "Update-Verbs", null));
        return (r, bob);
    }

    /// <summary>The stat panel's messages (type, payload) among <paramref name="outputs"/>, oldest first.</summary>
    private static List<(string Type, JsonElement Payload)> Messages(List<TguiOutput> outputs) => outputs
        .Where(o => o.WindowId == "statbrowser" && o.Kind == TguiOutputKind.Message)
        .Select(o => JsonDocument.Parse(o.Json).RootElement)
        .Select(e => (e.GetProperty("type").GetString(), e.GetProperty("payload").Clone()))
        .ToList();

    private static void MakeAdmin(AudioRoom r, mob who) => r.In(() => Dm.@new<datum_admins>(
        Dm.list(Dm.@new<datum_admin_rank>("!localhost!", RANK_SOURCE_LOCAL, R_EVERYTHING, R_DBRANKS, R_EVERYTHING)), who.ckey, 1, 1));

    [Fact]
    public void TheStatusTabShowsTheRoundAndTheMobsOwnLines()
    {
        var (r, bob) = Room(19040);
        Feed feed = Listen(r);
        Assert.Contains(Take(bob), o => o.WindowId == "statbrowser" && o.Kind == TguiOutputKind.Initialize);
        // the page opens on its Status tab and says so (statbrowser.js set_byond_tab)
        r.In(() => bob.client.on_stat_panel_message("Set-Tab", Dm.list(Dm.kv("tab", "Status"))));
        Assert.Equal("Status", bob.client.stat_tab);

        r.Step(Second * 2);
        var messages = Messages(Take(bob));
        (string _, JsonElement status) = messages.Last(m => m.Type == "update_stat");
        var global = status.GetProperty("global_data").EnumerateArray().Select(e => e.ToString()).ToList();
        Assert.Contains(global, line => line.StartsWith("Round ID: ", StringComparison.Ordinal));
        Assert.Contains(global, line => line.StartsWith("Server Time/NST: ", StringComparison.Ordinal));
        Assert.Contains(global, line => line.StartsWith("Shift Time/PT: ", StringComparison.Ordinal));
        Assert.True(global[0] == "Loading" || global[0].StartsWith("Map: ", StringComparison.Ordinal), global[0]);
        // a human has no lines of its own: tg's offset line only
        Assert.Equal(new[] { "" }, status.GetProperty("other_str").EnumerateArray().Select(e => e.GetString()));
        // a player without rights is told to drop the admin tabs, every fire
        Assert.Contains(messages, m => m.Type == "remove_admin_tabs");
        Assert.DoesNotContain(messages, m => m.Type is "add_admin_tabs" or "update_mc");

        // the page answered at once, so the 30 s load check finds it ready
        r.Step(Second * 31);
        Assert.False(feed.Any("Statpanel failed to load"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminGetsTheAdminTabsAndTheMcTabWhenHeOpensIt()
    {
        var (r, bob) = Room(19041);
        MakeAdmin(r, bob);
        Assert.NotNull(bob.client.holder);
        r.Step(Second);
        var messages = Messages(Take(bob));
        Assert.Contains(messages, m => m.Type == "add_admin_tabs");
        Assert.Contains(messages, m => m.Type == "update_split_admin_tabs");
        Assert.DoesNotContain(messages, m => m.Type == "remove_admin_tabs");

        // the panel's Set-Tab message: the tab is sent at once (immediate_send_stat_data)
        r.In(() => bob.client.on_stat_panel_message("Set-Tab", Dm.list(Dm.kv("tab", "MC"))));
        Assert.Equal("MC", bob.client.stat_tab);
        (string _, JsonElement mc) = Messages(Take(bob)).Single(m => m.Type == "update_mc");
        var rows = mc.GetProperty("mc_data").EnumerateArray().Select(row => row.EnumerateArray().Select(e => e.ToString()).ToList()).ToList();
        List<string> master = rows.Single(row => row[1] == "Master Controller:");
        Assert.Matches(@"^\(TickRate:\d+\) \(Iteration:\d+\) \(TickLimit: [\d.]+\)$", master[2]);
        Assert.Equal("Edit", rows.Single(row => row[1] == "Globals:")[2]);
        Assert.StartsWith("Defcon: 5 (Interval: ", rows.Single(row => row[1] == "Failsafe Controller:")[2]);
        // one line per subsystem, its state letter in brackets
        List<string> self = rows.Single(row => row[1] == "Stat Panels");
        Assert.Matches(@"^\[[RQPS ]\]$", self[0]);
        Assert.Equal(r.In(() => (int)Master.subsystems.len), rows.Count(row => row[0].StartsWith('[')));
        Assert.False(string.IsNullOrEmpty(mc.GetProperty("coord_entry").GetString()));

        // the MC tab keeps coming while it is open
        r.Step(Second * 2);
        Assert.Contains(Messages(Take(bob)), m => m.Type == "update_mc");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EverySubsystemWritesItsMcLine()
    {
        var (r, _) = Room(19042);
        r.Step(Second);
        r.In(() =>
        {
            foreach (datum_controller_subsystem ss in Dm.each<datum_controller_subsystem>(Master.subsystems))
            {
                string line = Dm.str(ss.stat_entry());
                // tg's subsystem line: its cost, tick usage and overrun, ticks, then its own text; or OFFLINE and its text
                Assert.Matches(@"^(-?[\d.]+ms\|-?[\d.]+%\(-?[\d.]+%\)\|[\d.]+ |OFFLINE\t)", line);
            }
            Assert.EndsWith(" P:0", Dm.str(SSthrowing.stat_entry()).Replace("\t", " "));
            Assert.Equal("Edit", config.stat_entry());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ToggleStatPanelFlipsThePreference()
    {
        var (r, bob) = Room(19043);
        client c = bob.client;
        // DV1313: the preference is off by default, so the login leaves the panel closed
        Assert.False(c.dm_stat_panel_shown);
        r.In(() => Waiting.NoSleep(c.__gvb_toggle_stat_panel()));
        Assert.True(Dm.truthy(r.In(() => c.prefs.read_preference(typeof(datum_preference_toggle_statpanel)))));
        Assert.True(c.dm_stat_panel_shown);
        r.In(() => Waiting.NoSleep(c.__gvb_toggle_stat_panel()));
        Assert.False(Dm.truthy(r.In(() => c.prefs.read_preference(typeof(datum_preference_toggle_statpanel)))));
        Assert.False(c.dm_stat_panel_shown);

        // DV1313: admin rights do not open it (tg's needs_stat_panel); the toggle opens and closes it for admins too
        MakeAdmin(r, bob);
        Assert.False(c.dm_stat_panel_shown);
        r.In(() => Waiting.NoSleep(c.__gvb_toggle_stat_panel()));
        Assert.True(c.dm_stat_panel_shown);
        r.In(() => Waiting.NoSleep(c.__gvb_toggle_stat_panel()));
        Assert.False(c.dm_stat_panel_shown);
        r.In(() => Waiting.NoSleep(c.__gvb_toggle_stat_panel()));
        Assert.True(c.dm_stat_panel_shown);
        r.AssertNoRuntimes();
    }

    private static List<(string Category, string Name)> Pairs(JsonElement list) => list.EnumerateArray()
        .Select(p => (p[0].ValueKind == JsonValueKind.Null ? null : p[0].GetString(), p[1].GetString())).ToList();

    [Fact]
    public void TheVerbTabsListTheVerbsOfTheClientAndItsMobWithACategory()
    {
        var (r, bob) = Room(19044);
        Take(bob);
        // the page asks for its verbs once loaded (statbrowser.js window.onload)
        r.In(() => bob.client.on_stat_panel_message("Update-Verbs", null));
        (string _, JsonElement init) = Messages(Take(bob)).Single(m => m.Type == "init_verbs");
        var verbs = Pairs(init.GetProperty("verblist"));
        Assert.Contains(("OOC", "Who"), verbs); // the client's
        Assert.Contains(("Admin", "Adminhelp"), verbs);
        Assert.Contains(("OOC", "Vote"), verbs); // the mob's
        Assert.Contains(("OOC", "Ghost"), verbs); // a living mob's
        Assert.DoesNotContain(verbs, v => v.Name == "Toggle Stat Panel"); // hidden: no category
        Assert.Equal(verbs.Count, verbs.Distinct().Count());
        var tabs = init.GetProperty("panel_tabs").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal(new[] { "Admin", "OOC" }, tabs.Order(StringComparer.Ordinal));
        Assert.Equal(tabs, r.In(() => Dm.each(bob.client.panel_tabs).Select(t => Dm.str(t)).ToList()));

        // a verb taken away or given back tells the page (verbs.dm add_verb, remove_verb)
        r.In(() => remove_verb(bob.client, client.ADMINHELP_VERB));
        (string _, JsonElement removed) = Messages(Take(bob)).Single(m => m.Type == "remove_verb_list");
        Assert.Equal(new[] { ("Admin", "Adminhelp") }, Pairs(removed));
        r.In(() => add_verb(bob.client, client.ADMINHELP_VERB));
        (string _, JsonElement added) = Messages(Take(bob)).Single(m => m.Type == "add_verb_list");
        Assert.Equal(new[] { ("Admin", "Adminhelp") }, Pairs(added));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AVerbRunsByItsNameAsBYONDsCommand()
    {
        var (r, bob) = Room(19045);
        client c = bob.client;
        Assert.False(c.dm_stat_panel_shown);
        // tg's skin button runs the hidden Toggle Stat Panel verb by its command name
        r.In(() => ClientSeam.RunVerb(c, "toggle-stat-panel"));
        r.Step(2);
        Assert.True(c.dm_stat_panel_shown);
        // a verb tab's click: the name with dashes for spaces, the case aside
        r.In(() => ClientSeam.RunVerb(c, "Toggle-Stat-Panel"));
        r.Step(2);
        Assert.False(c.dm_stat_panel_shown);
        // a name nobody has is a click on nothing
        r.In(() => ClientSeam.RunVerb(c, "no-such-verb"));
        r.Step(2);
        Assert.False(c.dm_stat_panel_shown);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAdminsVerbsGetTheirTabsWhenHeBecomesAdmin()
    {
        var (r, bob) = Room(19046);
        Take(bob);
        MakeAdmin(r, bob);
        // holder2.dm associate re-initializes the verb list with the admin verbs
        (string _, JsonElement init) = Messages(Take(bob)).Last(m => m.Type == "init_verbs");
        var verbs = Pairs(init.GetProperty("verblist"));
        Assert.Contains(verbs, v => v.Category != null && v.Category.StartsWith("Admin.", StringComparison.Ordinal));
        Assert.Contains(verbs, v => v.Category == "Debug");
        r.AssertNoRuntimes();
    }

    private static List<List<string>> Rows(JsonElement list) => list.EnumerateArray()
        .Select(row => row.ValueKind == JsonValueKind.Array ? row.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Null ? null : e.ToString()).ToList() : null)
        .ToList();

    // the link statbrowser.js gives a statclick row: the object's Click through atom/Topic
    private static void ClickStatclick(AudioRoom r, mob who, string reference) =>
        r.In(() => ClientSeam.Topic(who.client, "byond://?src=" + reference + ";statpanel_item_click=left"));

    [Fact]
    public void TheTicketsTabListsTheTicketsAndATicketsStatclickOpensItsPanel()
    {
        var (r, bob) = Room(19047);
        mob_living_carbon_human ann = r.Join(7, 5, "Ann");
        MakeAdmin(r, bob);
        r.In(() => ann.client.no_tgui_adminhelp("The clown stole my shoes"));
        Take(bob);
        Take(ann);

        r.In(() => bob.client.on_stat_panel_message("Set-Tab", Dm.list(Dm.kv("tab", "Tickets"))));
        (string _, JsonElement tickets) = Messages(Take(bob)).Last(m => m.Type == "update_tickets");
        var rows = Rows(tickets);
        Assert.Equal(new[] { "Active Tickets:", "1", null }, rows[0].Take(3));
        datum_admin_help ticket = r.In(() => GLOB.ahelp_tickets.active_tickets[1] as datum_admin_help);
        Assert.Equal(new[] { "#1. " + r.In(() => Dm.str(ticket.initiator_key_name)) + ":", r.In(() => Dm.str(ticket.name)), r.In(() => REF(ticket)) }, rows[1]);
        Assert.Equal("Closed Tickets:", rows[2][0]);
        Assert.Equal("0", rows[2][1]);
        Assert.Equal("Resolved Tickets:", rows[3][0]);
        // the ticket's own statclick: its name, the ticket panel for an admin, nothing for a player (StatPanelGameplayTests clicks the
        // ticket list statclicks, which the test harness makes before SSatoms)
        Assert.Equal(rows[1][1], r.In(() => ticket.statclick.name));
        ClickStatclick(r, ann, r.In(() => Dm.str(REF(ticket.statclick))));
        r.Step(2);
        Assert.DoesNotContain(Take(ann), o => o.Kind == TguiOutputKind.Browse);
        ClickStatclick(r, bob, r.In(() => Dm.str(REF(ticket.statclick))));
        r.Step(2);
        Assert.Contains(Take(bob), o => o.Kind == TguiOutputKind.Browse);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSdql2TabListsAQueryAndItsDeleteStatclickDeletesIt()
    {
        var (r, bob) = Room(19048);
        MakeAdmin(r, bob);
        var query = r.In(() =>
        {
            World.Current.usr = bob;
            return Dm.@new<datum_sdql2_query>(Dm.list(Dm.kv("select", Dm.list("/obj/item/crowbar"))));
        });
        Take(bob);
        r.In(() => SSstatpanels.set_SDQL2_tab(bob.client));
        (string _, JsonElement sdql2) = Messages(Take(bob)).Last(m => m.Type == "update_sdql2");
        var rows = Rows(sdql2);
        Assert.Equal(new[] { "", "Access Global SDQL2 List", r.In(() => REF(GLOB.sdql2_vv_statobj)) }, rows[0]);
        Assert.Equal(r.In(() => Dm.str(query.id)) + " ", rows[1][0]);
        Assert.StartsWith("DELETE QUERY | STATE : ", rows[1][1], StringComparison.Ordinal);
        Assert.Contains("| ALL/ELIG/FIN 0/0/0 - ", rows[1][1], StringComparison.Ordinal);
        Assert.Equal(new[] { " ", "RUN" }, rows[2].Take(2));

        ClickStatclick(r, bob, rows[1][2]);
        r.Step(2);
        Assert.True(r.In(() => QDELETED(query)));
        Assert.Equal(0, r.In(() => (int)GLOB.sdql2_queries.len));
        Assert.True(r.In(() => QDELETED(query.delete_click))); // the statclick goes with its query
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheDebugStatPanelVerbTogglesTheDebugTab()
    {
        var (r, bob) = Room(19049);
        MakeAdmin(r, bob);
        Take(bob);
        r.In(() => Waiting.NoSleep(SSadmin_verbs.dynamic_invoke_verb(bob.client, typeof(datum_admin_verb_debug_statpanel))));
        r.Step(2);
        Assert.Contains(Messages(Take(bob)), m => m.Type == "create_debug");
        r.AssertNoRuntimes();
    }
}
