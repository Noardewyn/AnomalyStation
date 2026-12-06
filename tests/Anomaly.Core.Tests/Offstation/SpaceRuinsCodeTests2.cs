using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.M3Maps.P2;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The second half of the space ruins' code (the old station's MOD installer and R&amp;D server, the derelict's vault controller, the
/// haunted trading post's traps) and the small types the ruins' maps place: ghost role spawners, spider webs, the mapping helpers
/// and the cult pieces, plus a check that the types the ruin maps place are live.
/// </summary>
public class SpaceRuinsCodeTests2
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed, int width = 13, int height = 9)
    {
        var r = new AudioRoom(width, height, seed: seed);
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
    public void The_mod_installer_mounts_its_unit_onto_the_occupant_and_opens()
    {
        var (r, _, bob) = Room(9501);
        var installer = r.In(() => Dm.@new<obj_machinery_mod_installer>(locate(6, 4, 1)));
        r.Step(2);
        Assert.IsType<obj_item_mod_control_pre_equipped_prototype>(installer.mod_unit);
        var unit = (obj_item_mod_control)installer.mod_unit;
        // tg only starts the suit when the occupant wears both an outer suit and a hat (the installer drops them first), so Bob does
        var vest = r.In(() => Dm.@new<obj_item_clothing_suit_hazardvest>(bob.loc));
        var hat = r.In(() => Dm.@new<obj_item_clothing_head_utility_hardhat>(bob.loc));
        r.In(() =>
        {
            Waiting.NoSleep(bob.equip_to_slot_if_possible(vest, ITEM_SLOT_OCLOTHING));
            Waiting.NoSleep(bob.equip_to_slot_if_possible(hat, ITEM_SLOT_HEAD));
            Assert.Same(vest, bob.wear_suit);
            Assert.Same(hat, bob.head);
        });
        r.In(() =>
        {
            Waiting.NoSleep(installer.open_machine());
            Waiting.NoSleep(installer.close_machine(bob));
        });
        Assert.Same(bob, r.In(() => installer.occupant));
        Assert.True(r.In(() => Dm.truthy(installer.density)));
        r.Step(Second + 2); // the process starts a second after the door shuts
        Assert.True(r.In(() => Dm.truthy(installer.busy)));
        Assert.Equal("mod_installer_raising", r.In(() => installer.icon_state));
        r.Step(3 * Second); // raising, then the active phase (2.5 seconds in)
        Assert.Equal("mod_installer_active", r.In(() => installer.icon_state));
        // the occupant cannot walk out while it works
        r.In(() => Waiting.NoSleep(installer.relaymove(bob, NORTH)));
        Assert.False(r.In(() => Dm.truthy(installer.state_open)));
        r.Step(5 * Second);
        r.In(() => Assert.Same(unit, bob.back));
        r.Step(20 * Second); // the suit's own start-up sequence
        r.In(() =>
        {
            Assert.False(Dm.truthy(installer.busy));
            Assert.True(Dm.truthy(installer.state_open));
            Assert.Null(installer.mod_unit);
            Assert.Same(unit, bob.back);
            Assert.True(Dm.truthy(unit.active), "the suit did not start"); // quick_activation
            Assert.NotSame(vest, bob.wear_suit); // the old clothes were dropped for the suit's parts
            Assert.NotNull(bob.wear_suit);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_old_stations_servers_share_one_techweb_and_turn_research_notes_into_points()
    {
        var (r, _, bob) = Room(9502);
        var first = r.In(() => Dm.@new<obj_machinery_rnd_server_oldstation>(locate(6, 4, 1)));
        var second = r.In(() => Dm.@new<obj_machinery_rnd_server_oldstation>(locate(8, 4, 1)));
        r.Step(2);
        Assert.IsType<datum_techweb_oldstation>(first.stored_research);
        Assert.Same(first.stored_research, second.stored_research);
        float before = r.In(() => Dm.num(first.stored_research.research_points[TECHWEB_POINT_TYPE_GENERIC]));
        var notes = r.In(() => Dm.@new<obj_item_research_notes>(bob.loc));
        r.In(() => notes.value = 250);
        var result = r.In(() => Waiting.NoSleep(first.item_interaction(bob, notes, Dm.list())));
        Assert.Equal(ITEM_INTERACT_SUCCESS, result);
        Assert.Equal(before + 250, r.In(() => Dm.num(second.stored_research.research_points[TECHWEB_POINT_TYPE_GENERIC])));
        Assert.True(r.In(() => QDELETED(notes)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_vault_controller_siphons_power_then_cycles_the_two_vault_airlocks()
    {
        var (r, _, bob) = Room(9503);
        var controller = r.In(() => Dm.@new<obj_machinery_computer_vaultcontroller>(locate(5, 2, 1)));
        // the airlocks the controller finds by their id tag
        var door1 = Mapped<obj_machinery_door_airlock_vault_derelict>(r, 3, 6);
        var door2 = Mapped<obj_machinery_door_airlock_vault_derelict>(r, 7, 6);
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(door1.locked) && Dm.truthy(door1.density));
            // a cable with a powernet that has a surplus lets the controller siphon
            var cable = Dm.@new<obj_structure_cable>(controller.loc);
            var net = Dm.@new<datum_powernet>();
            cable.powernet = net;
            net.avail = 5000;
            net.load = 1000;
            controller.process(2);
            Assert.Same(cable, controller.attached_cable);
            Assert.Equal(4000f, controller.siphoned_power);
            Assert.Equal(5000f, Dm.num(net.load));
        });
        // not charged: the toggle does nothing
        r.In(() => Waiting.NoSleep(controller.ui_act("togglelock", Dm.list(), Dm.@new<datum_tgui>(bob, controller, "VaultController"))));
        r.Step(Second);
        Assert.True(r.In(() => Dm.truthy(door1.density)));
        r.In(() => controller.siphoned_power = controller.siphon_max);
        r.In(() => Waiting.Detach(controller.ui_act("togglelock", Dm.list(), Dm.@new<datum_tgui>(bob, controller, "VaultController"))));
        r.Step(5 * Second);
        r.In(() =>
        {
            Assert.Same(door1, controller.door1);
            Assert.Same(door2, controller.door2);
            Assert.False(Dm.truthy(door1.density));
            Assert.True(Dm.truthy(door1.locked)); // opened, then bolted
            Assert.False(Dm.truthy(door2.density));
            Assert.False(Dm.truthy(controller.locked));
        });
        r.In(() => Waiting.Detach(controller.ui_act("togglelock", Dm.list(), Dm.@new<datum_tgui>(bob, controller, "VaultController"))));
        r.Step(5 * Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(door1.density) && Dm.truthy(door2.density));
            Assert.True(Dm.truthy(controller.locked));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_derelict_vault_airlock_refuses_its_panel_and_the_captains_tape_spawns_unspooled()
    {
        var (r, feed, bob) = Room(9504);
        var door = r.In(() => Dm.@new<obj_machinery_door_airlock_vault_derelict>(locate(7, 6, 1)));
        var driver = r.In(() => Dm.@new<obj_item_screwdriver>(bob.loc));
        r.In(() => Waiting.NoSleep(door.screwdriver_act(bob, driver)));
        Assert.True(feed.Any("makes it impossible to access the panel"));
        var tape = r.In(() => Dm.@new<obj_item_tape_captains_log>(locate(5, 6, 1)));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(tape.unspooled)));
        Assert.True(r.In(() => Dm.num(Dm.length(tape.storedinfo))) > 50);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_sonic_tripwire_springs_its_trap_once_for_a_living_human_and_a_pact_dies_together()
    {
        var (r, _, bob) = Room(9505);
        var wire = Mapped<obj_machinery_button_door_invisible_tripwire>(r, 6, 4);
        var dead = r.Dummy(6, 6);
        var alone = Mapped<obj_machinery_button_door_invisible_tripwire>(r, 6, 6);
        r.In(() => Waiting.NoSleep(dead.death()));
        var pact_a = Mapped<obj_machinery_button_door_invisible_tripwire>(r, 2, 2, Dm.list(Dm.kv("suicide_pact", 1), Dm.kv("suicide_pact_id", "wirepact")));
        var pact_b = Mapped<obj_machinery_button_door_invisible_tripwire>(r, 10, 2, Dm.list(Dm.kv("suicide_pact", 1), Dm.kv("suicide_pact_id", "wirepact")));
        r.Step(2);
        // SSatoms runs the late initialization of what asked for it; the toy room does not, so the pact's pop is done here
        r.In(() =>
        {
            Waiting.NoSleep(pact_a.post_machine_initialize());
            Waiting.NoSleep(pact_b.post_machine_initialize());
        });
        r.In(() => Assert.Equal(INVISIBILITY_ABSTRACT, wire.invisibility));
        // a corpse's step does nothing; Bob's does
        r.In(() => Assert.False(QDELETED(alone)));
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(6, 4, 1))));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(wire)));
        r.In(() => Assert.False(QDELETED(alone)));
        // the pact: one of the two fires and both go
        r.In(() => Assert.False(QDELETED(pact_a) || QDELETED(pact_b)));
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(2, 2, 1))));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(QDELETED(pact_a));
            Assert.True(QDELETED(pact_b));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_self_destructing_button_is_gone_once_pressed()
    {
        var (r, _, bob) = Room(9506);
        var button = Mapped<obj_machinery_button_door_selfdestructs>(r, 6, 4);
        r.Step(2);
        r.In(() => Assert.Equal("button-warning", button.icon_state));
        r.In(() => Waiting.NoSleep(button.attempt_press(bob)));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(button)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_overloader_trap_shocks_whoever_comes_near_and_spares_its_own_faction()
    {
        var (r, feed, bob) = Room(9507);
        var host = r.In(() => Dm.@new<obj_machinery_computer_terminal>(locate(8, 4, 1)));
        var trap = Mapped<obj_effect_overloader_trap>(r, 8, 4);
        var friend = r.Dummy(10, 4);
        r.In(() => friend.add_faction(ROLE_SYNDICATE));
        r.Step(2);
        r.In(() =>
        {
            Assert.Same(host, trap.host_machine);
            Assert.NotNull(trap.proximity_monitor);
        });
        float integrity = r.In(() => Dm.num(host.get_integrity()));
        // Bob steps next to the machine: it shakes, then shocks him
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(7, 4, 1))));
        r.Step(2 * Second);
        Assert.True(feed.Any("You are struck by an arc of electricity!"));
        r.In(() =>
        {
            Assert.True(Dm.num(bob.get_fire_loss()) > 0, "Bob was not shocked");
            Assert.Equal(3f, trap.uses_remaining);
            Assert.True(Dm.num(host.get_integrity()) < integrity);
        });
        // a syndicate mob next to it is let alone: its cooldown is the only thing that moved
        float used = r.In(() => trap.uses_remaining);
        r.In(() => Waiting.NoSleep(friend.forceMove(locate(9, 4, 1))));
        r.Step(2 * Second);
        r.In(() =>
        {
            Assert.Equal(used, trap.uses_remaining);
            Assert.Equal(0f, Dm.num(friend.get_fire_loss()));
        });
        // the trap is disarmed when its machine is gone
        r.In(() => qdel(host));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(8, 5, 1))));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(trap)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_trading_posts_ai_shield_and_smes_line_up_for_the_self_destruct()
    {
        var (r, _, _) = Room(9508);
        var shield = Mapped<obj_structure_holosign_barrier_cyborg_cybersun_ai_shield>(r, 4, 6);
        var smes = Mapped<obj_machinery_power_smes_magical_cybersun>(r, 6, 6, Dm.list(Dm.kv("donk_ai_slave", 1)));
        r.Step(2);
        // both wait in the AI's queue for a partner that never comes
        r.In(() =>
        {
            var queue = SSqueuelinks.queues["hauntedtradingpost_sd"] as datum_queue_link;
            Assert.NotNull(queue);
            Assert.Equal(2f, Dm.num(Dm.length(queue.partners)));
        });
        // made outside the map load, the shield does not queue
        var loose = r.In(() => Dm.@new<obj_structure_holosign_barrier_cyborg_cybersun_ai_shield>(locate(8, 6, 1)));
        r.Step(2);
        r.In(() => Assert.Equal(2f, Dm.num(Dm.length((SSqueuelinks.queues["hauntedtradingpost_sd"] as datum_queue_link).partners))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_flesh_pod_gives_up_its_organ_to_a_blade_and_leaves_an_open_pod()
    {
        var (r, feed, bob) = Room(9509);
        var pod = r.In(() => Dm.@new<obj_structure_meateor_fluff_flesh_pod>(locate(5, 4, 1)));
        r.Step(2);
        Assert.NotNull(r.In(() => pod.stored_organ));
        var knife = r.In(() => Dm.@new<obj_item_knife_kitchen>(bob.loc));
        var blunt = r.In(() => Dm.@new<obj_item_pen>(bob.loc));
        Assert.Equal(NONE, r.In(() => Waiting.NoSleep(pod.item_interaction(bob, blunt, Dm.list()))));
        r.In(() => Waiting.Detach(pod.item_interaction(bob, knife, Dm.list())));
        r.Step(4 * Second);
        r.In(() =>
        {
            Assert.True(QDELETED(pod));
            Assert.Single(Dm.each<obj_structure_meateor_fluff_flesh_pod_open>(locate(5, 4, 1)).ToList());
            Assert.NotEmpty(Dm.each<obj_item_organ>(locate(5, 4, 1)).ToList());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_perforated_tiger_cultist_has_an_exit_wound_in_the_chest()
    {
        var (r, _, _) = Room(9510);
        var spawner = Mapped<obj_effect_mob_spawn_corpse_human_tigercultist_perforated>(r, 5, 4);
        r.Step(2);
        var corpse = r.In(() => Dm.each<mob_living_carbon_human>(locate(5, 4, 1)).Single());
        Assert.Equal(DEAD, r.In(() => corpse.stat));
        var chest = r.In(() => corpse.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart);
        Assert.True(r.In(() => Dm.num(Dm.length(chest.wounds))) >= 1);
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(obj_effect_mob_spawn_ghost_role_human_oldstation_eng))]
    [InlineData(typeof(obj_effect_mob_spawn_ghost_role_human_oldstation_sci))]
    [InlineData(typeof(obj_effect_mob_spawn_ghost_role_human_oldstation_sec))]
    public void An_old_station_pod_wakes_its_crewman_and_leaves_a_used_pod(Type pod_type)
    {
        var r = new AudioRoom(13, 9, seed: 9511);
        var ghost = Ghost(r, 4, 4, "bob");
        var pod = r.In(() => Dm.@new(pod_type, locate(8, 4, 1)) as obj_effect_mob_spawn_ghost_role_human_oldstation);
        r.Step(2);
        var created = r.In(() => pod.create_from_ghost(ghost, FALSE) as mob_living_carbon_human);
        r.Step(2);
        Assert.NotNull(created);
        Assert.Equal("bob", r.In(() => Dm.str(created.ckey)));
        Assert.NotNull(r.In(() => created.w_uniform));
        Assert.NotNull(r.In(() => created.wear_id));
        Assert.True(r.In(() => QDELETED(pod)));
        Assert.Single(r.In(() => Dm.each<obj_structure_showcase_machinery_oldpod_used>(locate(8, 4, 1)).ToList()));
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(obj_effect_mob_spawn_ghost_role_human_syndicatespace), false)]
    [InlineData(typeof(obj_effect_mob_spawn_ghost_role_human_syndicatespace_captain), true)]
    public void The_forgotten_ships_crew_wake_up_as_syndicate_with_codespeak(Type spawner_type, bool captain)
    {
        var r = new AudioRoom(13, 9, seed: 9512);
        var ghost = Ghost(r, 4, 4, "bob");
        var spawner = r.In(() => Dm.@new(spawner_type, locate(8, 4, 1)) as obj_effect_mob_spawn_ghost_role_human_syndicatespace);
        r.Step(2);
        var created = r.In(() => spawner.create_from_ghost(ghost, FALSE) as mob_living_carbon_human);
        r.Step(2);
        Assert.NotNull(created);
        Assert.True(r.In(() => created.faction.Contains(ROLE_SYNDICATE)), "no syndicate faction");
        Assert.True(r.In(() => Dm.truthy(created.has_language(typeof(datum_language_codespeak)))), "no codespeak");
        Assert.Equal(captain, r.In(() => Dm.each<obj_structure_fluff_empty_sleeper_syndicate_captain>(locate(8, 4, 1)).Any()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_asteroid_comms_agent_is_mostly_an_ordinary_syndicate_trooper()
    {
        var (r, _, _) = Room(9513, width: 15, height: 11);
        const int many = 40;
        for (int i = 0; i < many; i++)
            Mapped<obj_effect_mob_spawn_ghost_role_human_lavaland_syndicate_comms_space>(r, 2 + i % 12, 2 + i / 12);
        r.Step(2);
        int spawners = r.In(() => Dm.each<obj_effect_mob_spawn_ghost_role_human_lavaland_syndicate_comms_space>(world.contents).Count(s => !QDELETED(s)));
        int made = r.In(() => Dm.each<mob_living_basic_trooper_syndicate_ranged>(world.contents).Count());
        Assert.Equal(many, made + spawners);
        Assert.True(made > spawners, "troopers " + made + " spawners " + spawners);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_cocoon_splits_open_for_what_it_holds_and_the_effigy_fades_away()
    {
        var (r, feed, bob) = Room(9514);
        var cocoon = r.In(() => Dm.@new<obj_structure_spider_cocoon>(locate(6, 4, 1)));
        var bundle = r.In(() => Dm.@new<obj_item_pen>(cocoon));
        r.Step(2);
        Assert.Contains(cocoon.icon_state, new[] { "cocoon1", "cocoon2", "cocoon3" });
        r.In(() => qdel(cocoon));
        r.Step(2);
        Assert.True(feed.Any("splits open"));
        Assert.Same(locate_in(r, 6, 4), r.In(() => bundle.loc));
        var effigy = r.In(() => Dm.@new<obj_structure_spider_effigy>(locate(8, 4, 1)));
        r.Step(Second);
        Assert.False(r.In(() => QDELETED(effigy)));
        r.Step(70 * Second);
        Assert.True(r.In(() => QDELETED(effigy)));
        r.AssertNoRuntimes();
    }

    /// A player who joins on (x, y) and ghosts: their client is on the observer.
    private static mob_dead_observer Ghost(AudioRoom r, int x, int y, string key)
    {
        mob_living_carbon_human body = r.Join(x, y, key);
        client player = body.client;
        r.In(() => body.ghostize(TRUE));
        r.Step(2);
        return Assert.IsType<mob_dead_observer>(player.mob);
    }

    private static turf locate_in(AudioRoom r, int x, int y) => r.In(() => locate(x, y, 1) as turf);

    [Fact]
    public void Web_spikes_stab_whoever_steps_on_them_and_a_web_passage_seals_the_air()
    {
        var (r, _, bob) = Room(9515);
        var spikes = r.In(() => Dm.@new<obj_structure_spider_spikes>(locate(6, 4, 1)));
        var passage = r.In(() => Dm.@new<obj_structure_spider_passage>(locate(8, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.NotNull(spikes.GetComponent(typeof(datum_component_caltrop)));
            Assert.Equal(-9f, Dm.num(spikes.pixel_x));
            Assert.Equal(ATMOS_PASS_NO, passage.can_atmos_pass);
            Assert.True(Dm.truthy(passage.opacity));
            Assert.False(Dm.truthy(passage.density));
        });
        float brute = r.In(() => Dm.num(bob.get_brute_loss()));
        r.In(() => Waiting.NoSleep(bob.forceMove(locate(6, 4, 1))));
        r.Step(2);
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) > brute, "the spikes did not stab");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_viper_spider_hits_the_wounded_harder_and_can_switch_to_a_defensive_mode()
    {
        var (r, _, bob) = Room(9516);
        var viper = r.In(() => Dm.@new<mob_living_basic_spider_giant_viper>(locate(7, 4, 1)));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(viper._listen_lookup?[COMSIG_HOSTILE_POST_ATTACKINGTARGET]), "the element did not attach"));
        r.In(() => Waiting.NoSleep(bob.adjust_brute_loss(60)));
        float brute = r.In(() => Dm.num(bob.get_brute_loss()));
        // above the threshold nothing extra happens
        r.In(() => viper.SEND_SIGNAL(COMSIG_HOSTILE_POST_ATTACKINGTARGET, Dm.list(viper, bob, TRUE)));
        Assert.Equal(brute, r.In(() => Dm.num(bob.get_brute_loss())));
        // under 20 percent of health the bite is followed by 15 brute
        r.In(() => Waiting.NoSleep(bob.adjust_brute_loss(40)));
        brute = r.In(() => Dm.num(bob.get_brute_loss()));
        r.In(() => viper.SEND_SIGNAL(COMSIG_HOSTILE_POST_ATTACKINGTARGET, Dm.list(viper, bob, TRUE)));
        Assert.True(brute + 15 == r.In(() => Dm.num(bob.get_brute_loss())), r.In(() => "health " + bob.health + " max " + bob.maxHealth + " stat " + bob.stat + " brute " + bob.get_brute_loss()));
        // the defensive mode
        var mode = r.In(() => Dm.each<datum_action_cooldown_mob_cooldown_defensive_mode>(viper.actions).Single());
        r.In(() => Waiting.NoSleep(mode.Activate(viper)));
        r.In(() =>
        {
            Assert.True(Dm.truthy(mode.defense_active));
            Assert.Equal("viper_d", viper.icon_state);
        });
        r.In(() => Waiting.NoSleep(mode.Activate(viper)));
        r.In(() =>
        {
            Assert.False(Dm.truthy(mode.defense_active));
            Assert.Equal("viper", viper.icon_state);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_broken_machine_helper_breaks_the_machine_on_its_tile_and_goes_away()
    {
        var (r, _, _) = Room(9517);
        var terminal = r.In(() => Dm.@new<obj_machinery_computer_terminal>(locate(8, 4, 1)));
        var helper = Mapped<obj_effect_mapping_helpers_broken_machine>(r, 8, 4);
        var lonely = Mapped<obj_effect_mapping_helpers_broken_machine>(r, 10, 6); // nothing to break: it only logs
        r.Step(2);
        r.In(() =>
        {
            helper.LateInitialize(); // SSatoms' late pass, which the toy room does not run
            lonely.LateInitialize();
        });
        r.In(() =>
        {
            Assert.True(Dm.truthy(Dm.bitand(terminal.machine_stat, BROKEN)));
            Assert.True(QDELETED(helper));
            Assert.True(QDELETED(lonely));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_element_injector_gives_the_atom_on_its_tile_the_element_and_goes_away()
    {
        var (r, _, _) = Room(9518);
        var terminal = r.In(() => Dm.@new<obj_machinery_computer_terminal>(locate(8, 4, 1)));
        var injector = Mapped<obj_effect_mapping_helpers_atom_injector_element_injector>(r, 8, 4,
            Dm.list(Dm.kv("target_type", typeof(obj_machinery_computer_terminal)), Dm.kv("element_type", typeof(datum_element_empprotection)), Dm.kv("element_args", Dm.list(EMP_PROTECT_ALL))));
        r.Step(2);
        r.In(() => injector.LateInitialize()); // SSatoms' late pass, which the toy room does not run
        r.In(() =>
        {
            Assert.True(QDELETED(injector));
            Assert.True(Dm.truthy(terminal._listen_lookup?[COMSIG_ATOM_PRE_EMP_ACT]), "the element was not attached");
        });
        // a wrong element type is a mapping error
        var bad = Mapped<obj_effect_mapping_helpers_atom_injector_element_injector>(r, 10, 4);
        r.In(() =>
        {
            bad.element_type = typeof(datum_component_gps);
            Assert.ThrowsAny<Exception>(() => bad.check_validity());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_cult_ruins_pieces_do_what_their_originals_do()
    {
        var (r, _, bob) = Room(9519);
        // the cult barrier shrugs off EMPs
        var shield = r.In(() => Dm.@new<obj_structure_emergency_shield_cult>(locate(4, 6, 1)));
        // the grille cannot be cut or unscrewed, the table not unscrewed or unwrenched
        var grille = r.In(() => Dm.@new<obj_structure_grille_indestructible>(locate(6, 6, 1)));
        var table = r.In(() => Dm.@new<obj_structure_table_reinforced_ctf>(locate(8, 6, 1)));
        var whetstone = r.In(() => Dm.@new<obj_item_sharpener_cult>(bob.loc));
        var robes = r.In(() => Dm.@new<obj_item_clothing_suit_hooded_cultrobes_alt>(bob.loc));
        var pylon = r.In(() => Dm.@new<obj_structure_destructible_cult_pylon>(locate(10, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(shield._listen_lookup?[COMSIG_ATOM_PRE_EMP_ACT]));
            Assert.True(Dm.truthy(grille._listen_lookup?[COMSIG_ATOM_TOOL_ACT(TOOL_WIRECUTTER)]) || Dm.truthy(grille._listen_lookup?[COMSIG_ATOM_TOOL_ACT(TOOL_SCREWDRIVER)]));
            Assert.True(Dm.truthy(table._listen_lookup?[COMSIG_ATOM_SECONDARY_TOOL_ACT(TOOL_WRENCH)]));
            Assert.Equal("cult_sharpener", whetstone.icon_state);
            whetstone.uses = 0;
            Waiting.NoSleep(whetstone.update_icon_state());
            Assert.Equal("cult_sharpener_used", whetstone.icon_state);
            Assert.NotNull(pylon.GetComponent(typeof(datum_component_aura_healing)));
            Assert.Equal(typeof(obj_item_clothing_head_hooded_cult_hoodie_alt), robes.hoodtype);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_pylon_turns_the_floor_around_it_into_cult_floor_one_tile_at_a_time()
    {
        var (r, _, _) = Room(9520);
        var (pylon, before) = r.In(() =>
        {
            var made = Dm.@new<obj_structure_destructible_cult_pylon>(locate(6, 4, 1));
            return (made, CultFloors(made));
        });
        // the pylon processes on its own and turns a floor at a time, a cooldown apart
        r.Step(2 * Second);
        int first = r.In(() => CultFloors(pylon));
        Assert.Equal(before + 1, first);
        r.Step(Second);
        Assert.Equal(first, r.In(() => CultFloors(pylon)));
        r.Step(6 * Second);
        Assert.True(r.In(() => CultFloors(pylon)) > first);
        r.AssertNoRuntimes();
    }

    private static int CultFloors(atom center) => Dm.each<turf>(range(5, center)).Count(t => t is turf_open_floor_engine_cult);

    [Fact]
    public void A_material_airlock_goes_see_through_with_its_glassy_materials_when_it_closes()
    {
        var (r, _, _) = Room(9521);
        // made with their materials, as a map or a door assembly makes them (glass applied to a standing door clears its opacity
        // without its light blocking, and tg's own close then warns of the light blocking's signal registered twice)
        var glassy = Mapped<obj_machinery_door_airlock_material>(r, 6, 4,
            Dm.list(Dm.kv("custom_materials", Dm.list(Dm.kv(typeof(datum_material_glass), SHEET_MATERIAL_AMOUNT)))));
        var iron = Mapped<obj_machinery_door_airlock_material>(r, 8, 4,
            Dm.list(Dm.kv("custom_materials", Dm.list(Dm.kv(typeof(datum_material_iron), SHEET_MATERIAL_AMOUNT)))));
        r.Step(2);
        foreach (var door in new[] { glassy, iron })
            r.In(() => Waiting.Detach(door.open()));
        r.Step(3 * Second);
        Assert.False(r.In(() => Dm.truthy(glassy.density)));
        foreach (var door in new[] { glassy, iron })
            r.In(() => Waiting.Detach(door.close()));
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(glassy.density));
            Assert.False(Dm.truthy(glassy.opacity)); // glass lets the light through
            Assert.True(Dm.truthy(iron.opacity));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_ruins_floors_behave_the_way_tg_makes_them()
    {
        var (r, _, _) = Room(9522);
        var meat = r.In(() => Waiting.NoSleep(locate(4, 6, 1).ChangeTurf(typeof(turf_open_floor_material_meat_airless))) as turf_open_floor_material_meat_airless);
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal(1f, Dm.num(Dm.length(meat.custom_materials)));
            Assert.True(Dm.truthy(meat.has_tile()));
        });
        var sand = r.In(() => Waiting.NoSleep(locate(6, 6, 1).ChangeTurf(typeof(turf_open_misc_sandy_dirt))) as turf_open_misc_sandy_dirt);
        r.In(() =>
        {
            sand.break_tile();
            Assert.Equal("sand_damaged", sand.icon_state);
        });
        // plasma lava burns the living, and an ice moon's is a kind of it
        var lava = r.In(() => Waiting.NoSleep(locate(8, 6, 1).ChangeTurf(typeof(turf_open_lava_plasma_ice_moon))) as turf_open_lava_plasma_ice_moon);
        var victim = r.Dummy(8, 6);
        r.Step(2);
        float tox = r.In(() => Dm.num(victim.get_tox_loss()));
        float fire = r.In(() => Dm.num(victim.get_fire_loss()));
        r.In(() => lava.do_burn(victim, 1));
        r.In(() =>
        {
            Assert.True(Dm.num(victim.get_tox_loss()) > tox);
            Assert.True(Dm.num(victim.get_fire_loss()) > fire);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_cybernetics_pamphlet_drops_its_sample_when_read_and_the_hilbert_note_names_the_mystery_room()
    {
        var (r, feed, bob) = Room(9523);
        var pamphlet = r.In(() => Dm.@new<obj_item_paper_pamphlet_cybernetics>(bob.loc));
        r.Step(2);
        Assert.NotNull(r.In(() => pamphlet.sample));
        Assert.Contains("Has an attached", r.In(() => Dm.str(pamphlet.desc)));
        var sample = r.In(() => pamphlet.sample);
        r.In(() => Waiting.NoSleep(pamphlet.attack_self(bob)));
        Assert.True(feed.Any("a free sample falls out"));
        r.In(() =>
        {
            Assert.Null(pamphlet.sample);
            Assert.DoesNotContain("Has an attached", Dm.str(pamphlet.desc));
            Assert.NotSame(pamphlet, sample.loc);
        });
        float room = r.In(() => Dm.num(GLOB.hhMysteryRoomNumber));
        Assert.InRange(room, 1, 999999); // set when the globals boot
        var note = r.In(() => Dm.@new<obj_item_paper_crumpled_ruins_note_institute>(bob.loc));
        string number = r.In(() => Dm.str(uppertext(num2hex(GLOB.hhMysteryRoomNumber, 0))));
        Assert.Contains("<u>" + number + "</u>", r.In(() => Dm.str(note.default_raw_text)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_secret_recipe_paper_writes_a_recipe_down_once_the_round_is_up()
    {
        var (r, _, bob) = Room(9524);
        var paper = r.In(() => Dm.@new<obj_item_paper_secretrecipe>(bob.loc));
        r.Step(2);
        r.In(() => paper.UpdateInfo());
        string text = r.In(() => Dm.str(paper.get_raw_text()));
        Assert.Contains("Mix slowly", text);
        Assert.Contains("keeping your pH", text);
        // the living read the text, the dead get lorem ipsum
        var data = r.In(() => Waiting.NoSleep(paper.ui_static_data(bob)) as DmList);
        Assert.NotNull(data);
        r.In(() => Waiting.NoSleep(bob.death()));
        var dead_data = r.In(() => Waiting.NoSleep(paper.ui_static_data(bob)) as DmList);
        Assert.Contains("Lorem ipsum", Dm.str(dead_data["text"]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_data_types_of_the_ruins_are_live_and_hold_their_text()
    {
        var (r, _, bob) = Room(9525);
        foreach (Type type in new[]
        {
            typeof(obj_item_paper_fluff_ruins_djstation), typeof(obj_modular_map_root_djstation), typeof(obj_item_paper_fluff_ruins_allamericandiner),
            typeof(turf_open_floor_iron_co2_pressurized), typeof(turf_open_floor_engine_co2_equalized_with_regular_air),
            typeof(obj_item_disk_design_disk_cleric_mace), typeof(obj_item_paper_fluff_ruins_exp_cloning_log), typeof(obj_effect_mob_spawn_corpse_human_laborer),
            typeof(area_awaymission_bmpship_aft), typeof(obj_machinery_computer_terminal_sulaco_overwatch_main),
            typeof(obj_item_clothing_suit_armor_vest_marine_sulaco), typeof(obj_item_broadcast_camera_film_studio),
            typeof(obj_machinery_door_puzzle_keycard_office), typeof(obj_item_keycard_stockroom),
            typeof(obj_item_paper_fluff_ruins_interdyne_note_4), typeof(obj_item_paper_pamphlet_ruin_originalcontent_stickman),
            typeof(obj_item_paper_pamphlet_ruin_spacehotel), typeof(obj_item_card_id_away_the_outlet_mad_manager),
            typeof(obj_item_paper_fluff_ruins_tram_syndicate_blueprints), typeof(obj_item_paper_fluff_ruins_whiteship_cere_cargo_vent),
            typeof(obj_machinery_computer_shuttle_white_ship_ruin), typeof(obj_item_paper_fluff_ruins_oldstation_damagereport),
            typeof(obj_machinery_computer_terminal_derelict_bridge), typeof(obj_item_card_id_away_donk_boss),
            typeof(obj_machinery_porta_turret_syndicate_donk), typeof(obj_structure_sign_poster_contraband_donk_co_directional_north),
            typeof(obj_structure_sign_poster_contraband_mothic_rations_directional_north), typeof(obj_structure_sign_poster_contraband_tea_over_tizira_directional_east),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
        var deskpaper = r.In(() => Dm.@new<obj_item_paper_fluff_ruins_deepstorage_hydro_notice>(locate(5, 4, 1)));
        r.Step(2);
        Assert.Equal("hydroponics notice", r.In(() => Dm.str(deskpaper.name)));
        // the donk poster's browse-more text
        var poster = r.In(() => Dm.@new<obj_structure_sign_poster_contraband_donk_co>(locate(6, 4, 1)));
        var lines = r.In(() => Waiting.NoSleep(poster.examine_more(bob)) as DmList);
        Assert.Equal(4f, Dm.num(Dm.length(lines)));
        r.AssertNoRuntimes();
    }

    /// <summary>
    /// Every type the converted space ruin maps place is live, but the ones left inert on purpose: the heretic and cult antagonist
    /// pieces, the ruin defender mobs, the experimental cloner and the minebot, and the Cards Against Spess decks (their card
    /// texts are not shipped).
    /// </summary>
    [Fact]
    public void Every_type_the_space_ruin_maps_place_is_live_but_the_ones_left_inert_on_purpose()
    {
        string root = MapFixtures.RepoRoot();
        Assert.NotNull(root);
        string ruins = Path.Combine(root, "maps", "RandomRuins", "SpaceRuins");
        Assert.True(Directory.Exists(ruins));
        var placed = new SortedSet<string>(StringComparer.Ordinal);
        var tile = new Regex(@"^\d+,\d+: (?<cell>.*)$");
        foreach (string file in Directory.EnumerateFiles(ruins, "*.as3dmap", SearchOption.AllDirectories))
        {
            foreach (string line in File.ReadLines(file))
            {
                Match m = tile.Match(line);
                if (!m.Success)
                    continue;
                foreach (string part in m.Groups["cell"].Value.Split(" | "))
                {
                    string path = part.Split('{')[0].Trim();
                    if (path.StartsWith('/'))
                        placed.Add(path);
                }
            }
        }
        Assert.True(placed.Count > 300, "too few types placed: " + placed.Count);
        string[] left_inert = { "heretic", "eldritch", "/obj/effect/rune", "juggernaut", "living_floor", "living_limb_flesh", "mad_piano", "cybersun_ai_core",
            "experimental_cloner", "mining_drone", "/obj/item/toy/cards/deck/cas" };
        var missing = new List<string>();
        var inert = new List<string>();
        foreach (string path in placed)
        {
            Type type = DmTypes.FromPath(path);
            if (type == null)
            {
                missing.Add(path);
                continue;
            }
            if (Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false) && !left_inert.Any(path.Contains))
                inert.Add(path);
        }
        Assert.True(missing.Count == 0, "types without a class: " + string.Join(", ", missing));
        Assert.True(inert.Count == 0, "inert: " + string.Join(", ", inert));
    }
}
