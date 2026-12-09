using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's investigation tools (Investigate, View Round Logs, the lists of bombers, signalers, DNA and fingerprints, the Requests Manager, the
/// Policy Panel and the Trophy and Paintings managers) as admins run them on a real server through the console's admin-verb command, their
/// windows' acts and the links of their pages.
/// </summary>
public sealed class AdminInvestigationGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-admininvestigate-" + Guid.NewGuid().ToString("N"));

    public AdminInvestigationGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Funner
            Include = FUN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nFun = Funner\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.LastOrDefault(v => v.Interface == @interface);

    private static int Windows(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.Count(v => v.Interface == @interface);

    private static IEnumerable<UiWindowState> Opened(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.Where(v => v.Interface != "EscapeMenu");

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static UiValue Text(string text) => UiValue.Of(text);

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, Params(pairs)), action);
        w.Run(Second / 2);
    }

    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string line)
    {
        p.Session.DevCommand("admin-verb " + line);
        w.Run(Second / 2);
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    private static int HeardCount(List<ServerText> chat, string text) => chat.Count(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    // the href of a chat link whose query has the given part, as the client sends it back
    private static string Href(List<ServerText> chat, string part)
    {
        foreach (ServerText t in chat.AsEnumerable().Reverse())
        {
            Match m = Regex.Match(t.Html ?? "", "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
            if (m.Success)
                return m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        }
        return null;
    }

    // the HTML of the player's last browse() page
    private static string Page(RealHeadlessWorld.Player p)
    {
        UiWindowState window = Window(p, Limits.BrowseUiInterface);
        Assert.NotNull(window);
        return string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));
    }

    private static turf Spot(RealHeadlessWorld w, RealHeadlessWorld.Player p, int dx = 0) => In(w, () =>
    {
        turf at = get_turf(w.MobOf(p));
        return locate(at.x + dx, at.y, at.z);
    });

    private static string Ref(RealHeadlessWorld w, object thing) => In(w, () => Dm.str(REF(thing)));

    private static List<UiValue> Requests(RealHeadlessWorld.Player p) => Window(p, "RequestManager").Merged.Get("requests").Items.ToList();

    private static UiValue Request(RealHeadlessWorld.Player p, string type) => Requests(p).Single(r => r.Get("req_type").Text == type);

    private static UiValue Id(UiValue request) => UiValue.Of(request.Get("id").Number);

    [Fact]
    public void Each_verb_is_refused_without_its_right_and_opens_for_the_moderator()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> funChat = Listen(fun);
        w.Run(4 * Second);

        string[] verbs = { "log_viewer_new", "list_bombers", "list_signalers", "list_dna", "list_fingerprints", "policy_panel", "painting_manager", "trophy_manager" };
        foreach (string verb in verbs)
        {
            Verb(w, fun, verb);
            Verb(w, pleb, verb);
        }
        Verb(w, pleb, "requests");
        Verb(w, pleb, "investigate_show");
        Assert.Equal(verbs.Length, HeardCount(funChat, "You lack the permissions"));
        Assert.Empty(Opened(fun));
        Assert.Empty(Opened(pleb));

        // the moderator (R_ADMIN) has them all
        foreach (string verb in verbs.Where(v => v != "policy_panel"))
            Verb(w, mod, verb);
        Assert.NotNull(Window(mod, "LogViewer"));
        Assert.NotNull(Window(mod, "PaintingAdminPanel"));
        Assert.NotNull(Window(mod, "TrophyAdminPanel"));
        Assert.True(Windows(mod, Limits.BrowseUiInterface) >= 4); // bombers, signalers, DNA and fingerprints
        Verb(w, mod, "requests");
        Assert.NotNull(Window(mod, "RequestManager"));
        // with no policy the panel says so
        Verb(w, mod, "policy_panel");
        Assert.NotNull(Window(mod, "AlertModal"));
        Assert.Null(Window(mod, "Policypanel"));

        // Investigate is for every admin (R_NONE): a fun admin gets the list
        Verb(w, fun, "investigate_show");
        Assert.NotNull(Window(fun, "ListInputWindow"));
    }

    [Fact]
    public void Investigate_lists_the_logs_and_shows_a_logged_entry()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Do(w, () => GLOB.log_directory = "data/logs/investigate-test");
        var horn = In(w, () => Dm.@new<obj_item_bikehorn>(Spot(w, boss, 1)));
        Do(w, () =>
        {
            horn.investigate_log("the horn was honked", INVESTIGATE_ATMOS);
            w.MobOf(pleb).investigate_log("the pleb did a thing", INVESTIGATE_ATMOS);
        });

        Verb(w, boss, "investigate_show");
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        List<string> items = list.Merged.Get("items").Items.Select(i => i.Text).ToList();
        Assert.Contains("atmos", items); // a log with an entry
        Assert.Contains("botany (empty)", items); // one without
        Assert.Contains("notes, memos, watchlist", items);

        Submit(w, boss, "ListInputWindow", Text("atmos"));
        string page = Page(boss);
        Assert.Contains("Investigation of atmos", page);
        Assert.Contains("the horn was honked", page);
        Assert.Contains("the pleb did a thing", page);
        Assert.Contains("(pleb)", page); // a living mob's line names its key

        // an empty one, a name that is not on the list and the divider show nothing
        int pages = Windows(boss, Limits.BrowseUiInterface);
        Verb(w, boss, "investigate_show");
        Submit(w, boss, "ListInputWindow", Text("botany (empty)"));
        Assert.True(Heard(chat, "No botany logfile was found."));
        Verb(w, boss, "investigate_show");
        Submit(w, boss, "ListInputWindow", Text("../../../server"));
        Verb(w, boss, "investigate_show");
        Submit(w, boss, "ListInputWindow", Text("---"));
        Assert.Equal(pages, Windows(boss, Limits.BrowseUiInterface));
        // the notes, memos and watchlist open the notes page (it needs the server's database, which the toy world of this test has)
        int before = Windows(boss, Limits.BrowseUiInterface);
        Verb(w, boss, "investigate_show");
        Submit(w, boss, "ListInputWindow", Text("notes, memos, watchlist"));
        Assert.Equal(before + 1, Windows(boss, Limits.BrowseUiInterface));
    }

    [Fact]
    public void The_log_viewer_lists_the_categories_and_an_entry_and_refreshes_for_an_admin_only()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);

        Verb(w, boss, "log_viewer_new");
        UiWindowState viewer = Window(boss, "LogViewer");
        Assert.NotNull(viewer);
        List<string> enabled = viewer.Merged.Get("tree").Get("enabled").Items.Select(i => i.Text).ToList();
        // a category that is enabled and not switched off by the config
        List<string> disabled = viewer.Merged.Get("tree").Get("disabled").Items.Select(i => i.Text).ToList();
        string category = enabled.Where(c => !disabled.Contains(c)).OrderBy(c => c, StringComparer.Ordinal).First();

        Do(w, () => logger.Log(category, "viewer test entry"));
        Act(w, boss, viewer, "refresh");
        UiWindowState shown = Window(boss, "LogViewer");
        UiValue game = shown.Merged.Get("categories").Get(category);
        Assert.Contains(game.Get("entries").Items, e => e.Get("message").Text.Contains("viewer test entry", StringComparison.Ordinal));
        Assert.True(game.Get("entry_count").Number >= 1);

        // the entries of the window are bounded: a flood of entries sends the newest ones only
        Do(w, () =>
        {
            for (int i = 0; i < 400; i++)
                logger.Log(category, "flood " + i);
        });
        Act(w, boss, shown, "refresh");
        UiValue flooded = Window(boss, "LogViewer").Merged.Get("categories").Get(category);
        Assert.True(flooded.Get("entries").Items.Count <= 100);
        Assert.Contains(flooded.Get("entries").Items, e => e.Get("message").Text == "flood 399");
        Assert.True(flooded.Get("entry_count").Number >= 401);

        // after the admin deadmins the window's refresh does nothing
        Verb(w, boss, "deadmin");
        w.Run(Second);
        Do(w, () => logger.Log(category, "after the deadmin"));
        boss.Session.UiAct(shown.Window, "refresh", Params());
        w.Run(Second);
        UiWindowState after = Window(boss, "LogViewer");
        Assert.True(after == null || !after.Merged.Get("categories").Get(category).Get("entries").Items.Any(e => e.Get("message").Text == "after the deadmin"),
            "the deadminned admin's refresh brought the new entry");
    }

    [Fact]
    public void The_lists_show_the_bombs_the_signalers_the_dna_and_the_fingerprints()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        Assert.True(In(w, () => Dm.truthy(SSticker.HasRoundStarted())));
        Do(w, () =>
        {
            GLOB.bombers.Add("Bomb set off by Santa at the north pole");
            add_to_signaler_investigate_log("Signaler 12 pulsed by Santa");
        });

        Verb(w, boss, "list_bombers");
        Assert.Contains("Bomb set off by Santa", Page(boss));
        Verb(w, boss, "list_signalers");
        Assert.Contains("Signaler 12 pulsed by Santa", Page(boss));
        Assert.Contains("Showing last 1 signalers", Page(boss));

        var human = In(w, () => (mob_living_carbon_human)w.MobOf(pleb));
        string enzymes = In(w, () => Dm.str(human.dna.unique_enzymes));
        string prints = In(w, () => Dm.md5(human.dna.unique_identity));
        string name = In(w, () => Dm.str(human.name));
        Verb(w, boss, "list_dna");
        Assert.Contains(enzymes, Page(boss));
        Assert.Contains(name, Page(boss));
        Verb(w, boss, "list_fingerprints");
        Assert.Contains(prints, Page(boss));
        Assert.Contains(name, Page(boss));
        // a mob nobody plays is not listed
        var npc = In(w, () => Dm.@new<mob_living_carbon_human>(Spot(w, boss, 2)));
        Do(w, () => { npc.real_name = "Nobody Special"; npc.name = "Nobody Special"; });
        Verb(w, boss, "list_dna");
        Assert.DoesNotContain("Nobody Special", Page(boss));
    }

    [Fact]
    public void The_secrets_panel_list_buttons_open_the_lists_of_their_verbs()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Assert.True(In(w, () => Dm.truthy(SSticker.HasRoundStarted())));
        Do(w, () =>
        {
            GLOB.bombers.Add("Bomb set off by Santa at the north pole");
            add_to_signaler_investigate_log("Signaler 12 pulsed by Santa");
        });
        var human = In(w, () => (mob_living_carbon_human)w.MobOf(pleb));
        string enzymes = In(w, () => Dm.str(human.dna.unique_enzymes));
        string prints = In(w, () => Dm.md5(human.dna.unique_identity));

        Verb(w, boss, "secrets");
        UiWindowState secrets = Window(boss, "Secrets");
        Assert.NotNull(secrets);
        Act(w, boss, secrets, "list_bombers");
        Assert.Contains("Bomb set off by Santa", Page(boss));
        Act(w, boss, secrets, "list_signalers");
        Assert.Contains("Signaler 12 pulsed by Santa", Page(boss));
        Act(w, boss, secrets, "dna");
        Assert.Contains(enzymes, Page(boss));
        Act(w, boss, secrets, "fingerprints");
        Assert.Contains(prints, Page(boss));
        Act(w, boss, secrets, "manifest");
        Assert.NotNull(Window(boss, "CrewManifest"));
        Assert.False(Heard(chat, "not ported yet"));
    }

    [Fact]
    public void The_player_panels_Make_Human_dresses_a_new_body_and_its_Ban_button_says_it_is_not_available()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        mob before = w.MobOf(pleb);

        Verb(w, boss, "show_player_panel Pleb");
        UiWindowState panel = Window(boss, "PlayerPanel");
        Assert.NotNull(panel);

        // the ban panel is not translated: no ban is made and nothing is logged as one
        Act(w, boss, panel, "newbankey");
        Assert.True(Heard(chat, "is not available yet"));
        Assert.DoesNotContain(Opened(boss), v => v.Interface != "PlayerPanel");

        // Make Human: delete the old mob, then the dress shop's outfit
        Act(w, boss, panel, "simplemake", ("kind", Text("human")));
        Act(w, boss, Window(boss, "AlertModal"), "choose", ("choice", Text("Yes")));
        Submit(w, boss, "ListInputWindow", Text("Naked"));
        w.Run(Second);
        mob after = w.MobOf(pleb);
        Assert.NotSame(before, after);
        Assert.IsType<mob_living_carbon_human>(after);
        Assert.True(In(w, () => QDELETED(before)));
        Assert.True(Heard(chat, "has used rudimentary transformation"));
    }

    // a fax that Boss sends to CentCom's machine from a fax machine beside her
    private static (obj_machinery_fax beta, obj_machinery_fax_admin centcom, obj_item_paper note) FaxToCentcom(RealHeadlessWorld w, RealHeadlessWorld.Player boss, string text)
    {
        obj_machinery_fax beta = null;
        obj_machinery_fax_admin centcom = null;
        Do(w, () =>
        {
            beta = Dm.@new<obj_machinery_fax>(Spot(w, boss, 2));
            beta.fax_name = "Beta Fax";
            centcom = Dm.@new<obj_machinery_fax_admin>(Spot(w, boss, 3));
        });
        w.Run(Second);
        var note = In(w, () => Dm.@new<obj_item_paper>(Spot(w, boss, 2)));
        Do(w, () =>
        {
            Waiting.NoSleep(w.MobOf(boss).forceMove(get_turf(beta))); // a machine's window is used from beside it
            beta.loaded_item_ref = WEAKREF(note) as datum_weakref;
            Waiting.NoSleep(note.forceMove(beta));
            Waiting.NoSleep(beta.ui_interact(w.MobOf(boss)));
        });
        w.Run(Second);
        UiWindowState machine = Window(boss, "Fax");
        Assert.NotNull(machine);
        Act(w, boss, machine, "send_special", ("id", Text(In(w, () => Dm.str(centcom.fax_id)))), ("name", Text("CentCom")));
        return (beta, centcom, note);
    }

    [Fact]
    public void A_prayer_a_centcom_message_and_a_fax_reach_the_requests_manager_and_its_acts_work()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> chat = Listen(boss);
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        // Pleb wears a headset, so a reply reaches him; and he has an attack on his log
        Do(w, () =>
        {
            var plebMob = (mob_living_carbon_human)w.MobOf(pleb);
            if (plebMob.ears is not obj_item_radio_headset)
            {
                if (plebMob.ears != null)
                    Waiting.NoSleep(plebMob.ears.forceMove(get_turf(plebMob)));
                Waiting.NoSleep(plebMob.equip_to_slot_or_del(Dm.@new<obj_item_radio_headset>(get_turf(plebMob)), ITEM_SLOT_EARS));
            }
            plebMob.log_message("has punched the clown", LOG_ATTACK);
        });
        Assert.True(In(w, () => ((mob_living_carbon_human)w.MobOf(pleb)).ears is obj_item_radio_headset));

        // a prayer, a CentCom message, a Syndicate message and a nuke code request from Pleb
        pleb.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Pray, "please save us", false));
        w.Run(Second);
        Do(w, () => message_centcom("we need a medic", w.MobOf(pleb)));
        Do(w, () => message_syndicate("greetings from the void", w.MobOf(pleb)));
        var bomb = In(w, () => Dm.@new<obj_machinery_nuclearbomb_selfdestruct>(Spot(w, boss, 5)));
        Do(w, () => nuke_request("send the codes", w.MobOf(pleb)));
        w.Run(Second);
        var (beta, centcom, note) = FaxToCentcom(w, boss, "fax body");
        Assert.True(Heard(chat, "FAX REQUEST"));
        Assert.True(Heard(chat, "please save us"));
        // the admins' lines carry the links of the player (the full monty) and the reply
        Assert.NotNull(Href(chat, "CentComReply="));
        Assert.NotNull(Href(chat, "SyndicateReply="));
        Assert.NotNull(Href(chat, "set_selfdestruct_code=1"));

        Verb(w, boss, "requests");
        UiWindowState window = Window(boss, "RequestManager");
        Assert.NotNull(window);
        List<UiValue> requests = Requests(boss);
        Assert.Equal(new[] { "request_prayer", "request_centcom", "request_syndicate", "request_nuke", "request_fax" }, requests.Select(r => r.Get("req_type").Text).ToArray());
        UiValue prayer = Request(boss, "request_prayer");
        Assert.Contains("please save us", prayer.Get("message").Text);
        Assert.Equal("pleb", prayer.Get("owner_ckey").Text);
        Assert.Contains("Pleb", prayer.Get("owner_name").Text);
        Assert.NotEqual(UiValueKind.Null, prayer.Get("owner").Kind); // still connected
        Assert.Equal(5, requests.Select(r => r.Get("id").Number).Distinct().Count());

        // PP, VV and LOGS open their windows for the player of the request
        Act(w, boss, window, "pp", ("id", Id(prayer)));
        Assert.NotNull(Window(boss, "PlayerPanel"));
        Act(w, boss, window, "vv", ("id", Id(prayer)));
        Assert.NotNull(Window(boss, "ViewVariables"));
        int pages = Windows(boss, Limits.BrowseUiInterface);
        Act(w, boss, window, "logs", ("id", Id(prayer)));
        Assert.Equal(pages + 1, Windows(boss, Limits.BrowseUiInterface));
        Assert.Contains("Individual Logs", Page(boss));
        Assert.Contains("has punched the clown", Page(boss)); // tg's default: the ckey's attack log
        // SMITE asks which smite
        Act(w, boss, window, "smite", ("id", Id(prayer)));
        Assert.NotNull(Window(boss, "ListInputWindow"));
        boss.Session.UiClose(Window(boss, "ListInputWindow").Window);
        w.Run(Second / 2);

        // a prayer has no reply; a CentCom message is answered as CentCom and a Syndicate one as the benefactor, through the headset
        Act(w, boss, window, "rply", ("id", Id(prayer)));
        Assert.True(Heard(chat, "Cannot reply to a prayer"));
        Act(w, boss, window, "rply", ("id", Id(Request(boss, "request_centcom"))));
        Assert.Equal("Outgoing message from CentCom", Window(boss, "TextInputModal").Merged.Get("title").Text);
        Submit(w, boss, "TextInputModal", Text("a medic is on the way"));
        Act(w, boss, Window(boss, "AlertModal"), "choose", ("choice", Text("No"))); // no custom text format
        Assert.True(Heard(plebChat, "Central Command"));
        Assert.True(Heard(plebChat, "a medic is on the way"));
        Act(w, boss, window, "rply", ("id", Id(Request(boss, "request_syndicate"))));
        Assert.Equal("Outgoing message from Syndicate", Window(boss, "TextInputModal").Merged.Get("title").Text);
        Submit(w, boss, "TextInputModal", Text("the void hears you"));
        Act(w, boss, Window(boss, "AlertModal"), "choose", ("choice", Text("No"))); // no custom text format
        Assert.True(Heard(plebChat, "your benefactor"));
        Assert.True(Heard(plebChat, "the void hears you"));

        // the nuke code request sets the self-destruct code
        string before = In(w, () => Dm.str(bomb.r_code));
        Act(w, boss, window, "setcode", ("id", Id(Request(boss, "request_nuke"))));
        Assert.True(Heard(chat, "has set the self-destruct code"));
        Assert.NotEqual(before, In(w, () => Dm.str(bomb.r_code)));
        Act(w, boss, window, "setcode", ("id", Id(prayer)));
        Assert.True(Heard(chat, "You cannot set the nuke code for a non-nuke-code-request request!"));

        // the fax: the request holds the paper (it is in nullspace), SHOW opens it and PRINT prints it on CentCom's machine
        UiValue faxRequest = Request(boss, "request_fax");
        string noteRef = Ref(w, note);
        var weakNote = new WeakReference<obj_item_paper>(note);
        note = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.True(weakNote.TryGetTarget(out _));
        // a machine's output leaves its tile for a free one next to it, so a paper it printed lies on the tile or any around it
        List<obj_item_paper> PapersAt(obj_machinery_fax fax) => In(w, () =>
        {
            turf at = get_turf(fax);
            var found = new List<obj_item_paper>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (locate(at.x + dx, at.y + dy, at.z) is turf t)
                        found.AddRange(Dm.each<obj_item_paper>(t.contents));
            return found;
        });
        int sheets = Windows(boss, "PaperSheet");
        Act(w, boss, window, "show", ("id", Id(faxRequest)));
        Assert.Equal(sheets + 1, Windows(boss, "PaperSheet"));
        Act(w, boss, window, "show", ("id", Id(prayer)));
        Assert.True(Heard(chat, "Request doesn't have a paper to read."));
        Assert.DoesNotContain(PapersAt(centcom), p => Ref(w, p) == noteRef);
        Act(w, boss, window, "print", ("id", Id(faxRequest)));
        w.Run(4 * Second);
        Assert.Contains(PapersAt(centcom), p => Ref(w, p) == noteRef);
        Act(w, boss, window, "print", ("id", Id(prayer)));
        Assert.True(Heard(chat, "Request doesn't have a paper to print."));

        // Auto-print Faxes toggles
        bool auto = In(w, () => Dm.truthy(GLOB.fax_autoprinting));
        Act(w, boss, window, "toggleprint");
        Assert.Equal(!auto, In(w, () => Dm.truthy(GLOB.fax_autoprinting)));
        Act(w, boss, window, "toggleprint");

        // an id that names no request, or no id, is told so and does nothing
        Act(w, boss, window, "pp", ("id", UiValue.Of(9999)));
        Assert.True(Heard(chat, "Failed to find that request"));
        Act(w, boss, window, "pp", ("id", Text("abc")));
        Act(w, boss, window, "pp", ("id", UiValue.Of(-3)));
        Act(w, boss, window, "pp", ("id", UiValue.Of(1.5)));
        Act(w, boss, window, "pp");
        Assert.True(Heard(chat, "Failed to find a request ID"));

        // Pleb leaves: the request stays, its player is gone and its acts say so
        w.Leave(pleb);
        w.Run(2 * Second);
        UiValue gone = Request(boss, "request_prayer");
        Assert.Equal(UiValueKind.Null, gone.Get("owner").Kind);
        Assert.Equal("pleb", gone.Get("owner_ckey").Text);
        Act(w, boss, Window(boss, "RequestManager"), "pp", ("id", Id(gone)));
        Assert.True(Heard(chat, "not connected"));
    }

    [Fact]
    public void The_requests_acts_and_the_paper_links_are_refused_to_a_non_admin_after_a_deadmin_and_for_forged_refs()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Do(w, () => message_centcom("we need a medic", w.MobOf(pleb)));
        var (beta, centcom, note) = FaxToCentcom(w, boss, "fax body");
        Verb(w, boss, "requests");
        Verb(w, fun, "requests"); // R_NONE: the verb is there, the window needs R_ADMIN
        UiWindowState window = Window(boss, "RequestManager");
        Assert.NotNull(window);
        UiValue faxRequest = Request(boss, "request_fax");
        UiValue centcomRequest = Request(boss, "request_centcom");
        // a machine's output leaves its tile for a free one next to it, so a paper it printed lies on the tile or any around it
        List<obj_item_paper> PapersAt(obj_machinery_fax fax) => In(w, () =>
        {
            turf at = get_turf(fax);
            var found = new List<obj_item_paper>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (locate(at.x + dx, at.y + dy, at.z) is turf t)
                        found.AddRange(Dm.each<obj_item_paper>(t.contents));
            return found;
        });

        // a fun admin (R_FUN) gets no window, and acts sent with the admin's window id from the fun admin's session do nothing
        bool auto = In(w, () => Dm.truthy(GLOB.fax_autoprinting));
        int sheets = Windows(fun, "PaperSheet");
        Assert.Null(Window(fun, "RequestManager"));
        fun.Session.UiAct(window.Window, "toggleprint", Params());
        fun.Session.UiAct(window.Window, "show", Params(("id", Id(faxRequest))));
        fun.Session.UiAct(window.Window, "print", Params(("id", Id(faxRequest))));
        fun.Session.UiAct(window.Window, "pp", Params(("id", Id(centcomRequest))));
        w.Run(2 * Second);
        Assert.Equal(auto, In(w, () => Dm.truthy(GLOB.fax_autoprinting)));
        Assert.Equal(sheets, Windows(fun, "PaperSheet"));
        Assert.Null(Window(fun, "PlayerPanel"));
        Assert.Empty(PapersAt(centcom));

        // forged links: a ref that is no paper of a request, an item, a paper nobody sent to the admins
        var horn = In(w, () => Dm.@new<obj_item_bikehorn>(Spot(w, boss, -1)));
        var plain = In(w, () => Dm.@new<obj_item_paper>(Spot(w, boss, -1)));
        string showLink = Href(chat, "show_paper=");
        string printLink = Href(chat, "print_fax=");
        Assert.NotNull(showLink);
        Assert.NotNull(printLink);
        string With(string link, string key, string value) => Regex.Replace(link, key + "=[^;&']*", key + "=" + value);
        int boxes = Windows(boss, "PaperSheet");
        foreach (object thing in new object[] { horn, plain })
        {
            boss.Session.Topic(With(showLink, "show_paper", Ref(w, thing)));
            boss.Session.Topic(With(printLink, "print_fax", Ref(w, thing)));
        }
        boss.Session.Topic(With(showLink, "show_paper", "[0xffffff]"));
        w.Run(2 * Second);
        Assert.Equal(boxes, Windows(boss, "PaperSheet"));
        Assert.Empty(PapersAt(centcom));
        Assert.False(In(w, () => horn.loc is obj_machinery_fax));
        Assert.False(In(w, () => plain.loc is obj_machinery_fax));
        // the real links still work
        Assert.True(boss.Session.Topic(showLink));
        w.Run(Second);
        Assert.Equal(boxes + 1, Windows(boss, "PaperSheet"));

        // a fun admin's click on the real link does nothing
        fun.Session.Topic(printLink);
        w.Run(2 * Second);
        Assert.Empty(PapersAt(centcom));

        // after the admin deadmins her open window's acts do nothing
        bool autoprint = In(w, () => Dm.truthy(GLOB.fax_autoprinting));
        Verb(w, boss, "deadmin");
        w.Run(Second);
        Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
        boss.Session.UiAct(window.Window, "toggleprint", Params());
        boss.Session.UiAct(window.Window, "print", Params(("id", Id(faxRequest))));
        boss.Session.UiAct(window.Window, "pp", Params(("id", Id(centcomRequest))));
        boss.Session.Topic(printLink);
        w.Run(2 * Second);
        Assert.Equal(autoprint, In(w, () => Dm.truthy(GLOB.fax_autoprinting)));
        Assert.Empty(PapersAt(centcom));
        Assert.Null(Window(boss, "PlayerPanel"));
    }

    [Fact]
    public void The_policy_panel_shows_the_policy_the_server_has()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        Do(w, () => config.policy = Dm.list(Dm.kv("antag_traitor", "Be a good traitor"), Dm.kv("antag_changeling", "Be a good changeling")));

        Verb(w, boss, "policy_panel");
        UiWindowState panel = Window(boss, "Policypanel");
        Assert.NotNull(panel);
        Assert.Equal("Be a good traitor", panel.Merged.Get("policy").Get("antag_traitor").Text);
        Assert.Equal("Be a good changeling", panel.Merged.Get("policy").Get("antag_changeling").Text);

        // closing the window ends it; the verb opens a new one
        boss.Session.UiClose(panel.Window);
        w.Run(Second);
        Verb(w, boss, "policy_panel");
        Assert.NotNull(Window(boss, "Policypanel"));
    }

    [Fact]
    public void The_trophy_manager_lists_edits_and_deletes_a_trophy_for_an_admin_with_the_right()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);
        datum_trophy_data trophy = null;
        Do(w, () =>
        {
            trophy = Dm.@new<datum_trophy_data>();
            trophy.path = "/obj/item/bikehorn";
            trophy.message = "Honk";
            trophy.placer_key = "Santa";
            SSpersistence.saved_trophies = Dm.list(trophy);
        });
        string trophyRef = Ref(w, trophy);

        Verb(w, boss, "trophy_manager");
        UiWindowState panel = Window(boss, "TrophyAdminPanel");
        Assert.NotNull(panel);
        UiValue shown = panel.Merged.Get("trophies").Items.Single();
        Assert.Equal("/obj/item/bikehorn", shown.Get("path").Text);
        Assert.Equal("Santa", shown.Get("placer_key").Text);
        Assert.True(shown.Get("is_valid").Truthy);
        Assert.Equal(trophyRef, shown.Get("ref").Text);

        // a ref of something else is no trophy
        var horn = In(w, () => Dm.@new<obj_item_bikehorn>(Spot(w, boss, 1)));
        Act(w, boss, panel, "delete", ("ref", Text(Ref(w, horn))));
        Act(w, boss, panel, "delete", ("ref", Text("garbage")));
        Assert.Single(In(w, () => Dm.each(SSpersistence.saved_trophies).ToList()));

        // the message and the path
        Act(w, boss, panel, "edit_message", ("ref", Text(trophyRef)));
        Submit(w, boss, "TextInputModal", Text("Honk honk"));
        Assert.Equal("Honk honk", In(w, () => Dm.str(trophy.message)));
        Act(w, boss, panel, "edit_path", ("ref", Text(trophyRef)));
        Submit(w, boss, "TextInputModal", Text("/mob/living/carbon/human")); // not an item
        Assert.Equal("/obj/item/bikehorn", In(w, () => Dm.str(trophy.path)));
        Act(w, boss, panel, "edit_path", ("ref", Text(trophyRef)));
        Submit(w, boss, "TextInputModal", Text("/obj/item/pen"));
        Assert.Equal("/obj/item/pen", In(w, () => Dm.str(trophy.path)));
        Act(w, boss, panel, "edit_path", ("ref", Text(trophyRef)));
        Submit(w, boss, "TextInputModal", Text("/no/such/path"));
        Assert.Equal("/obj/item/pen", In(w, () => Dm.str(trophy.path)));

        // a moderator (R_ADMIN) has the right; the delete takes the trophy
        Verb(w, mod, "trophy_manager");
        Act(w, mod, Window(mod, "TrophyAdminPanel"), "delete", ("ref", Text(trophyRef)));
        Assert.Empty(In(w, () => Dm.each(SSpersistence.saved_trophies).ToList()));

        // after the admin deadmins the open window does nothing
        Do(w, () => SSpersistence.saved_trophies = Dm.list(trophy));
        Verb(w, boss, "deadmin");
        w.Run(Second);
        boss.Session.UiAct(panel.Window, "delete", Params(("ref", Text(trophyRef))));
        w.Run(Second);
        Assert.Single(In(w, () => Dm.each(SSpersistence.saved_trophies).ToList()));
    }

    [Fact]
    public void The_paintings_manager_lists_the_paintings_and_redacts_them()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        w.Run(4 * Second);
        datum_painting painting = null;
        Do(w, () =>
        {
            painting = Dm.@new<datum_painting>();
            painting.md5 = "0123456789abcdef0123456789abcdef";
            painting.title = "Starry Night";
            painting.creator_ckey = "bob";
            painting.creator_name = "Bob";
            painting.creation_date = "2026-01-01";
            painting.creation_round_id = 4;
            painting.tags = Dm.list("night");
            painting.patron_ckey = "rich";
            painting.patron_name = "Richie";
            painting.credit_value = 500;
            painting.width = 24;
            painting.height = 24;
            painting.medium = "oil";
            SSpersistent_paintings.paintings.Add(painting);
            SSpersistent_paintings.cache_paintings();
        });
        string paintingRef = Ref(w, painting);

        Verb(w, boss, "painting_manager");
        UiWindowState panel = Window(boss, "PaintingAdminPanel");
        Assert.NotNull(panel);
        UiValue shown = panel.Merged.Get("paintings").Items.Single(p => p.Get("ref").Text == paintingRef);
        Assert.Equal("Starry Night", shown.Get("title").Text);
        Assert.Equal("bob", shown.Get("creator_ckey").Text);
        Assert.Equal(500, shown.Get("credit_value").Number);

        // a ref of something else is no painting
        var horn = In(w, () => Dm.@new<obj_item_bikehorn>(Spot(w, boss, 1)));
        Act(w, boss, panel, "delete", ("ref", Text(Ref(w, horn))));
        Act(w, boss, panel, "delete", ("ref", Text("garbage")));
        Assert.Contains(painting, In(w, () => Dm.each<datum_painting>(SSpersistent_paintings.paintings).ToList()));

        // a fun admin (R_FUN) cannot redact
        Verb(w, fun, "painting_manager");
        Assert.Null(Window(fun, "PaintingAdminPanel"));

        // rename, rename the author, tags and the patronage reset show in the window
        Act(w, boss, panel, "rename", ("ref", Text(paintingRef)));
        Submit(w, boss, "TextInputModal", Text("Sunflowers"));
        Assert.Equal("Sunflowers", In(w, () => Dm.str(painting.title)));
        Assert.Equal("Sunflowers", Window(boss, "PaintingAdminPanel").Merged.Get("paintings").Items.Single(p => p.Get("ref").Text == paintingRef).Get("title").Text);
        Act(w, boss, panel, "rename_author", ("ref", Text(paintingRef)));
        Submit(w, boss, "TextInputModal", Text("Vincent"));
        Assert.Equal("Vincent", In(w, () => Dm.str(painting.creator_name)));
        Act(w, boss, panel, "add_tag", ("ref", Text(paintingRef)));
        Submit(w, boss, "TextInputModal", Text("flowers"));
        Assert.Equal(new[] { "night", "flowers" }, In(w, () => Dm.each(painting.tags).Select(t => Dm.str(t)).ToArray()));
        Act(w, boss, panel, "remove_tag", ("ref", Text(paintingRef)), ("tag", Text("night")));
        Assert.Equal(new[] { "flowers" }, In(w, () => Dm.each(painting.tags).Select(t => Dm.str(t)).ToArray()));
        Act(w, boss, panel, "dumpit", ("ref", Text(paintingRef)));
        Assert.Equal(0, In(w, () => painting.credit_value));
        Assert.Equal("", In(w, () => Dm.str(painting.patron_ckey)));

        // Delete takes it out of the archive
        Act(w, boss, panel, "delete", ("ref", Text(paintingRef)));
        Assert.DoesNotContain(painting, In(w, () => Dm.each<datum_painting>(SSpersistent_paintings.paintings).ToList()));
        Assert.Contains("0123456789abcdef0123456789abcdef", In(w, () => Dm.each(SSpersistent_paintings.deleted_paintings_md5s).Select(m => Dm.str(m)).ToList()));
        Assert.DoesNotContain(Window(boss, "PaintingAdminPanel").Merged.Get("paintings").Items, p => p.Get("ref").Text == paintingRef);
    }
}
