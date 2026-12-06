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
/// The space ruins' defenders (the living floor, the living limb flesh, the mass of flesh, the mad piano, the Cybersun AI core), the
/// experimental cloner (console, scanner, pod and the things that can go wrong with a clone) and the minebot (its AI, abilities,
/// upgrades and remote control), driven through movement, attacks, the AI's ticks and the windows' acts.
/// </summary>
public class RuinDefendersTests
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
        // the map loader's last step: the atoms that asked for a late initialization get it
        foreach (atom late in Dm.each<atom>(SSatoms.late_loaders.Copy()))
            if (!QDELETED(late))
                late.LateInitialize();
        SSatoms.late_loaders.Cut();
        return made;
    });

    private static string Chat(Feed feed) => string.Join(" | ", feed.Chat.Select(c => c.Html));

    private static float Brute(AudioRoom r, mob_living who) => r.In(() => Dm.num(who.get_brute_loss()));

    private static float Fire(AudioRoom r, mob_living who) => r.In(() => Dm.num(who.get_fire_loss()));

    private static void MoveTo(AudioRoom r, atom_movable who, int x, int y) => r.In(() => Waiting.NoSleep(who.forceMove(locate(x, y, 1))));

    // ---- the living floor ----

    [Fact]
    public void The_living_floor_looks_aggressive_when_someone_comes_near_and_bites_whoever_steps_onto_it()
    {
        var (r, _, bob) = Room(9601);
        var floor = r.In(() => Dm.@new<mob_living_basic_living_floor>(locate(7, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(floor, TRAIT_GODMODE));
            Assert.True(HAS_TRAIT(floor, TRAIT_IMMOBILIZED));
            Assert.Equal("floor", floor.icon_state);
        });

        // coming next to it makes it look hungry, without biting
        MoveTo(r, bob, 6, 4);
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal("floor-hostile", floor.icon_state);
            Assert.Contains("filled with teeth", Dm.str(floor.desc));
        });
        Assert.Equal(0f, Brute(r, bob));

        // stepping onto it is a guaranteed bite
        MoveTo(r, bob, 7, 4);
        float bitten = Brute(r, bob);
        Assert.True(bitten > 0, "the floor did not bite");
        // and its AI keeps biting whoever stays on its tile
        r.Step(4 * Second);
        Assert.True(Brute(r, bob) > bitten, "the AI did not bite again");

        // leaving makes it look like a floor again; nothing but a crowbar hurts it
        MoveTo(r, bob, 3, 4);
        r.Step(2);
        r.In(() => Assert.Equal("floor", floor.icon_state));
        r.In(() => Waiting.NoSleep(floor.apply_damage(60)));
        r.In(() => Assert.Equal(Dm.num(floor.maxHealth), Dm.num(floor.health)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_living_floor_is_pried_up_with_a_crowbar_and_leaves_gibs()
    {
        var (r, _, bob) = Room(9602);
        var floor = r.In(() => Dm.@new<mob_living_basic_living_floor_white>(locate(5, 4, 1)));
        var crowbar = r.In(() => Dm.@new<obj_item_crowbar>(bob.loc));
        r.Step(2);
        r.In(() => Assert.Equal("white", floor.icon_state));
        r.In(() => Waiting.Detach(floor.crowbar_act(bob, crowbar)));
        r.Step(2 * Second);
        r.In(() => Assert.False(QDELETED(floor))); // prying takes five seconds
        r.Step(4 * Second);
        r.In(() =>
        {
            Assert.True(QDELETED(floor));
            Assert.NotEmpty(Dm.each<obj_effect_decal_cleanable_blood_gibs>(world.contents).ToList());
        });
        r.AssertNoRuntimes();
    }

    // ---- the living limb flesh ----

    /// <summary>Hurts Bob's left arm enough to tempt the flesh, then lets its AI attack him until it has latched on.</summary>
    private static void Latch(AudioRoom r, mob_living_carbon_human bob, mob_living_basic_living_limb_flesh flesh)
    {
        r.In(() => Waiting.NoSleep(bob.apply_damage(30, BRUTE, BODY_ZONE_L_ARM)));
        for (int i = 0; i < 40 && r.In(() => flesh.current_bodypart) == null; i++)
            r.Step(Second);
        Assert.NotNull(r.In(() => flesh.current_bodypart));
    }

    [Fact]
    public void The_living_limb_flesh_replaces_a_hurt_limb_feeds_on_its_host_and_lets_go_when_the_host_dies()
    {
        var (r, feed, bob) = Room(9603);
        var flesh = r.In(() => Dm.@new<mob_living_basic_living_limb_flesh>(locate(6, 4, 1)));
        r.Step(2);
        Latch(r, bob, flesh);
        obj_item_bodypart arm = r.In(() => flesh.current_bodypart);
        r.In(() =>
        {
            Assert.IsType<obj_item_bodypart_arm_left_flesh>(arm);
            Assert.Same(arm, bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.Same(arm, flesh.loc);
            Assert.NotEqual(AI_STATUS_ON, Dm.str(((datum_ai_controller)flesh.ai_controller).ai_status));
        });
        Assert.True(feed.Any("tears off your left arm"), Chat(feed));

        // it feeds on its host's nutrition and makes the skin crawl
        float nutrition = r.In(() => Dm.num(bob.nutrition));
        r.Step(120 * Second);
        Assert.True(r.In(() => Dm.num(bob.nutrition)) < nutrition - 3, "the flesh did not drain its host");
        Assert.True(feed.Any("crawls"), Chat(feed));

        // a dead host is left behind: the limb falls off and the flesh wakes up
        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(5 * Second);
        r.In(() =>
        {
            Assert.Null(flesh.current_bodypart);
            Assert.True(isturf(flesh.loc));
            Assert.True(QDELETED(arm));
            Assert.Equal(AI_STATUS_ON, Dm.str(((datum_ai_controller)flesh.ai_controller).ai_status));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_living_limb_flesh_detaches_when_its_host_is_shocked()
    {
        var (r, feed, bob) = Room(9604);
        var flesh = r.In(() => Dm.@new<mob_living_basic_living_limb_flesh>(locate(6, 4, 1)));
        r.Step(2);
        Latch(r, bob, flesh);
        obj_item_bodypart arm = r.In(() => flesh.current_bodypart);
        r.In(() => Waiting.NoSleep(bob.electrocute_act(15, "test", flags: SHOCK_NOGLOVES)));
        // the limb comes off at once, with the flesh still inside it
        r.In(() =>
        {
            Assert.Null(flesh.current_bodypart);
            Assert.Null(bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.Same(arm, flesh.loc);
        });
        Assert.True(feed.Any("left arm begins to convulse wildly"), Chat(feed));
        // and it wakes up two seconds later, which frees the flesh and deletes the limb (its AI then goes after Bob again)
        r.Step(2 * Second - 4);
        r.In(() => Assert.False(QDELETED(arm)));
        r.Step(8);
        r.In(() => Assert.True(QDELETED(arm)));
        r.AssertNoRuntimes();
    }

    // ---- the mass of flesh ----

    [Fact]
    public void The_mass_of_flesh_grabs_whoever_it_hits_assimilates_them_and_lets_them_struggle_free()
    {
        var (r, _, bob) = Room(9605);
        var blob = r.In(() => Dm.@new<mob_living_basic_fleshblob>(locate(5, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(blob, TRAIT_STRONG_GRABBER));
            Assert.Single(Dm.each<datum_action_consume_fleshblob>(blob.actions).ToList());
        });
        // it attacks by itself, grabs the victim and starts assimilating
        r.Step(2 * Second);
        r.In(() => Assert.Same(bob, blob.pulling));
        r.Step(5 * Second);
        r.In(() => Assert.Same(blob, bob.loc));

        // the victim struggles for four seconds and is let out
        r.In(() => Waiting.Detach(blob.container_resist_act(bob)));
        r.Step(5 * Second);
        r.In(() => Assert.NotSame(blob, bob.loc));
        r.AssertNoRuntimes();
    }

    // ---- the mad piano ----

    [Fact]
    public void The_mad_piano_wakes_up_when_someone_comes_near_bites_and_calms_down_after_a_while()
    {
        var (r, _, bob) = Room(9606);
        var piano = r.In(() => Dm.@new<mob_living_basic_mad_piano>(locate(6, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal("space piano", piano.name);
            Assert.Equal("calm", piano.icon_state);
            Assert.True(HAS_TRAIT(piano, TRAIT_IMMOBILIZED));
            Assert.True(HAS_TRAIT(piano, TRAIT_PACIFISM));
        });
        Assert.Equal(0f, Brute(r, bob));

        // a living thing coming next to it wakes it, and it starts to bite
        MoveTo(r, bob, 5, 4);
        r.Step(2);
        r.In(() =>
        {
            Assert.Equal("mad piano", piano.name);
            Assert.Equal("aggressive", piano.icon_state);
            Assert.Contains("big chomping teeth", Dm.str(piano.desc));
            Assert.False(HAS_TRAIT(piano, TRAIT_IMMOBILIZED));
            Assert.False(HAS_TRAIT(piano, TRAIT_PACIFISM));
        });
        r.Step(3 * Second);
        Assert.True(Brute(r, bob) > 0, "the piano did not bite");

        // the tantrum is over after a few seconds, once nobody keeps it up
        MoveTo(r, bob, 1, 1);
        r.Step(10 * Second);
        r.In(() =>
        {
            Assert.Equal("space piano", piano.name);
            Assert.Equal("calm", piano.icon_state);
            Assert.True(HAS_TRAIT(piano, TRAIT_IMMOBILIZED));
            Assert.True(HAS_TRAIT(piano, TRAIT_PACIFISM));
        });
        r.AssertNoRuntimes();
    }

    // ---- the Cybersun AI core ----

    [Fact]
    public void The_cybersun_ai_core_calls_down_lightning_and_a_beam_barrage_on_its_target()
    {
        var (r, _, bob) = Room(9607);
        var core = r.In(() => Dm.@new<mob_living_basic_cybersun_ai_core>(locate(8, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(core, TRAIT_IMMOBILIZED));
            Assert.Equal(2f, Dm.num(Dm.length(core.actions)));
            var controller = (datum_ai_controller)core.ai_controller;
            Assert.IsType<datum_action_cooldown_spell_pointed_lightning_strike>(controller.blackboard[BB_CYBERSUN_CORE_LIGHTNING]);
            Assert.IsType<datum_action_cooldown_spell_pointed_projectile_cybersun_barrage>(controller.blackboard[BB_CYBERSUN_CORE_BARRAGE]);
        });
        bool struck = false;
        bool aimed = false;
        for (int i = 0; i < 40 * Second / 2 && !(struck && aimed); i++)
        {
            r.Step(2);
            struck |= r.In(() => Dm.each<obj_effect_temp_visual_lightning_strike>(world.contents).Any());
            aimed |= r.In(() => Dm.each<obj_projectile>(world.contents).Any());
        }
        Assert.True(struck, "no lightning strike was telegraphed");
        Assert.True(aimed, "no beam was fired");
        r.Step(5 * Second);
        Assert.True(Brute(r, bob) + Fire(r, bob) > 0, "the core did not hurt its target");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_cybersun_ai_core_takes_the_ruins_self_destruct_queue_with_it_when_it_dies()
    {
        var (r, _, _) = Room(9608);
        var shield = Mapped<obj_structure_holosign_barrier_cyborg_cybersun_ai_shield>(r, 4, 6);
        var smes = Mapped<obj_machinery_power_smes_magical_cybersun>(r, 6, 6, Dm.list(Dm.kv("donk_ai_slave", 1)));
        var core = Mapped<mob_living_basic_cybersun_ai_core>(r, 8, 6, Dm.list(Dm.kv("donk_ai_master", 1)));
        r.Step(2);
        // the core pops the queue its partners wait in
        r.In(() => Assert.Null(SSqueuelinks.queues["hauntedtradingpost_sd"]));
        r.In(() => Waiting.NoSleep(core.death()));
        r.Step(2);
        r.In(() =>
        {
            Assert.True(QDELETED(core));
            Assert.True(QDELETED(shield));
            Assert.True(QDELETED(smes));
        });
        // its death leaves a wreck that falls apart in two seconds
        Assert.NotEmpty(r.In(() => Dm.each<obj_effect_temp_visual_cybersun_ai_core_death>(world.contents).ToList()));
        r.Step(3 * Second);
        Assert.Empty(r.In(() => Dm.each<obj_effect_temp_visual_cybersun_ai_core_death>(world.contents).ToList()));
        r.AssertNoRuntimes();
    }

    // ---- the experimental cloner ----

    /// <summary>A player who joins on (x, y) and ghosts: their client is on the observer.</summary>
    private static mob_dead_observer Ghost(AudioRoom r, int x, int y, string key)
    {
        mob_living_carbon_human body = r.Join(x, y, key);
        client player = body.client;
        r.In(() => body.ghostize(TRUE));
        r.Step(2);
        return Assert.IsType<mob_dead_observer>(player.mob);
    }

    private static atom_movable_screen_alert_poll_alert AlertOf(AudioRoom r, mob who)
        => r.In(() => Dm.each(who.alerts).Select(k => who.alerts[k]).OfType<atom_movable_screen_alert_poll_alert>().SingleOrDefault());

    private static datum_tgui WindowOf(AudioRoom r, mob who, datum host, string name) => r.In(() => Dm.@new<datum_tgui>(who, host, name));

    private static void Act(AudioRoom r, mob who, obj_machinery_computer_experimental_cloner console, string action)
        => r.In(() => Waiting.Detach(console.ui_act(action, Dm.list(), Dm.@new<datum_tgui>(who, console, "ExperimentalCloner"))));

    /// <summary>A console linked to a scanner and a pod the way the map loader links them: the machines first, then the console.</summary>
    private static (obj_machinery_experimental_cloner_scanner Scanner, obj_machinery_experimental_cloner Pod, obj_machinery_computer_experimental_cloner Console) Cloner(AudioRoom r)
    {
        var scanner = Mapped<obj_machinery_experimental_cloner_scanner>(r, 6, 6);
        var pod = Mapped<obj_machinery_experimental_cloner>(r, 10, 6);
        var console = Mapped<obj_machinery_computer_experimental_cloner>(r, 8, 7);
        r.Step(2);
        return (scanner, pod, console);
    }

    [Fact]
    public void The_cloner_console_links_up_scans_a_subject_into_a_record_and_shows_it_in_its_window()
    {
        var (r, feed, bob) = Room(9621);
        var (scanner, pod, console) = Cloner(r);
        r.In(() =>
        {
            Assert.Same(scanner, console.input);
            Assert.Same(pod, console.output);
            Assert.Equal(0f, Dm.num(GLOB.experimental_cloner_fuckup_chance) - 50f);
        });
        r.In(() => Dm.@new<datum_tgui>(bob, console, "ExperimentalCloner")); // the window's first look
        DmList empty = r.In(() => Waiting.NoSleep(console.ui_data(bob)) as DmList);
        Assert.Equal(TRUE, empty["linked_scanner"]);
        Assert.Equal(TRUE, empty["linked_pod"]);
        Assert.Null(empty["record_name"]);

        // with nobody in the tank the scan is refused
        Act(r, bob, console, "start_scan");
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(scanner.scanning)));

        // the subject climbs in (a drag onto the tank) and the scan starts
        r.In(() => Waiting.Detach(scanner.mouse_drop_receive(bob, bob)));
        r.Step(2);
        r.In(() => Assert.Same(bob, scanner.occupant));
        Act(r, bob, console, "start_scan");
        r.Step(Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(scanner.scanning));
            Assert.True(Dm.truthy(scanner.locked));
        });
        DmList scanning = r.In(() => Waiting.NoSleep(console.ui_data(bob)) as DmList);
        Assert.Equal(TRUE, scanning["is_scanning"]);
        Assert.Equal(bob.name, Dm.str(scanning["scanner_occupant"]));
        Assert.Equal(Dm.str(((datum_species)bob.dna.species).name), Dm.str(scanning["scanner_species"]));
        r.Step(11 * Second);
        r.In(() =>
        {
            Assert.False(Dm.truthy(scanner.scanning));
            Assert.False(Dm.truthy(scanner.locked));
            Assert.NotNull(console.stored_record);
            Assert.Equal(bob.real_name, console.stored_record.name);
            Assert.NotSame(bob.dna, console.stored_record.dna); // a copy
            Assert.Equal(Dm.str(bob.dna.unique_identity), Dm.str(console.stored_record.dna.unique_identity));
            Assert.Equal(Dm.num(bob.mob_height), Dm.num(console.stored_record.height));
        });
        DmList stored = r.In(() => Waiting.NoSleep(console.ui_data(bob)) as DmList);
        Assert.Equal(bob.real_name, Dm.str(stored["record_name"]));
        Assert.Equal(Dm.str(((datum_species)bob.dna.species).name), Dm.str(stored["record_species"]));

        // clearing the record empties the window
        Act(r, bob, console, "clear_record");
        r.Step(2);
        r.In(() => Assert.Null(console.stored_record));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_subject_locked_in_the_scanner_can_break_out_but_the_scan_is_lost()
    {
        var (r, feed, bob) = Room(9627);
        var (scanner, _, console) = Cloner(r);
        r.In(() => Waiting.Detach(scanner.mouse_drop_receive(bob, bob)));
        r.Step(2);
        Act(r, bob, console, "start_scan");
        r.Step(Second);
        // the door does not budge, and the subject starts pushing it open
        r.In(() => Waiting.Detach(scanner.relaymove(bob, NORTH)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(scanner.locked));
            Assert.Same(bob, scanner.occupant);
        });
        r.Step(4 * Second);
        Assert.True(feed.Any("You successfully break out"), Chat(feed));
        r.In(() =>
        {
            Assert.Null(scanner.occupant);
            Assert.False(Dm.truthy(scanner.scanning));
            Assert.Null(console.stored_record);
        });
        r.Step(12 * Second);
        r.In(() => Assert.Null(console.stored_record)); // the timer is gone with the scan
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_cloner_grows_a_clone_from_the_record_and_gives_it_to_the_ghost_that_signs_up()
    {
        var (r, feed, bob) = Room(9622);
        mob_dead_observer gina = Ghost(r, 12, 2, "Gina");
        client ginaClient = r.In(() => gina.client);
        var (scanner, pod, console) = Cloner(r);
        r.In(() => GLOB.experimental_cloner_fuckup_chance = 0); // nothing goes wrong with this one
        r.In(() => Waiting.Detach(scanner.mouse_drop_receive(bob, bob)));
        r.Step(2);
        Act(r, bob, console, "start_scan");
        r.Step(12 * Second);
        r.In(() => Assert.NotNull(console.stored_record));

        // the pod refuses without a record, and then starts
        Act(r, bob, console, "start_clone");
        r.Step(2);
        r.In(() =>
        {
            Assert.True(Dm.truthy(pod.running));
            Assert.Same(console.stored_record, pod.loaded_record);
            Assert.Equal("pod_1", pod.icon_state);
        });
        r.Step(30 * Second);
        DmList halfway = r.In(() => Waiting.NoSleep(console.ui_data(bob)) as DmList);
        Assert.Equal(TRUE, halfway["is_cloning"]);
        Assert.Equal(bob.real_name, Dm.str(halfway["cloning_name"]));
        Assert.InRange(Dm.num(halfway["cloning_progress"]), 40f, 60f);

        // a second order while it runs is refused; a minute later the clone is done and the ghosts are polled
        Act(r, bob, console, "start_clone");
        r.Step(31 * Second);
        r.In(() => Assert.True(Dm.truthy(pod.awaiting_ghost)));
        atom_movable_screen_alert_poll_alert alert = AlertOf(r, gina);
        Assert.NotNull(alert);
        Click(r, gina, alert);
        r.Step(11 * Second);

        r.In(() =>
        {
            Assert.False(Dm.truthy(pod.running));
            Assert.False(Dm.truthy(pod.awaiting_ghost));
            Assert.Null(pod.loaded_record);
            Assert.Equal("pod_0", pod.icon_state);
            mob clone = ginaClient.mob;
            Assert.IsType<mob_living_carbon_human>(clone);
            Assert.NotSame(bob, clone);
            Assert.Equal(bob.real_name, ((mob_living_carbon_human)clone).real_name);
            Assert.True(isturf(clone.loc)); // out of the pod
            Assert.True(Dm.num(GLOB.experimental_cloner_fuckup_chance) is > 0 and <= 5); // every success makes the next more unstable
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_clone_nobody_takes_over_is_flushed_away()
    {
        var (r, _, bob) = Room(9623);
        Ghost(r, 12, 2, "Gina"); // asked, never answers
        var (scanner, pod, console) = Cloner(r);
        r.In(() => GLOB.experimental_cloner_fuckup_chance = 0);
        r.In(() => Waiting.Detach(scanner.mouse_drop_receive(bob, bob)));
        r.Step(2);
        Act(r, bob, console, "start_scan");
        r.Step(12 * Second);
        Act(r, bob, console, "start_clone");
        r.Step(2);
        int humans = r.In(() => Dm.each<mob_living_carbon_human>(world.contents).Count());
        r.Step(61 * Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(pod.awaiting_ghost));
            Assert.Equal(humans + 1, Dm.each<mob_living_carbon_human>(world.contents).Count()); // the clone, waiting in the pod
        });
        r.Step(11 * Second); // nobody signs up
        r.In(() =>
        {
            Assert.False(Dm.truthy(pod.running));
            Assert.Null(pod.loaded_record);
            Assert.Equal(humans, Dm.each<mob_living_carbon_human>(world.contents).Count());
            Assert.NotEmpty(Dm.each<obj_effect_decal_cleanable_blood_gibs>(world.contents).ToList());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Losing_power_or_taking_the_pod_apart_while_it_grows_a_clone_kills_it()
    {
        var (r, _, bob) = Room(9624);
        var (scanner, pod, console) = Cloner(r);
        r.In(() => Waiting.Detach(scanner.mouse_drop_receive(bob, bob)));
        r.Step(2);
        Act(r, bob, console, "start_scan");
        r.Step(12 * Second);
        Act(r, bob, console, "start_clone");
        r.Step(2 * Second);
        r.In(() => Assert.True(Dm.truthy(pod.running)));
        r.In(() =>
        {
            area room = (area)get_area(pod);
            room.requires_power = TRUE;
            room.power_equip = FALSE;
            pod.power_change();
        });
        r.Step(2);
        r.In(() =>
        {
            Assert.False(Dm.truthy(pod.running));
            Assert.Null(pod.loaded_record);
            Assert.NotEmpty(Dm.each<obj_effect_decal_cleanable_blood_gibs>(world.contents).ToList());
        });
        // the console still has the record, and a new clone can be started once the power is back
        r.In(() =>
        {
            area room = (area)get_area(pod);
            room.power_equip = TRUE;
            pod.power_change();
        });
        Act(r, bob, console, "start_clone");
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(pod.running)));
        r.In(() => Waiting.Detach(pod.deconstruct(TRUE)));
        r.Step(2);
        r.In(() => Assert.True(QDELETED(pod)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_things_that_go_wrong_with_a_clone_each_do_their_damage()
    {
        var (r, feed, bob) = Room(9625, 15, 11);
        var weights = r.In(() => Dm.each(subtypesof(typeof(datum_experimental_cloner_fuckup))).Select(t => Dm.num(Dm.initial(t, "weight"))).ToList());
        Assert.Equal(11, weights.Count);
        Assert.Equal(7, weights.Count(w => w == 3)); // the common ones
        Assert.Equal(4, weights.Count(w => w == 1)); // the rare ones, one of them (the psyker) does nothing in tg

        mob_living_carbon_human Subject(int x) => r.In(() =>
        {
            var human = Dm.@new<mob_living_carbon_human>(locate(x, 8, 1));
            Waiting.NoSleep(human.mind_initialize());
            return human;
        });
        T Fuckup<T>() where T : datum_experimental_cloner_fuckup => r.In(() => Dm.@new<T>());
        void Apply(datum_experimental_cloner_fuckup mistake, mob_living_carbon_human victim) => r.In(() => Waiting.Detach(mistake.apply_to_mob(victim)));
        void After(datum_experimental_cloner_fuckup mistake, mob_living victim) => r.In(() => Waiting.Detach(mistake.post_emerged(victim)));

        // a cat: humans become felinids, others only get the ears, tail and tongue; a felinid is not a valid subject
        var felinise = Fuckup<datum_experimental_cloner_fuckup_felinise>();
        r.In(() =>
        {
            Assert.True(Dm.truthy(felinise.is_valid(typeof(datum_species_human))));
            Assert.False(Dm.truthy(felinise.is_valid(typeof(datum_species_human_felinid))));
        });
        var catboy = Subject(3);
        Apply(felinise, catboy);
        r.Step(2);
        r.In(() => Assert.IsType<datum_species_human_felinid>(catboy.dna.species));

        // bald
        var bald = Fuckup<datum_experimental_cloner_fuckup_bald>();
        r.In(() => Assert.True(Dm.truthy(bald.is_valid(typeof(datum_species_human)))));
        var baldy = Subject(4);
        r.In(() => baldy.set_hairstyle("Afro", update: TRUE));
        Apply(bald, baldy);
        r.Step(2);
        r.In(() => Assert.Equal("Bald", Dm.str(baldy.hairstyle)));

        // brain traumas, scrambled organs and bad genes
        var trauma = Fuckup<datum_experimental_cloner_fuckup_brain_trauma>();
        var troubled = Subject(5);
        Apply(trauma, troubled);
        r.Step(2);
        r.In(() => Assert.True(Dm.num(Dm.length(troubled.get_traumas())) >= 1));
        var scramble = Fuckup<datum_experimental_cloner_fuckup_scramble>();
        var scrambled = Subject(6);
        Apply(scramble, scrambled);
        var mutate = Fuckup<datum_experimental_cloner_fuckup_mutate>();
        var mutated = Subject(7);
        Apply(mutate, mutated);
        r.Step(2);

        // limbs of living flesh, one to three of them, each with its flesh inside
        var lively = Fuckup<datum_experimental_cloner_fuckup_lively_flesh>();
        var fleshy = Subject(8);
        Apply(lively, fleshy);
        r.Step(2);
        r.In(() =>
        {
            int count = Dm.each<obj_item_bodypart>(fleshy.get_bodyparts()).Count(p => p is obj_item_bodypart_arm_left_flesh or obj_item_bodypart_arm_right_flesh or obj_item_bodypart_leg_left_flesh or obj_item_bodypart_leg_right_flesh);
            Assert.InRange(count, 1, 3);
            Assert.Equal(count, Dm.each<mob_living_basic_living_limb_flesh>(world.contents).Count(f => f.current_bodypart?.owner == fleshy));
        });

        // a fly
        var fly = Fuckup<datum_experimental_cloner_fuckup_fly_mishap>();
        var buzzer = Subject(9);
        Apply(fly, buzzer);
        r.Step(2);
        r.In(() => Assert.IsType<datum_species_fly>(buzzer.dna.species));

        // after the clone has come out: skin slithers off, back to the monkey, and the heap of flesh with the mind in it
        var skeletised = Fuckup<datum_experimental_cloner_fuckup_skeletised>();
        var bones = Subject(10);
        After(skeletised, bones);
        r.Step(2);
        r.In(() => Assert.IsType<datum_species_skeleton>(bones.dna.species));
        Assert.True(feed.Any("slithers off in a disgusting heap"));

        var monkey = Fuckup<datum_experimental_cloner_fuckup_monkey>();
        var ape = Subject(11);
        After(monkey, ape);
        r.Step(2);
        Assert.True(feed.Any("hair begins to grow rapidly") || feed.Any("all the hair on your body starts to grow"));

        var total = Fuckup<datum_experimental_cloner_fuckup_total_failure>();
        var victim = Subject(12);
        string name = r.In(() => Dm.str(victim.real_name));
        datum_mind mind = r.In(() => victim.mind);
        After(total, victim);
        r.Step(2 * Second);
        r.In(() =>
        {
            var blob = Dm.each<mob_living_basic_fleshblob>(world.contents).Single();
            Assert.Equal(name, blob.real_name);
            Assert.Same(mind, blob.mind);
            Assert.True(QDELETED(victim) || victim.stat == DEAD);
        });

        // the pod rolls one of them when its chance says so
        var pod = r.In(() => Dm.@new<obj_machinery_experimental_cloner>(locate(13, 2, 1)));
        r.In(() => pod.loaded_record = Dm.@new<datum_experimental_cloning_record>());
        r.In(() => Waiting.Detach(pod.loaded_record.create_profile(bob)));
        r.Step(2);
        r.In(() => GLOB.experimental_cloner_fuckup_chance = 100);
        Assert.NotNull(r.In(() => pod.get_cloning_mistake()));
        r.In(() => GLOB.experimental_cloner_fuckup_chance = 0);
        Assert.Null(r.In(() => pod.get_cloning_mistake()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_evil_clone_must_kill_everyone_else_with_its_name()
    {
        var (r, feed, bob) = Room(9626);
        mob_living_carbon_human other = r.Join(6, 4, "Carl"); // only connected players count
        r.In(() =>
        {
            Waiting.NoSleep(bob.mind_initialize());
            other.real_name = bob.real_name;
            Waiting.NoSleep(bob.mind.add_antag_datum(typeof(datum_antagonist_evil_clone)));
        });
        r.Step(2);
        r.In(() =>
        {
            var antag = Dm.each<datum_antagonist_evil_clone>(bob.mind.antag_datums).Single();
            Assert.Equal(bob.real_name + " Prime", antag.name);
            var objective = Assert.IsType<datum_objective_accept_no_substitutes>(Assert.Single(Dm.each<datum_objective>(antag.objectives).ToList()));
            Assert.Contains(Dm.str(bob.real_name), Dm.str(objective.explanation_text));
            Assert.False(Dm.truthy(objective.check_completion())); // the other bearer of the name still lives
            Waiting.NoSleep(other.death());
            Assert.True(Dm.truthy(objective.check_completion()));
        });
        Assert.True(feed.Any("You are the only") || feed.Any("<b>only</b>"), Chat(feed));
        r.AssertNoRuntimes();
    }

    // ---- the minebot ----

    /// <summary>The job system a minebot's access comes from (the bare test worlds have none; tg's MC always creates it).</summary>
    private static void WithJobs(AudioRoom r) => r.In(() =>
    {
        if (SSid_access != null)
            return;
        if (SSjob == null)
            Dm.@new<datum_controller_subsystem_job>();
        Waiting.NoSleep(Dm.@new<datum_controller_subsystem_id_access>().Initialize());
    });

    private static mob_living_basic_mining_drone Minebot(AudioRoom r, int x, int y)
    {
        WithJobs(r);
        return r.In(() => Dm.@new<mob_living_basic_mining_drone>(locate(x, y, 1)));
    }

    private static datum_ai_controller BrainOf(AudioRoom r, mob_living_basic_mining_drone bot) => r.In(() => (datum_ai_controller)bot.ai_controller);

    private static void Quiet(AudioRoom r, mob_living pawn) => r.In(() => Waiting.NoSleep(((datum_ai_controller)pawn.ai_controller).force_ai_off()));

    private static void Window(AudioRoom r, mob_living_basic_mining_drone bot, mob who, string action, params (string Key, object Value)[] args)
        => r.In(() =>
        {
            DmList @params = Dm.list();
            foreach ((string key, object value) in args)
                @params[key] = value;
            Waiting.Detach(bot.ui_act(action, @params, Dm.@new<datum_tgui>(who, bot, "MineBot")));
        });

    [Fact]
    public void The_minebot_carries_its_gun_obeys_commands_and_opens_its_settings_when_tapped()
    {
        var (r, _, bob) = Room(9631);
        var bot = Minebot(r, 5, 4);
        r.Step(2);
        r.In(() =>
        {
            Assert.NotNull(bot.stored_gun);
            Assert.Same(bot, bot.stored_gun.loc);
            Assert.NotNull(Dm.locate<obj_item_implant_radio_mining>(bot.contents));
            Assert.NotNull(bot.GetComponent(typeof(datum_component_obeys_commands)));
            Assert.NotEmpty(Dm.each(bot.GetComponents(typeof(datum_component_simple_access))).ToList());
            Assert.True(HAS_TRAIT(bot, TRAIT_MINING_AOE_IMMUNE));
            Assert.Equal(5f, Dm.num(Dm.length(bot.actions)));
            var brain = (datum_ai_controller)bot.ai_controller;
            Assert.IsType<datum_action_cooldown_mob_cooldown_missile_launcher>(brain.blackboard[BB_MINEBOT_MISSILE_ABILITY]);
            Assert.IsType<datum_action_cooldown_mob_cooldown_minedrone_dump_ore>(brain.blackboard[BB_MINEBOT_DUMP_ABILITY]);
        });

        // tapping it wakes its AI and opens its window
        r.In(() => Waiting.Detach(bot.attack_hand(bob, Dm.list(Dm.kv(LEFT_CLICK, 1)))));
        r.Step(2);

        Assert.True(r.In(() => Dm.each_cast<datum_tgui>(bob.tgui_open_uis).Select(u => Dm.str(u.@interface)).Contains("MineBot")), "combat=" + r.In(() => Dm.str(bob.combat_mode)) + " " + string.Join(" / ", r.Room.RuntimeText));
        DmList data = r.In(() => Waiting.NoSleep(bot.ui_data(bob)) as DmList);
        Assert.True(Dm.truthy(data["auto_defend"]));
        Assert.True(Dm.truthy(data["plant_mines"]));
        Assert.Equal(3f, Dm.num(data["bot_maintain_distance"]));
        Assert.Equal(125f, Dm.num(data["bot_maxhealth"]));
        Assert.Equal("Default", Dm.str(data["bot_color"]));
        DmList fixedData = r.In(() => Waiting.NoSleep(bot.ui_static_data(bob)) as DmList);
        Assert.Equal("mining_drone", Dm.str(((DmList)fixedData["bot_icon"])["icon_state"]));
        Assert.Equal(4f, Dm.num(Dm.length(fixedData["possible_colors"])));

        // its settings: the mode, the toggles, the distance it keeps, its name and colour
        Window(r, bot, bob, "toggle_mode");
        r.In(() =>
        {
            Assert.True(Dm.truthy(bot.combat_mode));
            Assert.Equal("mining_drone_offense", bot.icon_state);
        });
        Window(r, bot, bob, "toggle_defend");
        Window(r, bot, bob, "toggle_repair");
        Window(r, bot, bob, "toggle_mines");
        Window(r, bot, bob, "change_min_distance", ("distance", 9));
        Window(r, bot, bob, "set_name", ("chosen_name", "Digger 2"));
        Window(r, bot, bob, "set_color", ("chosen_color", "#70d5e7"));
        r.Step(2);
        r.In(() =>
        {
            var brain = (datum_ai_controller)bot.ai_controller;
            Assert.False(Dm.truthy(brain.blackboard[BB_MINEBOT_AUTO_DEFEND]));
            Assert.False(Dm.truthy(brain.blackboard[BB_MINEBOT_REPAIR_DRONE]));
            Assert.False(Dm.truthy(brain.blackboard[BB_MINEBOT_PLANT_MINES]));
            Assert.Equal(5f, Dm.num(brain.blackboard[BB_MINIMUM_SHOOTING_DISTANCE])); // clamped
            Assert.Equal("Digger 2", bot.name);
            Assert.Equal("#70d5e7", Dm.str(bot.neutral_overlay.color));
        });
        Assert.Equal("Blue", Dm.str(r.In(() => Waiting.NoSleep(bot.ui_data(bob)) as DmList)["bot_color"]));
        Window(r, bot, bob, "set_name", ("chosen_name", ""));
        r.In(() => Assert.Equal(Dm.str(Dm.initial(bot, (mob_living_basic_mining_drone p) => p.name)), Dm.str(bot.name))); // back to the factory name

        // alt-clicking toggles the mode as well, and examining shows the dents and the gun's capacity
        r.In(() => Waiting.NoSleep(bot.click_alt(bob)));
        r.In(() => Assert.False(Dm.truthy(bot.combat_mode)));
        r.In(() => Waiting.NoSleep(bot.adjust_brute_loss(80)));
        string examined = r.In(() => string.Join(" ", Dm.each(Waiting.NoSleep(bot.examine(bob))).Select(l => Dm.str(l))));
        Assert.Contains("severely dented", examined);
        Assert.Contains("mod capacity remaining", examined);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_minebots_light_meson_vision_and_ore_dump_work_from_its_actions()
    {
        var (r, feed, bob) = Room(9632);
        var bot = Minebot(r, 6, 4);
        r.Step(2);
        Quiet(r, bot);
        var brain = BrainOf(r, bot);
        var light = r.In(() => (datum_action_cooldown_mob_cooldown)brain.blackboard[BB_MINEBOT_LIGHT_ABILITY]);
        var dump = r.In(() => (datum_action_cooldown_mob_cooldown)brain.blackboard[BB_MINEBOT_DUMP_ABILITY]);
        var meson = r.In(() => Dm.each<datum_action_cooldown_mob_cooldown_minedrone_toggle_meson_vision>(bot.actions).Single());

        r.In(() => Assert.False(Dm.truthy(bot.light_on)));
        r.In(() => Waiting.NoSleep(light.Trigger(bot)));
        r.In(() => Assert.True(Dm.truthy(bot.light_on)));
        r.In(() => Waiting.NoSleep(light.Trigger(bot)));
        r.In(() => Assert.False(Dm.truthy(bot.light_on)));

        float cutoff = r.In(() => Dm.num(bot.lighting_cutoff_green));
        r.In(() => Waiting.NoSleep(meson.Trigger(bot)));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT_FROM(bot, TRAIT_MESON_VISION, ACTION_TRAIT));
            Assert.Equal(cutoff + 15, Dm.num(bot.lighting_cutoff_green));
        });
        Assert.True(feed.Any("You toggle your meson vision on"), Chat(feed));
        r.In(() => Waiting.NoSleep(meson.Trigger(bot)));
        r.In(() =>
        {
            Assert.False(HAS_TRAIT_FROM(bot, TRAIT_MESON_VISION, ACTION_TRAIT));
            Assert.Equal(cutoff, Dm.num(bot.lighting_cutoff_green));
        });

        // nothing to dump, then the ore it carries goes on the floor
        Assert.False(Dm.truthy(r.In(() => Waiting.NoSleep(dump.IsAvailable()))));
        var ore = r.In(() => Dm.@new<obj_item_stack_ore_iron>(bot));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(dump.IsAvailable()))));
        r.In(() => Waiting.NoSleep(dump.Trigger(bot)));
        r.In(() =>
        {
            Assert.Same(bot.loc, ore.loc);
            Assert.Null(Dm.locate<obj_item_stack_ore>(bot.contents));
        });
        r.AssertNoRuntimes();
    }

    /// <summary>A floor without air, where the minebot's rockets and mines work (they need a lavaland's thin air).</summary>
    private static void Airless(AudioRoom r, params (int X, int Y)[] places) => r.In(() =>
    {
        foreach ((int x, int y) in places)
            Waiting.NoSleep(locate(x, y, 1).ChangeTurf(typeof(turf_open_floor_plating_airless)));
    });

    [Fact]
    public void The_minebots_missile_and_landmine_only_work_in_thin_air_and_hurt_who_they_hit()
    {
        var (r, _, bob) = Room(9633);
        Airless(r, (7, 2), (7, 3), (7, 4), (7, 5), (9, 2), (9, 3), (9, 4), (9, 5));
        var bot = Minebot(r, 7, 4);
        r.Step(2);
        Quiet(r, bot);
        var brain = BrainOf(r, bot);
        var missile = r.In(() => (datum_action_cooldown_mob_cooldown_missile_launcher)brain.blackboard[BB_MINEBOT_MISSILE_ABILITY]);
        var mine = r.In(() => (datum_action_cooldown_mob_cooldown_drop_landmine)brain.blackboard[BB_MINEBOT_LANDMINE_ABILITY]);

        // standing on a pressurised floor neither is available
        r.In(() => Waiting.NoSleep(bot.forceMove(locate(5, 7, 1))));
        Assert.False(Dm.truthy(r.In(() => Waiting.NoSleep(missile.IsAvailable()))));
        Assert.False(Dm.truthy(r.In(() => Waiting.NoSleep(mine.IsAvailable()))));
        r.In(() => Waiting.NoSleep(bot.forceMove(locate(7, 4, 1))));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(mine.IsAvailable()))));

        // the missile rises, falls on the marked turf and hurts what stands near it
        MoveTo(r, bob, 9, 3); // next to the marked turf: oview leaves out the centre's own tile
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(missile.Activate(locate(9, 4, 1))))));
        r.Step(Second + 10); // a second of wind-up, then the rocket rises for two
        r.In(() => Assert.NotEmpty(Dm.each<obj_effect_temp_visual_rising_rocket>(world.contents).ToList()));
        r.Step(2 * Second); // and then it falls, over a shadow that shrinks, for 0.7 seconds
        r.In(() => Assert.NotEmpty(Dm.each<obj_effect_temp_visual_falling_rocket>(world.contents).ToList()));
        Assert.True(r.In(() => Dm.truthy(Dm.each<obj_effect_temp_visual_shadow_telegraph>(world.contents).Any())));
        r.Step(Second);
        Assert.True(Brute(r, bob) >= 90, "the missile did not hit: " + Brute(r, bob) + " health=" + r.In(() => Dm.str(bob.health)) + " bobloc=" + r.In(() => bob.x + "," + bob.y) + " smoke=" + r.In(() => Dm.each<obj_effect_particle_effect_fluid_smoke>(world.contents).Count()) + " falling=" + r.In(() => Dm.each<obj_effect_temp_visual_falling_rocket>(world.contents).Count()) + " " + string.Join(" / ", r.Room.RuntimeText));
        // a second one has to wait out the cooldown
        Assert.False(Dm.truthy(r.In(() => Waiting.NoSleep(missile.IsAvailable()))));

        // the landmine goes under the bot; its own side does not set it off, an enemy does
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(mine.Activate()))));
        var landmine = r.In(() => Dm.locate<obj_effect_mine_minebot>(bot.loc.contents));
        Assert.NotNull(landmine);
        r.Step(10 * Second); // it arms itself
        MoveTo(r, bob, 6, 4); // a miner is a friend, whatever the mine's faction list says
        var enemy = r.In(() => Dm.@new<mob_living_basic_stickman>(locate(7, 5, 1)));
        Quiet(r, enemy);
        float health = r.In(() => Dm.num(enemy.health));
        MoveTo(r, enemy, 7, 4);
        r.Step(2);
        MoveTo(r, enemy, 7, 5); // a mine clicks under a foot and goes off when it leaves
        r.Step(2 * Second);
        Assert.True(r.In(() => Dm.num(enemy.health)) <= health - 40, "the mine did not go off: " + string.Join(" / ", r.Room.RuntimeText) + " mine=" + r.In(() => Dm.str(landmine.armed) + Dm.str(landmine.triggered) + QDELETED(landmine)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_remote_control_marks_a_turf_for_the_minebots_rocket_once_primed()
    {
        var (r, _, bob) = Room(9634);
        var remote = r.In(() => Dm.@new<obj_item_minebot_remote_control>(bob.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.put_in_hands(remote)));
        // unprimed, a click does nothing
        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Waiting.NoSleep(remote.interact_with_atom(locate(8, 4, 1), bob, Dm.list()))));
        Assert.Empty(r.In(() => Dm.each<obj_effect_temp_visual_minebot_target>(world.contents).ToList()));
        // priming it, then a click on a wall is refused and a click on the floor marks the turf
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.In(() => Assert.True(Dm.truthy(remote.primed)));
        Assert.Equal(ITEM_INTERACT_SUCCESS, r.In(() => Waiting.NoSleep(remote.interact_with_atom(locate(8, 4, 1), bob, Dm.list()))));
        var marker = r.In(() => Dm.each<obj_effect_temp_visual_minebot_target>(world.contents).Single());
        r.In(() =>
        {
            Assert.Equal(locate(8, 4, 1), marker.loc);
            Assert.False(Dm.truthy(remote.primed));
        });
        // twenty seconds of cooldown, and the marker lasts five
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.In(() => Assert.False(Dm.truthy(remote.primed)));
        r.Step(6 * Second);
        r.In(() => Assert.True(QDELETED(marker)));
        r.Step(15 * Second);
        r.In(() => Waiting.NoSleep(remote.attack_self(bob)));
        r.In(() => Assert.True(Dm.truthy(remote.primed)));
        // moving it unprimes it
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(remote)));
        r.Step(2);
        r.In(() => Assert.False(Dm.truthy(remote.primed)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_minebot_upgrades_add_damage_armor_and_a_shield_that_blocks_weak_hits_and_recharges()
    {
        var (r, feed, bob) = Room(9635);
        var bot = Minebot(r, 6, 4);
        r.Step(2);
        Quiet(r, bot);

        var melee = r.In(() => Dm.@new<obj_item_mine_bot_upgrade>(bob.loc));
        Assert.Equal(ITEM_INTERACT_SUCCESS, r.In(() => Waiting.NoSleep(melee.interact_with_atom(bot, bob, Dm.list()))));
        r.In(() =>
        {
            Assert.Equal(22f, Dm.num(bot.melee_damage_lower));
            Assert.Equal(22f, Dm.num(bot.melee_damage_upper));
            Assert.True(QDELETED(melee));
        });
        var second = r.In(() => Dm.@new<obj_item_mine_bot_upgrade>(bob.loc));
        r.In(() => Waiting.NoSleep(second.interact_with_atom(bot, bob, Dm.list())));
        r.In(() =>
        {
            Assert.Equal(22f, Dm.num(bot.melee_damage_upper)); // already has it
            Assert.False(QDELETED(second));
        });
        Assert.Equal(NONE, r.In(() => Waiting.NoSleep(second.interact_with_atom(bob, bob, Dm.list()))));

        var armor = r.In(() => Dm.@new<obj_item_mine_bot_upgrade_health>(bob.loc));
        r.In(() => Waiting.NoSleep(armor.interact_with_atom(bot, bob, Dm.list())));
        r.In(() =>
        {
            Assert.Equal(170f, Dm.num(bot.maxHealth));
            Assert.True(QDELETED(armor));
        });

        // the AI potion resets both to its own boost
        var potion = r.In(() => Dm.@new<obj_item_slimepotion_sentience_mining>(bob.loc));
        r.In(() => Waiting.NoSleep(potion.after_success(bob, bot)));
        r.In(() =>
        {
            Assert.Equal(130f, Dm.num(bot.maxHealth));
            Assert.Equal(16f, Dm.num(bot.melee_damage_lower));
            Assert.Equal(2 * SECONDS + 10f, Dm.num(bot.stored_gun.recharge_time)); // 2 seconds and the potion's 10 deciseconds
        });

        // the shield blocks the hits that are not too strong, fifteen of them, and then goes down for two minutes
        var shield = r.In(() => Dm.@new<obj_item_mine_bot_upgrade_regnerative_shield>(bob.loc));
        r.In(() => Waiting.NoSleep(shield.interact_with_atom(bot, bob, Dm.list())));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bot, TRAIT_REGEN_SHIELD));
            var component = (datum_component_regenerative_shield)bot.GetComponent(typeof(datum_component_regenerative_shield));
            Assert.Equal(2f, Dm.num(Dm.length(component.shield_overlays)));
            Assert.Equal(2f, Dm.num(Dm.length(bot.vis_contents)));
        });
        Assert.Equal(SUCCESSFUL_BLOCK, r.In(() => Waiting.NoSleep(bot.check_block(bob, 10, "the hit", MELEE_ATTACK, 0, BRUTE))));
        Assert.Equal(NONE, r.In(() => Waiting.NoSleep(bot.check_block(bob, 60, "a big hit", MELEE_ATTACK, 0, BRUTE)))); // too strong
        for (int i = 0; i < 14; i++)
            r.In(() => Waiting.NoSleep(bot.check_block(bob, 10, "the hit", MELEE_ATTACK, 0, BRUTE)));
        Assert.Equal(NONE, r.In(() => Waiting.NoSleep(bot.check_block(bob, 10, "the hit", MELEE_ATTACK, 0, BRUTE)))); // spent
        r.Step(121 * Second);
        Assert.Equal(SUCCESSFUL_BLOCK, r.In(() => Waiting.NoSleep(bot.check_block(bob, 10, "the hit", MELEE_ATTACK, 0, BRUTE))));
        // a minebot that has it already says so
        var again = r.In(() => Dm.@new<obj_item_mine_bot_upgrade_regnerative_shield>(bob.loc));
        r.In(() => Waiting.NoSleep(again.interact_with_atom(bot, bob, Dm.list())));
        r.In(() => Assert.False(QDELETED(again)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_minebot_repairs_a_node_drone_it_attacks()
    {
        var (r, _, bob) = Room(9636);
        var bot = Minebot(r, 6, 4);
        var drone = r.In(() => Dm.@new<mob_living_basic_node_drone>(locate(7, 4, 1)));
        r.Step(2);
        Quiet(r, bot);
        Quiet(r, drone);
        r.In(() => Waiting.NoSleep(drone.adjust_brute_loss(60)));
        float health = r.In(() => Dm.num(drone.health));
        r.In(() => Waiting.Detach(bot.melee_attack(drone)));
        r.Step(2 * Second);
        r.In(() => Assert.Equal(health, Dm.num(drone.health))); // it takes six seconds
        r.Step(6 * Second);
        r.In(() => Assert.Equal(health + 50, Dm.num(drone.health)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_minebot_in_attack_mode_shoots_the_wildlife_it_sees()
    {
        var (r, _, bob) = Room(9637);
        var bot = Minebot(r, 6, 4);
        var mouse = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(10, 4, 1)));
        r.Step(2);
        Window(r, bot, bob, "toggle_mode");
        r.In(() => Assert.True(Dm.truthy(bot.combat_mode)));
        float charge = r.In(() => Dm.num(bot.stored_gun.recharge_time));
        bool dead = false;
        for (int i = 0; i < 30 && !dead; i++)
        {
            r.Step(Second);
            dead = r.In(() => QDELETED(mouse) || mouse.stat == DEAD);
        }
        Assert.True(dead, "the minebot did not kill the mouse");
        Assert.True(charge > 0);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_minebot_told_to_mine_shoots_out_a_mineral_wall_and_collects_the_ore()
    {
        var (r, _, bob) = Room(9638);
        r.In(() => Waiting.NoSleep(locate(6, 6, 1).ChangeTurf(typeof(turf_closed_mineral_iron))));
        // the owner's "mine" command: the pet command that turns the automated mining on
        WithJobs(r);
        var bot = r.In(() =>
        {
            var made = Dm.@new<mob_living_basic_mining_drone>(locate(6, 4, 1));
            var command = Dm.@new<datum_pet_command_automate_mining>();
            Waiting.NoSleep(command.execute_action((datum_ai_controller)made.ai_controller));
            return made;
        });
        r.In(() => Assert.IsAssignableFrom<turf_closed_mineral>(locate(6, 6, 1)));
        r.In(() => Assert.True(Dm.truthy(((datum_ai_controller)bot.ai_controller).blackboard[BB_AUTOMATED_MINING])));
        bool drilled = false;
        bool carrying = false;
        var trail = new List<string>();
        for (int i = 0; i < 60 && !(drilled && carrying); i++)
        {
            r.Step(Second);
            if (i % 3 == 0)
                trail.Add(r.In(() => bot.x + "," + bot.y + ":" + Dm.str(((datum_ai_controller)bot.ai_controller).ai_status) + ":" + string.Join("+", Dm.each(((datum_ai_controller)bot.ai_controller).bt_execution_log).TakeLast(3).Select(b => Dm.str(b)))));
            drilled = r.In(() => !(locate(6, 6, 1) is turf_closed_mineral));
            carrying = r.In(() => Dm.locate<obj_item_stack_ore>(bot.contents) != null);
        }
        Assert.True(drilled, "the wall was not mined: " + string.Join(" > ", trail) + " | " + r.In(() => string.Join(", ", Dm.each(((datum_ai_controller)bot.ai_controller).blackboard).Select(k => Dm.str(k) + "=" + Dm.str(((datum_ai_controller)bot.ai_controller).blackboard[k])))) + " at " + r.In(() => bot.x + "," + bot.y) + " minerals: " + r.In(() => string.Join(";", Dm.each<turf_closed_mineral>(world.contents).Select(t => t.type.Name + "@" + t.x + "," + t.y))) + " " + string.Join(" / ", r.Room.RuntimeText));
        Assert.True(carrying, "the ore was not collected");
        // told to stop, it dumps nothing but stops mining
        var free = r.In(() => Dm.@new<datum_pet_command_free_minebot>());
        r.In(() => Waiting.NoSleep(free.execute_action(BrainOf(r, bot))));
        r.In(() => Assert.False(Dm.truthy(((datum_ai_controller)bot.ai_controller).blackboard[BB_AUTOMATED_MINING])));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_owners_commands_set_what_the_minebot_does_next()
    {
        var (r, _, bob) = Room(9639);
        var bot = Minebot(r, 6, 4);
        var enemy = r.In(() => Dm.@new<mob_living_basic_mouse>(locate(10, 4, 1)));
        r.Step(2);
        Quiet(r, bot);
        Quiet(r, enemy);
        var brain = BrainOf(r, bot);
        T Command<T>() where T : datum_pet_command => r.In(() => Dm.@new<T>());
        void Run(datum_pet_command command) => r.In(() => Waiting.NoSleep(command.execute_action(brain)));
        bool Mining() => r.In(() => Dm.truthy(brain.blackboard[BB_AUTOMATED_MINING]));

        // "mine": for mineral turfs only, and it starts the automated mining
        var mine = Command<datum_pet_command_automate_mining>();
        r.In(() =>
        {
            Waiting.NoSleep(locate(6, 7, 1).ChangeTurf(typeof(turf_closed_mineral_iron)));
            Assert.True(Dm.truthy(mine.valid_callout_target(bob, null, locate(6, 7, 1))));
            Assert.EndsWith("Nanotrasen minebot to start mining!", Dm.str(mine.retrieve_command_text(bot, null)));
        });
        r.In(() => Assert.False(Dm.truthy(mine.valid_callout_target(bob, null, locate(6, 6, 1)))));
        Run(mine);
        Assert.True(Mining());

        // "light" and "dump": the abilities, and dumping stops the mining so that it does not pick the ore up again
        var light = Command<datum_pet_command_minebot_ability_light>();
        Run(light);
        r.In(() => Assert.True(Dm.truthy(bot.light_on)));
        r.Step(2);
        var ore = r.In(() => Dm.@new<obj_item_stack_ore_iron>(bot));
        var dump = Command<datum_pet_command_minebot_ability_dump>();
        Run(dump);
        r.Step(2);
        r.In(() => Assert.Null(Dm.locate<obj_item_stack_ore>(bot.contents)));
        Assert.False(Mining());

        // "free", "idle" and "attack" all end the mining; attacking also sets the combat mode
        Run(mine);
        Assert.True(Mining());
        Run(Command<datum_pet_command_free_minebot>());
        Assert.False(Mining());
        Run(mine);
        Run(Command<datum_pet_command_idle_minebot>());
        Assert.False(Mining());
        Run(mine);
        r.In(() => Assert.False(Dm.truthy(bot.combat_mode)));
        Run(Command<datum_pet_command_attack_minebot>());
        Assert.False(Mining());
        r.In(() => Assert.True(Dm.truthy(bot.combat_mode)));

        // "protect": only when its owner allows it does the bot take the owner's enemy for its target
        var protect = Command<datum_pet_command_protect_owner_minebot>();
        r.In(() => brain.clear_blackboard_key(BB_CURRENT_TARGET));
        r.In(() => brain.set_blackboard_key(BB_MINEBOT_AUTO_DEFEND, FALSE));
        Assert.False(Dm.truthy(r.In(() => Waiting.NoSleep(protect.set_command_target(bot, enemy)))));
        r.In(() => Assert.Null(brain.blackboard[BB_CURRENT_TARGET]));
        r.In(() => brain.set_blackboard_key(BB_MINEBOT_AUTO_DEFEND, TRUE));
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(protect.set_command_target(bot, enemy)))));
        r.In(() => Assert.Same(enemy, brain.blackboard[BB_CURRENT_TARGET]));
        r.AssertNoRuntimes();
    }
}
