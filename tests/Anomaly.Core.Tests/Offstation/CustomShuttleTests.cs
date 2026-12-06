using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.M5;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// Custom shuttles (`shuttle/mobile_port/variants/custom/`, `__HELPERS/shuttle.dm`, the shuttle construction elements): shuttle rods
/// build a lattice that marks its turf as part of a shuttle frame and a floor built on it keeps the mark; the blueprints designate a
/// shuttle from the frame their holder stands on (and refuse a frame in a bad area), expand it with another frame, link the consoles
/// built on the frame, and copy their plans; the custom port flies only with engines; the navigation computer's docker places a dock
/// the shuttle docks at with its turfs.
/// </summary>
public class CustomShuttleTests
{
    private const int Second = 20;

    private sealed class Feed : IMessageSink
    {
        public List<string> Lines { get; } = new();

        void IMessageSink.Chat(object target, DmList message) => Lines.Add(Dm.str(message?["html"]));

        public void Output(object target, string text) { }

        public void Balloon(object viewer, object atom, string text) => Lines.Add("balloon: " + text);

        public bool Any(string text) => Lines.Any(l => l != null && l.Contains(text, StringComparison.Ordinal));
    }

    private sealed record Rig(AudioRoom R, mob_living_carbon_human Bob, Feed Feed);

    // a room whose area allows docking (the shuttle areas' check), with Bob at (19, 20)
    private static Rig Room(ulong seed, bool docking = true, int size = 60)
    {
        var r = new AudioRoom(size, size, seed: seed);
        var feed = new Feed();
        PresentationSinks.Of(r.World).Messages = feed;
        mob_living_carbon_human bob = r.Join(19, 20, "Bob");
        r.In(() =>
        {
            ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test");
            ((area)get_area(locate(5, 5, 1))).allow_shuttle_docking = docking ? TRUE : FALSE;
        });
        r.Step(Second);
        return new Rig(r, bob, feed);
    }

    private static turf At(int x, int y) => locate(x, y, 1);

    private static void Space(Rig g, int x0, int y0, int w, int h) => g.R.In(() =>
    {
        for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
                Waiting.NoSleep(At(x, y).ChangeTurf(typeof(turf_open_space)));
    });

    // tg's own construction of a frame tile: shuttle rods make the lattice, an iron tile over it the plating
    private static void BuildFrame(Rig g, int x0, int y0, int w, int h)
    {
        Space(g, x0, y0, w, h);
        g.R.In(() =>
        {
            var rods = (obj_item_stack_rods_shuttle)Dm.@new(typeof(obj_item_stack_rods_shuttle), get_turf(g.Bob), 100f, FALSE);
            var tiles = (obj_item_stack_tile_iron)Dm.@new(typeof(obj_item_stack_tile_iron), get_turf(g.Bob), 100f, FALSE);
            for (int x = x0; x < x0 + w; x++)
            {
                for (int y = y0; y < y0 + h; y++)
                {
                    Waiting.NoSleep(At(x, y).item_interaction(g.Bob, rods, Dm.list()));
                    Waiting.NoSleep(At(x, y).item_interaction(g.Bob, tiles, Dm.list()));
                }
            }
        });
    }

    private static void Stand(Rig g, int x, int y) => g.R.In(() => Waiting.NoSleep(g.Bob.forceMove(At(x, y))));

    private static obj_item_shuttle_blueprints Blueprints(Rig g) => g.R.In(() =>
    {
        var prints = Dm.@new<obj_item_shuttle_blueprints>(get_turf(g.Bob));
        Waiting.NoSleep(g.Bob.put_in_hands(prints));
        return prints;
    });

    private static DmList Data(Rig g, obj_item_shuttle_blueprints prints) => g.R.In(() => (DmList)Waiting.NoSleep(prints.ui_data(g.Bob)));

    private static DmList Static(Rig g, obj_item_shuttle_blueprints prints) => g.R.In(() => (DmList)Waiting.NoSleep(prints.ui_static_data(g.Bob)));

    // an act of the blueprints' window, as the window sends it
    private static void Act(Rig g, obj_item_shuttle_blueprints prints, string action, params (string Key, object Value)[] args)
    {
        g.R.In(() =>
        {
            usr = g.Bob;
            datum_tgui ui = (datum_tgui)SStgui.get_open_ui(g.Bob, prints);
            if (ui == null)
            {
                Waiting.NoSleep(prints.ui_interact(g.Bob));
                ui = (datum_tgui)SStgui.get_open_ui(g.Bob, prints);
            }
            DmList parameters = Dm.list();
            foreach ((string key, object value) in args)
                parameters[key] = value;
            spawn(-1, async () => await prints.ui_act(action, parameters, ui, null));
        });
        g.R.Step(4);
    }

