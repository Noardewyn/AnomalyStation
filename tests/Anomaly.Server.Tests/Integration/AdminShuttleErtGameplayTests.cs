using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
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
/// tg's shuttle verbs, the Shuttle Manipulator, the CentCom pod launcher and Summon ERT as admins run them on a real server through the
/// console's admin-verb command and their windows' acts.
/// </summary>
public sealed class AdminShuttleErtGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminshuttle-" + Guid.NewGuid().ToString("N"));

    public AdminShuttleErtGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Funmin
            Include = FUN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nFun = Funmin\n");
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

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, Params(pairs)), action);
        w.Run(Second / 2);
    }

    // a button of the alert the verb asks
    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.NotNull(window);
        Act(w, p, window, "choose", ("choice", UiValue.Of(choice)));
    }

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    private static readonly string[] Prompts = { "AlertModal", "TextInputModal", "NumberInputModal", "ListInputWindow" };

    private static bool Prompted(RealHeadlessWorld.Player p) => Prompts.Any(i => Window(p, i) != null);

    // an idle emergency shuttle in the toy room (the room has no map, so no docks)
    private static obj_docking_port_mobile_emergency Emergency(RealHeadlessWorld w) => In(w, () =>
    {
        if (SSshuttle.emergency == null)
            Dm.@new<obj_docking_port_mobile_emergency>(locate(2, 9, 1)).register(); // registering makes it SSshuttle.emergency
        return SSshuttle.emergency;
    });

    [Fact]
    public void Each_verb_opens_for_the_rank_with_its_right_and_not_for_the_others()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        w.Run(4 * Second);
        Emergency(w);

        // a player, and a funmin (R_FUN only), have none of the R_ADMIN verbs
        foreach (RealHeadlessWorld.Player p in new[] { pleb, fun })
            foreach (string verb in new[] { "call_shuttle", "cancel_shuttle", "disable_shuttle", "enable_shuttle", "hostile_environment", "shuttle_panel", "centcom_podlauncher" })
                p.Session.DevCommand("admin-verb " + verb);
        // a player and a moderator (R_ADMIN only) cannot summon a response team; a player cannot change the shuttle events
        foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            p.Session.DevCommand("admin-verb summon_ert");
        pleb.Session.DevCommand("admin-verb change_shuttle_events");
        w.Run(Second);
        foreach (RealHeadlessWorld.Player p in new[] { pleb, fun, mod })
        {
            Assert.Null(Window(p, "ShuttleManipulator"));
            Assert.Null(Window(p, "CentcomPodLauncher"));
        }
        Assert.False(Prompted(pleb));
        Assert.False(Prompted(fun));
        Assert.False(Prompted(mod));

        // R_ADMIN is enough for the manipulator and the shuttle verbs
        mod.Session.DevCommand("admin-verb shuttle_panel");
        mod.Session.DevCommand("admin-verb call_shuttle");
        w.Run(Second);
        Assert.NotNull(Window(mod, "ShuttleManipulator"));
        Assert.NotNull(Window(mod, "AlertModal"));
        // R_FUN is enough for the shuttle events and for Summon ERT
        fun.Session.DevCommand("admin-verb summon_ert");
        w.Run(Second);
        Assert.NotNull(Window(fun, "ListInputWindow"));
        Act(w, fun, Window(fun, "ListInputWindow"), "cancel");
        fun.Session.DevCommand("admin-verb change_shuttle_events");
        w.Run(Second);
        Assert.NotNull(Window(fun, "ListInputWindow"));
    }

    [Fact]
    public void Call_and_cancel_shuttle_change_the_emergency_shuttle_and_disable_and_enable_stop_and_restore_it()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        obj_docking_port_mobile_emergency shuttle = Emergency(w);
        Assert.Equal(SHUTTLE_IDLE, In(w, () => shuttle.mode));

        // Call Shuttle with the no-recall option: the shuttle is called and cannot be recalled
        boss.Session.DevCommand("admin-verb call_shuttle");
        w.Run(Second);
        Choose(w, boss, "Yes (No Recall)");
        Assert.Equal(SHUTTLE_CALL, In(w, () => shuttle.mode));
        Assert.True(In(w, () => Dm.truthy(SSshuttle.admin_emergency_no_recall)));
        Assert.True(In(w, () => Dm.num(shuttle.timeLeft(1)) > 0));
        Assert.True(Heard(bossChat, "admin-called the emergency shuttle (non-recallable)"));

        // Cancel Shuttle fails while the recall is disabled; Enable Shuttle only works on a disabled shuttle
        boss.Session.DevCommand("admin-verb cancel_shuttle");
        w.Run(Second);
        Choose(w, boss, "Yes");
        Choose(w, boss, "No"); // the admin's confirmation to override the disabled recall
        Assert.Equal(SHUTTLE_CALL, In(w, () => shuttle.mode));
        Assert.True(In(w, () => Dm.truthy(SSshuttle.admin_emergency_no_recall)));
        boss.Session.DevCommand("admin-verb enable_shuttle");
        w.Run(Second);
        Assert.True(Heard(bossChat, "Error, shuttle not disabled."));

        // Disable Shuttle stops the timer and remembers the mode, Enable Shuttle puts both back
        boss.Session.DevCommand("admin-verb disable_shuttle");
        w.Run(Second);
        Choose(w, boss, "Yes");
        Assert.Equal(SHUTTLE_DISABLED, In(w, () => shuttle.mode));
        Assert.Equal(SHUTTLE_CALL, In(w, () => SSshuttle.last_mode));
        boss.Session.DevCommand("admin-verb disable_shuttle");
        w.Run(Second);
        Assert.True(Heard(bossChat, "Error, shuttle is already disabled."));
        boss.Session.DevCommand("admin-verb enable_shuttle");
        w.Run(Second);
        Choose(w, boss, "Yes");
        Assert.Equal(SHUTTLE_CALL, In(w, () => shuttle.mode));
        Assert.False(In(w, () => Dm.truthy(SSshuttle.admin_emergency_no_recall)));
        Assert.True(In(w, () => Dm.num(shuttle.timeLeft(1)) >= 10 * SECONDS));

        // now it can be recalled
        boss.Session.DevCommand("admin-verb cancel_shuttle");
        w.Run(Second);
        Choose(w, boss, "Yes");
        Assert.Equal(SHUTTLE_RECALL, In(w, () => shuttle.mode));
        Assert.True(Heard(bossChat, "admin-recalled the emergency shuttle."));

        // a plain call, answered "No", does nothing
        boss.Session.DevCommand("admin-verb call_shuttle");
        w.Run(Second);
        Choose(w, boss, "No");
        Assert.Equal(SHUTTLE_RECALL, In(w, () => shuttle.mode));
    }

    [Fact]
    public void Hostile_environment_registers_and_clears_the_admin_source()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Emergency(w);

        boss.Session.DevCommand("admin-verb hostile_environment");
        w.Run(Second);
        Choose(w, boss, "Enable");
        Assert.True(In(w, () => Dm.eq(SSshuttle.hostile_environments["Admin"], Dm.TRUE)));
        Assert.True(In(w, () => Dm.truthy(SSshuttle.emergency_no_escape)));
        boss.Session.DevCommand("admin-verb hostile_environment");
        w.Run(Second);
        Choose(w, boss, "Enable");
        Assert.True(Heard(chat, "Error, admin hostile environment already enabled."));

        boss.Session.DevCommand("admin-verb hostile_environment");
        w.Run(Second);
        Choose(w, boss, "Disable");
        Assert.False(In(w, () => Dm.truthy(SSshuttle.hostile_environments["Admin"])));
        Assert.False(In(w, () => Dm.truthy(SSshuttle.emergency_no_escape)));

        Do(w, () => SSshuttle.registerHostileEnvironment("Admin"));
        boss.Session.DevCommand("admin-verb hostile_environment");
        w.Run(Second);
        Choose(w, boss, "Clear All");
        Assert.Equal(0, In(w, () => SSshuttle.hostile_environments.Count));
    }

    [Fact]
    public void Change_shuttle_events_adds_and_removes_an_event_of_the_emergency_shuttle()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        obj_docking_port_mobile_emergency shuttle = Emergency(w);
        int before = In(w, () => shuttle.event_list.Count); // the shuttle's template may roll its own events (emergency.dm)

        boss.Session.DevCommand("admin-verb change_shuttle_events");
        w.Run(Second);
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        string add = In(w, () => Dm.each(subtypesof(typeof(datum_shuttle_event)) as DmList).OfType<Type>()
            .Where(t => !Attribute.IsDefined(t, typeof(DmInertAttribute), inherit: false))
            .Select(t => "(Add)" + Dm.str(Dm.initial(t, (datum_shuttle_event e) => e.name))).First());
        Submit(w, boss, "ListInputWindow", UiValue.Of(add));
        Assert.Equal(before + 1, In(w, () => shuttle.event_list.Count));
        Assert.True(Heard(chat, "has added"));

        boss.Session.DevCommand("admin-verb change_shuttle_events");
        w.Run(Second);
        Submit(w, boss, "ListInputWindow", UiValue.Of(add.Replace("(Add)", "(Remove)")));
        Assert.Equal(before, In(w, () => shuttle.event_list.Count));

        Do(w, () => shuttle.add_shuttle_event(typeof(datum_shuttle_event_simple_spawner_black_hole_no_escape)));
        boss.Session.DevCommand("admin-verb change_shuttle_events");
        w.Run(Second);
        Submit(w, boss, "ListInputWindow", UiValue.Of("Clear"));
        Assert.Equal(0, In(w, () => shuttle.event_list.Count));
    }

    // a mobile docking port in the room: the manipulator lists it, jumps to it and fast travels it
    private static obj_docking_port_mobile TestShip(RealHeadlessWorld w) => In(w, () =>
    {
        var ship = Dm.@new<obj_docking_port_mobile>(locate(12, 12, 1));
        ship.register();
        ship.mode = SHUTTLE_IGNITING;
        ship.setTimer(200);
        return ship;
    });

    [Fact]
    public void Shuttle_manipulator_lists_the_shuttles_jumps_fast_travels_and_selects_a_template_and_stops_after_the_deadmin()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player fun = w.Join("Fun");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Emergency(w);
        obj_docking_port_mobile ship = TestShip(w);
        var template = In(w, () =>
        {
            var t = (datum_map_template_shuttle)Waiting.NoSleep(Dm.new_async(typeof(datum_map_template_shuttle_emergency_box)));
            SSmapping.shuttle_templates[t.shuttle_id] = t;
            return t;
        });

        string templateId = Dm.str(template.shuttle_id), portId = Dm.str(template.port_id);
        boss.Session.DevCommand("admin-verb shuttle_panel");
        w.Run(Second);
        UiWindowState window = Window(boss, "ShuttleManipulator");
        Assert.NotNull(window);
        var listed = window.Data.Arr("shuttles");
        Assert.True(listed.Any(s => s.Str("id") == "shuttle" && s.Str("name") == "shuttle" && s.Truthy("can_fly")), window.Data.ToJson());
        UiValue emergency = listed.First(s => s.Str("id") == "emergency");
        Assert.False(emergency.Truthy("can_fly")); // the emergency shuttle has its own verbs
        Assert.Contains(window.Data.Arr("templates_tabs"), t => t.Text == portId);
        Assert.Equal(templateId, window.Data.Get("templates").Get(portId).Get("templates").Items[0].Str("shuttle_id"));

        // JMP: the admin's mob goes to the port
        Act(w, boss, window, "jump_to", ("type", UiValue.Of("mobile")), ("id", UiValue.Of("shuttle")));
        Assert.Equal((12, 12), In(w, () => ((int)w.MobOf(boss).x, (int)w.MobOf(boss).y)));
        Act(w, boss, window, "jump_to", ("type", UiValue.Of("mobile")), ("id", UiValue.Of("nowhere")));
        Assert.Equal((12, 12), In(w, () => ((int)w.MobOf(boss).x, (int)w.MobOf(boss).y)));

        // fast travel: the timer drops to 5 seconds
        Assert.True(In(w, () => Dm.num(ship.timeLeft(1)) > 50));
        Act(w, boss, window, "fast_travel", ("id", UiValue.Of("shuttle")));
        Assert.True(In(w, () => Dm.num(ship.timeLeft(1)) <= 50));
        Assert.True(Heard(chat, "fast travelled"));

        // selecting a template shows it in the window, with the shuttle of its docking port that it would replace
        Act(w, boss, window, "select_template", ("shuttle_id", UiValue.Of(templateId)));
        Assert.Same(template, In(w, () => SSshuttle.selected));
        window = Window(boss, "ShuttleManipulator");
        Assert.Equal(templateId, window.Data.Get("selected").Str("shuttle_id"));
        // a forged template id selects nothing
        Act(w, boss, window, "select_template", ("shuttle_id", UiValue.Of("not_a_template")));
        Assert.Same(template, In(w, () => SSshuttle.selected));

        // Fly on the emergency shuttle is its own verbs' job: the act asks for nothing
        Act(w, boss, window, "fly", ("id", UiValue.Of("emergency")));
        Assert.False(Prompted(boss));

        // after the deadmin the window's acts do nothing
        boss.Session.DevCommand("admin-verb deadmin");
        w.Run(Second);
        Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
        Do(w, () => ship.setTimer(200));
        boss.Session.UiAct(window.Window, "fast_travel", Params(("id", UiValue.Of("shuttle"))));
        boss.Session.UiAct(window.Window, "select_template", Params(("shuttle_id", UiValue.Of(templateId))));
        boss.Session.UiAct(window.Window, "jump_to", Params(("type", UiValue.Of("mobile")), ("id", UiValue.Of("emergency"))));
        w.Run(Second);
        Assert.True(In(w, () => Dm.num(ship.timeLeft(1)) > 100));
        Assert.Equal((12, 12), In(w, () => ((int)w.MobOf(boss).x, (int)w.MobOf(boss).y)));
        Assert.Null(Window(fun, "ShuttleManipulator"));
    }

    [Fact]
    public void Fly_on_a_shuttle_sends_it_into_infinite_transit_or_deletes_it()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        Emergency(w);
        obj_docking_port_mobile ship = TestShip(w);
        Do(w, () => { ship.mode = SHUTTLE_IDLE; ship.timer = null; });

        boss.Session.DevCommand("admin-verb shuttle_panel");
        w.Run(Second);
        UiWindowState window = Window(boss, "ShuttleManipulator");
        Act(w, boss, window, "fly", ("id", UiValue.Of("shuttle")));
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        Assert.Contains(list.StaticData.Arr("items"), i => i.Text == "Infinite Transit");
        Submit(w, boss, "ListInputWindow", UiValue.Of("Infinite Transit"));
        Assert.Equal(SHUTTLE_IGNITING, In(w, () => ship.mode));
        Assert.Null(In(w, () => ship.destination));

        // Delete Shuttle asks to confirm: Cancel keeps the shuttle, Really! removes it
        Act(w, boss, window, "fly", ("id", UiValue.Of("shuttle")));
        Submit(w, boss, "ListInputWindow", UiValue.Of("Delete Shuttle"));
        Choose(w, boss, "Cancel");
        Assert.True(In(w, () => !QDELETED(ship)));
        Act(w, boss, window, "fly", ("id", UiValue.Of("shuttle")));
        Submit(w, boss, "ListInputWindow", UiValue.Of("Delete Shuttle"));
        Choose(w, boss, "Really!");
        w.Run(Second);
        Assert.True(In(w, () => QDELETED(ship)));
    }

    // CentCom's supplypod bay one (four turfs, a pen on the first), the pod storage and the holding lane for the pods in transit
    private static obj_item_pen PodRooms(RealHeadlessWorld w) => In(w, () =>
    {
        var bay = Dm.@new<area_centcom_central_command_areas_supplypod_loading_one>();
        foreach ((int x, int y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3) })
            set_turf_to_area(locate(x, y, 1), bay);
        var storage = Dm.@new<area_centcom_central_command_areas_supplypod_pod_storage>();
        set_turf_to_area(locate(10, 2, 1), storage);
        var lane = GLOB.areas_by_type[typeof(area_centcom_central_command_areas_supplypod_supplypod_temp_holding)] as area
            ?? Dm.@new<area_centcom_central_command_areas_supplypod_supplypod_temp_holding>();
        set_turf_to_area(locate(1, 1, 1), lane);
        return Dm.@new<obj_item_pen>(locate(2, 2, 1));
    });

    private static datum_centcom_podlauncher Launcher(RealHeadlessWorld w, RealHeadlessWorld.Player p) => In(w, () =>
        Dm.each_cast<datum_tgui>(w.MobOf(p).tgui_open_uis).Select(u => u.src_object).OfType<datum_centcom_podlauncher>().First());

    [Fact]
    public void The_pod_launcher_launches_a_pod_with_the_bay_item_at_the_clicked_turf_and_it_lands()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        obj_item_pen pen = PodRooms(w);

        boss.Session.DevCommand("admin-verb centcom_podlauncher");
        w.Run(Second);
        UiWindowState window = Window(boss, "CentcomPodLauncher");
        Assert.True(window != null, w.Err.ToString() + w.Out.ToString());
        Assert.Equal("1", window.Data.Str("bayNumber"));
        Assert.Equal(1, window.Data.Num("numObjects"));
        Assert.True(window.StaticData.Arr("podStyles").Count > 1);

        // the pod gets there at once
        foreach (string timer in new[] { "1", "2", "3", "4" })
            Act(w, boss, window, "editTiming", ("timer", UiValue.Of(timer)), ("value", UiValue.Of(0)), ("reverse", UiValue.Of(false)));
        window = Window(boss, "CentcomPodLauncher");
        Assert.Equal(0, window.Data.Get("delays").Num("1"));

        // launch mode: the next click sends the pod
        Act(w, boss, window, "giveLauncher");
        Assert.True(In(w, () => ((client)GLOB.directory["boss"]).click_intercept is datum_centcom_podlauncher));
        // a turf two tiles from the admin
        (int tx, int ty) = In(w, () => ((int)w.MobOf(boss).x + 2, (int)w.MobOf(boss).y));
        Assert.True(boss.Session.Click(new ClickTarget(TargetKind.Turf, 0, tx, ty, 1), ClickButton.Left, ClickModifiers.None));
        string trail = "";
        for (int i = 0; i < 8; i++)
        {
            w.Run(Second);
            trail += In(w, () => $"[{pen.loc?.GetType().Name} {(pen.loc as atom)?.x},{(pen.loc as atom)?.y}] ");
        }
        Assert.True((tx, ty, 1) == In(w, () => ((int)pen.x, (int)pen.y, (int)pen.z)), trail + w.Err.ToString() + w.Out.ToString().Split("runtime").Skip(1).Aggregate("", (a, r) => a + " RUNTIME" + (r.Length > 900 ? r[..900] : r)) + In(w, () => "launcher: " + Launcher(w, boss).launcherActivated + " list " + Launcher(w, boss).launchList.Count + " acceptable " + Launcher(w, boss).acceptableTurfs.Count + " turfs " + Launcher(w, boss).numTurfs + " pen at " + pen.loc));
        Assert.True(In(w, () => pen.loc is turf));
        Assert.Equal(0, In(w, () => Dm.each_cast<atom_movable>(((turf)locate(2, 2, 1)).contents).Count(c => c == pen)));
    }

    [Fact]
    public void The_pod_launcher_checks_what_the_window_sends_and_bounds_what_the_admin_types()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        PodRooms(w);
        boss.Session.DevCommand("admin-verb centcom_podlauncher");
        w.Run(Second);
        UiWindowState window = Window(boss, "CentcomPodLauncher");
        datum_centcom_podlauncher launcher = Launcher(w, boss);
        obj_structure_closet_supplypod_centcompod pod = In(w, () => launcher.temp_pod);

        // a forged timer, bay, tab, style or reverse option changes nothing; a huge delay is held to two minutes
        Act(w, boss, window, "editTiming", ("timer", UiValue.Of("9")), ("value", UiValue.Of(5)));
        Assert.Equal(4, In(w, () => pod.delays.Count));
        Act(w, boss, window, "editTiming", ("timer", UiValue.Of("1")), ("value", UiValue.Of(1e9)));
        Assert.Equal(1200f, In(w, () => Dm.num(pod.delays["1"])));
        Act(w, boss, window, "switchBay", ("bayNumber", UiValue.Of("77")));
        Assert.Equal("1", In(w, () => Dm.str(launcher.bayNumber)));
        Act(w, boss, window, "tabSwitch", ("tabIndex", UiValue.Of(9)));
        Assert.Equal(1f, In(w, () => launcher.tabIndex));
        Type style = In(w, () => pod.style);
        Act(w, boss, window, "setStyle", ("style", UiValue.Of("forged")));
        Assert.Equal(style, In(w, () => pod.style));
        Act(w, boss, window, "reverseOption", ("reverseOption", UiValue.Of("Forged")));
        Assert.Null(In(w, () => pod.reverse_option_list["Forged"]));

        // a preset with forged and huge values is clamped field by field
        Act(w, boss, window, "loadDataFromPreset", ("payload", UiValue.FromJson("""
            {"bayNumber":"77","launchChoice":99,"explosionSize":[1000000000,-5,3,2,1,9],"delays":{"1":1000000000,"2":-4,"9":1},"styleChoice":"forged",
             "shrapnelType":"/mob/living/carbon/human","shrapnelMagnitude":1000000,"soundVolume":100000,"podName":"x","effectStun":1,"landingSound":"/etc/passwd"}
            """)));
        Assert.Equal("1", In(w, () => Dm.str(launcher.bayNumber)));
        Assert.Equal(2f, In(w, () => launcher.launchChoice));
        Assert.Equal(new float[] { 40, 0, 3, 2, 1 }, In(w, () => Dm.each(pod.explosionSize).Select(v => Dm.num(v)).ToArray()));
        Assert.Equal(1200f, In(w, () => Dm.num(pod.delays["1"])));
        Assert.Equal(0f, In(w, () => Dm.num(pod.delays["2"])));
        Assert.Equal(typeof(obj_projectile_bullet_shrapnel), In(w, () => pod.shrapnel_type));
        Assert.Equal(25f, In(w, () => pod.shrapnel_magnitude));
        Assert.Equal(100f, In(w, () => pod.soundVolume));
        Assert.True(In(w, () => Dm.truthy(pod.effectStun)));
        Assert.Null(In(w, () => pod.landingSound));

        // the explosion's ranges and the damage are typed: held to 40 and 5000
        Act(w, boss, window, "explosionCustom");
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(40, Window(boss, "NumberInputModal").StaticData.Num("max_value"));
            Submit(w, boss, "NumberInputModal", UiValue.Of(40));
        }
        Assert.All(In(w, () => Dm.each(pod.explosionSize).Select(v => Dm.num(v)).ToArray()), range => Assert.InRange(range, 0, 40));
        Act(w, boss, window, "damageCustom");
        Assert.Equal(5000, Window(boss, "NumberInputModal").StaticData.Num("max_value"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(5000));
        Assert.InRange(In(w, () => Dm.num(pod.damage)), -5000, 5000);

        // after the deadmin nothing in the window works
        boss.Session.DevCommand("admin-verb deadmin");
        w.Run(Second);
        boss.Session.UiAct(window.Window, "giveLauncher", Params());
        boss.Session.UiAct(window.Window, "effectStun", Params());
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(launcher.launcherActivated)));
        Assert.True(In(w, () => Dm.truthy(pod.effectStun))); // still what the preset set: the toggle did not flip it
    }

    // answers the prompts Summon ERT asks, in tg's settings order, until the poll starts: the template (the one with this name), the team size,
    // the mission and the poll text, six Yes/No questions (the first Yes) and the species, which keeps the default
    private static void AnswerSummonErt(RealHeadlessWorld w, RealHeadlessWorld.Player boss, string template, int teamSize)
    {
        w.Run(Second);
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        string item = list.StaticData.Arr("items").Select(i => i.Text).FirstOrDefault(i => i.Contains(template, StringComparison.Ordinal));
        Assert.True(item != null, string.Join(", ", list.StaticData.Arr("items").Take(10).Select(i => i.Text)));
        Submit(w, boss, "ListInputWindow", UiValue.Of(item));
        Submit(w, boss, "NumberInputModal", UiValue.Of(teamSize));
        Submit(w, boss, "TextInputModal", UiValue.Of("Test mission"));
        Submit(w, boss, "TextInputModal", UiValue.Of("a test response team"));
        Choose(w, boss, "Yes");
        for (int i = 0; i < 5; i++)
            Choose(w, boss, "No");
        Act(w, boss, Window(boss, "ListInputWindow"), "cancel"); // the species: the player's own
    }

    [Fact]
    public void Summon_ert_spawns_the_ghost_who_answers_the_poll_as_a_response_team_member()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player gina = w.Join("Gina");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Do(w, () => Dm.@new<obj_effect_landmark_ert_spawn>(locate(5, 5, 1)));
        Assert.Equal(1, In(w, () => GLOB.emergencyresponseteamspawn.Count));
        Do(w, () => ((mob_living)w.MobOf(gina)).ghostize(Dm.TRUE));
        w.Run(Second);

        boss.Session.DevCommand("admin-verb summon_ert");
        AnswerSummonErt(w, boss, "centcom_official", 2);

        // the ghost is polled; she signs up and the poll ends
        w.Run(2 * Second);
        datum_candidate_poll poll = In(w, () => Dm.each_cast<datum_candidate_poll>(SSpolling.currently_polling).FirstOrDefault());
        Assert.True(poll != null, string.Join(" | ", chat.Select(t => t.Html)) + In(w, () => " flags " + GLOB.ghost_role_flags) + w.Err);
        Assert.True(In(w, () => poll.question.ToString().Contains("a test response team", StringComparison.Ordinal)));
        Do(w, () =>
        {
            mob ghost = Dm.each<mob_dead_observer>(GLOB.player_list).First(g => g.ckey == "gina");
            Assert.True(Dm.truthy(poll.sign_up(ghost, Dm.TRUE)));
        });
        w.Run(32 * Second);

        mob body = In(w, () => ((client)GLOB.directory["gina"]).mob);
        Assert.IsType<mob_living_carbon_human>(body);
        Assert.True(In(w, () => Dm.each_cast<object>(body.mind.antag_datums).Any(a => a is datum_antagonist_ert)), w.Err.ToString());
        Assert.Equal((5, 5), In(w, () => ((int)body.x, (int)body.y)));
        Assert.True(Heard(chat, "created a CentCom response team"));
        Assert.True(Heard(chat, "has spawned with the mission: Test mission"));
    }

    [Fact]
    public void Summon_ert_without_volunteers_says_so_and_spawns_nothing()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> chat = Listen(boss);
        w.Run(4 * Second);
        Do(w, () => Dm.@new<obj_effect_landmark_ert_spawn>(locate(5, 5, 1)));
        boss.Session.DevCommand("admin-verb summon_ert");
        AnswerSummonErt(w, boss, "centcom_official", 2);
        w.Run(32 * Second);
        Assert.True(Heard(chat, "didn't find any candidates"), string.Join(" | ", chat.Select(t => t.Html)) + w.Err);
        Assert.False(Heard(chat, "created a CentCom response team"));

        // a cancelled prompt ends it with the admin's change of mind
        boss.Session.DevCommand("admin-verb summon_ert");
        w.Run(Second);
        Act(w, boss, Window(boss, "ListInputWindow"), "cancel"); // the template keeps its default
        Act(w, boss, Window(boss, "NumberInputModal"), "cancel");
        w.Run(Second);
        Assert.True(Heard(chat, "mind and didn&#39;t create a CentCom response team") || Heard(chat, "mind and didn't create a CentCom response team"));
    }

    [Fact]
    public void The_supply_pod_smite_opens_the_launcher_aimed_at_the_target()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        PodRooms(w);
        mob_living target = w.MobOf(pleb);
        Do(w, () => Waiting.NoSleep(Dm.@new<datum_smite_supply_pod>().effect((client)GLOB.directory["boss"], target)));
        w.Run(Second);
        Assert.NotNull(Window(boss, "CentcomPodLauncher"));
        datum_centcom_podlauncher launcher = Launcher(w, boss);
        Assert.Same(target, In(w, () => launcher.specificTarget));
        Assert.Equal(40f, In(w, () => Dm.num(launcher.temp_pod.damage)));
        Assert.True(In(w, () => Dm.truthy(launcher.temp_pod.effectStun)));
    }
}
