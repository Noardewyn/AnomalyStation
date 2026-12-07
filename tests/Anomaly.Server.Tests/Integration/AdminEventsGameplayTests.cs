using System.IO;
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
/// tg's round-event admin tools (Trigger Event, Create Command Report, Change Command Name, Set Security Level, Run and Stop Weather, the
/// Secrets Panel) as admins run them on a real server through the console's admin-verb command and their windows' acts.
/// </summary>
public sealed class AdminEventsGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminevents-" + Guid.NewGuid().ToString("N"));

    public AdminEventsGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\n");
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

    private static UiValue Params(params (string Key, UiValue Value)[] pairs) => UiValue.ObjectOf(pairs);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, Params(pairs)), action);
        w.Run(Second / 2);
    }

    // answers the player's open prompt window (TextInputModal, NumberInputModal, ListInputWindow) with its entry
    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Act(w, p, window, "submit", ("entry", entry));
    }

    // a button of the alert the verb asks
    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.NotNull(window);
        Act(w, p, window, "choose", ("choice", UiValue.Of(choice)));
    }

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    private static datum_round_event_control Control(RealHeadlessWorld w, Type type) =>
        In(w, () => Dm.each_cast<datum_round_event_control>(SSevents.control).First(c => c.GetType() == type));

    [Fact]
    public void Each_window_opens_for_the_rank_with_its_right_and_not_for_the_others()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        w.Run(4 * Second);

        // a player has no admin verbs; a moderator (R_ADMIN only) lacks R_FUN: no Trigger Event, no Command Report Content
        foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
        {
            p.Session.DevCommand("admin-verb force_event");
            p.Session.DevCommand("admin-verb command_report_content");
        }
        pleb.Session.DevCommand("admin-verb create_command_report");
        pleb.Session.DevCommand("admin-verb secrets");
        w.Run(Second);
        foreach (RealHeadlessWorld.Player p in new[] { pleb, mod })
            Assert.Null(Window(p, "ForceEvent"));
        Assert.Null(Window(mod, "TextInputModal"));
        Assert.Null(Window(pleb, "CommandReport"));
        Assert.Null(Window(pleb, "Secrets"));

        // R_ADMIN is enough for the Command Report and the Secrets Panel
        mod.Session.DevCommand("admin-verb create_command_report");
        mod.Session.DevCommand("admin-verb secrets");
        boss.Session.DevCommand("admin-verb force_event");
        w.Run(Second);
        Assert.NotNull(Window(mod, "CommandReport"));
        Assert.NotNull(Window(mod, "Secrets"));
        UiWindowState force = Window(boss, "ForceEvent");
        Assert.NotNull(force);
        Assert.NotEmpty(force.Merged.Get("categories").Items);
        Assert.Contains(force.Merged.Get("events").Items, e => e.Get("type").Text == "/datum/round_event_control/bureaucratic_error");
    }

    [Fact]
    public void Trigger_event_runs_the_chosen_event_and_blocks_and_unblocks_one()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        boss.Session.DevCommand("admin-verb force_event");
        w.Run(Second);
        UiWindowState force = Window(boss, "ForceEvent");
        Assert.NotNull(force);
        const string type = "/datum/round_event_control/bureaucratic_error";
        datum_round_event_control control = Control(w, typeof(datum_round_event_control_bureaucratic_error));
        float before = In(w, () => control.occurrences);

        // a path that is no event of the list does nothing
        Act(w, boss, force, "forceevent", ("type", UiValue.Of("/mob/living/carbon/human")), ("announce", UiValue.Of(false)));
        Act(w, boss, force, "forceevent", ("type", UiValue.Of("/datum/round_event_control/no_such_event")), ("announce", UiValue.Of(false)));
        Act(w, boss, force, "forceevent", ("type", UiValue.Of(7)), ("announce", UiValue.Of(false)));
        Assert.Equal(before, In(w, () => control.occurrences));

        Act(w, boss, force, "forceevent", ("type", UiValue.Of(type)), ("announce", UiValue.Of(false)));
        Assert.Equal(before + 1, In(w, () => control.occurrences));

        // blocking sets the flag and sends the list again with it
        Act(w, boss, force, "toggleevent", ("type", UiValue.Of(type)));
        Assert.True(In(w, () => Dm.truthy(control.admin_disabled)));
        Assert.True(Window(boss, "ForceEvent").Merged.Get("events").Items.Single(e => e.Get("type").Text == type).Get("disabled").Truthy);
        Act(w, boss, force, "toggleevent", ("type", UiValue.Of(type)));
        Assert.False(In(w, () => Dm.truthy(control.admin_disabled)));
    }

    [Fact]
    public void An_event_with_options_asks_the_admin_for_them()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        boss.Session.DevCommand("admin-verb force_event");
        w.Run(Second);
        UiWindowState force = Window(boss, "ForceEvent");
        Assert.True(force.Merged.Get("events").Items.Single(e => e.Get("type").Text == "/datum/round_event_control/falsealarm").Get("has_customization").Truthy);
        datum_round_event_control control = Control(w, typeof(datum_round_event_control_falsealarm));
        float before = In(w, () => control.occurrences);

        // the false alarm's list of fakes: picking the first option runs the event as it would run by itself
        Act(w, boss, force, "forceevent", ("type", UiValue.Of("/datum/round_event_control/falsealarm")), ("announce", UiValue.Of(false)));
        Assert.Equal(before, In(w, () => control.occurrences));
        Submit(w, boss, "ListInputWindow", UiValue.Of("Random Fake Event"));
        w.Run(Second);
        Assert.Equal(before + 1, In(w, () => control.occurrences));
    }

    [Fact]
    public void A_command_report_reaches_the_players_and_the_command_name_is_restored()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        boss.Session.DevCommand("admin-verb create_command_report");
        w.Run(Second);
        UiWindowState window = Window(boss, "CommandReport");
        Assert.NotNull(window);
        Assert.Contains(window.Merged.Get("command_name_presets").Items, i => i.Text == "The Syndicate");

        Act(w, boss, window, "update_command_name", ("updated_name", UiValue.Of("The Syndicate")));
        Act(w, boss, window, "set_subheader", ("new_subheader", UiValue.Of("Subheader of the test")));
        // a sound the window does not list and a report over the limit are refused
        Act(w, boss, window, "set_report_sound", ("picked_sound", UiValue.Of("sound/misc/some_file.ogg")));
        Assert.Equal("default_announcement", Window(boss, "CommandReport").Merged.Get("played_sound").Text);
        Act(w, boss, window, "submit_report", ("report", UiValue.Of(new string('x', 20000))));
        Assert.False(Heard(plebChat, "xxxxxxxxxx"));

        Act(w, boss, window, "submit_report", ("report", UiValue.Of("The body of the test report")));
        w.Run(Second);
        Assert.True(Heard(plebChat, "The body of the test report"));
        Assert.True(Heard(plebChat, "Subheader of the test"));
        Assert.Equal("Central Command", In(w, () => Dm.str(command_name())));

        // Change Command Name
        boss.Session.DevCommand("admin-verb change_command_name");
        w.Run(Second / 2);
        Submit(w, boss, "TextInputModal", UiValue.Of("Test Command"));
        Assert.Equal("Test Command", In(w, () => Dm.str(command_name())));
    }

    [Fact]
    public void Set_security_level_changes_the_level()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        Assert.Equal("green", In(w, () => SSsecurity_level.current_security_level.name));
        boss.Session.DevCommand("admin-verb change_sec_level");
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of("blue"));
        w.Run(Second);
        Assert.Equal("blue", In(w, () => SSsecurity_level.current_security_level.name));
        Assert.True(Heard(plebChat, "blue"));
    }

    [Fact]
    public void Run_weather_starts_a_weather_and_stop_weather_ends_it()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        int z = In(w, () => (int)get_turf(w.MobOf(boss)).z);
        Assert.Equal(0, In(w, () => Dm.length(SSweather.processing)));

        boss.Session.DevCommand("admin-verb run_weather");
        w.Run(Second / 2);
        Submit(w, boss, "ListInputWindow", UiValue.Of("/datum/weather/floor_is_lava"));
        Submit(w, boss, "NumberInputModal", UiValue.Of(z));
        Choose(w, boss, "Default");
        w.Run(Second);
        Assert.Equal(1, In(w, () => Dm.length(SSweather.processing)));

        boss.Session.DevCommand("admin-verb stop_weather");
        w.Run(2 * Second);
        Assert.Equal(0, In(w, () => Dm.length(SSweather.processing)));
    }

    [Fact]
    public void The_secrets_panel_runs_its_buttons_for_the_rights_of_the_admin()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> bossChat = Listen(boss);
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);

        // a moderator has no R_FUN: the fun buttons do nothing for them, the plain ones work
        mod.Session.DevCommand("admin-verb secrets");
        w.Run(Second);
        UiWindowState modWindow = Window(mod, "Secrets");
        Assert.NotNull(modWindow);
        Assert.False(modWindow.Merged.Get("is_funmin").Truthy);
        Act(w, mod, modWindow, "massbraindamage");
        Assert.Equal(0f, In(w, () => Dm.num(plebMob.get_organ_loss(ORGAN_SLOT_BRAIN))));
        Act(w, mod, modWindow, "set_name");
        Submit(w, mod, "TextInputModal", UiValue.Of("Moderated Station"));
        Assert.Equal("Moderated Station", In(w, () => Dm.str(station_name())));

        boss.Session.DevCommand("admin-verb secrets");
        w.Run(Second);
        UiWindowState bossWindow = Window(boss, "Secrets");
        Assert.True(bossWindow.Merged.Get("is_funmin").Truthy);
        Assert.True(bossWindow.Merged.Get("is_debugger").Truthy);

        // Everyone gets brain damage
        Act(w, boss, bossWindow, "massbraindamage");
        Assert.True(In(w, () => Dm.num(plebMob.get_organ_loss(ORGAN_SLOT_BRAIN))) >= 60f);

        // Change Bomb Cap
        Act(w, boss, bossWindow, "changebombcap");
        Submit(w, boss, "NumberInputModal", UiValue.Of(20));
        Assert.Equal(20f, In(w, () => GLOB.MAX_EX_LIGHT_RANGE));

        // Change all maintenance doors to brig access only: a maintenance door made for it goes from tunnels access to the brig's
        obj_machinery_door_airlock_maintenance door = In(w, () =>
        {
            turf at = get_turf(w.MobOf(boss));
            var made = Dm.@new<obj_machinery_door_airlock_maintenance>(Builtins.locate(at.x + 2, at.y, at.z));
            made.req_access = Dm.list(ACCESS_MAINT_TUNNELS);
            return made;
        });
        w.Run(Second / 2);
        Act(w, boss, bossWindow, "maint_access_brig");
        Assert.Equal(new object[] { ACCESS_BRIG }, In(w, () => Dm.each(door.req_access).ToArray()));
        Assert.Empty(In(w, () => Dm.each(door.req_one_access).ToArray()));

        // a button whose system is not translated tells the admin
        Act(w, boss, bossWindow, "guns");
        Assert.True(Heard(bossChat, "Summon Guns is not ported yet"));
    }

    [Fact]
    public void An_open_window_does_nothing_after_its_admin_deadmins()
    {
        using var w = new RealHeadlessWorld(config: Config());
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        List<ServerText> plebChat = Listen(pleb);
        w.Run(4 * Second);
        var plebMob = (mob_living_carbon_human)w.MobOf(pleb);
        boss.Session.DevCommand("admin-verb force_event");
        boss.Session.DevCommand("admin-verb secrets");
        boss.Session.DevCommand("admin-verb create_command_report");
        w.Run(Second);
        UiWindowState force = Window(boss, "ForceEvent");
        UiWindowState secrets = Window(boss, "Secrets");
        UiWindowState report = Window(boss, "CommandReport");
        Assert.NotNull(force);
        Assert.NotNull(secrets);
        Assert.NotNull(report);
        datum_round_event_control control = Control(w, typeof(datum_round_event_control_bureaucratic_error));
        float before = In(w, () => control.occurrences);

        boss.Session.DevCommand("admin-verb deadmin");
        w.Run(Second);
        Assert.Null(In(w, () => ((client)GLOB.directory["boss"]).holder));
        boss.Session.UiAct(force.Window, "forceevent", Params(("type", UiValue.Of("/datum/round_event_control/bureaucratic_error")), ("announce", UiValue.Of(false))));
        boss.Session.UiAct(force.Window, "toggleevent", Params(("type", UiValue.Of("/datum/round_event_control/bureaucratic_error"))));
        boss.Session.UiAct(secrets.Window, "massbraindamage", Params());
        boss.Session.UiAct(report.Window, "submit_report", Params(("report", UiValue.Of("A report after the deadmin"))));
        w.Run(Second);
        Assert.Equal(before, In(w, () => control.occurrences));
        Assert.False(In(w, () => Dm.truthy(control.admin_disabled)));
        Assert.Equal(0f, In(w, () => Dm.num(plebMob.get_organ_loss(ORGAN_SLOT_BRAIN))));
        Assert.False(Heard(plebChat, "A report after the deadmin"));
    }
}
