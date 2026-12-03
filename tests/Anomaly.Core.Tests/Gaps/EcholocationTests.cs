using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The psyker's echolocation (tg's echolocation component, given by the psyker brain) in a booted toy room with Bob as a player: the
/// brain blinds him but for his echoes (sight bypass while he hears), puts up the echo fullscreen, hides names and grants the focus
/// action; each pulse shows him fading images of the doors, tables and focused things within five tiles, which fade out and go when
/// they are not echoed again; the focus window toggles what the echoes show; taking the brain out undoes it all.
/// </summary>
public class EcholocationTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(16, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob, feed);
    }

    // tg's psykerize: the psyker head and brain in place of his own (psyker.dm:71)
    private static obj_item_organ_brain_psyker Psyker(AudioRoom r, mob_living_carbon_human who)
    {
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(who.psykerize()))));
        r.Step(2);
        return r.In(() => who.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ_brain_psyker);
    }

    private static datum_component_echolocation Echo(AudioRoom r, mob who)
        => r.In(() => who.GetComponent(typeof(datum_component_echolocation)) as datum_component_echolocation);

    // the echo images the player's client holds, by the atom each is on
    private static List<image> EchoesOn(AudioRoom r, mob who, atom thing)
        => r.In(() => Dm.each(who.client.images).OfType<image>().Where(i => ReferenceEquals(i.loc, thing)).ToList());

    [Fact]
    public void The_psyker_brain_blinds_him_but_for_his_echoes_and_its_removal_restores_his_sight()
    {
        var (r, bob, _) = Room(17608);
        var brain = Psyker(r, bob);
        datum_component_echolocation echo = Echo(r, bob);
        Assert.NotNull(echo);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_ECHOLOCATOR));
            Assert.True(HAS_TRAIT_FROM(bob, TRAIT_SIGHT_BYPASS, ECHOLOCATION_TRAIT), "a hearing echolocator sees by his echoes");
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_grouped_blindness)));
            Assert.True(Dm.truthy(bob.is_blind_from(ECHOLOCATION_TRAIT)));
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_grouped_see_no_names)));
            var screen = bob.screens[ECHOLOCATION_TRAIT] as atom_movable_screen_fullscreen_echo;
            Assert.NotNull(screen);
            Assert.Equal("echopsyker", screen.icon_state); // echo_icon "psyker" (psyker.dm:20)
            Assert.Equal(PLANE_SPACE_PARALLAX, Dm.num(PLANE_TO_TRUE(screen.plane)));
            Assert.IsType<particles_echo>(screen.particles);
            Assert.True(Dm.@in(screen, bob.client.screen), "the fullscreen is on his screen");
            Assert.True(Dm.@in(echo.focus, bob.actions), "the focus action is granted");
            Assert.True(Dm.truthy(Dm.bitand(bob.sight, SEE_TURFS)), "an echolocator sees the turfs (living.dm:2091)");
            Assert.True(Dm.truthy(Dm.bitand(bob.sight, SEE_MOBS)));
        });

        r.In(() => Waiting.NoSleep(brain.Remove(bob, special: TRUE, movement_flags: NO_ID_TRANSFER)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.Null(bob.GetComponent(typeof(datum_component_echolocation)));
            Assert.True(QDELETED(echo));
            Assert.False(HAS_TRAIT(bob, TRAIT_ECHOLOCATOR));
            Assert.False(HAS_TRAIT(bob, TRAIT_SIGHT_BYPASS));
            Assert.False(Dm.truthy(bob.is_blind_from(ECHOLOCATION_TRAIT)), "the echoes' blindness is cured (the psyker has no eyes: that blindness stays)");
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_grouped_see_no_names)));
            Assert.Null(bob.screens?[ECHOLOCATION_TRAIT]);
            Assert.DoesNotContain(Dm.each(bob.client.images), i => i is image { loc: atom });
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Going_deaf_takes_his_echo_sight_and_hearing_again_gives_it_back()
    {
        var (r, bob, _) = Room(17609);
        Psyker(r, bob);
        r.In(() => ADD_TRAIT(bob, TRAIT_DEAF, "test"));
        r.In(() => Assert.False(HAS_TRAIT(bob, TRAIT_SIGHT_BYPASS), "a deaf echolocator is really blind"));
        r.In(() => REMOVE_TRAIT(bob, TRAIT_DEAF, "test"));
        r.In(() => Assert.True(HAS_TRAIT_FROM(bob, TRAIT_SIGHT_BYPASS, ECHOLOCATION_TRAIT)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Each_pulse_echoes_the_doors_tables_and_items_in_range_and_unechoed_images_fade_and_go()
    {
        var (r, bob, _) = Room(17610);
        var door = Place<obj_machinery_door_airlock>(r, 5, 4);
        var table = Place<obj_structure_table>(r, 3, 6);
        var near = Place<obj_item_wrench>(r, 7, 6); // in sight past the door's side
        var far = Place<obj_item_screwdriver>(r, 9, 6); // six tiles away: past the echo's five
        var chair = Place<obj_structure_chair>(r, 4, 5); // not a kind the echoes show
        Psyker(r, bob);
        r.Step(4); // a fast-process pulse or two

        image doorEcho = Assert.Single(EchoesOn(r, bob, door));
        r.In(() =>
        {
            // the door's special overlay (echolocate.dmi), above the game plane
            Assert.Equal("door", doorEcho.icon_state);
            Assert.Equal("icons/effects/echolocate.dmi", Dm.str(doorEcho.icon));
            Assert.Equal(ABOVE_GAME_PLANE, Dm.num(PLANE_TO_TRUE(doorEcho.plane)));
            Assert.Equal(MOUSE_OPACITY_TRANSPARENT, doorEcho.mouse_opacity);
        });
        image tableEcho = Assert.Single(EchoesOn(r, bob, table));
        r.In(() =>
        {
            // a background thing: its own look, on the wall plane between the floor and the game
            Assert.Equal(table.icon_state, tableEcho.icon_state);
            Assert.Equal(WALL_PLANE, Dm.num(PLANE_TO_TRUE(tableEcho.plane)));
            Assert.Equal(ABOVE_NORMAL_TURF_LAYER, tableEcho.layer);
        });
        image itemEcho = Assert.Single(EchoesOn(r, bob, near));
        r.In(() =>
        {
            Assert.Equal(near.icon_state, itemEcho.icon_state);
            Assert.Equal(ABOVE_GAME_PLANE, Dm.num(PLANE_TO_TRUE(itemEcho.plane)));
            Assert.Equal((0f, 0f, 0f, 0f), (itemEcho.pixel_w, itemEcho.pixel_x, itemEcho.pixel_y, itemEcho.pixel_z));
        });
        Assert.Empty(EchoesOn(r, bob, far));
        Assert.Empty(EchoesOn(r, bob, chair));

        // echoed again at each pulse: the same image is kept, not a second one
        r.Step(Second);
        Assert.Same(doorEcho, Assert.Single(EchoesOn(r, bob, door)));

        // a thing taken out of range is not echoed again: its image fades (0.7 s, then 0.3 s) and goes 0.5 s later
        r.In(() => Waiting.NoSleep(near.forceMove(locate(12, 4, 1))));
        r.Step(Second / 2);
        Assert.Single(EchoesOn(r, bob, near));
        r.Step(2 * Second);
        Assert.Empty(EchoesOn(r, bob, near));
        Assert.Same(doorEcho, Assert.Single(EchoesOn(r, bob, door)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_dead_echolocator_sends_no_more_echoes()
    {
        var (r, bob, _) = Room(17611);
        var door = Place<obj_machinery_door_airlock>(r, 5, 4);
        Psyker(r, bob);
        r.Step(4);
        Assert.Single(EchoesOn(r, bob, door));
        r.In(() => Waiting.NoSleep(bob.death()));
        // the last echo fades and goes; no pulse brings it back
        r.Step(2 * Second);
        Assert.Empty(EchoesOn(r, bob, door));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_focus_window_lists_the_options_and_toggles_what_the_echoes_show()
    {
        var (r, bob, _) = Room(17612);
        var wrench = Place<obj_item_wrench>(r, 5, 4);
        Psyker(r, bob);
        datum_component_echolocation echo = Echo(r, bob);
        r.In(() =>
        {
            // tg's default focus: the first two options, blood and items
            Assert.Equal(new object[] { "Blood", "Items" }, Dm.each(echo.focus.selected_options).ToArray());
            Assert.True(Dm.truthy(is_type_in_typecache(wrench, echo.highlighted_paths)));
        });
        r.Step(4);
        Assert.Single(EchoesOn(r, bob, wrench));

        Take(bob);
        r.In(() => Waiting.NoSleep(echo.focus.Trigger(bob)));
        r.Step(2);
        JsonElement payload = LastFullUpdate(Take(bob), out string window);
        Assert.Equal("EcholocationFocus", InterfaceOf(payload));
        JsonElement data = payload.GetProperty("data");
        Assert.Equal(new[] { "Blood", "Items", "Floor Objects" }, data.GetProperty("all_options").EnumerateArray().Select(e => e.GetString()).ToArray());
        Assert.Equal(new[] { "Blood", "Items" }, data.GetProperty("selected_options").EnumerateArray().Select(e => e.GetString()).ToArray());

        Act(r, bob, window, "toggle", ("option", "Items"));
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal(new object[] { "Blood" }, Dm.each(echo.focus.selected_options).ToArray());
            Assert.False(Dm.truthy(is_type_in_typecache(wrench, echo.highlighted_paths)), "items are no longer echoed");
        });
        r.Step(2 * Second);
        Assert.Empty(EchoesOn(r, bob, wrench));

        Act(r, bob, window, "toggle", ("option", "Floor Objects"));
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal(new object[] { "Blood", "Floor Objects" }, Dm.each(echo.focus.selected_options).ToArray());
            // a floor-plane machine type (tg's typesof machinery and structures whose initial plane is the floor's)
            Assert.True(Dm.truthy(is_type_in_typecache(typeof(obj_machinery_atmospherics_components_unary_vent_pump), echo.highlighted_paths)));
        });
        r.AssertNoRuntimes();
    }
}
