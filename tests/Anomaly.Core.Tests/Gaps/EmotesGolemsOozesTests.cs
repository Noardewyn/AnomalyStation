using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Core.Tests.M4bAudio;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The wing emote, the ink spit's cooldown after an ink kiss and the animals' emotes; the golem's gibtonite fist and bluespace knot,
/// the golem shells and the hazard area that keeps free golems home; the gelatinous cube and the Sholean grapes.
/// </summary>
public class EmotesGolemsOozesTests
{
    private static string Diag(AudioRoom r, Feed feed) =>
        "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static void Golem(AudioRoom r, mob_living_carbon_human who)
    {
        r.In(() => who.set_species(typeof(datum_species_golem)));
        r.Step(2);
    }

    // --- emotes ---

    [Fact]
    public void TheWingEmoteOpensAndClosesWingsThatHaveAnOpenSprite()
    {
        var (r, feed, bob) = Room(16660);
        var wings = r.In(() =>
        {
            var made = Dm.@new<obj_item_organ_wings_angel>();
            Waiting.NoSleep(made.Insert(bob, special: TRUE));
            return made;
        });
        r.Step(2);
        object ran = r.In(() => Waiting.NoSleep(bob.emote("wing", intentional: TRUE)));
        r.Step(2);
        Assert.True(Dm.truthy(ran), Diag(r, feed));
        Assert.True(r.In(() => Dm.truthy(wings.wings_open)));
        Assert.True(feed.Any("opens h") && feed.Any(" wings."), Diag(r, feed));
        r.Step(Second); // the emote's cooldown
        r.In(() => Waiting.NoSleep(bob.emote("wing", intentional: TRUE)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(wings.wings_open)));
        Assert.True(feed.Any("closes h"), Diag(r, feed));

        // a moth's wings have no open sprite: no wing emote for them (they flap instead)
        var (r2, feed2, moth) = Room(16661);
        r2.In(() => Waiting.NoSleep(Dm.@new<obj_item_organ_wings_moth>().Insert(moth, special: TRUE)));
        r2.Step(2);
        Assert.False(Dm.truthy(r2.In(() => Waiting.NoSleep(moth.emote("wing", intentional: TRUE)))));
        Assert.False(feed2.Any("opens h"));
        r.AssertNoRuntimes();
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void AnInkKissPutsTheInkSpitOnCooldown()
    {
        var (r, feed, bob) = Room(16662);
        var spit = r.In(() =>
        {
            var action = Dm.@new<datum_action_cooldown_ink_spit>(bob);
            Waiting.NoSleep(action.Grant(bob));
            return action;
        });
        Assert.Equal(0f, r.In(() => spit.next_use_time));
        r.In(() => Waiting.NoSleep(bob.emote("kiss", intentional: TRUE)));
        r.Step(2);
        Assert.True(feed.Any("You ready your kiss-blowing hand."), Diag(r, feed));
        Assert.NotNull(r.In(() => bob.is_holding_item_of_type(typeof(obj_item_hand_item_kisser_ink))));
        Assert.True(r.In(() => spit.next_use_time > Dm.num(world.time)), Diag(r, feed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAnimalRunsItsOwnEmote()
    {
        var (r, feed, _) = Room(16663);
        var corgi = Place<mob_living_basic_pet_dog_corgi>(r, 6, 4);
        object ran = r.In(() => Waiting.NoSleep(corgi.emote("woof", intentional: TRUE)));
        r.Step(2);
        Assert.True(Dm.truthy(ran), Diag(r, feed));
        Assert.True(feed.Any("woofs happily!"), Diag(r, feed));
        r.AssertNoRuntimes();
    }

    // --- the golem's food ---

    [Fact]
    public void AGolemFedGibtoniteLaunchesItFromItsFist()
    {
        var (r, feed, bob) = Room(16664);
        Golem(r, bob);
        var gibtonite = Place<obj_item_gibtonite>(r, 3, 4);
        r.In(() => ((datum_golem_food_buff)GLOB.golem_stack_food_directory[typeof(obj_item_gibtonite)]).apply_effects(bob, gibtonite));
        r.Step(2);
        var fist = r.In(() => bob.is_holding_item_of_type(typeof(obj_item_gibtonite_hand)) as obj_item_gibtonite_hand);
        Assert.NotNull(fist);
        Assert.Same(fist, r.In(() => gibtonite.loc));
        Assert.True(r.In(() => HAS_TRAIT(fist, TRAIT_NODROP)));

        var far = r.In(() => (turf)locate(9, 4, 1));
        object done = r.In(() => Waiting.NoSleep(fist.ranged_interact_with_atom(far, bob)));
        Assert.Equal(ITEM_INTERACT_SUCCESS, done);
        r.Step(4);
        Assert.True(r.In(() => Dm.truthy(gibtonite.primed)), Diag(r, feed));
        Assert.Equal(2 * SECONDS, r.In(() => gibtonite.det_time));
        Assert.IsAssignableFrom<turf>(r.In(() => gibtonite.loc));
        Assert.True(r.In(() => QDELETED(fist)));
        r.In(() => qdel(gibtonite)); // before it blows
        r.Step(2);
    }

    [Fact]
    public void AGolemFedBluespaceTeleportsNearWhereItPoints()
    {
        var (r, feed, bob) = Room(16665);
        Golem(r, bob);
        r.In(() => ((datum_golem_food_buff)GLOB.golem_stack_food_directory[typeof(obj_item_stack_ore_bluespace_crystal)]).apply_effects(bob, null));
        r.Step(2);
        var knot = r.In(() => bob.is_holding_item_of_type(typeof(obj_item_bluespace_finger)) as obj_item_bluespace_finger);
        Assert.NotNull(knot);

        r.World.Rng.Reseed(16665, 1);
        var target = r.In(() => (turf)locate(7, 4, 1));
        r.In(() => Waiting.Detach(knot.ranged_interact_with_atom(target, bob)));
        r.Step(Second / 2);
        Assert.True(r.In(() => Dm.each<obj_effect_temp_visual_teleport_golem>(target.contents).Any()), "the landing silhouette");
        r.Step(3 * Second);
        var landed = r.In(() => get_turf(bob));
        Assert.True(landed != null, "bob.loc=" + r.In(() => Dm.str(bob.loc)) + " knot.loc=" + r.In(() => Dm.str(knot.loc)) + " " + Diag(r, feed));
        Assert.InRange(r.In(() => Dm.num(get_dist(landed, target))), -1, 2); // BYOND's get_dist of a turf to itself is -1
        Assert.True(r.In(() => QDELETED(knot)), Diag(r, feed));
        r.AssertNoRuntimes();
    }

    // --- golem shells ---

    [Fact]
    public void TenSheetsFinishAShellThatAGhostTakesAsAGolemOfThatMineral()
    {
        var (r, feed, bob) = Room(16666);
        mob_living_carbon_human carl = r.Join(7, 6, "Carl");
        r.Step(2);
        var shell = Place<obj_item_golem_shell>(r, 4, 4);
        var sheets = r.In(() => Dm.@new<obj_item_stack_sheet_mineral_silver>(locate(3, 4, 1), 12));
        r.Step(2);
        r.In(() => Waiting.Detach(shell.item_interaction(bob, sheets)));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(shell)), Diag(r, feed));
        Assert.Equal(2f, r.In(() => Dm.num(sheets.amount)));
        var spawner = r.In(() => Dm.each<obj_effect_mob_spawn_ghost_role_human_golem>((locate(4, 4, 1) as turf).contents).Single());
        Assert.Equal(typeof(obj_item_stack_sheet_mineral_silver), r.In(() => spawner.initial_type));

        var golem = r.In(() => (mob_living_carbon_human)spawner.create(carl));
        r.Step(Second);
        Assert.IsType<datum_species_golem>(r.In(() => golem.dna.species));
        Assert.Equal("Carl", r.In(() => Dm.str(golem.key)));
        // the silver buff, as if the golem had eaten its shell's mineral
        Assert.NotNull(r.In(() => golem.has_status_effect(typeof(datum_status_effect_golem_silver))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AServantShellBindsItsGolemToTheCreator()
    {
        var (r, feed, bob) = Room(16667);
        mob_living_carbon_human carl = r.Join(7, 6, "Carl");
        r.Step(2);
        var shell = Place<obj_item_golem_shell_servant>(r, 4, 4);
        var sheets = r.In(() => Dm.@new<obj_item_stack_sheet_iron>(locate(3, 4, 1), 10));
        r.Step(2);
        r.In(() => Waiting.Detach(shell.item_interaction(bob, sheets)));
        r.Step(5 * Second);
        var spawner = r.In(() => Dm.each<obj_effect_mob_spawn_ghost_role_human_golem_servant>((locate(4, 4, 1) as turf).contents).Single());
        Assert.Same(bob, r.In(() => spawner.owner_ref.resolve()));
        var golem = r.In(() => (mob_living_carbon_human)spawner.create(carl));
        r.Step(Second);
        Assert.StartsWith("Golem (", r.In(() => Dm.str(golem.real_name)));
        Assert.True(feed.Any("Serve " + r.In(() => Dm.str(bob.real_name))), Diag(r, feed));

        // a crowbar takes a finished shell apart
        var another = r.In(() => Dm.@new<obj_effect_mob_spawn_ghost_role_human_golem>(locate(5, 4, 1), null, typeof(obj_item_stack_sheet_iron)));
        var crowbar = r.In(() => Dm.@new<obj_item_crowbar>(locate(3, 4, 1)));
        r.In(() => Waiting.Detach(another.crowbar_act(bob, crowbar)));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(another)));
        Assert.True(r.In(() => Dm.each<obj_item_stack_sheet_mineral_adamantine>((locate(5, 4, 1) as turf).contents).Any()));
        Assert.True(r.In(() => Dm.each<obj_item_stack_sheet_iron>((locate(5, 4, 1) as turf).contents).Any()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheChargedAdamantineExtractMakesAServantShell()
    {
        var (r, feed, bob) = Room(16668);
        var extract = r.In(() => Dm.@new<obj_item_slimecross_charged_adamantine>(bob.loc));
        r.In(() => Waiting.NoSleep(extract.do_effect(bob)));
        r.Step(2);
        Assert.True(feed.Any("produces a fully formed golem shell!"), Diag(r, feed));
        var spawner = r.In(() => Dm.each<obj_effect_mob_spawn_ghost_role_human_golem_servant>((get_turf(bob)).contents).Single());
        Assert.False(r.In(() => InertSeam.IsInert(spawner)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHazardAreaSlowsAFreeGolemOutsideItsHome()
    {
        var (r, feed, bob) = Room(16669);
        var hazard = r.In(() =>
        {
            Waiting.NoSleep(bob.AddComponent(typeof(datum_component_hazard_area), null, Dm.list(typeof(area_golem))));
            return (datum_component_hazard_area)bob.GetComponent(typeof(datum_component_hazard_area));
        });
        Assert.NotNull(hazard);
        r.In(() => hazard.handle_parent_area_change(bob, (area)get_area(bob)));
        r.Step(2);
        Assert.NotNull(r.In(() => bob.has_status_effect(typeof(datum_status_effect_hazard_area))));
        Assert.True(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_status_effect_hazard_area)))));
        // an area the golem made itself is home
        r.In(() => hazard.on_area_creation(SSdcs, (area)get_area(bob), Dm.list(), bob));
        r.In(() => hazard.handle_parent_area_change(bob, Dm.@new<area_golem>()));
        r.Step(2);
        Assert.Null(r.In(() => bob.has_status_effect(typeof(datum_status_effect_hazard_area))));
        r.AssertNoRuntimes();
    }

    // --- oozes ---

    [Fact]
    public void TheGelatinousCubeDevoursWhatItPullsAndPukesItOut()
    {
        var (r, feed, bob) = Room(16670);
        var cube = Place<mob_living_simple_animal_hostile_ooze_gelatinous>(r, 4, 4);
        r.In(() => cube.toggle_ai(AI_OFF));
        Assert.NotNull(r.In(() => cube.consume));
        Assert.NotNull(r.In(() => Dm.locate<datum_action_cooldown_metabolicboost>(cube.actions)));
        r.In(() => Waiting.NoSleep(cube.start_pulling(bob)));
        r.In(() => Waiting.Detach(cube.consume.Trigger()));
        r.Step(2 * Second);
        Assert.Same(cube, r.In(() => bob.loc));
        Assert.True(feed.Any("devours " + r.In(() => Dm.str(bob.real_name)) + "!"), Diag(r, feed));
        float before = r.In(() => Dm.num(bob.get_brute_loss()));
        r.Step(3 * Second);
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) > before, Diag(r, feed));
        r.In(() => Waiting.NoSleep(cube.consume.Trigger()));
        r.Step(2);
        Assert.IsAssignableFrom<turf>(r.In(() => bob.loc));
        Assert.True(feed.Any("pukes out " + r.In(() => Dm.str(bob.real_name)) + "!"), Diag(r, feed));

        // the metabolic boost speeds it up for six seconds at ten nutrition
        var boost = r.In(() => Dm.locate<datum_action_cooldown_metabolicboost>(cube.actions));
        float nutrition = r.In(() => cube.ooze_nutrition);
        r.In(() => Waiting.NoSleep(boost.Trigger()));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(cube.has_movespeed_modifier(typeof(datum_movespeed_modifier_metabolicboost)))), Diag(r, feed));
        Assert.Equal(nutrition - 10, r.In(() => cube.ooze_nutrition));
        r.Step(7 * Second);
        Assert.False(r.In(() => Dm.truthy(cube.has_movespeed_modifier(typeof(datum_movespeed_modifier_metabolicboost)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheGrapesWrapAPulledPersonInAHealingCocoon()
    {
        var (r, feed, bob) = Room(16671);
        var grapes = Place<mob_living_simple_animal_hostile_ooze_grapes>(r, 4, 4);
        r.In(() => grapes.toggle_ai(AI_OFF));
        Assert.NotNull(r.In(() => Dm.locate<datum_action_cooldown_globules>(grapes.actions)));
        var cocoonAction = r.In(() => Dm.locate<datum_action_cooldown_gel_cocoon>(grapes.actions));
        r.In(() => Waiting.NoSleep(grapes.start_pulling(bob)));
        r.In(() => Waiting.Detach(cocoonAction.Trigger()));
        r.Step(2 * Second);
        var cocoon = r.In(() => bob.loc as obj_structure_gel_cocoon);
        Assert.NotNull(cocoon);
        Assert.Equal(20f, r.In(() => grapes.ooze_nutrition)); // 50 - 30
        r.Step(3 * Second);
        Assert.True(r.In(() => Dm.num(((datum_reagents)bob.reagents).get_reagent_amount(typeof(datum_reagent_medicine_atropine)))) > 0, Diag(r, feed));
        Assert.True(r.In(() => Dm.num(((datum_reagents)bob.reagents).get_reagent_amount(typeof(datum_reagent_consumable_milk)))) > 0);
        r.In(() => qdel(cocoon));
        r.Step(2);
        Assert.IsAssignableFrom<turf>(r.In(() => bob.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveAreMadeAndDestroyedCleanly()
    {
        var r = new AudioRoom(7, 7, seed: 16672);
        r.Step();
        foreach (Type type in new[]
        {
            typeof(mob_living_simple_animal_hostile_ooze_gelatinous), typeof(mob_living_simple_animal_hostile_ooze_grapes),
            typeof(obj_structure_gel_cocoon), typeof(obj_item_bluespace_finger), typeof(obj_item_golem_shell),
            typeof(obj_item_golem_shell_servant), typeof(obj_effect_mob_spawn_ghost_role_human_golem),
            typeof(obj_effect_mob_spawn_ghost_role_human_golem_adamantine), typeof(obj_effect_mob_spawn_ghost_role_human_golem_servant),
        })
        {
            atom made = r.In(() => (atom)Dm.@new(type, locate(3, 3, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(made)), type.Name);
            r.In(() => qdel(made));
            r.Step(2);
        }
        // a gibtonite fist with nothing to hold deletes itself
        var empty = r.In(() => Dm.@new<obj_item_gibtonite_hand>(locate(3, 3, 1)));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(empty)));
        r.AssertNoRuntimes();
    }
}