    // the shuttle Bob's blueprints designate from a 3 x 3 frame at x 20-22, y 20-22 (Bob on its middle tile)
    private static (obj_item_shuttle_blueprints Prints, obj_docking_port_mobile_custom Shuttle) BuildShuttle(Rig g)
    {
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var prints = Blueprints(g);
        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        var shuttle = g.R.In(() => prints.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(shuttle);
        return (prints, shuttle);
    }

    // ---------------------------------------------------------------- the shuttle construction lattice and turf

    [Fact]
    public void Shuttle_rods_on_space_build_a_lattice_that_marks_its_turf_and_plain_rods_do_not()
    {
        var g = Room(9101);
        Space(g, 20, 20, 5, 1);
        var shuttleRods = WallTests.Hold<obj_item_stack_rods_shuttle>(g.R, g.Bob, 10);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 20)));

        var lattice = Assert.Single(g.R.In(() => Dm.each_cast<atom>(At(20, 20).contents).OfType<obj_structure_lattice>().ToList()));
        Assert.True(g.R.In(() => HAS_TRAIT(At(20, 20), TRAIT_SHUTTLE_CONSTRUCTION_TURF)));
        Assert.Contains("ruin the treatment that makes it suitable for shuttle construction",
            g.R.In(() => string.Join("\n", Dm.each(Waiting.NoSleep(lattice.examine(g.Bob)) as DmList).Cast<object>().Select(Dm.str))));
        var frame = g.R.In(() => GLOB.shuttle_frames_by_turf[At(20, 20)] as datum_shuttle_frame);
        Assert.NotNull(frame);
        Assert.True(g.R.In(() => Dm.truthy(frame.turfs[At(20, 20)])));

        // the next lattice joins the frame; a lattice two tiles on makes a frame of its own
        Stand(g, 22, 21);
        g.R.In(() => Waiting.NoSleep(At(21, 20).item_interaction(g.Bob, shuttleRods, Dm.list())));
        g.R.In(() => Waiting.NoSleep(At(23, 20).item_interaction(g.Bob, shuttleRods, Dm.list())));
        Assert.Same(frame, g.R.In(() => GLOB.shuttle_frames_by_turf[At(21, 20)]));
        var other = g.R.In(() => GLOB.shuttle_frames_by_turf[At(23, 20)] as datum_shuttle_frame);
        Assert.NotNull(other);
        Assert.NotSame(frame, other);

        // plain rods build an ordinary lattice
        var plain = WallTests.Hold<obj_item_stack_rods>(g.R, g.Bob, 10);
        g.R.In(() => Waiting.NoSleep(At(24, 20).item_interaction(g.Bob, plain, Dm.list())));
        Assert.Single(g.R.In(() => Dm.each_cast<atom>(At(24, 20).contents).OfType<obj_structure_lattice>().ToList()));
        Assert.False(g.R.In(() => HAS_TRAIT(At(24, 20), TRAIT_SHUTTLE_CONSTRUCTION_TURF)));
        Assert.Null(g.R.In(() => GLOB.shuttle_frames_by_turf[At(24, 20)]));

        // cutting the lattice ruins it: the mark and the frame's turf go
        WallTests.Hold<obj_item_wirecutters>(g.R, g.Bob);
        Stand(g, 20, 21);
        WallTests.Click(g.R, g.Bob, lattice);
        Assert.False(g.R.In(() => HAS_TRAIT(At(20, 20), TRAIT_SHUTTLE_CONSTRUCTION_TURF)));
        Assert.Null(g.R.In(() => GLOB.shuttle_frames_by_turf[At(20, 20)]));
        Assert.False(g.R.In(() => Dm.truthy(frame.turfs[At(20, 20)])));
        Assert.True(g.R.In(() => Dm.truthy(frame.turfs[At(21, 20)])));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void An_iron_tile_over_the_lattice_keeps_the_mark_and_the_frame_on_the_new_floor()
    {
        var g = Room(9102);
        Space(g, 20, 20, 2, 1);
        WallTests.Hold<obj_item_stack_rods_shuttle>(g.R, g.Bob, 10);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 20)));
        Stand(g, 21, 21);
        g.R.In(() => Waiting.NoSleep(At(21, 20).item_interaction(g.Bob, (obj_item_stack_rods_shuttle)Dm.@new(typeof(obj_item_stack_rods_shuttle), get_turf(g.Bob), 5f, FALSE), Dm.list())));
        var frame = g.R.In(() => GLOB.shuttle_frames_by_turf[At(20, 20)] as datum_shuttle_frame);

        Stand(g, 19, 20);
        WallTests.Hold<obj_item_stack_tile_iron>(g.R, g.Bob, 10);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 20)));

        var plating = Assert.IsType<turf_open_floor_plating>(g.R.In(() => At(20, 20)));
        Assert.Empty(g.R.In(() => Dm.each_cast<atom>(plating.contents).OfType<obj_structure_lattice>().ToList()));
        Assert.True(g.R.In(() => HAS_TRAIT(plating, TRAIT_SHUTTLE_CONSTRUCTION_TURF)));
        Assert.Same(frame, g.R.In(() => GLOB.shuttle_frames_by_turf[plating]));
        Assert.True(g.R.In(() => Dm.truthy(frame.turfs[plating])));
        Assert.Equal(2f, g.R.In(() => (float)Dm.length(frame.turfs)));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void A_floor_changed_in_a_blueprint_made_area_keeps_its_previous_area_on_the_new_turf()
    {
        var g = Room(9116);
        g.R.In(() =>
        {
            area station = (area)get_area(At(30, 30));
            var custom = (area)Dm.@new(typeof(area));
            var component = (datum_component_custom_area)Waiting.NoSleep(custom.AddComponent(typeof(datum_component_custom_area)));
            custom.setup("Hangar");
            GLOB.custom_areas[custom] = TRUE;
            set_turf_to_area(At(30, 30), custom);
            Assert.Same(station, component.previous_areas[At(30, 30)]);

            turf old_turf = At(30, 30);
            turf wall = (turf)Waiting.NoSleep(old_turf.ChangeTurf(typeof(turf_closed_wall)));
            Assert.Same(station, component.previous_areas[wall]);
            Assert.False(Dm.truthy(component.previous_areas[old_turf]));
            Assert.Equal(1f, (float)Dm.length(component.previous_areas));
        });
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void A_floor_tile_built_in_a_shuttle_area_gets_the_shuttle_baseturf_skipover_and_shuttle_rods_there_build_no_frame()
    {
        var g = Room(9103);
        Space(g, 20, 20, 2, 1);
        g.R.In(() =>
        {
            var shuttleArea = Dm.@new<area_shuttle>();
            set_turfs_to_area(Dm.list(At(20, 20), At(21, 20)), shuttleArea);
        });
        WallTests.Hold<obj_item_stack_rods_shuttle>(g.R, g.Bob, 10);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 20)));
        Assert.Single(g.R.In(() => Dm.each_cast<atom>(At(20, 20).contents).OfType<obj_structure_lattice>().ToList()));
        Assert.False(g.R.In(() => HAS_TRAIT(At(20, 20), TRAIT_SHUTTLE_CONSTRUCTION_TURF)));

        WallTests.Hold<obj_item_stack_tile_iron>(g.R, g.Bob, 10);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 20)));
        var plating = Assert.IsType<turf_open_floor_plating>(g.R.In(() => At(20, 20)));
        Assert.True(g.R.In(() => Dm.truthy(plating.depth_to_find_baseturf(typeof(turf_baseturf_skipover_shuttle)))));
        Assert.True(g.R.In(() => isshuttleturf(plating)));
        g.R.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the blueprints

    [Fact]
    public void The_blueprints_read_the_frame_their_holder_stands_on_and_designate_a_shuttle_from_it()
    {
        var g = Room(9104);
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var prints = Blueprints(g);

        DmList data = Data(g, prints);
        Assert.Equal(0f, Dm.num(data["linkedShuttle"]));
        Assert.Equal(1f, Dm.num(data["onShuttleFrame"]));
        Assert.Equal(9f, Dm.num(data["size"]));
        Assert.Equal(250f, Dm.num(data["maxShuttleSize"]));
        Assert.Equal(0f, Dm.num(data["problems"]));
        Assert.Equal(0f, Dm.num(data["onCustomShuttle"]));
        Assert.Equal(0f, Dm.num(data["tooManyShuttles"]));
        Assert.Contains("can be used to construct a custom shuttle", g.R.In(() => string.Join("\n", Dm.each(Waiting.NoSleep(prints.examine(g.Bob)) as DmList).Cast<object>().Select(Dm.str))));

        // the frame's tiles are in the frame; the designation turns them into a shuttle
        Act(g, prints, "tryBuildShuttle", ("dir", (float)EAST));
        var shuttle = g.R.In(() => prints.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(shuttle);
        g.R.In(() =>
        {
            Assert.Equal(1f, (float)Dm.length(SSshuttle.custom_shuttles));
            Assert.Equal(9f, shuttle.turf_count);
            Assert.Equal("custom_1", Dm.str(shuttle.shuttle_id));
            Assert.Contains("Unnamed Shuttle", shuttle.name);
            Assert.IsType<area_shuttle_custom>(shuttle.default_area);
            Assert.Equal(shuttle.default_area, get_area(At(21, 21)));
            Assert.Equal(9f, (float)Dm.length(shuttle.default_area.get_turfs_by_zlevel(1)));
            Assert.Equal(REVERSE_DIR(EAST), shuttle.port_direction);
            Assert.Same(prints, shuttle.master_blueprint.resolve());
            Assert.Equal("shuttle_blueprints1", prints.icon_state);
            Assert.Contains("Unnamed Shuttle", prints.name);
            Assert.Equal(prints.linked_desc, prints.desc);
            Assert.True(isshuttleturf(At(20, 20)));
            Assert.Same(shuttle, SSshuttle.get_containing_shuttle(At(22, 22)));
            Assert.False(HAS_TRAIT(At(21, 21), TRAIT_SHUTTLE_CONSTRUCTION_TURF)); // a finished turf is no frame any more
            Assert.Contains("the master blueprint", string.Join("\n", Dm.each(Waiting.NoSleep(prints.examine(g.Bob)) as DmList).Cast<object>().Select(Dm.str)), StringComparison.Ordinal);
        });

        // the window of the linked blueprints
        data = Data(g, prints);
        Assert.Equal(g.R.In(() => Dm.str(prints.shuttle_ref.reference)), Dm.str(data["linkedShuttle"]));
        Assert.Equal((1f, 1f, 1f, 1f), (Dm.num(data["onShuttle"]), Dm.num(data["inDefaultArea"]), Dm.num(data["isMaster"]), Dm.num(data["idle"])));
        Assert.Equal(0f, Dm.num(data["onShuttleFrame"]));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void A_frame_in_an_area_that_does_not_allow_docking_is_refused()
    {
        var g = Room(9105, docking: false);
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var prints = Blueprints(g);
        Assert.Equal((float)INTERSECTS_NON_WHITELISTED_AREA, Dm.num(Data(g, prints)["problems"]));

        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        Assert.True(g.Feed.Any("balloon: frame overlaps disallowed areas!"), string.Join(" | ", g.Feed.Lines));
        Assert.Equal(0f, g.R.In(() => (float)Dm.length(SSshuttle.custom_shuttles)));
        Assert.Null(g.R.In(() => prints.shuttle_ref));

        // a frame the holder does not stand on, and a direction that is none
        Stand(g, 30, 30);
        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        Assert.True(g.Feed.Any("balloon: not on shuttle frame!"), string.Join(" | ", g.Feed.Lines));
        Act(g, prints, "tryBuildShuttle", ("dir", 3f));
        Assert.Equal(0f, g.R.In(() => (float)Dm.length(SSshuttle.custom_shuttles)));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void The_blueprints_expand_the_shuttle_with_an_adjacent_frame_and_refuse_a_frame_that_is_apart()
    {
        var g = Room(9106);
        var (prints, shuttle) = BuildShuttle(g);
        BuildFrame(g, 23, 20, 1, 3);
        BuildFrame(g, 30, 30, 2, 2);

        // the frame apart: the problem bit and the refusal
        Stand(g, 30, 30);
        DmList data = Data(g, prints);
        Assert.Equal((float)FRAME_NOT_ADJACENT_TO_LINKED_SHUTTLE, Dm.num(data["problems"]));
        Act(g, prints, "expandWithFrame");
        Assert.True(g.Feed.Any("balloon: not connected to linked shuttle!"), string.Join(" | ", g.Feed.Lines));
        Assert.Equal(9f, g.R.In(() => shuttle.turf_count));

        // the frame beside the shuttle: three more tiles (the shuttle's own tiles are no part of what it adds)
        Stand(g, 23, 21);
        data = Data(g, prints);
        Assert.Equal(1f, Dm.num(data["onShuttleFrame"]));
        Assert.Equal(12f, Dm.num(data["size"]));
        Assert.Equal(0f, Dm.num(data["problems"]));
        Act(g, prints, "expandWithFrame");
        g.R.In(() =>
        {
            Assert.Equal(12f, shuttle.turf_count);
            Assert.Same(shuttle, SSshuttle.get_containing_shuttle(At(23, 22)));
            Assert.Equal(shuttle.default_area, get_area(At(23, 20)));
            Assert.Equal(12f, (float)Dm.length(shuttle.default_area.get_turfs_by_zlevel(1)));
            Assert.True(isshuttleturf(At(23, 21)));
        });
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void A_new_area_is_designated_inside_the_shuttle_renamed_and_released()
    {
        var g = Room(9107);
        var (prints, shuttle) = BuildShuttle(g);
        // a closed room in the shuttle: walls round the middle tile
        g.R.In(() =>
        {
            foreach ((int x, int y) in new[] { (20, 20), (21, 20), (22, 20), (20, 21), (22, 21), (20, 22), (21, 22), (22, 22) })
                Waiting.NoSleep(At(x, y).ChangeTurf(typeof(turf_closed_indestructible)));
        });
        Stand(g, 21, 21);
        Assert.Equal(1f, Dm.num(Data(g, prints)["inDefaultArea"]));

        Act(g, prints, "createNewArea", ("name", "Crew Quarters"));
        var created = g.R.In(() => get_area(At(21, 21)) as area);
        Assert.IsType<area_shuttle_custom>(created);
        Assert.Equal("Crew Quarters", created.name);
        Assert.NotSame(shuttle.default_area, created);
        Assert.True(g.R.In(() => Dm.truthy(shuttle.shuttle_areas[created])));
        Assert.Equal(1f, Dm.num(Data(g, prints)["onShuttle"]));
        Assert.Equal(0f, Dm.num(Data(g, prints)["inDefaultArea"]));

        // a name for the area it stands in, then the area given back to the default one
        Act(g, prints, "renameArea", ("name", "Bunks"));
        Assert.Equal("Bunks", created.name);
        Act(g, prints, "releaseArea");
        Assert.Same(shuttle.default_area, g.R.In(() => get_area(At(21, 21))));
        Assert.False(g.R.In(() => Dm.truthy(shuttle.shuttle_areas[created])));
        Act(g, prints, "renameArea", ("name", "Nothing"));
        Assert.True(g.Feed.Any("balloon: can't rename default area!"), string.Join(" | ", g.Feed.Lines));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void Blank_blueprints_link_to_a_shuttle_only_as_a_copy_of_the_master_blueprints()
    {
        var g = Room(9108);
        var (master, shuttle) = BuildShuttle(g);
        var blank = g.R.In(() =>
        {
            var p = Dm.@new<obj_item_shuttle_blueprints>(get_turf(g.Bob));
            Waiting.NoSleep(g.Bob.put_in_hands(p));
            return p;
        });

        // the shuttle has its master: the blank cannot claim it, nor promote itself
        Act(g, blank, "tryLinkShuttle");
        Assert.True(g.Feed.Any("balloon: master blueprint already exists!"), string.Join(" | ", g.Feed.Lines));
        Assert.Equal(1f, Dm.num(Data(g, blank)["onCustomShuttle"]));
        Assert.Equal(1f, Dm.num(Data(g, blank)["masterExists"]));

        // the master copies itself to the blank in five seconds; the copy is no master
        g.R.In(() => Waiting.Detach(master.interact_with_atom(blank, g.Bob, Dm.list())));
        g.R.Step(6 * Second);
        Assert.Same(shuttle, g.R.In(() => blank.shuttle_ref?.resolve()));
        Assert.NotSame(blank, g.R.In(() => shuttle.master_blueprint.resolve()));
        Assert.Equal(0f, Dm.num(Data(g, blank)["isMaster"]));
        Assert.True(g.Feed.Any("balloon: copied"), string.Join(" | ", g.Feed.Lines));
        Act(g, blank, "cleanupEmptyTurfs"); // only the master may
        Assert.True(g.Feed.Any("balloon: not master blueprints!"), string.Join(" | ", g.Feed.Lines));

        // the shuttle ends: both blueprints let it go
        g.R.In(() => qdel(shuttle, force: TRUE));
        g.R.Step(2);
        Assert.Null(g.R.In(() => blank.shuttle_ref));
        Assert.Null(g.R.In(() => master.shuttle_ref));
        g.R.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the custom port

    [Fact]
    public void A_custom_shuttle_cannot_move_without_engines_and_its_engine_coefficient_follows_its_size()
    {
        var g = Room(9109);
        var (_, shuttle) = BuildShuttle(g);
        Assert.Equal(FALSE, g.R.In(() => shuttle.canMove()));
        Assert.Equal(CUSTOM_ENGINE_COEFF_MAX, g.R.In(() => shuttle.get_engine_coeff(0)));
        // the stationary dock it was built at is no place it can be called to without engines
        var dock = g.R.In(() => (obj_docking_port_stationary)shuttle.get_docked());
        Assert.Null(g.R.In(() => shuttle.request(dock)));
        Assert.Equal(SHUTTLE_IDLE, g.R.In(() => Dm.str(shuttle.mode)));

        g.R.In(() => shuttle.alter_engines(1));
        Assert.Equal(TRUE, g.R.In(() => shuttle.canMove()));
        float ratio = 1 * CUSTOM_ENGINE_POWER_MULTIPLIER / (9f + CUSTOM_ENGINE_POWER_TURF_COUNT_OFFSET);
        float expected = Math.Clamp(1 / (2 * (1 - MathF.Pow(NUM_E, -ratio))), CUSTOM_ENGINE_COEFF_MIN, CUSTOM_ENGINE_COEFF_MAX);
        Assert.Equal(expected, g.R.In(() => shuttle.get_engine_coeff(0)), 3);
        g.R.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the consoles

    [Fact]
    public void Consoles_built_on_the_frame_link_to_the_shuttle_when_it_is_designated_and_a_second_one_is_refused()
    {
        var g = Room(9110);
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var flight = g.R.In(() => Dm.@new<obj_machinery_computer_shuttle_custom_shuttle>(At(20, 20)));
        var nav = g.R.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_custom>(At(22, 22)));
        g.R.Step(2);
        g.R.In(() => Waiting.NoSleep(flight.on_construction(g.Bob)));
        g.R.In(() => Waiting.NoSleep(nav.on_construction(g.Bob)));
        Assert.True(g.Feed.Any("Console will automatically link on shuttle completion."), string.Join(" | ", g.Feed.Lines));
        Assert.Equal("", g.R.In(() => Dm.str(flight.shuttleId)));

        var prints = Blueprints(g);
        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        var shuttle = g.R.In(() => prints.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(shuttle);
        g.R.In(() =>
        {
            Assert.Equal("custom_1", Dm.str(flight.shuttleId));
            Assert.Contains("custom_1_custom", flight.possible_destinations);
            Assert.Contains("Unnamed Shuttle", flight.name);
            Assert.Same(flight, shuttle.control_console.resolve());
            Assert.Equal("custom_1", Dm.str(nav.shuttleId));
            Assert.Contains("navigation computer", nav.name);
            Assert.Same(nav, shuttle.navigation_console.resolve());
            Assert.True(Dm.@in(nav, GLOB.jam_on_wardec));
        });

        // a second console of each kind on the shuttle is refused
        var second = g.R.In(() => Dm.@new<obj_machinery_computer_shuttle_custom_shuttle>(At(21, 20)));
        g.R.In(() => Waiting.NoSleep(second.on_construction(g.Bob)));
        Assert.True(g.Feed.Any("Control console already present!"), string.Join(" | ", g.Feed.Lines));
        Assert.Equal("", g.R.In(() => Dm.str(second.shuttleId)));
        var secondNav = g.R.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_custom>(At(21, 22)));
        g.R.In(() => Waiting.NoSleep(secondNav.on_construction(g.Bob)));
        Assert.True(g.Feed.Any("Navigation console already present!"), string.Join(" | ", g.Feed.Lines));

        // the navigation computer needs its shuttle: an unlinked one refuses to be used
        var lone = g.R.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_custom>(At(30, 30)));
        g.R.In(() => Waiting.NoSleep(lone.attack_hand(g.Bob)));
        Assert.True(g.Feed.Any("You must link the console to a shuttle first."), string.Join(" | ", g.Feed.Lines));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void The_navigation_computers_docker_places_a_dock_and_the_shuttle_docks_there_with_its_turfs()
    {
        var g = Room(9111);
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var nav = g.R.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_custom>(At(22, 22)));
        g.R.Step(2);
        g.R.In(() => Waiting.NoSleep(nav.on_construction(g.Bob)));
        var prints = Blueprints(g);
        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        var shuttle = g.R.In(() => prints.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(shuttle);
        g.R.In(() => shuttle.alter_engines(1));
        // the room has no APC: the shuttle's area (which asks for power, as custom areas do) is given power
        g.R.In(() =>
        {
            shuttle.default_area.requires_power = FALSE;
            shuttle.default_area.power_change();
        });
        g.R.Step(2);

        // open the camera eye, move it to open space and place the landing spot (ten seconds of targeting)
        Space(g, 30, 30, 10, 10);
        g.R.In(() =>
        {
            // the toy room has no z-level datums: the docker reads the level's traits
            SSmapping.z_list = Dm.list();
            SSmapping.z_list.Add(Dm.@new<datum_space_level>(1, "Level 1", Dm.list()));
        });
        g.R.In(() => Waiting.NoSleep(nav.attack_hand(g.Bob)));
        var eye = g.R.In(() => nav.eyeobj as mob_eye_camera_remote_shuttle_docker);
        Assert.True(eye != null, string.Join(" | ", g.Feed.Lines));
        g.R.In(() => eye.setLoc(At(34, 34)));
        g.R.In(() => Waiting.Detach(nav.placeLandingSpot()));
        g.R.Step(11 * Second);
        var spot = g.R.In(() => nav.my_port);
        Assert.NotNull(spot);
        Assert.InRange(g.R.In(() => spot.x), 30f, 39f);

        // the shuttle is sent to the dock and arrives with its tiles
        g.R.In(() => Waiting.Detach(shuttle.initiate_docking(spot)));
        g.R.Step(2 * Second);
        g.R.In(() =>
        {
            Assert.Same(spot, shuttle.get_docked());
            Assert.Equal(9f, (float)Dm.length(shuttle.default_area.get_turfs_by_zlevel(1)));
            Assert.Equal(shuttle.default_area, get_area(locate(spot.x, spot.y, 1)));
            Assert.Same(shuttle, SSshuttle.get_containing_shuttle(locate(spot.x + 1, spot.y + 1, 1)));
        });
        g.R.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the christening, the cyborg database, the visualization, the clean-up

    [Fact]
    public void A_glass_bottle_christens_the_shuttle_only_with_fluid_in_it_and_from_outside()
    {
        var g = Room(9112);
        BuildFrame(g, 20, 20, 3, 3);
        Stand(g, 21, 21);
        var bottle = g.R.In(() =>
        {
            var b = Dm.@new<obj_item_reagent_containers_cup_glass_bottle>(get_turf(g.Bob));
            Waiting.NoSleep(g.Bob.put_in_hands(b));
            return b;
        });
        var prints = Blueprints(g);
        Act(g, prints, "tryBuildShuttle", ("dir", (float)NORTH));
        var shuttle = g.R.In(() => prints.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(shuttle);
        var wall = g.R.In(() => (turf)Waiting.NoSleep(At(20, 21).ChangeTurf(typeof(turf_closed_wall))));
        Assert.True(g.R.In(() => isshuttleturf(At(20, 21))));
        Assert.True(g.R.In(() => Dm.@in(g.Bob.get_active_held_item(), g.Bob.held_items) && g.Bob.get_active_held_item() == bottle));

        // outside, with an empty bottle
        Stand(g, 19, 21);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 21)));
        Assert.True(g.Feed.Any("You should put some christening fluid in"), string.Join(" | ", g.Feed.Lines));

        // inside, with fluid
        g.R.In(() => Waiting.NoSleep(((datum_reagents)bottle.reagents).add_reagent(typeof(datum_reagent_water), 30)));
        Stand(g, 21, 21);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 21)));
        Assert.True(g.Feed.Any("from inside of"), string.Join(" | ", g.Feed.Lines));
        Assert.Contains("Unnamed Shuttle", g.R.In(() => shuttle.name));

        // outside, the name is asked, and the bottle breaks on the hull
        Stand(g, 19, 21);
        WallTests.Click(g.R, g.Bob, g.R.In(() => At(20, 21)));
        g.R.Step(2);
        string window = g.R.In(() => Dm.str(Dm.each_cast<datum_tgui>(g.Bob.tgui_open_uis).Last(u => Dm.str(u.@interface) == "TextInputModal").window.id));
        g.R.Command(() => ClientSeam.TguiMessage(g.Bob.client, window, "act/submit", Dm.list(Dm.kv("entry", "Sea Cow"))));
        g.R.Step(2 * Second);
        Assert.Equal("Sea Cow", g.R.In(() => shuttle.name));
        Assert.Equal("Sea Cow", g.R.In(() => shuttle.default_area.name));
        Assert.True(g.Feed.Any("christens the shuttle as") || g.Feed.Any("You christen the shuttle as"), string.Join(" | ", g.Feed.Lines));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void The_cyborgs_database_keeps_every_shuttle_it_designated_and_switches_between_them()
    {
        var g = Room(9113);
        BuildFrame(g, 20, 20, 3, 3);
        BuildFrame(g, 30, 30, 3, 3);
        var database = g.R.In(() =>
        {
            var d = Dm.@new<obj_item_shuttle_blueprints_borg>(get_turf(g.Bob));
            Waiting.NoSleep(g.Bob.put_in_hands(d));
            return d;
        });
        Stand(g, 21, 21);
        Act(g, database, "tryBuildShuttle", ("dir", (float)NORTH));
        Act(g, database, "unsetShuttle"); // (a database linked to a shuttle that builds another one signs up to the first one again)
        Stand(g, 31, 31);
        Act(g, database, "tryBuildShuttle", ("dir", (float)SOUTH));
        var second = g.R.In(() => database.shuttle_ref?.resolve() as obj_docking_port_mobile_custom);
        Assert.NotNull(second);
        Assert.Equal(2f, g.R.In(() => (float)Dm.length(database.shuttles)));
        Assert.Contains("shuttle blueprint database (", g.R.In(() => database.name));

        DmList data = Data(g, database);
        Assert.Equal(2f, (float)Dm.length(data["shuttles"]));
        Assert.Equal(g.R.In(() => Dm.str(database.shuttle_ref.reference)), Dm.str(data["linkedShuttle"]));

        Act(g, database, "unsetShuttle");
        Assert.Null(g.R.In(() => database.shuttle_ref));
        Assert.Equal(0f, Dm.num(Data(g, database)["linkedShuttle"]));
        Assert.Equal(2f, g.R.In(() => (float)Dm.length(database.shuttles)));

        // the first shuttle is picked again by its ref
        string secondRef = g.R.In(() => Dm.str(REF(second)));
        DmList listed = Data(g, database)["shuttles"] as DmList;
        string firstRef = g.R.In(() => Dm.each(listed).Cast<object>().Select(Dm.str).First(r => r != secondRef));
        Act(g, database, "switchShuttle", ("ref", firstRef));
        Assert.NotSame(second, g.R.In(() => database.shuttle_ref?.resolve()));
        Assert.NotNull(g.R.In(() => database.shuttle_ref?.resolve()));

        // the linked shuttle that ends leaves the database
        var linked = g.R.In(() => (obj_docking_port_mobile_custom)database.shuttle_ref.resolve());
        g.R.In(() => qdel(linked, force: TRUE));
        g.R.Step(2);
        Assert.Equal(1f, g.R.In(() => (float)Dm.length(database.shuttles)));
        Assert.Null(g.R.In(() => database.shuttle_ref));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void The_visualization_shows_the_frame_tiles_green_to_the_holders_client()
    {
        var g = Room(9114);
        BuildFrame(g, 20, 20, 2, 2);
        Stand(g, 20, 20);
        var prints = Blueprints(g);

        Act(g, prints, "toggleVisualization");
        Assert.Equal(1f, Dm.num(Data(g, prints)["visualizing"]));
        var holders = g.R.In(() => prints.prox_monitor.image_holders);
        Assert.True(g.R.In(() => Dm.length(holders)) > 0f);
        var green = g.R.In(() => holders[At(20, 20)] as obj_effect_client_image_holder);
        var clear = g.R.In(() => holders[At(18, 18)] as obj_effect_client_image_holder);
        Assert.NotNull(green);
        Assert.NotNull(clear);
        Assert.Equal("green", g.R.In(() => Dm.str(green.image_state)));
        Assert.Equal("transparent", g.R.In(() => Dm.str(clear.image_state)));
        Assert.True(g.R.In(() => Dm.@in(green.shown_image, g.Bob.client.images)));

        // the second toggle takes the images back from the client (the holders stay, as tg's persist without seers)
        Act(g, prints, "toggleVisualization");
        Assert.Equal(0f, Dm.num(Data(g, prints)["visualizing"]));
        Assert.False(g.R.In(() => Dm.@in(green.shown_image, g.Bob.client.images)));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void Cleaning_up_empty_space_gives_back_the_turfs_the_shuttle_no_longer_needs()
    {
        var g = Room(9115);
        var (prints, shuttle) = BuildShuttle(g);
        // a tile of the shuttle blown out to space
        g.R.In(() => Waiting.NoSleep(At(22, 22).ChangeTurf(typeof(turf_open_space), Dm.list(typeof(turf_open_space)))));
        Assert.Equal(9f, g.R.In(() => shuttle.turf_count));

        Act(g, prints, "cleanupEmptyTurfs");
        Assert.Equal(8f, g.R.In(() => shuttle.turf_count));
        Assert.IsType<area_misc_testroom>(g.R.In(() => get_area(At(22, 22))));
        Assert.Equal(8f, g.R.In(() => (float)Dm.length(shuttle.default_area.get_turfs_by_zlevel(1))));
        Assert.False(g.R.In(() => QDELETED(shuttle)));
        g.R.AssertNoRuntimes();
    }
}
