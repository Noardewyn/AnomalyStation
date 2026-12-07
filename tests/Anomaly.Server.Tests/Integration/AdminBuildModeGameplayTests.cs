using System.IO;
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
/// tg's build mode as admins use it on a real server: the Toggle Build Mode Self verb, the buttons on the client's screen, the clicks the client
/// sends (a turf, a thing or a screen object with its mouse button and modifiers) and the prompts the submodes ask.
/// </summary>
public sealed class AdminBuildModeGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminbuild-" + Guid.NewGuid().ToString("N"));

    public AdminBuildModeGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Builder
            Include = BUILD
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nBob = Builder\n");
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

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == @interface);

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

    // a button of the alert a mode asks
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

    private static bool Heard(List<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.Ordinal));

    private (RealHeadlessWorld w, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player bob, RealHeadlessWorld.Player mod, RealHeadlessWorld.Player pleb) Start(int room = 24)
    {
        var w = new RealHeadlessWorld(config: Config(room));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player mod = w.Join("Mod");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        return (w, boss, bob, mod, pleb);
    }

    private static datum_buildmode Bm(RealHeadlessWorld w, string ckey) => In(w, () => (GLOB.directory[ckey] as client)?.click_intercept as datum_buildmode);

    private static client Client(RealHeadlessWorld w, string ckey) => In(w, () => GLOB.directory[ckey] as client);

    private static void Toggle(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        p.Session.DevCommand("admin-verb build_mode_self");
        w.Run(Second);
    }

    private static ClickTarget TurfAt(int x, int y, int z = 1) => new(TargetKind.Turf, 0, x, y, z, 16, 16);

    private static ClickTarget Thing(RealHeadlessWorld w, atom a) => new(TargetKind.Entity, In(w, () => a.dm_id), 0, 0, 0, 16, 16);

    private static ClickTarget Screen(RealHeadlessWorld w, atom a) => new(TargetKind.Screen, In(w, () => a.dm_id), 0, 0, 0, 16, 16);

    private static void Click(RealHeadlessWorld w, RealHeadlessWorld.Player p, ClickTarget target, ClickButton button = ClickButton.Left, ClickModifiers modifiers = ClickModifiers.None)
    {
        Assert.True(p.Session.Click(target, button, modifiers));
        w.Run(Second / 2);
    }

    // fill mode with a type chosen and its first corner selected: the client then holds the corner's selection image
    private static void SelectFillCorner(RealHeadlessWorld w, RealHeadlessWorld.Player p, string ckey)
    {
        SwitchTo(w, p, ckey, typeof(datum_buildmode_mode_fill));
        Configure(w, p, ckey);
        Submit(w, p, "TextInputModal", UiValue.Of("/obj/item/pen"));
        (int x, int y) = Where(w, p);
        Click(w, p, TurfAt(x + 2, y));
        Assert.Equal(1, In(w, () => (int)Dm.length(Client(w, ckey).images)));
    }

    // the mode button of the screen with the mode's type
    private static void SwitchTo(RealHeadlessWorld w, RealHeadlessWorld.Player p, string ckey, Type mode)
    {
        datum_buildmode bm = Bm(w, ckey);
        Click(w, p, Screen(w, In(w, () => bm.modebutton)));
        atom_movable_screen_buildmode_modeswitch button = In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).First(b => b.modetype == mode));
        Click(w, p, Screen(w, button));
        Assert.Equal(mode, In(w, () => bm.mode.GetType()));
    }

    // the right click on the mode button: the mode asks for its settings
    private static void Configure(RealHeadlessWorld w, RealHeadlessWorld.Player p, string ckey)
        => Click(w, p, Screen(w, In(w, () => Bm(w, ckey).modebutton)), ClickButton.Right);

    // the players start apart and a click reaches seven tiles: puts the mob two tiles east of the player
    private static void Near(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob who)
    {
        (int x, int y) = Where(w, p);
        Do(w, () => Waiting.NoSleep(who.forceMove(locate(x + 2, y, 1))));
        w.Run(Second / 4);
    }

    private static turf TurfOf(RealHeadlessWorld w, int x, int y) => In(w, () => locate(x, y, 1));

    private static (int x, int y) Where(RealHeadlessWorld w, RealHeadlessWorld.Player p) => In(w, () => ((int)w.MobOf(p).x, (int)w.MobOf(p).y));

    private static List<T> On<T>(RealHeadlessWorld w, int x, int y) where T : class => In(w, () => Dm.each<T>(locate(x, y, 1).contents).ToList());

    // CentCom's supplypod bay one, the pod storage and the holding lane for the pods in transit: what the pod launcher needs to open
    private static void PodRooms(RealHeadlessWorld w) => Do(w, () =>
    {
        var bay = Dm.@new<area_centcom_central_command_areas_supplypod_loading_one>();
        foreach ((int x, int y) in new[] { (2, 2), (3, 2), (2, 3), (3, 3) })
            set_turf_to_area(locate(x, y, 1), bay);
        var storage = Dm.@new<area_centcom_central_command_areas_supplypod_pod_storage>();
        set_turf_to_area(locate(10, 2, 1), storage);
        var lane = GLOB.areas_by_type[typeof(area_centcom_central_command_areas_supplypod_supplypod_temp_holding)] as area
            ?? Dm.@new<area_centcom_central_command_areas_supplypod_supplypod_temp_holding>();
        set_turf_to_area(locate(1, 1, 1), lane);
        Dm.@new<obj_item_pen>(locate(2, 2, 1));
    });

    [Fact]
    public void The_verb_is_for_the_build_right_and_a_player_cannot_get_build_mode()
    {
        var (w, boss, bob, mod, pleb) = Start();
        using (w)
        {
            // a player has no admin verbs, a moderator (R_ADMIN) lacks R_BUILD: neither gets the hook
            pleb.Session.DevCommand("admin-verb build_mode_self");
            mod.Session.DevCommand("admin-verb build_mode_self");
            w.Run(Second);
            Assert.Null(Bm(w, "pleb"));
            Assert.Null(Bm(w, "mod"));

            // the global proc that the View Variables dropdown and the pod launcher call does not hand it over either
            Do(w, () => togglebuildmode(w.MobOf(pleb)));
            Do(w, () => togglebuildmode(w.MobOf(mod)));
            Assert.Null(Bm(w, "pleb"));
            Assert.Null(Bm(w, "mod"));
            Assert.Equal(0, In(w, () => Dm.each<atom_movable_screen_buildmode>(Client(w, "pleb").screen).Count()));

            // the builder (R_BUILD only) and the host do
            Toggle(w, bob);
            Toggle(w, boss);
            Assert.NotNull(Bm(w, "bob"));
            Assert.NotNull(Bm(w, "boss"));
        }
    }

    [Fact]
    public void Build_mode_puts_its_buttons_on_the_screen_and_takes_them_away()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            List<ServerText> chat = Listen(boss);
            client admin = Client(w, "boss");
            Toggle(w, boss);
            datum_buildmode bm = Bm(w, "boss");
            Assert.NotNull(bm);
            Assert.True(In(w, () => bm.mode is datum_buildmode_mode_basic));
            Assert.Equal(0f, In(w, () => admin.show_popup_menus));
            List<atom_movable_screen_buildmode> buttons = In(w, () => Dm.each_cast<atom_movable_screen_buildmode>(bm.buttons).ToList());
            Assert.Equal(4, buttons.Count);
            Assert.All(buttons, b => Assert.True(In(w, () => Dm.@in(b, admin.screen))));
            // the mode, help, direction and quit buttons are at tg's places: the top left
            Assert.Equal(new[] { "NORTH,WEST", "NORTH,WEST+1", "NORTH,WEST+2", "NORTH,WEST+3" }, In(w, () => buttons.Select(b => b.screen_loc).ToArray()));
            // and the client's screen has them, with the build mode's icon file
            long[] ids = In(w, () => buttons.Select(b => b.dm_id).ToArray());
            Assert.Equal(4, boss.Session.Replica.Screen.Values.Count(e => ids.Contains(e.Id)));

            // the mode button opens the grid of modes (13 are translated: proccall and map export are not), a second click closes it
            Click(w, boss, Screen(w, buttons[0]));
            int modes = In(w, () => (int)Dm.length(bm.modeswitch_buttons));
            Assert.Equal(13, modes);
            Assert.All(In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).ToList()), b => Assert.True(In(w, () => Dm.@in(b, admin.screen))));
            Assert.DoesNotContain(In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).Select(b => b.name).ToList()), n => n is "proccall" or "mapexport");
            Assert.Contains("fill", In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).Select(b => b.name).ToList()));
            // the two submodes that are not translated are listed as deferred
            IReadOnlyList<string> deferred = In(w, () => DmWorldState.Of(w.World).DeferredSites);
            Assert.Contains("code/modules/buildmode/submodes/proccall.dm:2", deferred);
            Assert.Contains("code/modules/buildmode/submodes/map_export.dm:2", deferred);
            // the first button of the grid is a tile and a half below the corner, as tg's offsets
            Assert.Equal("NORTH:-48,WEST:16", In(w, () => (Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).First()).screen_loc));
            Click(w, boss, Screen(w, buttons[0]));
            Assert.All(In(w, () => Dm.each_cast<atom_movable_screen_buildmode_modeswitch>(bm.modeswitch_buttons).ToList()), b => Assert.False(In(w, () => Dm.@in(b, admin.screen))));

            // help prints the mode's keys
            Click(w, boss, Screen(w, buttons[1]));
            Assert.True(Heard(chat, "Construct / Upgrade"));

            // the direction button opens the eight directions; one of them sets the build direction and closes the list
            Click(w, boss, Screen(w, buttons[2]));
            List<atom_movable_screen_buildmode_dirswitch> dirs = In(w, () => Dm.each_cast<atom_movable_screen_buildmode_dirswitch>(bm.dirswitch_buttons).ToList());
            Assert.Equal(8, dirs.Count);
            atom_movable_screen_buildmode_dirswitch east = dirs.First(d => In(w, () => d.dir == Dm.EAST));
            Assert.Equal("east", In(w, () => east.name));
            Click(w, boss, Screen(w, east));
            Assert.Equal(Dm.EAST, In(w, () => bm.build_dir));
            Assert.Equal(Dm.EAST, In(w, () => bm.dirbutton.dir));
            Assert.All(dirs, d => Assert.False(In(w, () => Dm.@in(d, admin.screen))));

            // the quit button ends it: the buttons, the hook and a selected corner's image are gone
            SelectFillCorner(w, boss, "boss");
            Click(w, boss, Screen(w, buttons[3]));
            Assert.Null(Bm(w, "boss"));
            Assert.Equal(0, In(w, () => (int)Dm.length(admin.images)));
            Assert.Equal(1f, In(w, () => admin.show_popup_menus));
            Assert.All(buttons, b => Assert.False(In(w, () => Dm.@in(b, admin.screen))));

            // the verb toggles it on and off
            Toggle(w, boss);
            Assert.NotNull(Bm(w, "boss"));
            Toggle(w, boss);
            Assert.Null(Bm(w, "boss"));
            Assert.Equal(0, In(w, () => Dm.each<atom_movable_screen_buildmode>(admin.screen).Count()));
        }
    }

    [Fact]
    public void Basic_mode_builds_up_a_turf_with_a_left_click_and_takes_it_down_with_a_right_click()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            (int bx, int by) = Where(w, boss);
            int x = bx + 3, y = by;
            turf tile = In(w, () => (turf)Waiting.NoSleep(locate(x, y, 1).ChangeTurf(typeof(turf_open_floor_plating))));

            // plating becomes a floor, a floor a wall, a wall a reinforced wall
            Click(w, boss, TurfAt(x, y));
            Assert.IsType<turf_open_floor_iron>(TurfOf(w, x, y));
            Click(w, boss, TurfAt(x, y));
            Assert.IsType<turf_closed_wall>(TurfOf(w, x, y));
            Click(w, boss, TurfAt(x, y));
            Assert.IsType<turf_closed_wall_r_wall>(TurfOf(w, x, y));
            // a right click scrapes the top layer away: the walls stood on the floor, which is what shows again
            Click(w, boss, TurfAt(x, y), ClickButton.Right);
            Assert.IsType<turf_open_floor_iron>(TurfOf(w, x, y));

            // alt and left on a turf: an airlock; ctrl and left: a reinforced window facing the build direction
            Waiting.NoSleep(In(w, () => TurfOf(w, x, y).ChangeTurf(typeof(turf_open_floor_iron))));
            Click(w, boss, TurfAt(x, y), ClickButton.Left, ClickModifiers.Alt);
            Assert.Single(On<obj_machinery_door_airlock>(w, x, y));
            Click(w, boss, TurfAt(x, y), ClickButton.Left, ClickModifiers.Ctrl);
            Assert.Single(On<obj_structure_window_reinforced>(w, x, y));
            Assert.Equal(Dm.SOUTH, In(w, () => On<obj_structure_window_reinforced>(w, x, y)[0].dir));
            // a right click on an object deletes it
            obj_machinery_door_airlock door = On<obj_machinery_door_airlock>(w, x, y)[0];
            Click(w, boss, Thing(w, door), ClickButton.Right);
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(door)));
        }
    }

    [Fact]
    public void Advanced_mode_builds_the_chosen_type_facing_the_build_direction_and_refuses_forged_paths()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_advanced));
            (int bx, int by) = Where(w, boss);
            int x = bx + 3, y = by;

            // nothing chosen yet
            List<ServerText> chat = Listen(boss);
            Click(w, boss, TurfAt(x, y));
            Assert.True(Heard(chat, "Select object type first."));
            Assert.Empty(On<obj_item_bikehorn>(w, x, y));

            // a datum that is no atom, an area and a stand-in type are not paths to build
            foreach (string forged in new[] { "/datum/admins", "/area/space", "/obj/structure/closet/crate/necropolis/tendril/magic" })
            {
                Configure(w, boss, "boss");
                Submit(w, boss, "TextInputModal", UiValue.Of(forged));
                if (Window(boss, "AlertModal") != null)
                    Choose(w, boss, "Ok");
                else
                    foreach (string prompt in new[] { "ListInputWindow" })
                        if (Window(boss, prompt) != null)
                            Act(w, boss, Window(boss, prompt), "cancel");
                Assert.True(In(w, () => !Dm.truthy(((datum_buildmode_mode_advanced)Bm(w, "boss").mode).objholder) || buildable_stand(Bm(w, "boss"))), forged);
            }
            Click(w, boss, TurfAt(x, y));
            Assert.Empty(On<obj_item_bikehorn>(w, x, y));

            // a real path: the preview shows on the screen and the next click builds one facing south
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/bikehorn"));
            Assert.Equal(typeof(obj_item_bikehorn), In(w, () => ((datum_buildmode_mode_advanced)Bm(w, "boss").mode).objholder));
            Assert.True(In(w, () => Bm(w, "boss").preview != null && Dm.@in(Bm(w, "boss").preview, Client(w, "boss").screen)));
            Click(w, boss, TurfAt(x, y));
            List<obj_item_bikehorn> horns = On<obj_item_bikehorn>(w, x, y);
            Assert.Single(horns);
            Assert.Equal(Dm.SOUTH, In(w, () => horns[0].dir));

            // another direction
            datum_buildmode bm = Bm(w, "boss");
            Do(w, () => bm.change_dir(Dm.WEST));
            Click(w, boss, TurfAt(x, y));
            Assert.Equal(2, On<obj_item_bikehorn>(w, x, y).Count);
            Assert.Contains(On<obj_item_bikehorn>(w, x, y), h => In(w, () => h.dir == Dm.WEST));

            // a right click deletes the object
            Click(w, boss, Thing(w, horns[0]), ClickButton.Right);
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(horns[0])));

            // alt and left on a thing copies its type: the pen is next
            obj_item_pen pen = In(w, () => Dm.@new<obj_item_pen>(locate(x, y + 1, 1)));
            Click(w, boss, Thing(w, pen), ClickButton.Left, ClickModifiers.Alt);
            Assert.Equal(typeof(obj_item_pen), In(w, () => ((datum_buildmode_mode_advanced)Bm(w, "boss").mode).objholder));
            Click(w, boss, TurfAt(x, y + 1));
            Assert.Equal(2, On<obj_item_pen>(w, x, y + 1).Count);

            // a turf type replaces the turf
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/turf/closed/wall"));
            Click(w, boss, TurfAt(x, y - 1));
            Assert.IsType<turf_closed_wall>(TurfOf(w, x, y - 1));
        }
    }

    // whether the mode holds a path that build mode would build
    private static bool buildable_stand(datum_buildmode bm) => datum_buildmode_mode.buildable_type(((datum_buildmode_mode_advanced)bm.mode).objholder);

    [Fact]
    public void Fill_mode_fills_two_corners_confirms_a_large_region_and_deletes_with_alt()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_fill));
            (int bx, int by) = Where(w, boss);
            int x = bx + 2, y = by <= 12 ? by + 4 : by - 5; // a place the admin does not stand on, within the seven tiles a click reaches

            // no type yet: the click says so and selects nothing
            List<ServerText> chat = Listen(boss);
            Click(w, boss, TurfAt(x, y));
            Assert.True(Heard(chat, "Select an object type first."));
            Assert.Null(In(w, () => ((datum_buildmode_mode_fill)Bm(w, "boss").mode).cornerA));

            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/bikehorn"));
            Assert.Equal(typeof(obj_item_bikehorn), In(w, () => ((datum_buildmode_mode_fill)Bm(w, "boss").mode).objholder));

            // two corners and a third click fill the region: the corners are marked on the client
            Click(w, boss, TurfAt(x, y));
            Assert.Equal(1, In(w, () => (int)Dm.length(Client(w, "boss").images)));
            Click(w, boss, TurfAt(x + 2, y + 1));
            Assert.Equal(2, In(w, () => (int)Dm.length(Client(w, "boss").images)));
            Click(w, boss, TurfAt(x, y));
            for (int dx = 0; dx <= 2; dx++)
                for (int dy = 0; dy <= 1; dy++)
                    Assert.Single(On<obj_item_bikehorn>(w, x + dx, y + dy));
            Assert.Equal(0, In(w, () => (int)Dm.length(Client(w, "boss").images)));

            // a right click cancels a selection
            Click(w, boss, TurfAt(x, y));
            Click(w, boss, TurfAt(x + 1, y), ClickButton.Right);
            Assert.Null(In(w, () => ((datum_buildmode_mode_fill)Bm(w, "boss").mode).cornerA));
            Assert.Equal(0, In(w, () => (int)Dm.length(Client(w, "boss").images)));

            // alt on the third click deletes what is in the region
            Click(w, boss, TurfAt(x, y));
            Click(w, boss, TurfAt(x + 2, y + 1));
            Click(w, boss, TurfAt(x, y), ClickButton.Left, ClickModifiers.Alt);
            for (int dx = 0; dx <= 2; dx++)
                for (int dy = 0; dy <= 1; dy++)
                {
                    Assert.Empty(On<obj_item_bikehorn>(w, x + dx, y + dy));
                    // the scraped-away turfs got AfterChange (not the replaced ones): their adjacency is queued or already worked out, and nothing deleted is queued
                    Assert.True(In(w, () =>
                    {
                        turf t = locate(x + dx, y + dy, 1);
                        return !QDELETED(t) && (Dm.truthy(LAZYLEN(t.atmos_adjacent_turfs)) || Dm.@in(t, SSair.adjacent_rebuild));
                    }), $"turf {x + dx},{y + dy}");
                }
            Assert.DoesNotContain(In(w, () => Dm.each_cast<turf>(SSair.adjacent_rebuild).ToList()), t => In(w, () => QDELETED(t)));
        }
    }

    [Fact]
    public void Fill_mode_asks_to_confirm_a_large_region()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_fill));
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/pen"));

            // 14 x 13 tiles around the admin (the corners are within the seven tiles a click reaches): tg asks to confirm above 150 (13 x 12 here).
            // No leaves the room as it was, Yes fills it
            Do(w, () => Waiting.NoSleep(w.MobOf(boss).forceMove(locate(12, 12, 1))));
            w.Run(Second);
            (int bx, int by) = Where(w, boss);
            (int ax, int ay, int cx, int cy) = (bx - 6, by - 5, bx + 7, by + 7);
            Assert.True(ax >= 1 && ay >= 1 && cx <= 24 && cy <= 24, $"the admin stands at {bx},{by}");
            foreach (string answer in new[] { "No", "Yes" })
            {
                Click(w, boss, TurfAt(ax, ay));
                Click(w, boss, TurfAt(cx, cy));
                Click(w, boss, TurfAt(ax, ay));
                Choose(w, boss, answer);
                Assert.Equal(answer == "Yes" ? 1 : 0, On<obj_item_pen>(w, ax + 5, ay + 5).Count);
            }
            Assert.Single(On<obj_item_pen>(w, cx, cy));
            Assert.Single(On<obj_item_pen>(w, ax, ay));
        }
    }

    [Fact]
    public void Fill_area_edit_and_map_generator_modes_refuse_a_region_of_many_thousands_of_tiles_at_once()
    {
        var (w, boss, _, _, _) = Start(60);
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_fill));
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/pen"));
            List<ServerText> chat = Listen(boss);
            (int bx, int by) = Where(w, boss);

            // the corners are set where a click could not have put them (it reaches seven tiles): the whole room, 3600 tiles
            var watch = System.Diagnostics.Stopwatch.StartNew();
            datum_buildmode_mode_fill mode = In(w, () => (datum_buildmode_mode_fill)Bm(w, "boss").mode);
            Do(w, () => { mode.cornerA = locate(1, 1, 1); mode.cornerB = locate(60, 60, 1); });
            Click(w, boss, TurfAt(bx + 1, by));
            Assert.True(Heard(chat, "tiles, more than build mode works on at once"));
            Assert.Null(In(w, () => mode.cornerA));
            Assert.Empty(On<obj_item_pen>(w, 1, 1));
            Assert.Empty(On<obj_item_pen>(w, 30, 30));
            Assert.False(Prompted(boss));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), watch.Elapsed.ToString());

            // the delete variant too
            Type floor = TurfOf(w, 30, 30).GetType();
            Do(w, () => { mode.cornerA = locate(1, 1, 1); mode.cornerB = locate(60, 60, 1); });
            Click(w, boss, TurfAt(bx + 1, by), ClickButton.Left, ClickModifiers.Alt);
            Assert.Null(In(w, () => mode.cornerA));
            Assert.Equal(floor, TurfOf(w, 30, 30).GetType());

            // and the area edit's and the generator's
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_area_edit));
            datum_buildmode_mode_area_edit areaMode = In(w, () => (datum_buildmode_mode_area_edit)Bm(w, "boss").mode);
            Do(w, () => { areaMode.storedarea = get_area(locate(bx, by, 1)) as area; areaMode.cornerA = locate(1, 1, 1); areaMode.cornerB = locate(60, 60, 1); });
            Click(w, boss, TurfAt(bx + 1, by));
            Assert.Null(In(w, () => areaMode.cornerA));
            Assert.False(Prompted(boss));

            // the generator's too: it refuses before it defines a region or asks anything
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_mapgen));
            Configure(w, boss, "boss");
            string genName = In(w, () => Dm.str(Dm.initial(typeof(datum_map_generator_cave_generator), (datum_map_generator p) => p.buildmode_name)));
            Submit(w, boss, "ListInputWindow", UiValue.Of(genName));
            datum_buildmode_mode_mapgen genMode = In(w, () => (datum_buildmode_mode_mapgen)Bm(w, "boss").mode);
            chat.Clear();
            Do(w, () => { genMode.cornerA = locate(1, 1, 1); genMode.cornerB = locate(60, 60, 1); });
            Click(w, boss, TurfAt(bx + 1, by));
            Assert.True(Heard(chat, "tiles, more than build mode works on at once"));
            Assert.Null(In(w, () => genMode.cornerA));
            Assert.False(Prompted(boss));
            Assert.Equal(floor, TurfOf(w, 30, 30).GetType());
        }
    }

    [Fact]
    public void A_large_fill_confirmed_after_the_admin_lost_the_right_fills_nothing()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_fill));
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/pen"));
            Do(w, () => Waiting.NoSleep(w.MobOf(boss).forceMove(locate(12, 12, 1))));
            w.Run(Second);
            (int bx, int by) = Where(w, boss);
            (int ax, int ay, int cx, int cy) = (bx - 6, by - 5, bx + 7, by + 7);
            Click(w, boss, TurfAt(ax, ay));
            Click(w, boss, TurfAt(cx, cy));
            Click(w, boss, TurfAt(ax, ay));
            Assert.NotNull(Window(boss, "AlertModal"));

            // the right goes while the confirmation is open: Yes then fills nothing
            boss.Session.DevCommand("admin-verb deadmin");
            w.Run(Second);
            Assert.Null(Bm(w, "boss"));
            Choose(w, boss, "Yes");
            Assert.Empty(On<obj_item_pen>(w, ax, ay));
            Assert.Empty(On<obj_item_pen>(w, ax + 5, ay + 5));
            Assert.Empty(On<obj_item_pen>(w, cx, cy));
        }
    }

    [Fact]
    public void Area_edit_mode_paints_turfs_into_an_area_by_alt_click_and_by_region()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_area_edit));
            (int bx, int by) = Where(w, boss);
            int x = bx + 2, y = by + 3;
            List<ServerText> chat = Listen(boss);

            // no area yet
            Click(w, boss, TurfAt(x, y));
            Assert.True(Heard(chat, "Configure or select the area you want to paint first!"));

            // a path that is no area makes none; an area type makes the new area with the name
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/obj/item/pen"));
            Assert.Null(In(w, () => ((datum_buildmode_mode_area_edit)Bm(w, "boss").mode).storedarea));
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("/area/space"));
            Submit(w, boss, "TextInputModal", UiValue.Of("Painted room"));
            area painted = In(w, () => ((datum_buildmode_mode_area_edit)Bm(w, "boss").mode).storedarea);
            Assert.NotNull(painted);
            Assert.Equal("Painted room", In(w, () => painted.name));

            // alt and left paints one turf
            Click(w, boss, TurfAt(x, y), ClickButton.Left, ClickModifiers.Alt);
            Assert.Same(painted, In(w, () => get_area(locate(x, y, 1))));

            // a region: two corners and a third click, confirmed
            Click(w, boss, TurfAt(x + 1, y));
            Click(w, boss, TurfAt(x + 2, y + 1));
            Click(w, boss, TurfAt(x + 1, y));
            Choose(w, boss, "Yes");
            foreach ((int tx, int ty) in new[] { (x + 1, y), (x + 2, y), (x + 1, y + 1), (x + 2, y + 1) })
                Assert.Same(painted, In(w, () => get_area(locate(tx, ty, 1))));

            // a right click on a turf selects its area to paint
            Click(w, boss, TurfAt(bx, by), ClickButton.Right);
            Assert.NotSame(painted, In(w, () => ((datum_buildmode_mode_area_edit)Bm(w, "boss").mode).storedarea));
            Assert.Same(In(w, () => get_area(locate(bx, by, 1))), In(w, () => ((datum_buildmode_mode_area_edit)Bm(w, "boss").mode).storedarea));
        }
    }

    [Fact]
    public void Copy_delete_and_throw_modes_work_on_what_is_clicked()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            (int bx, int by) = Where(w, boss);
            int x = bx + 3, y = by;
            obj_item_pen pen = In(w, () => Dm.@new<obj_item_pen>(locate(x, y, 1)));
            In(w, () => { pen.name = "odd pen"; return 0; });

            // copy: a right click picks the pen, a left click on a turf makes a copy there
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_copy));
            Click(w, boss, Thing(w, pen), ClickButton.Right);
            Click(w, boss, TurfAt(x, y + 2));
            List<obj_item_pen> copies = On<obj_item_pen>(w, x, y + 2);
            Assert.Single(copies);
            Assert.Equal("odd pen", In(w, () => copies[0].name));
            // a turf is no template
            Click(w, boss, TurfAt(x, y + 1), ClickButton.Right);
            Assert.Same(pen, In(w, () => ((datum_buildmode_mode_copy)Bm(w, "boss").mode).stored));

            // throw: a left click selects the pen, a right click on a turf throws it
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_throwing));
            Click(w, boss, Thing(w, pen));
            Assert.Same(pen, In(w, () => ((datum_buildmode_mode_throwing)Bm(w, "boss").mode).throw_atom));
            Click(w, boss, TurfAt(x, y - 4), ClickButton.Right);
            w.Run(3 * Second);
            Assert.True(In(w, () => (int)get_turf(pen).y) < y, "the pen is still at its place"); // it is on its way to the turf four tiles south

            // delete: a left click deletes a thing, and a turf is scraped down
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_delete));
            Click(w, boss, Thing(w, copies[0]));
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(copies[0])));
            Waiting.NoSleep(In(w, () => TurfOf(w, x + 1, y + 3).ChangeTurf(typeof(turf_closed_wall))));
            Click(w, boss, TurfAt(x + 1, y + 3));
            Assert.IsNotType<turf_closed_wall>(TurfOf(w, x + 1, y + 3));

            // a right click deletes every instance of the type after the questions: a cancel keeps them, two yeses delete them
            obj_item_bikehorn horn1 = In(w, () => Dm.@new<obj_item_bikehorn>(locate(x, y + 4, 1)));
            obj_item_bikehorn horn2 = In(w, () => Dm.@new<obj_item_bikehorn>(locate(x + 1, y + 4, 1)));
            Click(w, boss, Thing(w, horn1), ClickButton.Right);
            Choose(w, boss, "Cancel");
            Assert.True(In(w, () => !QDELETED(horn1) && !QDELETED(horn2)));
            Click(w, boss, Thing(w, horn1), ClickButton.Right);
            Choose(w, boss, "Strict type");
            Choose(w, boss, "Yes");
            Choose(w, boss, "Yes");
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(horn1) && QDELETED(horn2)));
        }
    }

    [Fact]
    public void Delete_mode_deletes_by_type_only_for_those_with_the_debug_or_server_right()
    {
        var (w, boss, bob, _, _) = Start();
        using (w)
        {
            Toggle(w, bob);
            SwitchTo(w, bob, "bob", typeof(datum_buildmode_mode_delete));
            (int bx, int by) = Where(w, bob);
            obj_item_bikehorn horn = In(w, () => Dm.@new<obj_item_bikehorn>(locate(bx + 2, by, 1)));
            // the builder has no R_DEBUG or R_SERVER: no question, nothing deleted
            Click(w, bob, Thing(w, horn), ClickButton.Right);
            Assert.False(Prompted(bob));
            Assert.True(In(w, () => !QDELETED(horn)));
            // a left click is for every build mode
            Click(w, bob, Thing(w, horn));
            w.Run(Second);
            Assert.True(In(w, () => QDELETED(horn)));
        }
    }

    [Fact]
    public void Variable_edit_mode_sets_and_resets_a_variable_through_the_view_variables_checks()
    {
        var (w, boss, bob, _, _) = Start();
        using (w)
        {
            (int bx, int by) = Where(w, boss);
            obj_item_pen pen = In(w, () => Dm.@new<obj_item_pen>(locate(bx + 3, by, 1)));
            string initial = In(w, () => Dm.str(pen.name));

            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_varedit));
            List<ServerText> chat = Listen(boss);
            Click(w, boss, Thing(w, pen));
            Assert.True(Heard(chat, "Choose a variable to modify first."));

            // the variable's name, then View Variables' value prompt: text
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("name"));
            UiWindowState classes = Window(boss, "ListInputWindow");
            Assert.NotNull(classes);
            Submit(w, boss, "ListInputWindow", UiValue.Of(VV_TEXT));
            Submit(w, boss, "TextInputModal", UiValue.Of("pencil of power"));
            Assert.Equal("name", In(w, () => Dm.str(((datum_buildmode_mode_varedit)Bm(w, "boss").mode).varholder)));
            Assert.Equal("pencil of power", In(w, () => Dm.str(((datum_buildmode_mode_varedit)Bm(w, "boss").mode).valueholder)));

            Click(w, boss, Thing(w, pen));
            Assert.Equal("pencil of power", In(w, () => Dm.str(pen.name)));
            // a variable the thing does not have
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("no_such_variable_here"));
            Submit(w, boss, "ListInputWindow", UiValue.Of(VV_TEXT));
            Submit(w, boss, "TextInputModal", UiValue.Of("x"));
            Click(w, boss, Thing(w, pen));
            Assert.True(Heard(chat, "does not have a var called 'no_such_variable_here'"));
            Assert.Equal("pencil of power", In(w, () => Dm.str(pen.name)));
            // a right click puts the initial value back
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("name"));
            Submit(w, boss, "ListInputWindow", UiValue.Of(VV_TEXT));
            Submit(w, boss, "TextInputModal", UiValue.Of("pencil of power"));
            Click(w, boss, Thing(w, pen), ClickButton.Right);
            Assert.Equal(initial, In(w, () => Dm.str(pen.name)));

            // the builder has no R_VAREDIT: the same click changes nothing
            Toggle(w, bob);
            SwitchTo(w, bob, "bob", typeof(datum_buildmode_mode_varedit));
            Configure(w, bob, "bob");
            Submit(w, bob, "TextInputModal", UiValue.Of("name"));
            Submit(w, bob, "ListInputWindow", UiValue.Of(VV_TEXT));
            Submit(w, bob, "TextInputModal", UiValue.Of("stolen"));
            Click(w, bob, Thing(w, pen));
            Assert.Equal(initial, In(w, () => Dm.str(pen.name)));
            // and a locked variable's name is refused when it is chosen, without R_DEBUG
            Configure(w, bob, "bob");
            Submit(w, bob, "TextInputModal", UiValue.Of("vars"));
            Assert.Null(Window(bob, "ListInputWindow"));
        }
    }

    [Fact]
    public void Boom_mode_explodes_where_clicked_with_the_ranges_set_and_holds_a_range_in_bounds()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_boom));
            (int bx, int by) = Where(w, boss);
            int x = bx + 4, y = by;

            // nothing set: a click does nothing
            float before = In(w, () => SSexplosions.explosion_index);
            Click(w, boss, TurfAt(x, y));
            Assert.Equal(before, In(w, () => SSexplosions.explosion_index));

            // the five ranges in order: devastation, heavy, light, flash, flames. A range a million wide is held to the mode's limit, a negative one is none
            Configure(w, boss, "boss");
            foreach (double range in new[] { 0, 1, 1000000, -5, 0 })
                Submit(w, boss, "NumberInputModal", UiValue.Of(range));
            datum_buildmode_mode_boom mode = In(w, () => (datum_buildmode_mode_boom)Bm(w, "boss").mode);
            Assert.Equal(new float[] { 0, 1, datum_buildmode_mode_boom.BOOM_MAX_RANGE, 0, 0 }, In(w, () => new[] { "devastation", "heavy", "light", "flash", "flames" }.Select(k => Dm.num(mode.explosions[k])).ToArray()));

            // a small one for the test: the click explodes with them
            Do(w, () => { mode.explosions["light"] = 2; });
            obj_structure_closet closet = In(w, () => Dm.@new<obj_structure_closet>(locate(x, y, 1)));
            Click(w, boss, TurfAt(x, y));
            w.Run(Second);
            Assert.Equal(before + 1, In(w, () => SSexplosions.explosion_index));
        }
    }

    [Fact]
    public void Smite_mode_smites_the_clicked_mob_for_those_with_the_right_and_only_those()
    {
        var (w, boss, bob, _, pleb) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_smite));
            mob_living victim = (mob_living)w.MobOf(pleb);
            List<ServerText> chat = Listen(boss);
            Near(w, boss, victim);

            // no smite chosen
            Click(w, boss, Thing(w, victim));
            Assert.True(Heard(chat, "No smite selected."));
            Assert.True(In(w, () => victim.stat != DEAD && !QDELETED(victim)));

            // the builder picks one too, and the click is refused: the right is R_ADMIN or R_FUN
            Toggle(w, bob);
            SwitchTo(w, bob, "bob", typeof(datum_buildmode_mode_smite));
            Configure(w, bob, "bob");
            Submit(w, bob, "ListInputWindow", UiValue.Of("Gib"));
            Assert.NotNull(In(w, () => ((datum_buildmode_mode_smite)Bm(w, "bob").mode).selected_smite));
            Near(w, bob, victim);
            Click(w, bob, Thing(w, victim));
            w.Run(Second);
            Assert.True(In(w, () => victim.stat != DEAD && !QDELETED(victim)));

            // the host gibs the mob
            Near(w, boss, victim);
            Configure(w, boss, "boss");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Gib"));
            Assert.IsType<datum_smite_gib>(In(w, () => ((datum_buildmode_mode_smite)Bm(w, "boss").mode).selected_smite));
            Click(w, boss, Thing(w, victim));
            w.Run(2 * Second);
            Assert.True(In(w, () => QDELETED(victim) || victim.stat == DEAD || victim.loc is not turf));
        }
    }

    [Fact]
    public void Outfit_mode_dresses_and_strips_the_clicked_human()
    {
        var (w, boss, _, _, pleb) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_outfit));
            var victim = (mob_living_carbon_human)w.MobOf(pleb);
            List<ServerText> chat = Listen(boss);
            Near(w, boss, victim);

            Click(w, boss, Thing(w, victim));
            Assert.True(Heard(chat, "Pick an outfit first."));

            // the dress shop's "As Job..." and a job's outfit
            Configure(w, boss, "boss");
            Submit(w, boss, "ListInputWindow", UiValue.Of("As Job..."));
            Submit(w, boss, "ListInputWindow", UiValue.Of("Bartender"));
            Assert.Equal(typeof(datum_outfit_job_bartender), In(w, () => ((datum_buildmode_mode_outfit)Bm(w, "boss").mode).dressuptime));
            Click(w, boss, Thing(w, victim));
            w.Run(Second);
            Assert.True(In(w, () => victim.w_uniform != null && victim.w_uniform.type.Name.Contains("slacks_service", StringComparison.OrdinalIgnoreCase)), In(w, () => victim.w_uniform?.type.Name));

            // a right click strips everything worn
            Click(w, boss, Thing(w, victim), ClickButton.Right);
            w.Run(Second);
            Assert.Null(In(w, () => victim.w_uniform));

            // Naked dresses in nothing
            Configure(w, boss, "boss");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Naked"));
            Click(w, boss, Thing(w, victim));
            Assert.Null(In(w, () => victim.w_uniform));
        }
    }

    [Fact]
    public void Tweak_components_mode_sets_the_rating_of_the_machines_parts_and_bounds_what_is_typed()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_tweakcomps));
            (int bx, int by) = Where(w, boss);
            // (a machine's parts are mostly stock part datums, which have no rating of their own: tg's mode sets the rating of the part items)
            obj_machinery machine = In(w, () => Dm.@new<obj_machinery_recharger>(locate(bx + 3, by, 1)));
            In(w, () => { machine.component_parts ??= Dm.list(); Dm.append(machine.component_parts, Dm.@new<obj_item_stock_parts_power_store_cell>(machine)); return 0; });
            List<ServerText> chat = Listen(boss);

            // a number out of bounds, and text, are refused
            foreach (string bad in new[] { "100000", "many" })
            {
                Configure(w, boss, "boss");
                Submit(w, boss, "TextInputModal", UiValue.Of(bad));
                Choose(w, boss, "Ok");
                Assert.Null(In(w, () => ((datum_buildmode_mode_tweakcomps)Bm(w, "boss").mode).rating));
            }
            Configure(w, boss, "boss");
            Submit(w, boss, "TextInputModal", UiValue.Of("4"));
            Click(w, boss, Thing(w, machine));
            Assert.All(In(w, () => Dm.each<obj_item_stock_parts>(machine.component_parts).ToList()), p => Assert.Equal(4f, In(w, () => Dm.num(p.rating))));
            // something that is no machine
            Click(w, boss, TurfAt(bx + 2, by));
            Assert.True(Heard(chat, "This isn't machinery!"));
        }
    }

    [Fact]
    public void Mapgen_mode_asks_for_the_generator_and_the_region_and_runs_it_after_a_confirmation()
    {
        var (w, boss, _, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            SwitchTo(w, boss, "boss", typeof(datum_buildmode_mode_mapgen));
            (int bx, int by) = Where(w, boss);
            List<ServerText> chat = Listen(boss);

            Click(w, boss, TurfAt(bx + 2, by));
            Assert.True(Heard(chat, "Select generator type first."));

            // only the translated generators are listed (the cave generator is the one translated)
            Configure(w, boss, "boss");
            UiWindowState list = Window(boss, "ListInputWindow");
            Assert.NotNull(list);
            string name = In(w, () => Dm.str(Dm.initial(typeof(datum_map_generator_cave_generator), (datum_map_generator p) => p.buildmode_name)));
            Submit(w, boss, "ListInputWindow", UiValue.Of(name));
            Assert.Equal(typeof(datum_map_generator_cave_generator), In(w, () => ((datum_buildmode_mode_mapgen)Bm(w, "boss").mode).generator_path));

            // two corners and the third click; its confirmation, then it ran without a runtime
            int errors = w.World.RuntimeErrorCount;
            Click(w, boss, TurfAt(bx + 2, by + 2));
            Click(w, boss, TurfAt(bx + 4, by + 3));
            Click(w, boss, TurfAt(bx + 2, by + 2));
            Choose(w, boss, "Yes");
            Assert.False(Prompted(boss));
            Assert.Equal(errors, w.World.RuntimeErrorCount);
            // the region's highlight is taken down with the selection
            Assert.Equal(0, In(w, () => (int)Dm.length(Client(w, "boss").images)));
        }
    }

    [Fact]
    public void An_admin_who_deadmins_loses_build_mode_and_a_lost_right_ends_it_at_the_next_click()
    {
        var (w, boss, bob, _, _) = Start();
        using (w)
        {
            Toggle(w, boss);
            Toggle(w, bob);
            client admin = Client(w, "boss");
            datum_buildmode bm = Bm(w, "boss");
            List<atom_movable_screen_buildmode> buttons = In(w, () => Dm.each_cast<atom_movable_screen_buildmode>(bm.buttons).ToList());
            SelectFillCorner(w, boss, "boss");

            boss.Session.DevCommand("admin-verb deadmin");
            w.Run(Second);
            Assert.Null(In(w, () => admin.holder));
            Assert.Null(Bm(w, "boss"));
            Assert.Equal(0, In(w, () => (int)Dm.length(admin.images)));
            Assert.All(buttons, b => Assert.False(In(w, () => Dm.@in(b, admin.screen))));
            Assert.Equal(1f, In(w, () => admin.show_popup_menus));

            // the builder's rank loses the right (the rank list changes under it): the next click ends build mode and builds nothing
            (int bx, int by) = Where(w, bob);
            Type before = TurfOf(w, bx + 2, by).GetType();
            Do(w, () => { foreach (datum_admin_rank rank in Dm.each_cast<datum_admin_rank>(Client(w, "bob").holder.ranks)) rank.rights = 0; });
            Click(w, bob, TurfAt(bx + 2, by));
            Assert.Null(Bm(w, "bob"));
            Assert.Equal(before, TurfOf(w, bx + 2, by).GetType());
        }
    }

    [Fact]
    public void The_view_variables_dropdown_and_the_pod_launcher_toggle_it_for_those_with_the_right()
    {
        var (w, boss, bob, mod, pleb) = Start();
        using (w)
        {
            // the dropdown toggles the clicked mob's build mode; the mob's client needs R_BUILD
            string bobRef = In(w, () => Dm.@ref(w.MobOf(bob)));
            string plebRef = In(w, () => Dm.@ref(w.MobOf(pleb)));
            foreach ((string name, string reference) in new[] { ("Bob", bobRef), ("Pleb", plebRef) })
            {
                boss.Session.DevCommand("admin-verb debug_variables " + name);
                w.Run(Second / 2);
                UiWindowState vv = boss.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == reference);
                Assert.NotNull(vv);
                Assert.True(boss.Session.UiAct(vv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(VV_HK_BUILDMODE)))));
                w.Run(Second / 2);
            }
            Assert.NotNull(Bm(w, "bob"));
            Assert.Null(Bm(w, "pleb"));

            // the moderator (no R_BUILD) is stopped at the dropdown
            mod.Session.DevCommand("admin-verb debug_variables Bob");
            w.Run(Second / 2);
            UiWindowState modVv = mod.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ViewVariables" && v.Merged.Get("ref").Text == bobRef);
            Assert.NotNull(modVv);
            Assert.True(mod.Session.UiAct(modVv.Window, "option", UiValue.ObjectOf(("key", UiValue.Of(VV_HK_BUILDMODE)))));
            w.Run(Second / 2);
            Assert.NotNull(Bm(w, "bob")); // still on: not toggled off

            // the pod launcher's button: the moderator (R_ADMIN) opens the launcher and gets nothing, the host gets build mode
            Do(w, () => Bm(w, "bob").quit());
            PodRooms(w);
            foreach (RealHeadlessWorld.Player p in new[] { mod, boss })
            {
                p.Session.DevCommand("admin-verb centcom_podlauncher");
                w.Run(Second);
                UiWindowState launcher = Window(p, "CentcomPodLauncher");
                Assert.True(launcher != null, "no pod launcher for " + p.Name);
                Act(w, p, launcher, "buildMode");
            }
            Assert.Null(Bm(w, "mod"));
            Assert.NotNull(Bm(w, "boss"));
        }
    }
}
