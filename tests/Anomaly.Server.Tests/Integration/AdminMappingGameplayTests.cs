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
/// tg's mapping verbs (code/modules/admin/verbs/mapping.dm, map_template_loadverb.dm, fix_air.dm, machine_upgrade.dm, light_debug.dm,
/// the Load Away Mission and Lazy Template verbs and the Nature map generator test) as admins use them on a real server: the console's
/// admin-verb command, the prompts' windows and the browse() pages.
/// </summary>
public sealed class AdminMappingGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminmapping-" + Guid.NewGuid().ToString("N"));

    public AdminMappingGameplayTests()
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

            Name = Funner
            Include = FUN
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nDbg = Debugger\nFun = Funner\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(int room = 24) => new()
    {
        Seed = 7, RoomWidth = room, RoomHeight = room, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Page(UiWindowState window) => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));

    // the browse() page that has the text (a raw browse() has no title of its own to find it by)
    private static UiWindowState Browse(RealHeadlessWorld.Player p, string text) => p.Session.Replica.UiWindows.Values
        .FirstOrDefault(v => v.Interface == Limits.BrowseUiInterface && Page(v).Contains(text, StringComparison.Ordinal));

    private static string Titles(RealHeadlessWorld w, RealHeadlessWorld.Player p) => string.Join(" | ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface + ":" + v.Title))
        + "\n" + w.Err;

    private static List<UiWindowState> Windows(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.Where(v => v.Interface != "EscapeMenu").ToList();

    private static string Href(string html, string part)
    {
        Match m = Regex.Match(html, "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
        return m.Success ? m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal) : null;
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

    // the world, the host's boss with the mapping verbs shown or not
    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start(bool enable = true, int room = 24)
    {
        var w = new RealHeadlessWorld(config: Config(room));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        if (enable)
            Verb(w, boss, "enable_mapping_verbs");
        return (w, boss, pleb);
    }

    // an open floor turf of the admin's z-level at the offset from the player (the toy room is 24 tiles wide)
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

    // the mob the player's client has now (the avatar the rig keeps is the first body)
    private static mob Now(RealHeadlessWorld w, string ckey) => In(w, () => (GLOB.directory[ckey] as client)?.mob);

    private static int Markers<T>() where T : class => Dm.each<T>(GLOB.all_abstract_markers).Count();

    [Fact]
    public void The_mapping_verbs_are_hidden_until_enabled_and_hidden_again()
    {
        var (w, boss, pleb) = Start(enable: false);
        using (w)
        {
            var chat = Listen(boss);
            client bossClient = In(w, () => w.MobOf(boss).client);
            var camera = In(w, () => (datum_admin_verb)((datum_controller_subsystem_admin_verbs)SSadmin_verbs).admin_verbs_by_type[typeof(datum_admin_verb_camera_view)]);
            var enable = In(w, () => (datum_admin_verb)((datum_controller_subsystem_admin_verbs)SSadmin_verbs).admin_verbs_by_type[typeof(datum_admin_verb_enable_mapping_verbs)]);
            Assert.False(In(w, () => SSadmin_verbs.verify_visibility(bossClient, camera)));
            Assert.True(In(w, () => SSadmin_verbs.verify_visibility(bossClient, enable)));

            // hidden: the verb is refused and does nothing
            Verb(w, boss, "disable_communication");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.say_disabled));
            Assert.True(Heard(chat, "is hidden"), string.Join(" / ", chat.Select(t => t.Html)));

            Verb(w, boss, "enable_mapping_verbs");
            Assert.True(In(w, () => SSadmin_verbs.verify_visibility(bossClient, camera)));
            Verb(w, boss, "disable_communication");
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.say_disabled));
            Assert.True(Heard(chat, "killing all communication methods"));
            Verb(w, boss, "disable_communication");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.say_disabled));
            Assert.True(Heard(chat, "restoring all communication methods"));

            // Disable Mapping Verbs hides them again
            Verb(w, boss, "disable_mapping_verbs");
            Assert.False(In(w, () => SSadmin_verbs.verify_visibility(bossClient, camera)));
            chat.Clear();
            Verb(w, boss, "disable_communication");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.say_disabled));
            Assert.True(Heard(chat, "is hidden"));
            Assert.Empty(Windows(pleb));
        }
    }

    [Fact]
    public void Each_verb_is_refused_to_a_rank_without_its_right()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Join("Mod");
            RealHeadlessWorld.Player dbg = w.Join("Dbg");
            RealHeadlessWorld.Player fun = w.Join("Fun");
            w.Run(Second);
            Verb(w, dbg, "enable_mapping_verbs");
            var bossChat = Listen(boss);
            string[] debugVerbs =
            {
                "camera_view", "sec_camera_report", "intercom_view", "show_map_reports", "cmd_show_at_list", "cmd_show_at_markers", "count_objects_on_z_level",
                "count_objects_all", "disable_communication", "create_mapping_job_icons", "debug_z_levels", "station_food_debug", "station_stack_debug",
                "check_for_obstructed_atmospherics", "modify_lights", "visualize_lights", "map_template_load", "map_template_upload",
                "debug_nature_map_generator", "machine_upgrade Boss", "enable_mapping_verbs",
            };

            // a player and a moderator (R_ADMIN) have none of the debug rights: no window, no prompt, nothing changed
            foreach (RealHeadlessWorld.Player p in new[] { pleb, mod, fun })
            {
                foreach (string verb in debugVerbs)
                    p.Session.DevCommand("admin-verb " + verb);
                w.Run(Second);
                Assert.False(Prompted(p), p.Name);
                Assert.Empty(Windows(p));
            }
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.say_disabled));
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.light_debug_enabled));
            Assert.Equal(0, In(w, () => Dm.each<turf>(Dm.world).Count(t => Dm.truthy(t.maptext))));

            // R_ADMIN alone: Fix Air and the Lazy Template loader; R_FUN alone: Load Away Mission; R_DEBUG alone: neither Fix Air nor the others
            foreach (RealHeadlessWorld.Player p in new[] { pleb, dbg, fun })
            {
                p.Session.DevCommand("admin-verb fix_air Boss 2");
                p.Session.DevCommand("admin-verb load_lazy_template");
            }
            dbg.Session.DevCommand("admin-verb load_away_mission");
            mod.Session.DevCommand("admin-verb load_away_mission");
            w.Run(Second);
            Assert.False(Heard(bossChat, "fixed air with range"));
            foreach (RealHeadlessWorld.Player p in new[] { pleb, dbg, fun, mod })
                Assert.Empty(Windows(p));

            Verb(w, mod, "load_lazy_template");
            Assert.NotNull(Window(mod, "ListInputWindow"));
            Verb(w, fun, "load_away_mission");
            Assert.NotNull(Window(fun, "AlertModal"));
            Verb(w, dbg, "debug_nature_map_generator");
            Assert.NotNull(Window(dbg, "TextInputModal"));
        }
    }

    [Fact]
    public void Camera_range_display_marks_the_turfs_the_cameras_see_and_a_second_use_clears_them()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            turf a = Floor(w, boss, 3, 0);
            turf b = Floor(w, boss, 3, 2);
            Assert.NotNull(a);
            Assert.NotNull(b);
            var (camA, camB) = In(w, () => (Dm.@new<obj_machinery_camera>(a), Dm.@new<obj_machinery_camera>(b)));
            In(w, () => { camA.c_tag = "Duplicate tag"; camB.c_tag = "Duplicate tag"; return 0; });
            int Marked() => In(w, () => Dm.each<turf>(Dm.world).Count(t => Dm.truthy(t.maptext)));
            Assert.Equal(0, Marked());

            Verb(w, boss, "camera_view");
            int marked = Marked();
            Assert.True(marked >= 9, "marked " + marked);
            Assert.Equal("2", In(w, () => Dm.each<turf>(Dm.world).First(t => t == a).maptext is string s && s.Contains('2', StringComparison.Ordinal) ? "2" : a.maptext));

            Verb(w, boss, "camera_view");
            Assert.Equal(0, Marked());

            // the report finds the two cameras of one tag, and cameras that stand free of a wall
            Verb(w, boss, "sec_camera_report");
            UiWindowState report = Browse(boss, "Camera Abnormalities Report");
            Assert.NotNull(report);
            Assert.Contains("c_tag match for cameras", Page(report), StringComparison.Ordinal);
            Assert.Contains("Duplicate tag", Page(report), StringComparison.Ordinal);
            Assert.Contains("Camera not connected to wall", Page(report), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Intercom_range_display_marks_the_tiles_the_intercom_covers_and_a_second_use_clears_them()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            turf t = Floor(w, boss, 4, 1);
            In(w, () => Dm.@new<obj_item_radio_intercom>(t));
            w.Run(Second);
            Assert.True(In(w, () => Dm.each(GLOB.all_radios).Any()), "the intercom is not in the radio lists");
            Assert.Equal(0, In(w, () => Markers<obj_effect_abstract_marker_intercom>()));

            Verb(w, boss, "intercom_view");
            int markers = In(w, () => Markers<obj_effect_abstract_marker_intercom>());
            Assert.True(markers >= 9, "markers " + markers);
            Assert.Equal(markers, In(w, () => Dm.each<obj_effect_abstract_marker_intercom>(GLOB.all_abstract_markers).Select(m => get_turf(m)).Distinct().Count()));

            Verb(w, boss, "intercom_view");
            Assert.Equal(0, In(w, () => Markers<obj_effect_abstract_marker_intercom>()));
        }
    }

    [Fact]
    public void Roundstart_active_turfs_are_listed_and_marked_and_map_reports_open_from_their_link()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            turf t1 = Floor(w, boss, 2, 0);
            turf t2 = Floor(w, boss, 2, 3);
            In(w, () => { GLOB.active_turfs_startlist.Add(t1); GLOB.active_turfs_startlist.Add(t2); return 0; });

            Verb(w, boss, "cmd_show_at_list");
            Assert.NotNull(Browse(boss, "Coordinate list of Active Turfs at Roundstart"));

            Verb(w, boss, "cmd_show_at_markers");
            Assert.True(Heard(chat, "2 AT markers placed"), string.Join(" / ", chat.Select(t => t.Html)));
            Assert.Equal(2, In(w, () => Markers<obj_effect_abstract_marker_at>()));
            Verb(w, boss, "cmd_show_at_markers");
            Assert.True(Heard(chat, "2 AT markers removed"));
            Assert.Equal(0, In(w, () => Markers<obj_effect_abstract_marker_at>()));

            // a report of a map file: the list shows it, its link opens the page
            In(w, () =>
            {
                var report = Dm.@new<datum_map_report>();
                report.tag = "mapreport_1";
                report.original_path = "maps/test_map.dmm";
                report.bad_paths["/obj/not_a_thing"] = Dm.list("a", "b");
                return 0;
            });
            Verb(w, boss, "show_map_reports");
            UiWindowState list = Browse(boss, "List of all map reports");
            Assert.NotNull(list);
            Assert.Contains("mapreport_1", Page(list), StringComparison.Ordinal);
            string link = Href(Page(list), "show=1");
            Assert.NotNull(link);
            Assert.True(boss.Session.Topic(link));
            w.Run(Second);
            UiWindowState shown = Browse(boss, "Report for map file maps/test_map.dmm");
            Assert.True(shown != null, Titles(w, boss));
            Assert.Contains("Bad paths", Page(shown), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Count_objects_reports_the_planted_count_and_the_counting_prompts_check_what_they_are_given()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            turf here = Floor(w, boss, 2, 1);
            In(w, () => { for (int i = 0; i < 3; i++) Dm.@new<obj_item_bikehorn>(here); return 0; });
            int horns = In(w, () => Dm.each<obj_item_bikehorn>(Dm.world).Count());
            Assert.True(horns >= 3);
            int z = In(w, () => (int)here.z);

            Verb(w, boss, "count_objects_on_z_level");
            Submit(w, boss, "TextInputModal", UiValue.Of(z.ToString()));
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/bikehorn"));
            w.Run(Second);
            Assert.True(Heard(chat, $"There are {horns} objects of type /obj/item/bikehorn on z-level {z}"), string.Join(" / ", chat.Select(t => t.Html)));

            chat.Clear();
            Verb(w, boss, "count_objects_all");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/bikehorn"));
            w.Run(Second);
            Assert.True(Heard(chat, $"There are {horns} objects of type /obj/item/bikehorn in the game world"));

            // a z-level that is no number ends the verb before it asks for a path; a path that does not exist says nothing
            chat.Clear();
            Verb(w, boss, "count_objects_on_z_level");
            Submit(w, boss, "TextInputModal", UiValue.Of("abc"));
            w.Run(Second);
            Assert.False(Prompted(boss));
            Verb(w, boss, "count_objects_all");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/not/a/real/thing"));
            w.Run(Second);
            Assert.False(Heard(chat, "There are"));
        }
    }

    [Fact]
    public void Debug_z_levels_lists_the_levels_of_the_world()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            Verb(w, boss, "debug_z_levels");
            int maxz = In(w, () => (int)Dm.world.maxz);
            Assert.True(Heard(chat, "<b>World</b>"), string.Join(" / ", chat.Select(t => t.Html)) + w.Err);
            for (int z = 1; z <= maxz; z++)
                Assert.True(Heard(chat, $"<b>{z}</b>:"), "z " + z);
            Assert.Contains("<b>World</b>", In(w, () => gather_z_level_information(append_grid: true)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Obstructed_atmospherics_finds_a_thing_on_a_vent_and_says_so_when_there_is_none()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            Verb(w, boss, "check_for_obstructed_atmospherics");
            Assert.True(Heard(chat, "No obstructions detected"), string.Join(" / ", chat.Select(t => t.Html)));

            // the check looks at the first object of the tile: the horn is first, the vent on top of it
            turf t = Floor(w, boss, 3, 2);
            var horn = In(w, () => { var h = Dm.@new<obj_item_bikehorn>(t); Dm.@new<obj_machinery_atmospherics_components_unary_vent_pump>(t); return h; });
            chat.Clear();
            Verb(w, boss, "check_for_obstructed_atmospherics");
            UiWindowState page = Browse(boss, "obstruct an atmospherics machine");
            Assert.True(page != null, Titles(w, boss));
            Assert.Contains("There is an obstruction on top of an atmospherics machine at", Page(page), StringComparison.Ordinal);

            In(w, () => { qdel(horn); return 0; });
            w.Run(Second);
            chat.Clear();
            Verb(w, boss, "check_for_obstructed_atmospherics");
            Assert.True(Heard(chat, "No obstructions detected"));
        }
    }

    [Fact]
    public void Fix_air_restores_the_air_and_the_temperature_within_its_radius_and_refuses_a_radius_out_of_bounds()
    {
        var (w, boss, pleb) = Start();
        using (w)
        {
            var chat = Listen(boss);
            turf near = In(w, () => get_turf(w.MobOf(pleb)) as turf);
            turf far = Floor(w, pleb, 8, 0);
            Assert.NotNull(near);
            Assert.NotNull(far);
            Assert.True(In(w, () => MathF.Max(MathF.Abs(far.x - near.x), MathF.Abs(far.y - near.y))) > 4);
            float Pressure(turf t) => In(w, () => Dm.num(((turf_open)t).air.return_pressure()));
            float Temperature(turf t) => In(w, () => Dm.num(t.temperature));
            In(w, () =>
            {
                ((turf_open)near).air.remove_ratio(1);
                near.temperature = 5;
                far.temperature = 5;
                return 0;
            });
            Assert.True(Pressure(near) < 1);

            // out of bounds: refused, nothing told to the admins and nothing changed
            Verb(w, boss, "fix_air Pleb 31");
            Verb(w, boss, "fix_air Pleb -1");
            Assert.False(Heard(chat, "fixed air with range"));
            Assert.Equal(5, Temperature(near));

            Verb(w, boss, "fix_air Pleb 2");
            Assert.True(Heard(chat, "fixed air with range 2"), string.Join(" / ", chat.Select(t => t.Html)));
            Assert.True(Pressure(near) > 90, "pressure " + Pressure(near));
            Assert.True(Temperature(near) > 250, "temperature " + Temperature(near));
            Assert.Equal(5, Temperature(far)); // beyond the radius
        }
    }

    [Fact]
    public void Tweak_component_ratings_sets_the_rating_of_the_parts_of_a_machine_within_its_bounds()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            turf t = Floor(w, boss, 3, 1);
            (obj_machinery machine, obj_item_stock_parts part, long id) = In(w, () =>
            {
                var m = Dm.@new<obj_machinery_recharger>(t);
                var p = Dm.@new<obj_item_stock_parts_capacitor>(null);
                m.component_parts = Dm.list(p);
                return ((obj_machinery)m, (obj_item_stock_parts)p, (long)m.dm_id);
            });
            Assert.Equal(1f, In(w, () => part.rating ?? 0));

            // a rating over the prompt's bound is refused and the prompt asks again, a rating inside it is set
            Verb(w, boss, "machine_upgrade #" + id);
            Submit(w, boss, "NumberInputModal", UiValue.Of(99));
            w.Run(Second);
            Assert.Equal(1f, In(w, () => part.rating ?? 0));
            Assert.NotNull(Window(boss, "NumberInputModal")); // the prompt keeps asking
            Submit(w, boss, "NumberInputModal", UiValue.Of(3));
            w.Run(Second);
            Assert.Equal(3f, In(w, () => part.rating ?? 0));
            Assert.False(Prompted(boss));
        }
    }

    [Fact]
    public void AGhost_ghostizes_an_admin_keeps_the_body_for_them_and_takes_them_back()
    {
        var (w, boss, pleb) = Start(enable: false);
        using (w)
        {
            mob body = Now(w, "boss");
            Assert.False(body is mob_dead_observer);

            Verb(w, boss, "admin_ghost");
            mob ghost = Now(w, "boss");
            Assert.IsType<mob_dead_observer>(ghost);
            Assert.Equal("@Boss", In(w, () => body.key));
            Assert.Same(body, In(w, () => ((mob_dead_observer)ghost).mind?.current));
            Assert.True(In(w, () => Dm.truthy(((mob_dead_observer)ghost).can_reenter_corpse)));

            // used again as a ghost it goes back into the body
            Verb(w, boss, "admin_ghost");
            Assert.Same(body, Now(w, "boss"));

            // the ghost can also re-enter by its own verb
            Verb(w, boss, "admin_ghost");
            var again = (mob_dead_observer)Now(w, "boss");
            In(w, () => { again.reenter_corpse(); return 0; });
            w.Run(Second);
            Assert.Same(body, Now(w, "boss"));

            // a player who is no admin is refused
            mob plebBody = Now(w, "pleb");
            Verb(w, pleb, "admin_ghost");
            Assert.Same(plebBody, Now(w, "pleb"));
        }
    }

    [Fact]
    public void AGhost_is_refused_in_the_lobby()
    {
        var config = new ServerConfig
        {
            Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
            DevCommands = false, ConfigFile = Config().ConfigFile, Lobby = true,
        };
        using var w = new RealHeadlessWorld(config: config);
        RealHeadlessWorld.Player boss = w.Join("Boss");
        w.Run(4 * Second);
        var chat = Listen(boss);
        mob before = Now(w, "boss");
        Assert.True(In(w, () => isnewplayer(before)));
        Verb(w, boss, "admin_ghost");
        Assert.Same(before, Now(w, "boss"));
        Assert.True(Heard(chat, "Can't admin-ghost whilst in the lobby"), string.Join(" / ", chat.Select(x => x.Html)));
    }

    [Fact]
    public void The_player_panel_and_the_fax_panel_follow_buttons_make_the_admin_a_ghost()
    {
        var (w, boss, pleb) = Start(enable: false);
        using (w)
        {
            string plebRef = In(w, () => Dm.@ref(w.MobOf(pleb)));
            Verb(w, boss, "cmd_player_panel");
            UiWindowState list = Window(boss, "PlayersPanel");
            Assert.NotNull(list);
            Act(w, boss, list, "follow", ("ref", UiValue.Of(plebRef)));
            Assert.IsType<mob_dead_observer>(Now(w, "boss"));

            Verb(w, boss, "admin_ghost"); // back into the body
            Assert.False(Now(w, "boss") is mob_dead_observer);
            In(w, () =>
            {
                var fax = Dm.@new<obj_machinery_fax>(Floor(w, boss, 1, 0));
                fax.fax_name = "Alpha Fax";
                return 0;
            });
            w.Run(Second);
            Verb(w, boss, "fax_panel");
            UiWindowState panel = Window(boss, "AdminFax");
            Assert.NotNull(panel);
            Act(w, boss, panel, "follow", ("faxName", UiValue.Of("Alpha Fax")));
            Assert.IsType<mob_dead_observer>(Now(w, "boss"));
        }
    }

    [Fact]
    public void Toggle_light_debug_freezes_the_lights_and_leaves_no_state_behind()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            turf t = Floor(w, boss, 3, 0);
            obj_item_bikehorn lamp = In(w, () =>
            {
                var h = Dm.@new<obj_item_bikehorn>(t);
                Waiting.NoSleep(h.set_light(l_range: 3, l_power: 1, l_color: "#ffffff", l_on: Dm.TRUE));
                return h;
            });
            w.Run(Second);
            Assert.NotNull(In(w, () => lamp.light));

            Verb(w, boss, "modify_lights");
            Assert.Equal(Dm.TRUE, In(w, () => GLOB.light_debug_enabled));
            Assert.True(Heard(chat, "total iterated"), string.Join(" / ", chat.Select(x => x.Html)));
            Assert.True(In(w, () => HAS_TRAIT(lamp, TRAIT_LIGHTING_DEBUGGED)));
            Assert.True(In(w, () => Dm.truthy(Dm.bitand(lamp.light_flags, LIGHT_FROZEN))));
            Assert.True(In(w, () => GLOB.light_debugged_atoms.len) >= 1);

            // a light made while the debugger is on is debugged too
            obj_item_bikehorn late = In(w, () =>
            {
                var h = Dm.@new<obj_item_bikehorn>(Floor(w, boss, 3, 2));
                Waiting.NoSleep(h.set_light(l_range: 2, l_power: 1, l_color: "#ffffff", l_on: Dm.TRUE));
                return h;
            });
            w.Run(Second);
            Assert.True(In(w, () => HAS_TRAIT(late, TRAIT_LIGHTING_DEBUGGED)));

            Verb(w, boss, "modify_lights");
            Assert.Equal(Dm.FALSE, In(w, () => GLOB.light_debug_enabled));
            Assert.False(In(w, () => HAS_TRAIT(late, TRAIT_LIGHTING_DEBUGGED)));
            Assert.False(In(w, () => HAS_TRAIT(lamp, TRAIT_LIGHTING_DEBUGGED)));
            Assert.False(In(w, () => Dm.truthy(Dm.bitand(lamp.light_flags, LIGHT_FROZEN))));
            Assert.Equal(0, In(w, () => (int)GLOB.light_debugged_atoms.len));
            Assert.Equal(0, In(w, () => Dm.each<atom>(Dm.world).Count(a => HAS_TRAIT(a, TRAIT_LIGHTING_DEBUGGED))));
        }
    }

    [Fact]
    public void Visualize_lighting_corners_draws_a_marker_on_the_turfs_with_corners()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            // the toy room has no lit areas, so no corners: one is made at the corner of a tile
            turf t = Floor(w, boss, 3, 1);
            In(w, () => { Waiting.NoSleep(Dm.new_async(typeof(datum_lighting_corner), t.x, t.y, t.z)); return 0; });
            Assert.True(In(w, () => Dm.each<datum_lighting_corner>().Any()), "no lighting corner was made");
            int runtimes = Regex.Matches(w.Err.ToString(), "runtime at tick").Count;
            int Overlaid() => In(w, () => Dm.each<turf>(Dm.world).Count(x => x.overlays != null && x.overlays.len > 0));
            int before = Overlaid();
            Verb(w, boss, "visualize_lights");
            Assert.True(Overlaid() > before, $"overlays {before} -> {Overlaid()}");
            Assert.Equal(runtimes, Regex.Matches(w.Err.ToString(), "runtime at tick").Count);
        }
    }

    [Fact]
    public void The_verbs_of_systems_this_game_does_not_have_say_so()
    {
        var (w, boss, _) = Start();
        using (w)
        {
            var chat = Listen(boss);
            Verb(w, boss, "create_mapping_job_icons");
            Assert.True(Heard(chat, "builds a .dmi of the DM project"));
            Verb(w, boss, "map_template_upload");
            Assert.True(Heard(chat, "not a file from an admin's computer") || Heard(chat, "Map Template - Upload is not available"));
            // tg's TESTING build alone has Dirty Varedits
            Assert.Null(In(w, () => ((datum_controller_subsystem_admin_verbs)SSadmin_verbs).admin_verbs_by_type[DmTypes.FromPath("/datum/admin_verb/see_dirty_varedits")]));

            // Load Away Mission: tg's two questions, then the list that has only Custom here (the away missions' maps are not shipped), which says so
            Verb(w, boss, "load_away_mission");
            Choose(w, boss, "Yes"); // no gateway on the station: continue
            Choose(w, boss, "No"); // not secret
            UiWindowState kinds = Window(boss, "ListInputWindow");
            Assert.NotNull(kinds);
            Assert.Single(kinds.Merged.Get("items").Items);
            Submit(w, boss, "ListInputWindow", UiValue.Of("Custom"));
            Assert.True(Heard(chat, "A custom away mission is a file from your computer"));
        }
    }

    [Fact]
    public void Nature_map_generator_refuses_a_region_bigger_than_it_is_tried_on()
    {
        var (w, boss, _) = Start(room: 60); // 3600 tiles: more than the generator takes
        using (w)
        {
            var chat = Listen(boss);
            int z = In(w, () => (int)w.MobOf(boss).z);
            Verb(w, boss, "debug_nature_map_generator");
            Submit(w, boss, "TextInputModal", UiValue.Of($"1;1;{z}"));
            Submit(w, boss, "TextInputModal", UiValue.Of($"{In(w, () => (int)Dm.world.maxx)};{In(w, () => (int)Dm.world.maxy)};{z}"));
            Assert.True(Heard(chat, "more than the generator is tried on at once"), string.Join(" / ", chat.Select(t => t.Html)));
            Assert.False(Prompted(boss));
            Assert.Equal(0, In(w, () => Dm.each<turf_open_floor_grass>(Dm.world).Count()));

            // coordinates that are no three numbers or no turf are refused before anything is made
            chat.Clear();
            Verb(w, boss, "debug_nature_map_generator");
            Submit(w, boss, "TextInputModal", UiValue.Of("1;1"));
            Submit(w, boss, "TextInputModal", UiValue.Of("4;4;" + z));
            Assert.True(Heard(chat, "Invalid Coords"));
            Verb(w, boss, "debug_nature_map_generator");
            Submit(w, boss, "TextInputModal", UiValue.Of("1;1;" + z));
            Submit(w, boss, "TextInputModal", UiValue.Of("9999;9999;" + z));
            Assert.True(Heard(chat, "Invalid Turfs"));
        }
    }

    // a world of the game's own map: its levels are managed, its templates and lazy templates are loadable
    private RealHeadlessWorld MapWorld(string maps, out RealHeadlessWorld.Player boss)
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5, TimeoutSteps = 400 }, new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Map = "multiz_debug", MapsFolder = maps, DevCommands = false,
            ConfigFile = Config().ConfigFile, Lobby = false,
        }, strict: false);
        boss = w.Join("Boss");
        w.Run(4 * Second);
        Verb(w, boss, "enable_mapping_verbs");
        return w;
    }

    [Fact]
    public void On_a_map_world_the_station_counts_the_nature_generator_the_template_and_the_lazy_template_work()
    {
        string maps = MultizDebugBreachTests.RepoMaps();
        if (maps == null)
            return; // the converted maps are not here (tools/convert-maps.sh)
        using RealHeadlessWorld w = MapWorld(maps, out RealHeadlessWorld.Player boss);
        var chat = Listen(boss);
        mob me = w.MobOf(boss);
        (int x, int y, int z) = In(w, () => ((int)me.x, (int)me.y, (int)me.z));
        int Runtimes() => Regex.Matches(w.Err.ToString(), "runtime at tick").Count;
        int runtimes = Runtimes();

        // Debug Z-Levels: the managed levels, with their names and linkage
        Verb(w, boss, "debug_z_levels");
        Assert.True(Heard(chat, $"<b>{z}</b>:"), string.Join(" / ", chat.Select(t => t.Html)));
        Assert.True(Heard(chat, "traits:"));

        // the station counts read the levels of the station trait: this one gets it, a donut and a stack of seven plates are planted
        turf here = Floor(w, boss, 2, 1);
        In(w, () =>
        {
            ((datum_space_level)SSmapping.z_list[here.z]).traits[ZTRAIT_STATION] = Dm.TRUE;
            Dm.@new<obj_item_food_donut_plain>(here);
            var sheets = Dm.@new<obj_item_stack_sheet_iron>(here);
            sheets.amount = 7;
            return 0;
        });
        Verb(w, boss, "station_food_debug");
        UiWindowState food = Browse(boss, "Station Food Count");
        Assert.True(food != null, Titles(w, boss));
        Assert.Contains("/obj/item/food/donut/plain", Page(food), StringComparison.Ordinal);
        Verb(w, boss, "station_stack_debug");
        UiWindowState stacks = Browse(boss, "Station Stack Count");
        Assert.True(stacks != null, Titles(w, boss));
        Assert.Matches(@"/obj/item/stack/sheet/iron</td> <td>\d+</td>", Page(stacks));

        // the nature generator over a small region around the admin: grass turfs, and none outside the region
        int x1 = Math.Max(2, x - 3), y1 = Math.Max(2, y - 3);
        int x2 = x1 + 5, y2 = y1 + 5;
        bool Inside(turf g) => g.z == z && g.x >= x1 && g.x <= x2 && g.y >= y1 && g.y <= y2;
        int Grass(bool inside) => In(w, () => Dm.each<turf_open_floor_grass>(Dm.world).Count(g => Inside(g) == inside));
        int grassIn = Grass(true), grassOut = Grass(false); // the map has grass of its own
        chat.Clear();
        Verb(w, boss, "debug_nature_map_generator");
        Submit(w, boss, "TextInputModal", UiValue.Of($"{x1};{y1};{z}"));
        Submit(w, boss, "TextInputModal", UiValue.Of($"{x2};{y2};{z}"));
        Submit(w, boss, "ListInputWindow", UiValue.Of("None"));
        w.Run(5 * Second);
        Assert.True(Heard(chat, "Generated Region"), string.Join(" / ", chat.Select(t => t.Html)));
        int grass = Grass(true);
        Assert.True(grass >= grassIn + 20, "grass " + grassIn + " -> " + grass + w.Err);
        Assert.Equal(grassOut, Grass(false)); // none outside the region

        // Map Template - Place: the smallest of the game's templates, put where the admin stands
        (string name, int width, int height) = In(w, () =>
        {
            string smallest = null;
            float area = float.MaxValue;
            int sw = 0, sh = 0;
            foreach (object key in Dm.each(SSmapping.map_templates))
            {
                var template = SSmapping.map_templates[key] as datum_map_template;
                float size = Dm.num(template?.width) * Dm.num(template?.height);
                if (template != null && size > 0 && size < area)
                {
                    area = size;
                    smallest = Dm.str(key);
                    sw = (int)Dm.num(template.width);
                    sh = (int)Dm.num(template.height);
                }
            }
            return (smallest, sw, sh);
        });
        Assert.NotNull(name);
        (x, y, z) = In(w, () => ((int)me.x, (int)me.y, (int)me.z));
        string Signature() => In(w, () => string.Join(",", Dm.each<turf>(block(x, y, z, x + width - 1, y + height - 1, z))
            .SelectMany(t => Dm.each<atom>(t.contents).Select(a => a.GetType().Name).Prepend(t.GetType().Name))));
        string before = Signature();
        chat.Clear();
        Verb(w, boss, "map_template_load");
        UiWindowState list = Window(boss, "ListInputWindow");
        Assert.NotNull(list);
        Assert.Contains(list.Merged.Get("items").Items, i => i.Text == name);
        Submit(w, boss, "ListInputWindow", UiValue.Of(name));
        Choose(w, boss, "No"); // not centered: its corner is the admin's tile
        Assert.True(In(w, () => me.client.images.len) > 0); // the green preview is on the admin's screen until the confirm
        Choose(w, boss, "Yes");
        w.Run(5 * Second);
        Assert.True(Heard(chat, "has placed a map template (" + name + ")"), Titles(w, boss) + string.Join(" / ", chat.Select(t => t.Html)));
        Assert.False(Heard(chat, "Failed to place map"));
        Assert.Equal(0, In(w, () => (int)me.client.images.len)); // the preview is gone
        Assert.NotEqual(before, Signature());

        // Load/Jump Lazy Template: the keys, the load and the jump; loaded already, it offers to jump or to load again
        chat.Clear();
        Verb(w, boss, "load_lazy_template");
        UiWindowState keys = Window(boss, "ListInputWindow");
        Assert.NotNull(keys);
        Assert.Contains(keys.Merged.Get("items").Items, i => i.Text == "Nukie Elevator");
        Submit(w, boss, "ListInputWindow", UiValue.Of("Nukie Elevator"));
        Submit(w, boss, "ListInputWindow", UiValue.Of("Yes"));
        w.Run(10 * Second);
        Assert.True(Heard(chat, "has loaded lazy template 'LT_NUKIEELEVATOR'"), Titles(w, boss) + string.Join(" / ", chat.Select(t => t.Html)));
        Assert.True(Heard(chat, "you have been moved to the bottom left of the reservation"));
        Assert.IsType<mob_dead_observer>(Now(w, "boss")); // the admin is made a ghost first, as in tg
        Assert.NotEqual(z, In(w, () => (int)Now(w, "boss").z));
        Verb(w, boss, "load_lazy_template");
        Submit(w, boss, "ListInputWindow", UiValue.Of("Nukie Elevator"));
        Submit(w, boss, "ListInputWindow", UiValue.Of("No"));
        Assert.NotNull(Window(boss, "AlertModal"));
        Assert.Equal(runtimes, Runtimes());
    }
}
