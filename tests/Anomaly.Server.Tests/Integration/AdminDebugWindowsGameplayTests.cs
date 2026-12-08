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
/// The debug windows of the admins (the event logger, the light windows of the light debug mode, the colour blindness test, Filterrific, the
/// chemical reaction tester, the path debugger's action and the atmos panel's tile display) as admins use them on a real server: the console's
/// admin-verb command, the windows' acts, clicks on the world and what they leave in the world.
/// </summary>
public sealed class AdminDebugWindowsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-admindebugwin-" + Guid.NewGuid().ToString("N"));

    public AdminDebugWindowsGameplayTests()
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

            Name = Varedit
            Include = VAREDIT
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDbg = Debugger\nVed = Varedit\n");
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

    private static List<UiWindowState> Windows(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.Where(v => v.Interface != "EscapeMenu").ToList();

    private static string Titles(RealHeadlessWorld w, RealHeadlessWorld.Player p) => string.Join(" | ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface + ":" + v.Title))
        + "\n" + w.Err;

    // the tgui the player has open on a datum, and its ui_act called on the server directly: a window that closed itself at a deadmin does not
    // prove the act's own rights check, a call with the deadminned user's ui does
    private static datum_tgui OpenUi(RealHeadlessWorld w, RealHeadlessWorld.Player p, Func<datum> src) => In(w, () => SStgui.get_open_ui(w.MobOf(p), src()) as datum_tgui);

    private static bool DirectAct(RealHeadlessWorld w, RealHeadlessWorld.Player p, Func<datum> src, datum_tgui ui, string action, DmList @params = null)
        => In(w, () => Dm.truthy(Waiting.NoSleep(Interactive(ui, w.MobOf(p), src()).ui_act(action, @params ?? Dm.list(), ui, null))));

    // an act call that comes before the window closed: the base ui_act bails out of a UI that is not interactive
    private static datum Interactive(datum_tgui ui, mob user, datum src)
    {
        ui.user = user; // a closed window has dropped its user
        ui.status = UI_INTERACTIVE;
        return src;
    }

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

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

    private static client Client(RealHeadlessWorld w, string ckey) => In(w, () => GLOB.directory[ckey] as client);

    private static int ImageCount(RealHeadlessWorld w, string ckey) => In(w, () => (int)Dm.length(Client(w, ckey).images));

    private static turf Floor(RealHeadlessWorld w, RealHeadlessWorld.Player p, int dx, int dy) => In(w, () =>
    {
        mob me = w.MobOf(p);
        for (int d = 0; d <= 6; d++)
        {
            foreach (int sign in new[] { 1, -1 })
            {
                var t = locate(me.x + (dx * sign) + (d * sign), me.y + dy, me.z) as turf;
                if (t is turf_open && !Dm.truthy(t.density))
                    return t;
            }
        }
        return null;
    });

    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start()
    {
        var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        Verb(w, boss, "enable_mapping_verbs"); // tg hides the mapping and debug verbs until an admin shows them
        return (w, boss, pleb);
    }

    // a bike horn that is a light, standing near the admin
    private static obj_item_bikehorn Lamp(RealHeadlessWorld w, RealHeadlessWorld.Player boss, int dx, int dy, float range = 3)
    {
        turf t = Floor(w, boss, dx, dy);
        obj_item_bikehorn lamp = In(w, () =>
        {
            var h = Dm.@new<obj_item_bikehorn>(t);
            Waiting.NoSleep(h.set_light(l_range: range, l_power: 1, l_color: "#ffffff", l_on: Dm.TRUE));
            return h;
        });
        w.Run(Second);
        return lamp;
    }

    private static string TemplateId(RealHeadlessWorld w, string endsWith) => In(w, () => Dm.each(GLOB.light_types).Select(k => Dm.str(k)).First(k => k.EndsWith(endsWith, StringComparison.Ordinal)));

    // ---------------------------------------------------------------------------------------------------------------------------------
    // rights

    [Fact]
    public void Each_verb_is_refused_to_a_rank_without_its_right()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Join("Mod");
            w.Run(Second);
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            {
                foreach (string verb in new[] { "open_event_logger", "debug_color_test", "test_pathfinding", "modify_lights" })
                    p.Session.DevCommand("admin-verb " + verb);
                w.Run(Second);
                Assert.False(Prompted(p));
                Assert.Empty(Windows(p));
            }
            Assert.Equal(0, In(w, () => Dm.each(w.MobOf(pleb).actions).OfType<datum_action_innate_path_debug_jps>().Count()));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.light_debug_enabled));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the event logger

    [Fact]
    public void The_event_logger_records_the_events_of_a_picked_thing_and_shows_them_in_the_world()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            mob_living_basic mouse = In(w, () => Waiting.NoSleep(Dm.new_async<mob_living_basic_mouse>(get_turf(w.MobOf(boss)))) as mob_living_basic);
            Assert.NotNull(In(w, () => mouse.ai_controller));
            turf elsewhere = Floor(w, boss, 4, 2);

            Verb(w, boss, "open_event_logger");
            UiWindowState logger = Window(boss, "EventLogger");
            Assert.True(logger != null, Titles(w, boss));
            Assert.False(logger.Merged.Get("running").Truthy);

            // an event of a thing that is not tracked, or while the logger is off, is not kept
            In(w, () => { EVLOG_TEXT(mouse, EVLOG_CATEGORY_AI_BEHAVIORS, "off"); return 0; });
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.event_logger.tracks)));

            // pick the mouse by a click on it: its flag, and its controller's, come on
            Act(w, boss, logger, "start_pick_target");
            Assert.True(Window(boss, "EventLogger").Merged.Get("awaiting_pick").Truthy);
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => mouse.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(mouse.datum_flags, DF_EVLOGGING))));
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(((datum)mouse.ai_controller).datum_flags, DF_EVLOGGING))));
            Assert.False(Window(boss, "EventLogger").Merged.Get("awaiting_pick").Truthy);

            // nothing is recorded until the logger runs
            In(w, () => { EVLOG_TEXT(mouse, EVLOG_CATEGORY_AI_BEHAVIORS, "off"); return 0; });
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.event_logger.tracks)));
            Act(w, boss, Window(boss, "EventLogger"), "toggle_running");
            Assert.True(Window(boss, "EventLogger").Merged.Get("running").Truthy);

            // the events: a text one of the controller (its track is the pawn's, with a snapshot of its tree and blackboard), a place and a line
            In(w, () =>
            {
                EVLOG_TEXT((datum)mouse.ai_controller, EVLOG_CATEGORY_AI_BEHAVIORS, "from the controller");
                EVLOG_LOCATION(mouse, EVLOG_CATEGORY_AI_TARGETING, "a place", elsewhere);
                EVLOG_LINES(mouse, EVLOG_CATEGORY_AI_TARGETING, "a line", get_turf(mouse), elsewhere);
                EVLOG_MAPTEXT(mouse, EVLOG_CATEGORY_AI_TARGETING, "a label", elsewhere, "Target: nobody");
                EVLOG_PATH(mouse, EVLOG_CATEGORY_JPS, "a path", Dm.list(get_turf(mouse), elsewhere));
                return 0;
            });
            // only the selected track's events (and the newest few of the others) carry their snapshots
            Act(w, boss, Window(boss, "EventLogger"), "select_track", ("ref", UiValue.Of(In(w, () => Dm.str(REF(mouse))))));
            w.Run(Second);
            UiValue data = Window(boss, "EventLogger").Merged;
            UiValue track = Assert.Single(data.Get("tracks").Items);
            Assert.Contains("mouse", track.Get("name").Text, StringComparison.OrdinalIgnoreCase);
            IReadOnlyList<UiValue> events = track.Get("events").Items;
            Assert.True(events.Count >= 5, events.Count.ToString());
            UiValue first = events.First(e => e.Get("info").Text == "from the controller");
            Assert.Equal("text", first.Get("log_type").Text);
            Assert.Contains(first.Get("track_info").Items, i => i.Get("category").Text == "Blackboard");
            Assert.Contains(first.Get("track_info").Items, i => i.Get("title").Text == "Full Tree State");
            // (the mouse's own AI and movement log too while it runs: there may be more categories than the three of the test)
            Assert.All(new[] { EVLOG_CATEGORY_AI_BEHAVIORS, EVLOG_CATEGORY_AI_TARGETING, EVLOG_CATEGORY_JPS }, name => Assert.Contains(data.Get("categories").Items, c => c.Get("name").Text == name));
            int categoryCount = data.Get("categories").Items.Count;
            Assert.All(data.Get("categories").Items, c => Assert.True(c.Get("enabled").Truthy));

            // a category is switched; a name the logger does not know does nothing
            Act(w, boss, Window(boss, "EventLogger"), "toggle_category", ("name", UiValue.Of(EVLOG_CATEGORY_JPS)));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.event_logger.categories[EVLOG_CATEGORY_JPS]));
            Act(w, boss, Window(boss, "EventLogger"), "toggle_category", ("name", UiValue.Of("nothing")));
            Assert.Equal(categoryCount, In(w, () => (int)Dm.length(GLOB.event_logger.categories)));

            // the events a window selects are drawn on the admin's own client: images on the tiles
            string trackRef = track.Get("ref").Text;
            double locationId = events.First(e => e.Get("log_type").Text == "location").Get("id").Number;
            int before = ImageCount(w, "boss");
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(new[] { UiValue.Of(locationId) })));
            Assert.Equal(before + 1, ImageCount(w, "boss"));
            double pathId = events.First(e => e.Get("log_type").Text == "path").Get("id").Number;
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(new[] { UiValue.Of(pathId) })));
            Assert.True(ImageCount(w, "boss") >= before + 3, "a path is a start, an arrow and an end");
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(new UiValue[0])));
            Assert.Equal(before, ImageCount(w, "boss"));

            // ids that are not events, or not ids, draw nothing and break nothing
            int runtimes = Runtimes(w);
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(new[] { UiValue.Of(99999), UiValue.Of("x"), UiValue.ObjectOf(("a", UiValue.Of(1))) })));
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.Of("not a list")));
            Assert.Equal(before, ImageCount(w, "boss"));
            Assert.Equal(runtimes, Runtimes(w));

            // a selection is at most 100 events
            In(w, () => { for (int i = 0; i < 150; i++) EVLOG_LOCATION(mouse, EVLOG_CATEGORY_AI_TARGETING, "many", elsewhere); return 0; });
            w.Run(Second);
            IReadOnlyList<UiValue> all = Window(boss, "EventLogger").Merged.Get("tracks").Items[0].Get("events").Items;
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(all.Select(e => UiValue.Of(e.Get("id").Number)))));
            Assert.InRange(ImageCount(w, "boss") - before, 1, 100);
            Act(w, boss, Window(boss, "EventLogger"), "select_events", ("ids", UiValue.ListOf(new UiValue[0])));

            // the jump goes to the place of the event
            Act(w, boss, Window(boss, "EventLogger"), "teleport_to_event", ("id", UiValue.Of(locationId)));
            Assert.Same(elsewhere, In(w, () => get_turf(w.MobOf(boss))));
            Act(w, boss, Window(boss, "EventLogger"), "teleport_to_event", ("id", UiValue.Of(first.Get("id").Number))); // a text event has no place
            Assert.Same(elsewhere, In(w, () => get_turf(w.MobOf(boss))));

            // a track the logger does not have is not removed or stopped, and a forged ref picks nothing
            Act(w, boss, Window(boss, "EventLogger"), "select_track", ("ref", UiValue.Of("[0x1000000]")));
            Assert.Null(In(w, () => GLOB.event_logger.selected_ref));
            Act(w, boss, Window(boss, "EventLogger"), "select_track", ("ref", UiValue.Of(trackRef)));
            Assert.Equal(trackRef, In(w, () => (string)GLOB.event_logger.selected_ref));
            Act(w, boss, Window(boss, "EventLogger"), "disable_evlogging", ("ref", UiValue.Of("[0x1000000]")));
            Assert.False(Prompted(boss));
            Act(w, boss, Window(boss, "EventLogger"), "remove_track", ("ref", UiValue.Of("[0x1000000]")));
            Assert.Equal(1, In(w, () => (int)Dm.length(GLOB.event_logger.tracks)));

            // stop tracking asks first; the thing stops logging
            Act(w, boss, Window(boss, "EventLogger"), "disable_evlogging", ("ref", UiValue.Of(trackRef)));
            Choose(w, boss, "Stop Tracking");
            Assert.False(In(w, () => Dm.truthy(Dm.bitand(mouse.datum_flags, DF_EVLOGGING))));
            Assert.False(In(w, () => Dm.truthy(Dm.bitand(((datum)mouse.ai_controller).datum_flags, DF_EVLOGGING))));
            int count = In(w, () => (int)Dm.length(GLOB.event_logger.events_by_id));
            In(w, () => { EVLOG_TEXT(mouse, EVLOG_CATEGORY_AI_BEHAVIORS, "after"); return 0; });
            Assert.Equal(count, In(w, () => (int)Dm.length(GLOB.event_logger.events_by_id)));

            // removing a track takes its events
            Act(w, boss, Window(boss, "EventLogger"), "remove_track", ("ref", UiValue.Of(trackRef)));
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.event_logger.tracks)));
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.event_logger.events_by_id)));

            // clearing resets the logger
            Act(w, boss, Window(boss, "EventLogger"), "clear");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.event_logger.running));
            Assert.Equal(0, In(w, () => (int)Dm.length(GLOB.event_logger.categories)));
        }
    }

    private static int UiValueCount(UiValue v) => 1 + v.Items.Sum(UiValueCount) + v.Fields.Sum(f => UiValueCount(f.Value));

    [Fact]
    public void The_event_logger_window_of_an_ai_mob_with_many_events_stays_under_the_wire_cap_and_keeps_the_selected_track()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            mob_living_basic mouse = In(w, () => Waiting.NoSleep(Dm.new_async<mob_living_basic_mouse>(get_turf(w.MobOf(boss)))) as mob_living_basic);
            Assert.NotNull(In(w, () => mouse.ai_controller));
            turf elsewhere = Floor(w, boss, 4, 2);
            Verb(w, boss, "open_event_logger");
            string trackRef = In(w, () => Dm.str(REF(mouse)));
            In(w, () => { mouse.enable_evlogging(); GLOB.event_logger.start(); return 0; });

            // the controller's events carry a snapshot of its tree and blackboard, a path's carry its coordinates: far more than the cap in sum
            In(w, () =>
            {
                for (int i = 0; i < 1500; i++)
                {
                    EVLOG_TEXT((datum)mouse.ai_controller, EVLOG_CATEGORY_AI_BEHAVIORS, "event " + i);
                    if (i % 10 == 0)
                        EVLOG_PATH(mouse, EVLOG_CATEGORY_JPS, "path " + i, Dm.list(Enumerable.Repeat((object)elsewhere, 60).ToArray()));
                }
                return 0;
            });
            Act(w, boss, Window(boss, "EventLogger"), "select_track", ("ref", UiValue.Of(trackRef)));
            w.Run(Second);

            Assert.True(Runtimes(w) == 0, w.Err.ToString());
            UiValue data = Window(boss, "EventLogger").Merged;
            Assert.True(UiValueCount(data) < Limits.MaxUiValues, UiValueCount(data).ToString());
            UiValue track = Assert.Single(data.Get("tracks").Items);
            IReadOnlyList<UiValue> events = track.Get("events").Items;
            Assert.True(events.Count > 20, events.Count.ToString());
            // the newest events of the selected track are there, with their snapshots
            UiValue newest = events.Last(e => e.Get("info").Text.StartsWith("event ", StringComparison.Ordinal));
            Assert.Equal("event 1499", newest.Get("info").Text);
            Assert.Contains(newest.Get("track_info").Items, i => i.Get("category").Text == "Blackboard" || i.Get("category").Text == "Execution Context");
        }
    }

    [Fact]
    public void The_event_logger_stops_at_its_record_cap_and_its_window_is_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            mob_living_basic mouse = In(w, () => Waiting.NoSleep(Dm.new_async<mob_living_basic_mouse>(get_turf(w.MobOf(boss)))) as mob_living_basic);
            In(w, () => { mouse.enable_evlogging(); GLOB.event_logger.start(); return 0; });

            // the recording stops at its cap: a flood of events does not grow the logger without a bound
            In(w, () => { for (int i = 0; i < 20500; i++) EVLOG_TEXT(mouse, EVLOG_CATEGORY_AI_BEHAVIORS, "x"); return 0; });
            Assert.True(In(w, () => (int)Dm.length(GLOB.event_logger.events_by_id)) <= 20000);

            Verb(w, boss, "open_event_logger");
            UiWindowState logger = Window(boss, "EventLogger");
            Assert.NotNull(logger);
            // the window is sent at most 1500 events
            Assert.True(logger.Merged.Get("tracks").Items[0].Get("events").Items.Count <= 1500);

            datum_tgui ui = OpenUi(w, boss, () => GLOB.event_logger);
            Assert.NotNull(ui);
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.event_logger.running));
            Verb(w, boss, "deadmin");
            Assert.Null(In(w, () => Client(w, "boss").holder));
            boss.Session.UiAct(logger.Window, "toggle_running", UiValue.ObjectOf());
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => GLOB.event_logger, ui, "toggle_running"));
            Assert.False(DirectAct(w, boss, () => GLOB.event_logger, ui, "clear"));
            Assert.False(DirectAct(w, boss, () => GLOB.event_logger, ui, "start_pick_target"));
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.event_logger.running));
            Assert.Null(In(w, () => GLOB.event_logger.awaiting_pick_user));
            Assert.True(In(w, () => Dm.length(GLOB.event_logger.events_by_id)) > 0);
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the light debug mode

    [Fact]
    public void The_spawn_light_window_makes_a_light_of_a_template_and_is_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "modify_lights");
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.light_debug_enabled));

            // the admin has the action, and a client that connects later gets it too
            var action = In(w, () => Dm.each(w.MobOf(boss).actions).OfType<datum_action_spawn_light>().FirstOrDefault());
            Assert.NotNull(action);
            RealHeadlessWorld.Player late = w.Join("Mod");
            w.Run(Second);
            // (tg's connect hook grants it to every client that connects; the window itself is held to the debug right)
            Assert.NotNull(In(w, () => Dm.each(w.MobOf(late).actions).OfType<datum_action_spawn_light>().FirstOrDefault()));

            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(action.Trigger(w.MobOf(boss))); return 0; });
            w.Run(Second);
            UiWindowState window = Window(boss, "LightSpawn");
            Assert.True(window != null, Titles(w, boss));
            UiValue templates = window.Merged.Get("templates");
            Assert.True(templates.Fields.Count > 10);
            Assert.NotEmpty(window.Merged.Get("category_ids").Fields);
            Assert.False(string.IsNullOrEmpty(window.Merged.Get("default_id").Text));
            string id = TemplateId(w, "standard_bulb");
            UiValue info = templates.Get(id);
            Assert.Equal("Light Bulb", info.Get("light_info").Get("name").Text);
            Assert.False(string.IsNullOrEmpty(info.Get("icon").Text));

            int Bulbs() => In(w, () => Dm.each<obj_machinery_light_small>(Dm.world).Count(l => l.GetType() == typeof(obj_machinery_light_small)));
            int before = Bulbs();
            // a light of the template appears on the admin's tile, with the template's numbers, facing the chosen way, frozen
            Act(w, boss, window, "spawn_template", ("id", UiValue.Of(id)), ("dir", UiValue.Of(4)));
            w.Run(Second);
            Assert.Equal(before + 1, Bulbs());
            obj_machinery_light_small made = In(w, () => Dm.each<obj_machinery_light_small>(Dm.world).Last(l => l.GetType() == typeof(obj_machinery_light_small)));
            Assert.Same(In(w, () => get_turf(w.MobOf(boss))), In(w, () => get_turf(made)));
            Assert.Equal(4f, In(w, () => Dm.num(made.dir)));
            Assert.Equal(In(w, () => Dm.initial(typeof(obj_machinery_light_small), (obj_machinery_light p) => p.brightness)), In(w, () => made.light_range));
            Assert.Equal(Dm.TRUE, In(w, () => made.light_on));
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(made.light_flags, LIGHT_FROZEN))));

            // a direction that is no direction goes south; an id that is no template makes nothing; a type of the client's own makes nothing
            Act(w, boss, window, "spawn_template", ("id", UiValue.Of(id)), ("dir", UiValue.Of(1234)));
            Assert.Equal(2f, In(w, () => Dm.num(Dm.each<obj_machinery_light_small>(Dm.world).Last(l => l.GetType() == typeof(obj_machinery_light_small)).dir)));
            int made2 = Bulbs();
            int runtimes = Runtimes(w);
            Act(w, boss, window, "spawn_template", ("id", UiValue.Of("/obj/item/bikehorn")), ("dir", UiValue.Of(2)));
            Act(w, boss, window, "spawn_template", ("dir", UiValue.Of(2)));
            Act(w, boss, window, "spawn_template", ("id", UiValue.ListOf(new[] { UiValue.Of(1) })));
            Assert.Equal(made2, Bulbs());
            Assert.Equal(runtimes, Runtimes(w));

            // after a deadmin the window does nothing, nor does a call of the act itself
            datum_tgui ui = OpenUi(w, boss, () => action);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            boss.Session.UiAct(window.Window, "spawn_template", UiValue.ObjectOf(("id", UiValue.Of(id)), ("dir", UiValue.Of(2))));
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => action, ui, "spawn_template", Dm.list(Dm.kv("id", id), Dm.kv("dir", 2))));
            Assert.Equal(made2, Bulbs());

            // and the action goes with the mode
            Verb(w, late, "modify_lights");
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.light_debug_enabled)); // the moderator is no debugger: nothing changed
        }
    }

    [Fact]
    public void The_light_controller_edits_a_debugged_light_within_its_bounds_and_is_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            obj_item_bikehorn lamp = Lamp(w, boss, 3, 0);
            Verb(w, boss, "modify_lights");
            Assert.True(In(w, () => HAS_TRAIT(lamp, TRAIT_LIGHTING_DEBUGGED)));

            // the three buttons hang in the light's vis_contents; the edit one opens the window (its View Variables entry opens it too)
            Assert.Equal(1, In(w, () => Dm.each(lamp.vis_contents).OfType<atom_movable_screen_light_button_toggle>().Count()));
            Assert.Equal(1, In(w, () => Dm.each(lamp.vis_contents).OfType<atom_movable_screen_light_button_move>().Count()));
            var edit = In(w, () => Dm.each(lamp.vis_contents).OfType<atom_movable_screen_light_button_edit>().Single());
            Assert.True(In(w, () => Dm.each_cast<DmList>((DmList)lamp.vv_get_dropdown()).Any(option => Dm.str(option[1]) == "edit_light_controller")));
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(lamp.vv_do_topic(Dm.list(Dm.kv("edit_light_controller", "1")))); return 0; });
            w.Run(Second);
            UiWindowState window = Window(boss, "LightController");
            Assert.True(window != null, Titles(w, boss));
            Assert.Equal(3, window.Merged.Get("light_info").Get("range").Number);
            Assert.True(window.Merged.Get("on").Truthy);
            Assert.True(window.Merged.Get("templates").Fields.Count > 10);

            // the numbers: each is set, a number out of bounds is held to them, and a text that is no number does nothing
            Act(w, boss, window, "set_range", ("value", UiValue.Of(5)));
            Assert.Equal(5f, In(w, () => lamp.light_range));
            Act(w, boss, window, "set_range", ("value", UiValue.Of(9999)));
            Assert.Equal(20f, In(w, () => lamp.light_range));
            Act(w, boss, window, "set_range", ("value", UiValue.Of("lots")));
            Assert.Equal(20f, In(w, () => lamp.light_range));
            Act(w, boss, window, "set_power", ("value", UiValue.Of(2.5)));
            Assert.Equal(2.5f, In(w, () => lamp.light_power));
            Act(w, boss, window, "set_power", ("value", UiValue.Of(-9999)));
            Assert.Equal(-10f, In(w, () => lamp.light_power));
            Act(w, boss, window, "set_angle", ("value", UiValue.Of(90)));
            Assert.Equal(90f, In(w, () => lamp.light_angle));
            Act(w, boss, window, "set_angle", ("value", UiValue.Of(9000)));
            Assert.Equal(360f, In(w, () => lamp.light_angle));
            Act(w, boss, window, "set_dir", ("value", UiValue.Of(4)));
            Assert.Equal(4f, In(w, () => Dm.num(lamp.dir)));
            Act(w, boss, window, "set_dir", ("value", UiValue.Of(3)));
            Assert.Equal(4f, In(w, () => Dm.num(lamp.dir)));

            // the switch, and the flag that keeps the light frozen after each act
            Act(w, boss, window, "set_on", ("value", UiValue.Of(false)));
            Assert.Equal(Dm.FALSE, In(w, () => lamp.light_on));
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(lamp.light_flags, LIGHT_FROZEN))));
            Act(w, boss, window, "set_on", ("value", UiValue.Of(true)));
            Assert.Equal(Dm.TRUE, In(w, () => lamp.light_on));

            // the toggle button flips it (a click of the button as the server gets it) and the move button drags it to a tile
            var toggle = In(w, () => Dm.each(lamp.vis_contents).OfType<atom_movable_screen_light_button_toggle>().Single());
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(toggle.Click()); return 0; });
            w.Run(Second);
            Assert.Equal(Dm.FALSE, In(w, () => lamp.light_on));
            Assert.Equal("light_disable", In(w, () => toggle.icon_state));
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(toggle.Click()); return 0; });
            w.Run(Second);
            Assert.Equal(Dm.TRUE, In(w, () => lamp.light_on));
            turf elsewhere = Floor(w, boss, 5, 2);
            var move = In(w, () => Dm.each(lamp.vis_contents).OfType<atom_movable_screen_light_button_move>().Single());
            In(w, () => { Waiting.NoSleep(move.mouse_drop_dragged(elsewhere, w.MobOf(boss))); return 0; });
            Assert.Same(elsewhere, In(w, () => get_turf(lamp)));

            // isolating the light switches its neighbours off for a while and then back, without runtime errors
            int runtimes = Runtimes(w);
            Act(w, boss, window, "isolate");
            w.Run(10 * Second);
            Assert.Equal(runtimes, Runtimes(w));
            Assert.Equal(Dm.TRUE, In(w, () => lamp.light_on));

            // an id that is no template changes nothing; a template turns the light into one of its kind and the buttons follow
            Act(w, boss, window, "mirror_template", ("id", UiValue.Of("/obj/item/bikehorn")));
            Act(w, boss, window, "mirror_template", ("id", UiValue.ListOf(new[] { UiValue.Of(1) })));
            Assert.False(In(w, () => QDELETED(lamp)));
            string id = TemplateId(w, "standard_bulb");
            Act(w, boss, window, "mirror_template", ("id", UiValue.Of(id)));
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(lamp)));
            obj_machinery_light_small replaced = In(w, () => Dm.each<obj_machinery_light_small>(Dm.world).Last(l => l.GetType() == typeof(obj_machinery_light_small)));
            Assert.Same(elsewhere, In(w, () => get_turf(replaced)));
            // (a light made while the mode is on is debugged and has buttons of its own, so it holds the old ones besides)
            Assert.Contains(edit, In(w, () => Dm.each(replaced.vis_contents).OfType<atom_movable_screen_light_button_edit>().ToList()));
            Assert.Same(replaced, In(w, () => edit.loc));

            // after a deadmin nothing in the window works, from the window or from a call of the act itself
            datum_tgui ui = OpenUi(w, boss, () => edit);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            boss.Session.UiAct(window.Window, "set_on", UiValue.ObjectOf(("value", UiValue.Of(false))));
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => edit, ui, "set_on"));
            Assert.False(DirectAct(w, boss, () => edit, ui, "set_range", Dm.list(Dm.kv("value", 7))));
            Assert.Equal(Dm.TRUE, In(w, () => replaced.light_on));

            // and the buttons go when the mode ends
            RealHeadlessWorld.Player again = w.Join("Dbg");
            w.Run(Second);
            Verb(w, again, "enable_mapping_verbs");
            Verb(w, again, "modify_lights");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.light_debug_enabled));
            Assert.Equal(0, In(w, () => Dm.each(replaced.vis_contents).OfType<atom_movable_screen_light_button>().Count()));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the colour blindness test

    [Fact]
    public void The_colour_blind_tester_puts_a_matrix_on_the_game_plane_and_the_client_gets_it()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Assert.Empty(boss.Session.Replica.GamePlaneFilters);
            Verb(w, boss, "debug_color_test");
            UiWindowState window = Window(boss, "ColorBlindTester");
            Assert.True(window != null, Titles(w, boss));
            Assert.Equal(4, window.Merged.Get("details").Fields.Count);
            Assert.Equal("", window.Merged.Get("selected").Text);

            Act(w, boss, window, "set_matrix", ("name", UiValue.Of("Protanopia")));
            w.Run(Second);
            Assert.Equal("Protanopia", Window(boss, "ColorBlindTester").Merged.Get("selected").Text);
            FilterEntry filter = Assert.Single(boss.Session.Replica.GamePlaneFilters);
            Assert.Equal(FilterKind.Color, filter.Kind);
            Assert.NotNull(filter.ColorMatrix);
            Assert.Equal(20, filter.ColorMatrix.Length);
            Assert.NotNull(ViewBlur.ColorMatrix(boss.Session.Replica.GamePlaneFilters));

            // another kind replaces it; a name that is no kind does nothing
            Act(w, boss, Window(boss, "ColorBlindTester"), "set_matrix", ("name", UiValue.Of("Achromatopsia")));
            w.Run(Second);
            Assert.Single(boss.Session.Replica.GamePlaneFilters);
            Assert.Equal("Achromatopsia", Window(boss, "ColorBlindTester").Merged.Get("selected").Text);
            int runtimes = Runtimes(w);
            Act(w, boss, Window(boss, "ColorBlindTester"), "set_matrix", ("name", UiValue.Of("Nothing")));
            Act(w, boss, Window(boss, "ColorBlindTester"), "set_matrix", ("name", UiValue.ListOf(new[] { UiValue.Of(1) })));
            Assert.Equal("Achromatopsia", Window(boss, "ColorBlindTester").Merged.Get("selected").Text);
            Assert.Equal(runtimes, Runtimes(w));

            Act(w, boss, Window(boss, "ColorBlindTester"), "clear_matrix");
            w.Run(Second);
            Assert.Empty(boss.Session.Replica.GamePlaneFilters);

            // after a deadmin it does not work, from the window or from a call of the act itself
            Act(w, boss, Window(boss, "ColorBlindTester"), "set_matrix", ("name", UiValue.Of("Tritanopia")));
            datum_colorblind_tester tester = In(w, () => Client(w, "boss").holder.color_test);
            datum_tgui ui = OpenUi(w, boss, () => tester);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            Assert.False(DirectAct(w, boss, () => tester, ui, "clear_matrix"));
            Assert.Equal("Tritanopia", In(w, () => tester.selected_type));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Filterrific

    [Fact]
    public void Filterrific_adds_edits_and_removes_the_filters_of_an_atom_within_bounds_and_the_client_gets_them()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            obj_item_bikehorn horn = In(w, () => Dm.@new<obj_item_bikehorn>(Floor(w, boss, 2, 0)));
            w.Run(Second);
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(horn.vv_do_topic(Dm.list(Dm.kv("edit_filters", "1")))); return 0; });
            w.Run(Second);
            UiWindowState window = Window(boss, "Filterrific");
            Assert.True(window != null, Titles(w, boss));
            Assert.Contains("blur", window.Merged.Get("filter_info").Fields.Select(f => f.Key));
            Assert.Empty(window.Merged.Get("target_filter_data").Items);

            bool Replicated() => boss.Session.Replica.Entities.Where(e => e.Id == In(w, () => horn.dm_id))
                .Any(e => boss.Session.Replica.TryGetAppearance(e.State.Appearance, out AppearanceEntry a) && a.Filters != null && a.Filters.Any(f => f.Kind == FilterKind.Blur));

            // a filter by its type: it is on the atom and the client draws it
            Act(w, boss, window, "add_filter", ("name", UiValue.Of("test")), ("priority", UiValue.Of(5)), ("type", UiValue.Of("blur")));
            w.Run(Second);
            Assert.Equal(1, In(w, () => (int)Dm.length(horn.filter_data)));
            Assert.NotNull(In(w, () => horn.get_filter("test")));
            Assert.True(Replicated(), "the filter did not reach the client");
            UiValue shown = Assert.Single(Window(boss, "Filterrific").Merged.Get("target_filter_data").Items);
            Assert.Equal("test", shown.Get("name").Text);

            // the same name again is renamed by tg's loop
            Act(w, boss, Window(boss, "Filterrific"), "add_filter", ("name", UiValue.Of("test")), ("priority", UiValue.Of(7)), ("type", UiValue.Of("blur")));
            Assert.NotNull(In(w, () => horn.get_filter("test-dupe")));

            // a value of its type is set; a key that is not its type's, the icon file and a text too long are dropped; a number is a number
            Act(w, boss, Window(boss, "Filterrific"), "modify_filter_value", ("name", UiValue.Of("test")), ("new_data", UiValue.ObjectOf(("size", UiValue.Of(3)), ("evil", UiValue.Of(1)), ("icon", UiValue.Of("icons/obj/weapons/gun.dmi")))));
            Assert.Equal(3f, In(w, () => Dm.num(((DmList)horn.get_filter_data("test"))["size"])));
            Assert.Null(In(w, () => ((DmList)horn.get_filter_data("test"))["evil"]));
            Assert.Null(In(w, () => ((DmList)horn.get_filter_data("test"))["icon"]));
            int runtimes = Runtimes(w);
            Act(w, boss, Window(boss, "Filterrific"), "modify_filter_value", ("name", UiValue.Of("test")), ("new_data", UiValue.ObjectOf(("size", UiValue.Of(new string('x', 500))))));
            Act(w, boss, Window(boss, "Filterrific"), "modify_filter_value", ("name", UiValue.Of("test")), ("new_data", UiValue.Of("not a list")));
            Act(w, boss, Window(boss, "Filterrific"), "modify_filter_value", ("name", UiValue.Of("nothing")), ("new_data", UiValue.ObjectOf(("size", UiValue.Of(1)))));
            Act(w, boss, Window(boss, "Filterrific"), "transition_filter_value", ("name", UiValue.Of("test")), ("new_data", UiValue.ObjectOf(("size", UiValue.Of(4)))));
            Assert.Equal(4f, In(w, () => Dm.num(((DmList)horn.get_filter_data("test"))["size"])));
            Assert.Equal(runtimes, Runtimes(w));

            // the priority, the name and the removal
            Act(w, boss, Window(boss, "Filterrific"), "change_priority", ("name", UiValue.Of("test")), ("new_priority", UiValue.Of(1)));
            Assert.Equal(1f, In(w, () => Dm.num(((DmList)horn.get_filter_data("test"))["priority"])));
            Act(w, boss, Window(boss, "Filterrific"), "rename_filter", ("name", UiValue.Of("test")), ("new_name", UiValue.Of("renamed")));
            Assert.Null(In(w, () => horn.get_filter("test")));
            Assert.Equal(1f, In(w, () => Dm.num(((DmList)horn.get_filter_data("renamed"))["priority"]))); // the filter keeps its priority
            Act(w, boss, Window(boss, "Filterrific"), "rename_filter", ("name", UiValue.Of("renamed")), ("new_name", UiValue.Of("test-dupe"))); // a name that is taken
            Assert.NotNull(In(w, () => horn.get_filter("renamed")));
            Act(w, boss, Window(boss, "Filterrific"), "remove_filter", ("name", UiValue.Of("renamed")));
            Act(w, boss, Window(boss, "Filterrific"), "remove_filter", ("name", UiValue.Of("test-dupe")));
            Assert.Equal(0, In(w, () => (int)Dm.length(horn.filter_data)));
            w.Run(Second);
            Assert.False(Replicated());

            // a type that is no filter adds nothing, and an atom takes at most 24 filters
            Act(w, boss, Window(boss, "Filterrific"), "add_filter", ("name", UiValue.Of("x")), ("priority", UiValue.Of(1)), ("type", UiValue.Of("nothing")));
            Act(w, boss, Window(boss, "Filterrific"), "add_filter", ("name", UiValue.Of("x")), ("priority", UiValue.Of(1)), ("type", UiValue.ObjectOf(("a", UiValue.Of(1)))));
            Act(w, boss, Window(boss, "Filterrific"), "add_filter", ("name", UiValue.Of(new string('n', 500))), ("priority", UiValue.Of(1)), ("type", UiValue.Of("blur")));
            Assert.Equal(0, In(w, () => (int)Dm.length(horn.filter_data)));
            for (int i = 0; i < 30; i++)
                Assert.True(boss.Session.UiAct(Window(boss, "Filterrific").Window, "add_filter", UiValue.ObjectOf(("name", UiValue.Of("f" + i)), ("priority", UiValue.Of(i)), ("type", UiValue.Of("blur")))));
            w.Run(Second);
            Assert.Equal(24, In(w, () => (int)Dm.length(horn.filter_data)));
        }
    }

    [Fact]
    public void Filterrific_mass_edit_needs_the_fun_right_and_its_acts_are_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            RealHeadlessWorld.Player ved = w.Join("Ved");
            w.Run(Second);
            obj_item_bikehorn source = In(w, () => Dm.@new<obj_item_bikehorn>(Floor(w, boss, 2, 0)));
            obj_item_bikehorn other = In(w, () => Dm.@new<obj_item_bikehorn>(Floor(w, boss, 3, 1)));
            w.Run(Second);
            In(w, () => { Waiting.NoSleep(Dm.new_async<obj_item_bikehorn>(get_turf(w.MobOf(boss)))); return 0; });
            In(w, () => { source.add_filter("mine", 1, Dm.list(Dm.kv("type", "blur"), Dm.kv("size", 2))); return 0; });

            // a rank with the variable edit right opens the window, but its mass edit is refused
            In(w, () => { w.World.usr = w.MobOf(ved); Waiting.NoSleep(Client(w, "ved").open_filter_editor(source)); return 0; });
            w.Run(Second);
            var chat = Listen(ved);
            UiWindowState vedWindow = Window(ved, "Filterrific");
            Assert.True(vedWindow != null, Titles(w, ved));
            Assert.True(ved.Session.UiAct(vedWindow.Window, "mass_apply", UiValue.ObjectOf(("path", UiValue.Of("/obj/item/bikehorn")))));
            w.Run(Second);
            Assert.True(Heard(chat, "Stay in your lane"));
            Assert.Equal(0, In(w, () => (int)Dm.length(other.filter_data)));

            // the host's mass edit copies the filters to every atom of the path; a path that is no atom, or none, changes nothing
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(Client(w, "boss").open_filter_editor(source)); return 0; });
            w.Run(Second);
            UiWindowState window = Window(boss, "Filterrific");
            Assert.NotNull(window);
            int runtimes = Runtimes(w);
            Act(w, boss, window, "mass_apply", ("path", UiValue.Of("/datum/weakref")));
            Act(w, boss, window, "mass_apply", ("path", UiValue.Of("nothing")));
            Act(w, boss, window, "mass_apply", ("path", UiValue.ListOf(new[] { UiValue.Of(1) })));
            Assert.Equal(0, In(w, () => (int)Dm.length(other.filter_data)));
            Assert.Equal(runtimes, Runtimes(w));
            Act(w, boss, window, "mass_apply", ("path", UiValue.Of("/obj/item/bikehorn")));
            Assert.Equal(1, In(w, () => (int)Dm.length(other.filter_data)));
            Assert.NotNull(In(w, () => other.get_filter("mine")));
            // each atom has its own copy of the list
            In(w, () => { other.modify_filter("mine", Dm.list(Dm.kv("size", 9))); return 0; });
            Assert.Equal(2f, In(w, () => Dm.num(((DmList)source.get_filter_data("mine"))["size"])));

            // after a deadmin nothing in it works, from the window or from a call of the act itself
            datum_filter_editor editor = In(w, () => Client(w, "boss").holder.filterrific);
            datum_tgui ui = OpenUi(w, boss, () => editor);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            boss.Session.UiAct(window.Window, "remove_filter", UiValue.ObjectOf(("name", UiValue.Of("mine"))));
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => editor, ui, "remove_filter", Dm.list(Dm.kv("name", "mine"))));
            Assert.False(DirectAct(w, boss, () => editor, ui, "add_filter", Dm.list(Dm.kv("name", "again"), Dm.kv("priority", 1), Dm.kv("type", "blur"))));
            Assert.NotNull(In(w, () => source.get_filter("mine")));
            Assert.Null(In(w, () => source.get_filter("again")));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the chemical reaction tester

    [Fact]
    public void The_chem_recipe_tester_runs_a_reaction_and_edits_it_within_bounds_and_is_refused_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            obj_machinery_chem_recipe_debug machine = In(w, () => Dm.@new<obj_machinery_chem_recipe_debug>(Floor(w, boss, 1, 0)));
            w.Run(Second);
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.NoSleep(machine.ui_interact(w.MobOf(boss))); return 0; });
            w.Run(Second);
            UiWindowState window = Window(boss, "ChemRecipeDebug");
            Assert.True(window != null, Titles(w, boss));
            Assert.Equal("N/A", window.Merged.Get("current_reaction_name").Text);

            // the environment: values are numbers within a bound, the mode is one of the five
            Act(w, boss, window, "forced_temp", ("target", UiValue.Of(350)));
            Assert.Equal(350f, In(w, () => machine.forced_temp));
            Act(w, boss, window, "forced_temp", ("target", UiValue.Of(1e12)));
            Assert.Equal(100000f, In(w, () => machine.forced_temp));
            int runtimes = Runtimes(w);
            Act(w, boss, window, "forced_temp", ("target", UiValue.Of("hot")));
            Act(w, boss, window, "forced_ph", ("target", UiValue.ListOf(new[] { UiValue.Of(1) })));
            Assert.Equal(100000f, In(w, () => machine.forced_temp));
            Act(w, boss, window, "temp_mode", ("target", UiValue.Of("Forced Temp")));
            Assert.Equal(1f, In(w, () => machine.temp_mode));
            Act(w, boss, window, "temp_mode", ("target", UiValue.Of("Nonsense")));
            Assert.Equal(1f, In(w, () => machine.temp_mode));
            Act(w, boss, window, "forced_temp", ("target", UiValue.Of(300)));
            Act(w, boss, window, "toggle_forced_ph");
            Assert.Equal(Dm.TRUE, In(w, () => machine.use_forced_ph));
            Act(w, boss, window, "toggle_forced_ph");
            Act(w, boss, window, "volume_multiplier", ("target", UiValue.Of(2)));
            Assert.Equal(2f, In(w, () => machine.volume_multiplier));
            Act(w, boss, window, "temp_mode", ("target", UiValue.Of("Reaction Temp")));
            Assert.Equal(runtimes, Runtimes(w));

            // a reaction is picked from the list and started: its reagents are in the tester
            Act(w, boss, window, "start_reaction"); // nothing is picked yet: nothing happens
            Assert.Equal(0, In(w, () => (float)machine.target_reagents.total_volume));
            Act(w, boss, window, "pick_reaction");
            Choose(w, boss, "Specific");
            UiWindowState list = Window(boss, "ListInputWindow");
            Assert.NotNull(list);
            string chosen = list.Merged.Get("items").Items.Select(i => i.Text).First(t => t.StartsWith("Cryoxadone", StringComparison.Ordinal));
            Submit(w, boss, "ListInputWindow", UiValue.Of(chosen));
            Assert.Equal(1, In(w, () => (int)machine.reactions_to_test.len));
            Assert.Equal(chosen, Window(boss, "ChemRecipeDebug").Merged.Get("current_reaction_name").Text);
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "start_reaction");
            w.Run(2 * Second);
            Assert.True(In(w, () => Dm.num(machine.target_reagents.total_volume)) > 0);
            Assert.NotNull(Window(boss, "ChemRecipeDebug").Merged.Get("beaker"));

            // the edit of a reaction's numbers
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "edit_reaction");
            Submit(w, boss, "ListInputWindow", UiValue.Of(chosen));
            Assert.NotNull(In(w, () => machine.edit_reaction));
            float initial = In(w, () => machine.edit_reaction.optimal_temp);
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "edit_var", ("target", UiValue.Of("Optimal Temp")));
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "edit_value", ("target", UiValue.Of(123)));
            Assert.Equal(123f, In(w, () => machine.edit_reaction.optimal_temp));
            Assert.Equal(123f, Window(boss, "ChemRecipeDebug").Merged.Get("editReaction").Get("editValue").Number);
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "edit_value", ("target", UiValue.Of(-1e12)));
            Assert.Equal(-100000f, In(w, () => machine.edit_reaction.optimal_temp));
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "edit_var", ("target", UiValue.Of("name"))); // a var that is not in the list
            Assert.Equal("Optimal Temp", In(w, () => machine.edit_var));
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "reset_value");
            Assert.Equal(initial, In(w, () => machine.edit_reaction.optimal_temp));

            // eject: a container with what the tester held
            Act(w, boss, Window(boss, "ChemRecipeDebug"), "eject");
            // (the container goes to the admin's hand, so the tester lets go of it)
            Assert.Null(In(w, () => machine.container));
            Assert.True(In(w, () => Dm.each(w.MobOf(boss).held_items).OfType<obj_item_reagent_containers>().Any(c => Dm.num(((datum_reagents)c.reagents).total_volume) > 0)));

            // after a deadmin nothing in it works, from the window or from a call of the act itself
            datum_tgui ui = OpenUi(w, boss, () => machine);
            Assert.NotNull(ui);
            Verb(w, boss, "deadmin");
            boss.Session.UiAct(window.Window, "toggle_forced_ph", UiValue.ObjectOf());
            w.Run(Second);
            Assert.False(DirectAct(w, boss, () => machine, ui, "toggle_forced_ph"));
            Assert.False(DirectAct(w, boss, () => machine, ui, "toggle_forced_purity"));
            Assert.False(DirectAct(w, boss, () => machine, ui, "forced_temp", Dm.list(Dm.kv("target", 400))));
            Assert.Equal(Dm.FALSE, In(w, () => machine.use_forced_ph));
            Assert.Equal(Dm.FALSE, In(w, () => machine.use_forced_purity));
            Assert.Equal(300f, In(w, () => machine.forced_temp));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the path debugger

    [Fact]
    public void Pathfind_testing_draws_a_found_path_on_the_admins_client_and_stops_after_a_deadmin()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "test_pathfinding");
            Assert.NotNull(In(w, () => Client(w, "boss").holder.path_debug));
            var jps = In(w, () => Dm.each(w.MobOf(boss).actions).OfType<datum_action_innate_path_debug_jps>().FirstOrDefault());
            Assert.NotNull(jps);

            // the action asks for its numbers, then waits for clicks
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.Detach(jps.Trigger(w.MobOf(boss))); return 0; });
            w.Run(Second / 2);
            Submit(w, boss, "NumberInputModal", UiValue.Of(40));
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            Choose(w, boss, "Yes");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Leave Them Be"));
            Assert.Equal(Dm.TRUE, In(w, () => jps.active));
            Assert.Equal(40f, In(w, () => Dm.num(jps.max_distance)));

            turf a = Floor(w, boss, 2, 0);
            turf b = Floor(w, boss, 7, 3);
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)In(w, () => a.x), (int)In(w, () => a.y), (int)In(w, () => a.z), 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
            Assert.Same(a, In(w, () => jps.source_turf));
            Assert.Equal(1, ImageCount(w, "boss")); // the start marker
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)In(w, () => b.x), (int)In(w, () => b.y), (int)In(w, () => b.z), 16, 16), ClickButton.Right, ClickModifiers.None));
            w.Run(3 * Second);
            Assert.Same(b, In(w, () => jps.target_turf));
            Assert.True(In(w, () => (int)Dm.length(jps.display_turfs)) >= 2, "no path was found");
            // the start, the end and an arrow for each step but the last
            Assert.Equal(2 + In(w, () => (int)Dm.length(jps.display_turfs)) - 1, ImageCount(w, "boss"));

            // a shift click is the game's examine and moves nothing
            int images = ImageCount(w, "boss");
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)In(w, () => a.x), (int)In(w, () => a.y), (int)In(w, () => a.z), 16, 16), ClickButton.Left, ClickModifiers.Shift));
            w.Run(Second / 2);
            Assert.Same(a, In(w, () => jps.source_turf));
            Assert.Equal(images, ImageCount(w, "boss"));

            // after a deadmin the next click ends it and takes its images away
            Verb(w, boss, "deadmin");
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)In(w, () => b.x), (int)In(w, () => b.y), (int)In(w, () => b.z), 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Equal(Dm.FALSE, In(w, () => jps.active));
            Assert.Equal(0, ImageCount(w, "boss"));
        }
    }

    [Fact]
    public void Pathfind_testing_turns_off_with_the_verb_and_takes_its_action_away()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            Verb(w, boss, "test_pathfinding");
            var jps = In(w, () => Dm.each(w.MobOf(boss).actions).OfType<datum_action_innate_path_debug_jps>().FirstOrDefault());
            Assert.NotNull(jps);
            int images_before = ImageCount(w, "boss");

            // turned on, with a start marker drawn
            In(w, () => { w.World.usr = w.MobOf(boss); Waiting.Detach(jps.Trigger(w.MobOf(boss))); return 0; });
            w.Run(Second / 2);
            Submit(w, boss, "NumberInputModal", UiValue.Of(40));
            Submit(w, boss, "NumberInputModal", UiValue.Of(0));
            Choose(w, boss, "Yes");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Leave Them Be"));
            turf a = Floor(w, boss, 2, 0);
            Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, (int)In(w, () => a.x), (int)In(w, () => a.y), (int)In(w, () => a.z), 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
            Assert.Equal(images_before + 1, ImageCount(w, "boss"));

            Verb(w, boss, "test_pathfinding");
            Assert.Equal(images_before, ImageCount(w, "boss"));
            Assert.Null(In(w, () => Client(w, "boss").holder.path_debug));
            Assert.False(In(w, () => Dm.each(w.MobOf(boss).actions).OfType<datum_action_innate_path_debug_jps>().Any()));
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // the atmos panel's tile display

    [Fact]
    public void The_atmos_panels_personal_view_draws_the_displayed_groups_as_images_on_the_admins_client()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            turf_open[] tiles = In(w, () => new[] { Floor(w, boss, 2, 0), Floor(w, boss, 3, 1), Floor(w, boss, 4, 2) }.Cast<turf_open>().Distinct().ToArray());
            Assert.True(tiles.Length >= 2);
            In(w, () => { SSair.can_fire = Dm.FALSE; return 0; }); // the fake group would be dismantled by the next cycle
            var group = In(w, () =>
            {
                var g = Dm.@new<datum_excited_group>();
                foreach (turf_open t in tiles)
                    g.add_turf(t);
                Dm.append(ref SSair.excited_groups, g);
                return g;
            });

            Verb(w, boss, "atmos_control");
            UiWindowState panel = Window(boss, "AtmosControlPanel");
            Assert.NotNull(panel);
            int baseline = ImageCount(w, "boss");

            // the group is displayed (its Display switch), but nobody sees it before the admin turns on the personal view
            string reference = In(w, () => REF(group).ToString());
            Act(w, boss, panel, "toggle_show_group", ("group", UiValue.Of(reference)));
            Assert.Equal(Dm.TRUE, In(w, () => group.should_display));
            Assert.Equal(baseline, ImageCount(w, "boss"));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_user_display");
            Assert.Equal(baseline + tiles.Length, ImageCount(w, "boss"));
            Assert.All(In(w, () => Dm.each(Client(w, "boss").images).OfType<image>().Where(i => i.loc is turf).ToList()), i => Assert.Contains(i.loc, tiles));

            // hiding the group takes its images away; showing everything brings the group back
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_show_group", ("group", UiValue.Of(reference)));
            Assert.Equal(baseline, ImageCount(w, "boss"));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_show_all");
            Assert.Equal(baseline + tiles.Length, ImageCount(w, "boss"));
            Assert.Equal(Dm.TRUE, In(w, () => SSair.display_all_groups));

            // a tile that joins a displayed group shows too
            turf_open more = In(w, () => Floor(w, boss, 5, 3) as turf_open);
            if (!tiles.Contains(more))
            {
                In(w, () => { group.add_turf(more); return 0; });
                Assert.Equal(baseline + tiles.Length + 1, ImageCount(w, "boss"));
            }

            // the personal view off takes them out of the client; the groups stay displayed for the next one who looks
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_user_display");
            Assert.Equal(baseline, ImageCount(w, "boss"));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_user_display");
            Assert.True(ImageCount(w, "boss") >= baseline + tiles.Length);

            // a group that ends hides its tiles
            In(w, () => { group.garbage_collect(); return 0; });
            Assert.Equal(baseline, ImageCount(w, "boss"));
            Act(w, boss, Window(boss, "AtmosControlPanel"), "toggle_show_all");
        }
    }
}
