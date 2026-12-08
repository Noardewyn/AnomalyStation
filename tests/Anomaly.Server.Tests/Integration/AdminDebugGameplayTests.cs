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
/// tg's debug verbs (code/modules/admin/verbs/debug.dm, diagnostics.dm, atmosdebug.dm, fps.dm, code/controllers/admin.dm) and the
/// debug windows (the Controller Overview, the Atmos Control Panel, the Behavior Tree Viewer, the dependency graph) as admins use them
/// on a real server: the console's admin-verb command, the windows' acts and the links of the browse() pages.
/// </summary>
public sealed class AdminDebugGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-admindebug-" + Guid.NewGuid().ToString("N"));

    public AdminDebugGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Debugger
            Include = DEBUG
            Exclude =
            Edit =

            Name = Spawner
            Include = SPAWN
            Exclude =
            Edit =

            Name = Server
            Include = SERVER
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDbg = Debugger\nSpw = Spawner\nSrv = Server\n");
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

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    // a browse() page by its title: tg's datum/browser writes the title into the page's body (the window has none of its own)
    private static UiWindowState Browse(RealHeadlessWorld.Player p, string title) => p.Session.Replica.UiWindows.Values
        .FirstOrDefault(v => v.Interface == Limits.BrowseUiInterface && Page(v).Contains("<tt>" + title, StringComparison.Ordinal));

    // the shortest entry of the open list prompt: the type a search by its exact name finds first
    private static string Shortest(RealHeadlessWorld.Player p) => Window(p, "ListInputWindow").Merged.Get("items").Items.Select(i => i.Text).OrderBy(t => t.Length).First();

    private static string Titles(RealHeadlessWorld w, RealHeadlessWorld.Player p) => string.Join(" | ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface + ":" + v.Title))
        + "\n" + w.Err;

    // the windows a player has but the escape menu
    private static List<UiWindowState> Windows(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.Where(v => v.Interface != "EscapeMenu").ToList();

    // the tgui the player has open on a datum, and its ui_act called on the server directly: a window that closed itself at a deadmin
    // does not prove the act's own rights check, a call with the deadminned user's ui does
    private static datum_tgui OpenUi(RealHeadlessWorld w, RealHeadlessWorld.Player p, Func<datum> src) => In(w, () => SStgui.get_open_ui(w.MobOf(p), src()) as datum_tgui);

    private static bool DirectAct(RealHeadlessWorld w, RealHeadlessWorld.Player p, Func<datum> src, datum_tgui ui, string action)
        => In(w, () => Dm.truthy(Waiting.NoSleep(Interactive(ui, w.MobOf(p), src()).ui_act(action, Dm.list(), ui, null))));

    // an act call that comes before the window closed: the base ui_act bails out of a UI that is not interactive
    private static datum Interactive(datum_tgui ui, mob user, datum src)
    {
        ui.user = user; // a closed window has dropped its user
        ui.status = UI_INTERACTIVE;
        return src;
    }

    private static string Page(UiWindowState window) => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));

    private static string Href(string html, string part)
    {
        Match m = Regex.Match(html, "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
        return m.Success ? m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal) : null;
    }

    // the last link with the part: the viewer lists its entries after its refresh and back links
    private static string LastHref(string html, string part)
    {
        MatchCollection all = Regex.Matches(html, "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
        return all.Count == 0 ? null : all[^1].Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
    }

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + ")");
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.True(window != null, "no AlertModal window (" + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + ")");
        Act(w, p, window, "choose", ("choice", UiValue.Of(choice)));
    }

    private static readonly string[] Prompts = { "AlertModal", "TextInputModal", "NumberInputModal", "ListInputWindow" };

    private static bool Prompted(RealHeadlessWorld.Player p) => Prompts.Any(i => Window(p, i) != null);

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

    private static int Runtimes(RealHeadlessWorld w) => Regex.Matches(w.Err.ToString(), "runtime at tick").Count;

    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start()
    {
        var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        Verb(w, boss, "enable_mapping_verbs"); // tg hides the mapping and debug verbs until an admin shows them
        return (w, boss, pleb);
    }

    [Fact]
    public void Each_verb_is_refused_to_a_rank_without_its_right()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Join("Mod");
            RealHeadlessWorld.Player dbg = w.Join("Dbg");
            RealHeadlessWorld.Player spw = w.Join("Spw");
            RealHeadlessWorld.Player srv = w.Join("Srv");
            w.Run(Second);
            var bossChat = Listen(boss);

            // a player and a moderator (R_ADMIN only) have none of the debug rights
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                foreach (string verb in new[]
                {
                    "toggle_game_debug", "air_status", "view_runtimes", "atmos_control", "cmd_controller_view_ui", "debug_mc_dependencies", "view_behavior_tree",
                    "debug_mob_lists", "check_timer_sources", "count_instances", "cmd_admin_areatest_all", "power_debug", "atmos_debug", "restart_controller Failsafe",
                    "pump_random_event", "reload_configuration", "set_server_fps", "fix_next_move", "radio_report", "del_log", "init_log", "cmd_del_all /obj/item/bikehorn",
                    "cmd_debug_make_powernets", "cmd_admin_grantfullaccess Pleb", "cmd_admin_robotize Pleb", "place_ruin", "jump_to_ruin", "debug_controller",
                })
                    p.Session.DevCommand("admin-verb " + verb);
                w.Run(Second);
                Assert.False(Prompted(p));
                Assert.Empty(Windows(p));
            }
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.debugging_enabled));
            Assert.False(Heard(bossChat, "pumped a random event"));
            Assert.False(Heard(bossChat, "remade the powernet"));

            // the moderator has R_ADMIN: Modify Goals and Assume Direct Control are his (tg's rights of those two)
            Verb(w, mod, "modify_goals");
            Assert.True(Browse(mod, "Modify Goals") != null, Titles(w, mod));

            // tg's check_for_rights takes any one of a verb's rights (R_DEBUG|R_SPAWN, R_DEBUG|R_SERVER): R_DEBUG alone opens them, but not the
            // R_FUN verb (Make Cyborg)
            dbg.Session.DevCommand("admin-verb cmd_admin_robotize Pleb");
            w.Run(Second);
            Assert.False(In(w, () => w.MobOf(pleb) is mob_living_silicon_robot));
            Verb(w, dbg, "debug_mc_dependencies");
            Verb(w, dbg, "toggle_game_debug");
            Assert.NotNull(Window(dbg, "MCDependencyDebug"));
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.debugging_enabled));
            Verb(w, dbg, "toggle_game_debug");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.debugging_enabled));
            Verb(w, dbg, "atmos_control");
            Assert.NotNull(Window(dbg, "AtmosControlPanel"));
            Verb(w, dbg, "cmd_del_all /obj/item/bikehorn");
            Assert.NotNull(Window(dbg, "ListInputWindow"));

            // R_SPAWN alone: Del-All asks which type; the verbs of R_DEBUG and R_SERVER are refused
            Verb(w, spw, "cmd_del_all /obj/item/bikehorn");
            Assert.NotNull(Window(spw, "ListInputWindow"));
            foreach (string verb in new[] { "cmd_debug_make_powernets", "toggle_game_debug", "atmos_control", "cmd_controller_view_ui", "debug_mc_dependencies" })
                Verb(w, spw, verb);
            Assert.False(Heard(bossChat, "remade the powernet"));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.debugging_enabled));
            Assert.Null(Window(spw, "AtmosControlPanel"));
            Assert.Null(Window(spw, "ControllerOverview"));
            Assert.Null(Window(spw, "MCDependencyDebug"));

            // R_SERVER alone: Make Powernets and the Controller Overview, not Del-All nor the debug toggles
            Verb(w, srv, "cmd_del_all /obj/item/bikehorn");
            Verb(w, srv, "toggle_game_debug");
            Assert.Null(Window(srv, "ListInputWindow"));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.debugging_enabled));
            Verb(w, srv, "cmd_debug_make_powernets");
            Verb(w, srv, "cmd_controller_view_ui");
            Assert.True(Heard(bossChat, "remade the powernet"));
            Assert.NotNull(Window(srv, "ControllerOverview"));
        }
    }

    [Fact]
    public void Debug_game_toggles_and_air_status_reads_the_air_of_a_tile()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            var chat = Listen(boss);
            Verb(w, boss, "toggle_game_debug");
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.debugging_enabled));
            Assert.True(Heard(chat, "toggled debugging ON"));
            Verb(w, boss, "toggle_game_debug");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.debugging_enabled));

            // the air of the admin's own tile, and of another's through Debug Air Status (a turf argument, found as the player's tile)
            Verb(w, boss, "air_status");
            Assert.True(Heard(chat, "Pressure:"));
            chat.Clear();
            Verb(w, boss, "debug_air_status Pleb");
            Assert.True(Heard(chat, "Pressure:"));
            Assert.True(Heard(chat, "kPa"));
        }
    }

    [Fact]
    public void Del_all_deletes_every_instance_of_a_type_and_refuses_a_type_that_would_clear_the_world()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            int Horns() => In(w, () => Dm.each<obj_item_bikehorn>(Dm.world).Count(h => !QDELETED(h)));
            int Turfs() => In(w, () => Dm.each<turf>(Dm.world).Count());
            Verb(w, boss, "spawn_atom /obj/item/bikehorn!:3");
            int horns = Horns();
            Assert.True(horns >= 3);

            // the types matching the typed text are offered, the chosen one deleted
            Verb(w, boss, "cmd_del_all /obj/item/bikehorn");
            UiWindowState list = Window(boss, "ListInputWindow");
            Assert.NotNull(list);
            Assert.Contains(list.Merged.Get("items").Items, i => i.Text.EndsWith("/bikehorn", StringComparison.Ordinal));
            Submit(w, boss, "ListInputWindow", UiValue.Of(Shortest(boss)));
            w.Run(Second);
            Assert.Equal(0, Horns());
            Assert.True(Heard(chat, "has deleted all (" + horns + ") instances of /obj/item/bikehorn"));

            // the force version, and the hard one with its three questions
            Verb(w, boss, "spawn_atom /obj/item/bikehorn!:2");
            Verb(w, boss, "cmd_del_all_force /obj/item/bikehorn");
            Submit(w, boss, "ListInputWindow", UiValue.Of(Shortest(boss)));
            w.Run(Second);
            Assert.Equal(0, Horns());
            Assert.True(Heard(chat, "force-deleted all (2) instances"));
            Verb(w, boss, "spawn_atom /obj/item/bikehorn!:2");
            Verb(w, boss, "cmd_del_all_hard /obj/item/bikehorn");
            Submit(w, boss, "ListInputWindow", UiValue.Of(Shortest(boss)));
            Choose(w, boss, "Yes");
            Choose(w, boss, "Yes");
            Choose(w, boss, "Yield");
            w.Run(Second);
            Assert.Equal(0, Horns());
            Assert.True(Heard(chat, "hard deleted all (2) instances"));

            // a type that would delete the world, its turfs, its people or its things is refused whichever way it comes (tg's lists leave out the
            // abstract types, so most of the roots are never offered; the rest are refused when picked)
            Assert.True(client.del_all_refused(typeof(atom)));
            Assert.True(client.del_all_refused(typeof(turf)));
            Assert.True(client.del_all_refused(typeof(mob)));
            Assert.True(client.del_all_refused(typeof(area)));
            Assert.True(client.del_all_refused(typeof(obj_item)));
            Assert.True(client.del_all_refused(typeof(mob_living)));
            Assert.True(client.del_all_refused(typeof(datum))); // no atom at all
            Assert.False(client.del_all_refused(typeof(obj_item_bikehorn)));
            Assert.False(client.del_all_refused(typeof(turf_open_floor_iron)));
            int turfs = Turfs();
            int mobs = In(w, () => GLOB.mob_list.len > 0 ? (int)GLOB.mob_list.len : 0);
            foreach (string root in new[] { "/atom", "/turf", "/mob", "/area", "/obj", "/atom/movable", "/mob/living", "/obj/item", "/turf/open" })
            {
                chat.Clear();
                Verb(w, boss, "cmd_del_all " + root + "*");
                UiWindowState offer = Window(boss, "ListInputWindow");
                if (offer == null)
                    continue; // nothing matched
                string[] offered = offer.Merged.Get("items").Items.Select(i => i.Text).ToArray();
                if (offered.Contains(root))
                {
                    Submit(w, boss, "ListInputWindow", UiValue.Of(root));
                    w.Run(Second);
                    Assert.True(Heard(chat, "would clear the world"), root);
                    Assert.False(Heard(chat, "has deleted all"), root);
                }
                else
                    Act(w, boss, offer, "cancel"); // the root is not offered: nothing to refuse
            }
            Assert.Equal(turfs, Turfs());
            Assert.Equal(mobs, In(w, () => GLOB.mob_list.len > 0 ? (int)GLOB.mob_list.len : 0));
        }
    }

    [Fact]
    public void Grant_full_access_puts_a_debug_id_on_the_mob_and_direct_control_moves_the_admin_into_it()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            mob plebMob = w.MobOf(pleb);
            Verb(w, boss, "cmd_admin_grantfullaccess Pleb");
            int access = In(w, () =>
            {
                var human = plebMob as mob_living_carbon_human;
                var id = (human?.wear_id as obj_item)?.GetID() as obj_item_card_id;
                return id is obj_item_card_id_advanced_debug ? (int)((DmList)id.GetAccess()).len : -1;
            });
            Assert.True(access > 40, "access " + access);

            // Assume Direct Control of a mob someone plays asks first, makes the player a ghost and the admin the mob
            mob bossMob = w.MobOf(boss);
            Verb(w, boss, "cmd_assume_direct_control Pleb");
            Choose(w, boss, "Yes");
            w.Run(Second);
            Assert.Same(plebMob, In(w, () => ((client)GLOB.directory["boss"]).mob));
            Assert.True(In(w, () => ((client)GLOB.directory["pleb"]).mob is mob_dead_observer));
            Assert.NotSame(bossMob, plebMob);

            // Give Direct Control: the mob the admin plays goes to the player picked from the list; the player's ghost is deleted, the admin
            // is left a ghost
            mob plebGhost = In(w, () => ((client)GLOB.directory["pleb"]).mob);
            Verb(w, boss, "cmd_give_direct_control #" + In(w, () => plebMob.dm_id)); // by id: the name now finds the ghost
            Choose(w, boss, "Yes");
            UiWindowState players = Window(boss, "ListInputWindow");
            Assert.NotNull(players);
            Submit(w, boss, "ListInputWindow", UiValue.Of(players.Merged.Get("items").Items.First(i => i.Text.Contains("Pleb", StringComparison.Ordinal)).Text));
            w.Run(Second);
            Assert.Same(plebMob, In(w, () => ((client)GLOB.directory["pleb"]).mob));
            Assert.True(In(w, () => ((client)GLOB.directory["boss"]).mob is mob_dead_observer));
            Assert.True(In(w, () => QDELETED(plebGhost)));
        }
    }

    [Fact]
    public void Make_cyborg_robotizes_a_player()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            Verb(w, boss, "cmd_admin_robotize Pleb");
            w.Run(2 * Second);
            Assert.True(In(w, () => ((client)GLOB.directory["pleb"]).mob is mob_living_silicon_robot));
            // already a cyborg: it says so
            Verb(w, boss, "cmd_admin_robotize Pleb");
            Assert.NotNull(Window(boss, "AlertModal"));
        }
    }

    [Fact]
    public void Test_areas_reports_the_areas_without_their_machinery()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            // the verb asks for its two numbers when it is opened without them, as tg's verb metadata does
            Verb(w, boss, "cmd_admin_areatest_all");
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            UiWindowState page = Browse(boss, "Test Areas");
            Assert.True(page != null, Titles(w, boss));
            string html = Page(page);
            Assert.True(html.Contains("AREAS WITHOUT AN APC", StringComparison.Ordinal) || html.Contains("No problem areas!", StringComparison.Ordinal), html);
            Assert.DoesNotContain("Only checking areas on station z-levels", html);

            // the station version says so (it asks whether to leave maintenance out), and the one without maintenance too
            Verb(w, boss, "cmd_admin_areatest_station_no_maintenance");
            html = Page(Browse(boss, "Test Areas"));
            Assert.Contains("Only checking areas on station z-levels", html);
            Assert.Contains("Maintenance Areas Filtered Out", html);
            Verb(w, boss, "cmd_admin_areatest_station");
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            html = Page(Browse(boss, "Test Areas"));
            Assert.Contains("Only checking areas on station z-levels", html);
            Assert.DoesNotContain("Maintenance Areas Filtered Out", html);
            Verb(w, boss, "cmd_admin_areatest 0 1");
            Assert.Contains("Maintenance Areas Filtered Out", Page(Browse(boss, "Test Areas")));
        }
    }

    [Fact]
    public void View_runtimes_shows_a_runtime_and_its_stack_through_the_viewer_links()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            In(w, () =>
            {
                try { throw new InvalidOperationException("debug test runtime"); }
                catch (InvalidOperationException e) { w.World.ReportRuntime(e); }
                return 0;
            });
            Verb(w, boss, "view_runtimes");
            UiWindowState organized = Window(boss, Limits.BrowseUiInterface);
            Assert.NotNull(organized);
            string html = Page(organized);
            Assert.Contains("runtimes, <b>", html);
            Assert.Contains("debug test runtime", html);

            // the source's page, then the entry's with the stack of the test that threw it
            Assert.True(boss.Session.Topic(LastHref(html, "viewruntime=")));
            w.Run(Second);
            html = Page(Window(boss, Limits.BrowseUiInterface));
            Assert.Contains("debug test runtime", html);
            Assert.True(boss.Session.Topic(LastHref(html, "viewruntime=")));
            w.Run(Second);
            html = Page(Window(boss, Limits.BrowseUiInterface));
            Assert.Contains("class='runtime'", html);
            Assert.Contains("AdminDebugGameplayTests", html);

            // the linear view lists the entries
            Verb(w, boss, "view_runtimes");
            html = Page(Window(boss, Limits.BrowseUiInterface));
            Assert.True(boss.Session.Topic(Href(html, "viewruntime_linear=1")));
            w.Run(Second);
            Assert.Contains("debug test runtime", Page(Window(boss, Limits.BrowseUiInterface)));
        }
    }

    [Fact]
    public void Count_atoms_and_datums_report_the_instances_of_each_type()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "count_instances");
            Choose(w, boss, "Atoms");
            UiWindowState atoms = Browse(boss, "Atoms instance count");
            Assert.True(atoms != null, Titles(w, boss));
            Assert.Matches("instances of <b>\\d+</b> types", Page(atoms));
            Assert.Contains("/turf", Page(atoms));
            Verb(w, boss, "count_instances");
            Choose(w, boss, "Datums");
            UiWindowState datums = Browse(boss, "Datums instance count");
            Assert.True(datums != null, Titles(w, boss));
            Assert.Contains("/datum", Page(datums));
        }
    }

    [Fact]
    public void The_atmos_control_panel_lists_its_groups_and_its_acts_are_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "atmos_control");
            UiWindowState panel = Window(boss, "AtmosControlPanel");
            Assert.NotNull(panel);
            Assert.NotNull(panel.Merged.Get("excited_groups"));
            Assert.True(panel.Merged.Get("fire_count") != null);
            Assert.True(panel.Merged.Get("frozen").Truthy);
            Assert.Equal(Dm.TRUE, In(w, () => SSair.can_fire));

            // freeze the subsystem and thaw it
            Act(w, boss, panel, "toggle-freeze");
            Assert.Equal(Dm.FALSE, In(w, () => SSair.can_fire));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle-freeze");
            Assert.Equal(Dm.TRUE, In(w, () => SSair.can_fire));

            // the display switches set their flags
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_show_all");
            Assert.Equal(Dm.TRUE, In(w, () => SSair.display_all_groups));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_show_all");
            Assert.Equal(Dm.FALSE, In(w, () => SSair.display_all_groups));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_user_display");
            Assert.True(Window(boss, "AtmosControlPanel").Merged.Get("showing_user").Truthy);

            // after a deadmin nothing in it works, from the window or from a call of the act itself
            datum_tgui ui = OpenUi(w, boss, () => SSair);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
            boss.Session.UiAct(panel.Window, "toggle-freeze", UiValue.ObjectOf());
            boss.Session.UiAct(panel.Window, "toggle_show_all", UiValue.ObjectOf());
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => SSair, ui, "toggle-freeze"));
            Assert.False(DirectAct(w, boss, () => SSair, ui, "toggle_show_all"));
            Assert.Equal(Dm.TRUE, In(w, () => SSair.can_fire));
            Assert.Equal(Dm.FALSE, In(w, () => SSair.display_all_groups));
        }
    }

    [Fact]
    public void The_controller_overview_lists_the_subsystems_and_its_acts_keep_to_their_rights()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "cmd_controller_view_ui");
            UiWindowState overview = Window(boss, "ControllerOverview");
            Assert.NotNull(overview);
            IReadOnlyList<UiValue> subsystems = overview.Merged.Get("subsystems").Items;
            Assert.True(subsystems.Count > 20, "subsystems " + subsystems.Count);
            Assert.Contains(subsystems, s => s.Get("name").Text == "Atmospherics");
            Assert.All(subsystems, s => Assert.StartsWith("[0x", s.Get("ref").Text, StringComparison.Ordinal));
            Assert.True(In(w, () => Master.use_rolling_usage) == Dm.TRUE);

            Act(w, boss, overview, "toggle_fast_update");
            Assert.Equal(Dm.TRUE, In(w, () => Master.overview_fast_update));
            Act(w, boss, Window(boss, "ControllerOverview"), "toggle_fast_update");
            Assert.Equal(Dm.FALSE, In(w, () => Master.overview_fast_update));

            // the rolling length: a number of seconds, bounded
            Act(w, boss, Window(boss, "ControllerOverview"), "set_rolling_length", ("rolling_length", UiValue.Of("3")));
            Assert.Equal(30f, In(w, () => Master.rolling_usage_length));
            Act(w, boss, Window(boss, "ControllerOverview"), "set_rolling_length", ("rolling_length", UiValue.Of("99999999")));
            Assert.Equal(3000f, In(w, () => Master.rolling_usage_length));
            Act(w, boss, Window(boss, "ControllerOverview"), "set_rolling_length", ("rolling_length", UiValue.Of("-4")));
            Act(w, boss, Window(boss, "ControllerOverview"), "set_rolling_length", ("rolling_length", UiValue.Of("nonsense")));
            Assert.Equal(3000f, In(w, () => Master.rolling_usage_length));

            // View Variables of a subsystem, and of something that is no subsystem of the Master
            string air = subsystems.First(s => s.Get("name").Text == "Atmospherics").Get("ref").Text;
            Act(w, boss, Window(boss, "ControllerOverview"), "view_variables", ("ref", UiValue.Of(air)));
            Assert.NotNull(Window(boss, "ViewVariables"));
            var chat = Listen(boss);
            string bossRef = In(w, () => Dm.str(REF(w.MobOf(boss))));
            Act(w, boss, Window(boss, "ControllerOverview"), "view_variables", ("ref", UiValue.Of(bossRef)));
            Assert.True(Heard(chat, "Failed to locate subsystem"));

            // after a deadmin the window is closed to him and nothing it sends works, nor does a call of the act itself
            datum_tgui ui = OpenUi(w, boss, () => Master);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            boss.Session.UiAct(overview.Window, "toggle_fast_update", UiValue.ObjectOf());
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => Master, ui, "toggle_fast_update"));
            Assert.Equal(Dm.FALSE, In(w, () => Master.overview_fast_update));
        }
    }

    [Fact]
    public void The_dependency_graph_sends_every_subsystem_with_the_ones_that_depend_on_it()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "debug_mc_dependencies");
            UiWindowState graph = Window(boss, "MCDependencyDebug");
            Assert.NotNull(graph);
            IReadOnlyList<UiValue> subsystems = graph.Merged.Get("subsystems").Items;
            Assert.True(subsystems.Count > 20);
            Assert.All(subsystems, s => Assert.NotNull(s.Get("dependents")));
            Assert.Contains(subsystems, s => s.Get("dependents").Items.Count > 0);
        }
    }

    [Fact]
    public void The_behavior_tree_viewer_shows_the_tree_of_a_mob_with_an_ai_controller()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "view_behavior_tree");
            UiWindowState viewer = Window(boss, "BehaviorTreeViewer");
            Assert.NotNull(viewer);
            Assert.Empty(viewer.Merged.Get("nodes").Items);

            // picking waits for a click on the world: one on an atom that is no mob with a controller picks nothing and ends the pick
            mob_living_basic mouse = In(w, () => Waiting.NoSleep(Dm.new_async<mob_living_basic_mouse>(get_turf(w.MobOf(boss)))) as mob_living_basic);
            Assert.NotNull(mouse);
            Assert.NotNull(In(w, () => mouse.ai_controller));
            Act(w, boss, viewer, "pick_target");
            Assert.True(Window(boss, "BehaviorTreeViewer").Merged.Get("awaiting_pick").Truthy);
            Assert.True(In(w, () => GLOB.bt_viewer.awaiting_pick == Dm.TRUE));
            obj_item horn = In(w, () => Waiting.NoSleep(Dm.new_async<obj_item_bikehorn>(get_turf(w.MobOf(boss)))) as obj_item);
            ClickTarget onHorn = new(TargetKind.Entity, In(w, () => horn.dm_id), 0, 0, 0, 16, 16);
            ClickTarget onMouse = new(TargetKind.Entity, In(w, () => mouse.dm_id), 0, 0, 0, 16, 16);
            Assert.True(boss.Session.Click(onHorn, ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Null(In(w, () => GLOB.bt_viewer.viewing_controller));
            Assert.True(In(w, () => GLOB.bt_viewer.awaiting_pick == Dm.FALSE));

            // a click on the mob with a controller picks it and the pick ends
            Act(w, boss, Window(boss, "BehaviorTreeViewer"), "pick_target");
            Assert.True(boss.Session.Click(onMouse, ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Same(mouse, In(w, () => GLOB.bt_viewer.viewing_mob));
            Assert.True(In(w, () => GLOB.bt_viewer.awaiting_pick == Dm.FALSE));
            Assert.Null(In(w, () => GLOB.bt_viewer.awaiting_pick_user));
            UiValue data = Window(boss, "BehaviorTreeViewer").Merged;
            Assert.NotEmpty(data.Get("nodes").Items);
            Assert.NotEmpty(data.Get("roots").Items);
            Assert.NotEmpty(data.Get("blackboard").Items);
            Assert.False(string.IsNullOrEmpty(data.Get("controller_type").Text));
            Act(w, boss, Window(boss, "BehaviorTreeViewer"), "clear");
            Assert.Null(In(w, () => GLOB.bt_viewer.viewing_controller));

            // a pick that is open when the admin is deadminned picks nothing
            Act(w, boss, Window(boss, "BehaviorTreeViewer"), "pick_target");
            datum_tgui ui = OpenUi(w, boss, () => GLOB.bt_viewer);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            Assert.True(boss.Session.Click(onMouse, ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Null(In(w, () => GLOB.bt_viewer.viewing_controller));
            Assert.True(In(w, () => GLOB.bt_viewer.awaiting_pick == Dm.FALSE));

            // and its acts are refused, from the window and from a call of the act itself
            In(w, () => { GLOB.bt_viewer.set_target(mouse); return 0; });
            boss.Session.UiAct(Window(boss, "BehaviorTreeViewer")?.Window ?? 0, "clear", UiValue.ObjectOf());
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => GLOB.bt_viewer, ui, "clear"));
            Assert.False(DirectAct(w, boss, () => GLOB.bt_viewer, ui, "pick_target"));
            Assert.NotNull(In(w, () => GLOB.bt_viewer.viewing_controller));
            Assert.True(In(w, () => GLOB.bt_viewer.awaiting_pick == Dm.FALSE));
        }
    }

    [Fact]
    public void Reload_configuration_rereads_the_file_and_the_server_goes_on()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            int runtimes = Runtimes(w);
            Type flag = typeof(datum_config_entry_flag_allow_random_events);
            object original = In(w, () => config.Get(flag));
            In(w, () => { Waiting.NoSleep(config.Set(flag, Dm.truthy(original) ? Dm.FALSE : Dm.TRUE)); return 0; });
            Assert.NotEqual(Dm.truthy(original), In(w, () => Dm.truthy(config.Get(flag))));

            Verb(w, boss, "reload_configuration");
            Choose(w, boss, "No");
            Assert.NotEqual(Dm.truthy(original), In(w, () => Dm.truthy(config.Get(flag)))); // declined: the change stays
            Verb(w, boss, "reload_configuration");
            Choose(w, boss, "Yes");
            w.Run(2 * Second);
            Assert.Equal(Dm.truthy(original), In(w, () => Dm.truthy(config.Get(flag)))); // the file's value again
            Assert.True(In(w, () => Dm.truthy(config.loaded)));
            Assert.Equal(runtimes, Runtimes(w));
            w.Run(3 * Second);
            Assert.Equal(runtimes, Runtimes(w)); // the world still ticks without runtimes
            Assert.NotNull(In(w, () => w.MobOf(boss)));
        }
    }

    [Fact]
    public void Restart_controller_restarts_the_failsafe_and_says_it_cannot_restart_the_master()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            object master = In(w, () => Master);
            object failsafe = In(w, () => Failsafe);
            Verb(w, boss, "restart_controller Master");
            Assert.Same(master, In(w, () => Master));
            Assert.True(Heard(chat, "Master Controller cannot be restarted"));
            Assert.False(Heard(chat, "has restarted the Master"));
            Verb(w, boss, "restart_controller Failsafe");
            Assert.True(Heard(chat, "has restarted the Failsafe controller"));
            Assert.NotSame(failsafe, In(w, () => Failsafe));
            Assert.Same(master, In(w, () => Master));
            w.Run(Second);

            // Debug Controller offers the controllers that are no subsystems, and opens View Variables on the one picked
            Verb(w, boss, "debug_controller");
            UiWindowState list = Window(boss, "ListInputWindow");
            Assert.NotNull(list);
            Assert.Contains(list.Merged.Get("items").Items, i => i.Text == "Master");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Master"));
            Assert.NotNull(Window(boss, "ViewVariables"));
            Assert.True(Heard(chat, "is debugging the"));
        }
    }

    [Fact]
    public void Modify_goals_lists_the_goals_and_adds_one()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            Verb(w, boss, "modify_goals");
            string html = Page(Browse(boss, "Modify Goals"));
            Assert.Contains("Add New Goal", html);
            string add = Href(html, "add_station_goal=1");

            // an answer outside the list (the prompt takes only its entries) makes nothing
            int goals = In(w, () => (int)((DmList)SSstation.get_station_goals()).len);
            Assert.True(boss.Session.Topic(add));
            w.Run(Second);
            UiWindowState list = Window(boss, "ListInputWindow");
            Assert.NotNull(list);
            Assert.Contains(list.Merged.Get("items").Items, i => i.Text == "/datum/station_goal");
            Submit(w, boss, "ListInputWindow", UiValue.Of("/obj/item/bikehorn"));
            w.Run(Second);
            Assert.Equal(goals, In(w, () => (int)((DmList)SSstation.get_station_goals()).len));
            Assert.Null(Window(boss, "TextInputModal"));

            // a goal type of the list is added and the admins are told
            Assert.True(boss.Session.Topic(add));
            w.Run(Second);
            string type = Window(boss, "ListInputWindow").Merged.Get("items").Items.Select(i => i.Text).First(t => t != "/datum/station_goal");
            Submit(w, boss, "ListInputWindow", UiValue.Of(type));
            w.Run(Second);
            Assert.Equal(goals + 1, In(w, () => (int)((DmList)SSstation.get_station_goals()).len));
            Assert.True(Heard(chat, "station goal"));
        }
    }

    [Fact]
    public void The_diagnostics_verbs_report_into_the_admin_s_chat_and_windows()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            int runtimes = Runtimes(w);
            var chat = Listen(boss);
            Verb(w, boss, "pump_random_event");
            Assert.True(Heard(chat, "pumped a random event"));
            Verb(w, boss, "cmd_debug_make_powernets");
            Assert.True(Heard(chat, "has remade the powernets"));
            Verb(w, boss, "fix_next_move");
            Assert.True(Heard(chat, "had the largest move delay"));
            Assert.True(Heard(chat, "world.time = "));
            Verb(w, boss, "radio_report");
            Assert.Contains("Radio Report", Page(Browse(boss, "Radio Logs")));
            Verb(w, boss, "del_log");
            Assert.Contains("have gone through qdel", Page(Browse(boss, "Del Log")));
            Verb(w, boss, "init_log");
            Assert.NotNull(Browse(boss, "Initialize Log"));
            Verb(w, boss, "check_timer_sources");
            Assert.Contains("bucket_list", Page(Browse(boss, "Timer Sources")));
            Verb(w, boss, "power_debug");
            Verb(w, boss, "atmos_debug");
            Verb(w, boss, "show_powernets");
            Verb(w, boss, "show_powernets");
            Verb(w, boss, "debug_mob_lists");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Clients"));
            Assert.True(Heard(chat, "Boss"));

            // Debug HUDs opens View Variables on a HUD (a number outside the list says so)
            Verb(w, boss, "debug_huds 1");
            Assert.NotNull(Window(boss, "ViewVariables"));
            Verb(w, boss, "debug_huds 9999");
            Assert.True(Heard(chat, "There is no HUD number 9999"));

            // Clear Dynamic Turf Reservations asks first (only "YES" wipes), and the world goes on
            Verb(w, boss, "clear_turf_reservations");
            Choose(w, boss, "NO");
            Assert.False(Heard(chat, "cleared dynamic transit space"));
            Verb(w, boss, "clear_turf_reservations");
            Choose(w, boss, "YES");
            w.Run(Second);
            Assert.True(Heard(chat, "cleared dynamic transit space"));
            Assert.NotNull(w.MobOf(boss));
            Assert.True(runtimes == Runtimes(w), w.Err.ToString());
        }
    }

    [Fact]
    public void Spawn_ruin_places_a_small_ruin_on_a_space_level_and_jump_to_ruin_goes_back_to_it()
    {
        string maps = MultizDebugBreachTests.RepoMaps();
        if (maps == null)
            return; // the converted maps are not here (tools/convert-maps.sh)
        ServerConfig config = Config();
        config = new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Map = "multiz_debug", MapsFolder = maps, DevCommands = false,
            ConfigFile = config.ConfigFile, Lobby = false,
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5, TimeoutSteps = 400 }, config, strict: false);
        // the smallest space ruin of the game's templates, and a space level of its own to put it on (made before anyone joins: the clients
        // take the levels of the world as they join)
        (string name, int level) = In(w, () =>
        {
            var space = (DmList)SSmapping.themed_ruins[ZTRAIT_SPACE_RUINS];
            Assert.NotNull(space);
            string smallest = null;
            float area = float.MaxValue;
            foreach (object ruin in Dm.each(space))
            {
                var template = (datum_map_template_ruin)space[ruin];
                if (Dm.num(template.width) * Dm.num(template.height) < area && Dm.num(template.cost) <= 10)
                {
                    area = Dm.num(template.width) * Dm.num(template.height);
                    smallest = Dm.str(ruin);
                }
            }
            Waiting.NoSleep(SSmapping.add_new_zlevel("Ruin Test Level", Dm.list(Dm.kv(ZTRAIT_SPACE_RUINS, Dm.TRUE))));
            return (smallest, (int)Dm.world.maxz);
        });
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        var chat = Listen(boss);
        Assert.NotNull(name);
        int before = In(w, () => (int)GLOB.ruin_landmarks.len);
        mob me = w.MobOf(boss);
        int homeZ = In(w, () => (int)me.z);
        Assert.NotEqual(level, homeZ);

        Verb(w, boss, "enable_mapping_verbs");
        Verb(w, boss, "place_ruin");
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        Assert.Contains(list.Merged.Get("items").Items, i => i.Text.StartsWith("----", StringComparison.Ordinal));
        Assert.Contains(list.Merged.Get("items").Items, i => i.Text == name);
        Submit(w, boss, "ListInputWindow", UiValue.Of(name));
        w.Run(3 * Second);
        Assert.True(Heard(chat, "<span class='name'>" + name + "</span>"), Titles(w, boss) + " " + string.Join(" / ", chat.Select(t => t.Html))); // the ruin's name and description, as the verb tells them
        Assert.Equal(before + 1, In(w, () => (int)GLOB.ruin_landmarks.len));
        Assert.Equal(level, In(w, () => (int)me.z)); // the admin is put at the ruin
        Assert.False(Heard(chat, "Failed to place"));

        // a ruin that exists is offered again: jump to it or place another
        Verb(w, boss, "place_ruin");
        Submit(w, boss, "ListInputWindow", UiValue.Of(name));
        UiWindowState again = Window(boss, "AlertModal");
        Assert.NotNull(again);
        Act(w, boss, again, "choose", ("choice", UiValue.Of("Jump")));
        Assert.Equal(before + 1, In(w, () => (int)GLOB.ruin_landmarks.len));

        // Jump to Ruin from somewhere else
        In(w, () => { Waiting.NoSleep(me.forceMove(locate(5, 5, homeZ))); return 0; });
        Assert.Equal(homeZ, In(w, () => (int)me.z));
        chat.Clear();
        Verb(w, boss, "jump_to_ruin");
        UiWindowState jump = Window(boss, "ListInputWindow");
        Assert.NotNull(jump);
        Assert.Contains(jump.Merged.Get("items").Items, i => i.Text == name); // the placed ruins of the round, this one among them
        Submit(w, boss, "ListInputWindow", UiValue.Of(name));
        Assert.Equal(level, In(w, () => (int)me.z));

        // Clear Dynamic Turf Reservations on a map world: the reservation levels (the shuttles' transit space) are handed back and the world goes on
        int runtimes = Runtimes(w);
        // the reservations held before the wipe; the world may make new ones while it runs on (a shuttle's transit space)
        var heldBefore = In(w, () =>
        {
            var used = (DmList)SSmapping.used_turfs;
            var held = new HashSet<object>(ReferenceEqualityComparer.Instance);
            for (int i = 1; i <= used.len; i++)
                held.Add(used[used[(float)i]]);
            return held;
        });
        Verb(w, boss, "clear_turf_reservations");
        Choose(w, boss, "YES");
        w.Run(10 * Second);
        Assert.True(Heard(chat, "Clearing dynamic reservation space."), Titles(w, boss));
        Assert.Equal(Dm.FALSE, In(w, () => SSmapping.clearing_reserved_turfs));
        Assert.Equal(0, In(w, () =>
        {
            var used = (DmList)SSmapping.used_turfs;
            int stillHeld = 0;
            for (int i = 1; i <= used.len; i++)
                if (heldBefore.Contains(used[used[(float)i]]))
                    stillHeld++;
            return stillHeld;
        })); // every reservation held before the wipe was handed back
        Assert.Equal(runtimes, Runtimes(w));
        Assert.True(Heard(chat, "<span class='name'>" + name + "</span>")); // Jump to Ruin tells the ruin's name too
    }

    [Fact]
    public void The_verbs_of_systems_this_game_does_not_have_say_so()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            float fps = In(w, () => Dm.world.fps);
            foreach (string verb in new[]
            {
                "set_server_fps", "debug_plane_masters", "display_overlay_log", "toggle_cdn", "run_empty_query",
                "toggle_medal_disable", "reestablish_tts_connection", "allow_browser_inspect", "start_line_profiling", "stop_line_profiling", "show_line_profiling",
                "export_save_to_dev_preference", "unload_ctf",
            })
                Verb(w, boss, verb);
            Assert.True(Heard(chat, "fixed 20 frames-per-second"));
            Assert.True(Heard(chat, "Plane masters are"));
            Assert.True(Heard(chat, "keeps no statistics"));
            Assert.True(Heard(chat, "CDN asset transport"));
            Assert.True(Heard(chat, "no medal hub"));
            Assert.True(Heard(chat, "CTF cannot be unloaded"));
            Assert.Equal(fps, In(w, () => Dm.world.fps));
            // the verbs tg does not offer without its debugging build and the profiler DLL are not on the admin's panel
            foreach (string verb in new[] { "check_missing_sprites", "start_tracy", "queue_tracy" })
                Assert.Null(In(w, () => ((datum_controller_subsystem_admin_verbs)SSadmin_verbs).admin_verbs_by_type[DmTypes.FromPath("/datum/admin_verb/" + verb)]));
        }
    }
}
