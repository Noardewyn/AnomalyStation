using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The first half of the space ruins' code (`mapfluff/ruins/spaceruin_code`: the comms buoy, caravan ambush, cyborg mothership,
/// forgotten ship, meat derelict, eyesnatcher, anomaly research) and what it needs: the lore terminal, the meteor heart with its
/// spine traps, the hollow window spawners and the rusted reinforced wall.
/// </summary>
public class SpaceRuinsCodeTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        r.Step(Second);
        return (r, feed, bob);
    }

    /// <summary>An atom as the map loader makes it: the preloader's var edits, then Initialize with mapload.</summary>
    private static T Mapped<T>(AudioRoom r, int x, int y, DmList edits = null) where T : atom => r.In(() =>
    {
        float previous = SSatoms.initialized;
        SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
        if (edits != null)
            world.preloader_setup(edits, typeof(T));
        T made = Dm.@new<T>(locate(x, y, 1));
        SSatoms.initialized = previous;
        return made;
    });

    [Fact]
    public void The_terminal_gives_its_window_its_text_theme_and_opens_it()
    {
        var (r, _, bob) = Room(9401);
        var terminal = r.In(() => Dm.@new<obj_machinery_computer_terminal_nt_commsbuoy_relay>(locate(5, 4, 1)));
        DmList data = r.In(() => Waiting.NoSleep(terminal.ui_static_data(bob)) as DmList);
        Assert.Equal("LONG-RANGE INTERSTELLAR RELAY OPERATIONS READOUT", Dm.str(data["uppertext"]));
        Assert.Equal("ntos", Dm.str(data["tguitheme"]));
        Assert.Same(terminal.content, data["messages"]);
        Assert.Equal(4f, Dm.num(Dm.length(terminal.content)));

        // the plain terminal's defaults: the hackerman theme and one welcome message
        var plain = r.In(() => Dm.@new<obj_machinery_computer_terminal>(locate(6, 4, 1)));
        DmList plain_data = r.In(() => Waiting.NoSleep(plain.ui_static_data(bob)) as DmList);
        Assert.Equal("hackerman", Dm.str(plain_data["tguitheme"]));
        Assert.Equal(1f, Dm.num(Dm.length(plain_data["messages"])));

        r.In(() => Waiting.NoSleep(terminal.ui_interact(bob)));
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(bob.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.Contains("Terminal", open);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_caravan_and_mothership_navigation_computers_join_the_war_declaration_jam_list_until_destroyed()
    {
        var r = new AudioRoom(13, 9, seed: 9402);
        var freighter = r.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_caravan_trade1>(locate(3, 4, 1)));
        var pirate = r.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_caravan_pirate>(locate(4, 4, 1)));
        var mothership = r.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_cyborg_mothership>(locate(5, 4, 1)));
        foreach (var docker in new obj_machinery_computer_camera_advanced_shuttle_docker[] { freighter, pirate, mothership })
        {
            Assert.True(r.In(() => GLOB.jam_on_wardec.Contains(docker)));
            r.In(() => qdel(docker));
            Assert.False(r.In(() => GLOB.jam_on_wardec.Contains(docker)));
        }

        // the mothership's bridge console broadcasts a GPS signal
        var bridge = r.In(() => Dm.@new<obj_machinery_computer_shuttle_cyborg_mothership_bridge>(locate(6, 4, 1)));
        var gps = r.In(() => bridge.GetComponent(typeof(datum_component_gps)) as datum_component_gps);
        Assert.NotNull(gps);
        Assert.Equal(SPACE_SIGNAL_GPSTAG, gps.gpstag);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_forgotten_ships_password_is_on_its_pamphlet_and_opens_its_voice_door()
    {
        var (r, _, bob) = Room(9403);
        string password = r.In(() => Dm.str(GLOB.fscpassword));
        Assert.Matches(new Regex(@"^[\w-]+ \d{4}$"), password);

        var pamphlet = r.In(() => Dm.@new<obj_item_paper_fluff_ruins_forgottenship_password>(locate(5, 4, 1)));
        Assert.Contains(password, Dm.str(pamphlet.default_raw_text));
        Assert.Equal("paper_words", pamphlet.icon_state);

        var door = r.In(() => Dm.@new<obj_machinery_door_password_voice_sfc>(locate(7, 4, 1)));
        Assert.Equal(password, door.password);
        Assert.True(Dm.truthy(door.density));
        // a wrong word does nothing; the password said nearby opens the door
        r.In(() => Waiting.Detach(door.Hear(bob, null, "swordfish", null, null, null, Dm.list(), Dm.list(), null)));
        r.Step(2 * Second);
        Assert.True(Dm.truthy(door.density));
        r.In(() => Waiting.Detach(door.Hear(bob, null, "open sesame, " + password, null, null, null, Dm.list(), Dm.list(), null)));
        r.Step(3 * Second);
        Assert.False(Dm.truthy(door.density));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_forgotten_ships_captains_sleeper_gives_off_an_encrypted_signal()
    {
        var r = new AudioRoom(9, 9, seed: 9404);
        var sleeper = r.In(() => Dm.@new<obj_structure_fluff_empty_sleeper_syndicate_captain>(locate(4, 4, 1)));
        var gps = r.In(() => sleeper.GetComponent(typeof(datum_component_gps)) as datum_component_gps);
        Assert.NotNull(gps);
        Assert.Equal("Old Encrypted Signal", gps.gpstag);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_lightning_thrower_shocks_the_tiles_around_it_and_clears_them()
    {
        var (r, _, bob) = Room(9405);
        // The test drives process() itself, so the thrower comes off SSprocessing: a fire of its own in the last half second of
        // the step below would shock the diagonals after the clear timer, depending on SSprocessing's random first-fire offset.
        var thrower = r.In(() =>
        {
            var made = Dm.@new<obj_lightning_thrower>(locate(5, 4, 1));
            STOP_PROCESSING(SSprocessing, made);
            return made;
        });
        r.In(() => thrower.process(2));
        // cardinals first: all four neighbours are open floor, and Bob stands on one of them
        Assert.Equal(4f, Dm.num(Dm.length(thrower.signal_turfs)));
        Assert.True(Dm.truthy(thrower.throw_diagonals));
        Assert.True(r.In(() => Dm.num(bob.get_fire_loss())) > 0, "Bob was not shocked");
        // a mob that walks onto a shocked tile is shocked too
        float fire = r.In(() => Dm.num(bob.get_fire_loss()));
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(5, 5, 1))));
        Assert.True(r.In(() => Dm.num(bob.get_fire_loss())) > fire, "a mob entering a shocked tile was not shocked");
        // the shock ends after its duration
        r.Step(Second); // 0.5 seconds
        Assert.Equal(0f, Dm.num(Dm.length(thrower.signal_turfs)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_meat_derelicts_heart_opens_the_lockdown_door_when_it_dies()
    {
        var (r, _, _) = Room(9406);
        var heart = Mapped<mob_living_basic_meteor_heart_opens_puzzle_door>(r, 9, 2, Dm.list(Dm.kv("id", "md_prevault"), Dm.kv("queue_size", 2)));
        var door = Mapped<obj_machinery_door_puzzle_meatderelict>(r, 9, 6);
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(door.density));
            // the holder that outlives the heart sits on its tile
            Assert.Single(Dm.each<obj_effect_puzzle_death_signal_holder>(heart.loc).ToList());
            Assert.Null(SSqueuelinks.queues["md_prevault"]); // two of two: the link popped
            Waiting.NoSleep(heart.death());
        });
        r.Step(Second); // the holder waits its delay (2.5 seconds) before it signals
        Assert.True(Dm.truthy(door.density));
        r.Step(3 * Second);
        Assert.False(Dm.truthy(door.density));
        Assert.Empty(r.In(() => Dm.each<obj_effect_puzzle_death_signal_holder>(locate(9, 2, 1)).ToList()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_lockdown_panel_sounds_an_alarm_and_the_meat_blockade_opens_up()
    {
        var (r, feed, bob) = Room(9407);
        var button = Mapped<obj_machinery_puzzle_button_meatderelict>(r, 5, 4, Dm.list(Dm.kv("queue_size", 2)));
        var blockade = Mapped<obj_structure_puzzle_blockade_meat>(r, 7, 4, Dm.list(Dm.kv("id", "md_prevault")));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(blockade.density)));
        r.In(() => Waiting.NoSleep(button.attack_hand(bob)));
        r.Step(2);
        Assert.True(feed.Any("lets out an alarm as the lockdown is lifted"));
        r.In(() => Assert.False(QDELETED(blockade))); // it shakes for half a second first
        r.Step(Second);
        r.In(() => Assert.True(QDELETED(blockade)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_eyesnatcher_takes_a_targets_eyes_once()
    {
        var (r, feed, bob) = Room(9408);
        var victim = r.Dummy(5, 4);
        var snatcher = r.In(() => Dm.@new<obj_item_eyesnatcher>(bob.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.put_in_hands(snatcher)));
        r.In(() => Assert.Same(snatcher, bob.get_active_held_item()));
        r.In(() => Assert.NotNull(victim.get_organ_slot(ORGAN_SLOT_EYES)));
        r.In(() => Waiting.Detach(snatcher.attack__proc(victim, bob, Dm.list(), null)));
        r.Step(16 * Second); // three do_afters of five seconds
        Assert.True(feed.Any("You successfully extract"));
        r.In(() =>
        {
            Assert.Null(victim.get_organ_slot(ORGAN_SLOT_EYES));
            Assert.True(Dm.truthy(victim.is_blind()));
            Assert.True(Dm.truthy(snatcher.used));
            Assert.Equal("eyesnatcher-used", snatcher.icon_state);
            Assert.Single(Dm.each<obj_item_organ_eyes>(get_turf(victim)).ToList()); // the eyes lie where the victim stands
        });
        // used up: a second try goes the plain attack's way and takes nothing
        r.In(() => Waiting.Detach(snatcher.attack__proc(victim, bob, Dm.list(), null)));
        r.Step(Second);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_safe_anomaly_spawners_make_stable_anomalies_without_cores()
    {
        var r = new AudioRoom(13, 9, seed: 9409);
        var plain = Mapped<obj_effect_spawner_random_environmentally_safe_anomaly>(r, 4, 4);
        var immobile = Mapped<obj_effect_spawner_random_environmentally_safe_anomaly_immobile>(r, 8, 4);
        r.Step(2);
        r.In(() =>
        {
            // a hallucination anomaly sets decoys about itself
            var here = Dm.each<obj_effect_anomaly>(locate(4, 4, 1)).Where(a => a is not obj_effect_anomaly_hallucination_decoy).ToList();
            Assert.True(here.Count == 1, string.Join(", ", here.Select(a => a.GetType().Name)));
            obj_effect_anomaly made = here[0];
            Assert.True(Dm.truthy(made.immortal));
            Assert.StartsWith("hollow ", made.name);
            Assert.Null(made.anomaly_core);
            Assert.DoesNotContain(made.GetType(), new[] { typeof(obj_effect_anomaly_pyro), typeof(obj_effect_anomaly_grav) });

            var there = Dm.each<obj_effect_anomaly>(locate(8, 4, 1)).Where(a => a is not obj_effect_anomaly_hallucination_decoy).ToList();
            Assert.True(there.Count == 1, string.Join(", ", there.Select(a => a.GetType().Name + "@" + a.x + "," + a.y)));
            obj_effect_anomaly still = there[0];
            Assert.True(Dm.truthy(still.immortal));
            Assert.Equal(0f, Dm.num(still.move_chance)); // anchored anomalies do not drift
        });
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_end), NORTH,
        new[] { "obj_structure_grille", "obj_structure_window_spawner_directional_east", "obj_structure_window_spawner_directional_north", "obj_structure_window_spawner_directional_west" })]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_reinforced_middle), EAST,
        new[] { "obj_structure_grille", "obj_structure_window_reinforced_spawner_directional_east", "obj_structure_window_reinforced_spawner_directional_west" })]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_titanium_directional), NORTHEAST,
        new[] { "obj_structure_grille", "obj_structure_window_reinforced_titanium_spawner_directional_east", "obj_structure_window_reinforced_titanium_spawner_directional_north" })]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_survival_pod_end), SOUTH,
        new[] { "obj_structure_grille", "obj_structure_window_reinforced_survival_pod", "obj_structure_window_reinforced_survival_pod_spawner_directional_east", "obj_structure_window_reinforced_survival_pod_spawner_directional_west" })]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_plasma_directional), SOUTHWEST,
        new[] { "obj_structure_grille", "obj_structure_window_plasma", "obj_structure_window_plasma_spawner_directional_west" })]
    [InlineData(typeof(obj_effect_spawner_structure_window_hollow_reinforced_plasma_middle), NORTH,
        new[] { "obj_structure_grille", "obj_structure_window_reinforced_plasma", "obj_structure_window_reinforced_plasma_spawner_directional_north" })]
    public void A_hollow_window_spawner_makes_the_windows_of_its_direction(Type spawner, int dir, string[] expected)
    {
        var r = new AudioRoom(9, 9, seed: 9410);
        r.In(() =>
        {
            float previous = SSatoms.initialized;
            SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
            world.preloader_setup(Dm.list(Dm.kv("dir", dir)), spawner);
            Dm.@new(spawner, locate(4, 4, 1));
            SSatoms.initialized = previous;
        });
        r.Step(2);
        var made = r.In(() => Dm.each<obj>(locate(4, 4, 1)).Select(o => o.GetType().Name).Where(n => n.StartsWith("obj_structure_")).OrderBy(n => n, StringComparer.Ordinal).ToList());
        Assert.Equal(expected.OrderBy(n => n, StringComparer.Ordinal).ToList(), made);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_rusted_reinforced_wall_gets_its_rust()
    {
        var r = new AudioRoom(9, 9, seed: 9411);
        var wall = r.In(() => Waiting.NoSleep(locate(4, 4, 1).ChangeTurf(typeof(turf_closed_wall_r_wall_rust))) as turf_closed_wall_r_wall_rust);
        r.Step(2);
        Assert.NotNull(wall);
        Assert.True(r.In(() => HAS_TRAIT(wall, TRAIT_RUSTY)));
        // a plain reinforced wall has none
        var plain = r.In(() => Waiting.NoSleep(locate(6, 4, 1).ChangeTurf(typeof(turf_closed_wall_r_wall))) as turf_closed_wall_r_wall);
        Assert.False(r.In(() => HAS_TRAIT(plain, TRAIT_RUSTY)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_meteor_heart_sleeps_until_attacked_then_stands_down()
    {
        var (r, _, bob) = Room(9412);
        var heart = r.In(() => Dm.@new<mob_living_basic_meteor_heart>(locate(7, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(heart, TRAIT_IMMOBILIZED));
            Assert.NotNull(heart.soundloop);
            var ai = (datum_ai_controller)heart.ai_controller;
            Assert.NotEqual(AI_STATUS_ON, Dm.str(ai.ai_status));
            // both abilities are granted: the spike chaser and the spine traps
            Assert.Equal(2f, Dm.num(Dm.length(heart.actions)));
            Assert.Equal("heart", heart.icon_state);
            // an attack wakes it, through the signal relay_attackers sends
            heart.SEND_SIGNAL(COMSIG_ATOM_WAS_ATTACKED, Dm.list(heart, bob, 0, 0));
            Assert.Equal(AI_STATUS_ON, Dm.str(ai.ai_status));
            Assert.Equal("heart_aggro", heart.icon_state);
            Waiting.NoSleep(heart.deaggro());
            Assert.Equal("heart", heart.icon_state);
            Assert.NotEqual(AI_STATUS_ON, Dm.str(ai.ai_status));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_meteor_hearts_spine_traps_mark_zones_that_stab_whoever_steps_on_them()
    {
        var (r, _, bob) = Room(9413);
        var heart = r.In(() => Dm.@new<mob_living_basic_meteor_heart>(locate(7, 4, 1)));
        r.Step(2);
        var traps = r.In(() => Dm.each<datum_action_cooldown_mob_cooldown_spine_traps>(heart.actions).Single());
        r.In(() => Waiting.NoSleep(traps.Activate(bob)));
        var spines = r.In(() => Dm.each<obj_effect_temp_visual_thrusting_spines>().ToList());
        Assert.InRange(spines.Count, 9, 27); // up to three 3x3 zones
        r.Step(Second + 2); // the spines are ready after a second
        var spine = spines.First();
        float brute = r.In(() => Dm.num(bob.get_brute_loss()));
        r.In(() => Waiting.NoSleep(bob.forceMove(get_turf(spine)))); // stepping on the tile stabs, through connect_loc
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) > brute, "the spines did not stab");
        r.Step(10 * Second);
        Assert.Empty(r.In(() => Dm.each<obj_effect_temp_visual_thrusting_spines>().ToList())); // they retract and vanish
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_meteor_hearts_death_pops_the_eyeballs_around_it()
    {
        var (r, _, _) = Room(9414);
        var eyeball = r.In(() => Dm.@new<obj_structure_meateor_fluff_eyeball>(locate(3, 2, 1)));
        r.In(() => Dm.@new<obj_effect_temp_visual_meteor_heart_death>(locate(7, 4, 1)));
        r.Step(2 * Second);
        Assert.False(r.In(() => QDELETED(eyeball)));
        r.Step(3 * Second); // the heart dies after three seconds and each eyeball pops a moment later
        Assert.True(r.In(() => QDELETED(eyeball)));
        r.AssertNoRuntimes();
    }
}
