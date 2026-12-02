using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Syndicate;

/// <summary>
/// The traitors' last steal targets and objectives (objective_items.dm, objective.dm, theft_tools.dm, aicard_evil.dm) in a booted
/// toy room: the black box and the CMO's hypospray are found by their steal targets; the supermatter sliver is scraped off the
/// crystal, carried in the tongs and sealed in its bin, which completes its steal; a carded AI completes the functional-AI steal
/// while it lives; the destroy-the-AI objective targets the station's AI and completes at its death; the syndiCard brings a ghost
/// in as a syndicate AI and the upgrade disk widens its reach; a plasmaman operative gets the plasmaman kit.
/// </summary>
public class StealTargetsTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.In(() =>
        {
            // the toy room has no z-level traits: its first level is the station (is_station_level's cache)
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
            // the toy room has no APC: free power
            (get_area(locate(5, 5, 1)) as area).requires_power = FALSE;
            // tg's shipped config allows the AI job (game_options.txt ALLOW_AI)
            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_allow_ai), TRUE));
            SSjob.setup_occupations();
        });
        r.Step(Second);
        return (r, feed, bob);
    }

    // tg's admin Make AI: the player becomes an AI where they stand
    private static mob_living_silicon_ai Aiize(AudioRoom r, mob_living_carbon_human who)
    {
        r.In(() => Waiting.Detach(who.AIize(who.client, FALSE)));
        r.Step(Second);
        return r.In(() => Dm.each<mob_living_silicon_ai>(GLOB.ai_list).Single());
    }

    private static datum_objective_steal Steal<T>(AudioRoom r, mob who) where T : datum_objective_item => r.In(() =>
    {
        T item = Dm.@new<T>();
        Assert.False(QDELETED(item), typeof(T).Name + " found no target");
        datum_objective_steal o = Dm.@new<datum_objective_steal>();
        o.owner = who.mind;
        Waiting.NoSleep(o.set_target(item));
        return o;
    });

    private static T Held<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item => r.In(() =>
    {
        T item = Dm.@new<T>(who.loc);
        Waiting.NoSleep(who.put_in_active_hand(item));
        return item;
    });

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[]
        {
            typeof(obj_item_nuke_core_supermatter_sliver), typeof(obj_item_nuke_core_container_supermatter), typeof(obj_item_scalpel_supermatter),
            typeof(obj_item_hemostat_supermatter), typeof(obj_item_blackbox), typeof(obj_item_aicard_syndie), typeof(obj_item_aicard_syndie_loaded),
            typeof(obj_item_disk_computer_syndie_ai_upgrade), typeof(datum_objective_destroy), typeof(datum_objective_item_steal_supermatter),
            typeof(datum_objective_item_steal_functionalai), typeof(datum_objective_item_steal_blackbox), typeof(datum_objective_item_steal_hypo),
            typeof(obj_item_reagent_containers_hypospray_cmo), typeof(datum_outfit_syndicate_plasmaman), typeof(datum_outfit_syndicate_leader_plasmaman),
            typeof(datum_outfit_syndicate_full_plasmaman), typeof(datum_uplink_item_suits_syndi_intellicard), typeof(datum_uplink_item_suits_synd_ai_upgrade),
        })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void TheBlackBoxAndTheHypoAreFoundByTheirStealTargets()
    {
        var (r, _, bob) = Room(17101);
        var box = r.In(() => Dm.@new<obj_item_blackbox>(locate(8, 6, 1)));
        var hypo = r.In(() => Dm.@new<obj_item_reagent_containers_hypospray_cmo>(locate(8, 5, 1)));
        r.Step(2);
        datum_objective_steal stealBox = Steal<datum_objective_item_steal_blackbox>(r, bob);
        datum_objective_steal stealHypo = Steal<datum_objective_item_steal_hypo>(r, bob);
        Assert.Equal("Steal the Blackbox.", r.In(() => stealBox.explanation_text));
        Assert.False(r.In(() => Dm.truthy(stealBox.check_completion())));
        Assert.False(r.In(() => Dm.truthy(stealHypo.check_completion())));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(box)));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(hypo)));
        Assert.True(r.In(() => Dm.truthy(stealBox.check_completion())));
        Assert.True(r.In(() => Dm.truthy(stealHypo.check_completion())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSliverIsScrapedOffTheCrystalCarriedInTheTongsAndSealedInItsBin()
    {
        var (r, feed, bob) = Room(17102);
        var sm = r.In(() =>
        {
            var crystal = Dm.@new<obj_machinery_power_supermatter_crystal_engine>(locate(4, 6, 1));
            crystal.time_frozen();
            crystal.activation_logged = TRUE;
            return crystal;
        });
        r.Step(2);
        // the steal target exists while the station has its main engine
        Assert.Same(sm, r.In(() => GLOB.main_supermatter_engine));
        datum_objective_steal steal = Steal<datum_objective_item_steal_supermatter>(r, bob);
        Assert.True(r.In(() => Dm.@in(typeof(obj_item_storage_box_syndie_kit_supermatter), ((datum_objective_item)steal.targetinfo).special_equipment)));

        var scalpel = Held<obj_item_scalpel_supermatter>(r, bob);
        float uses = r.In(() => Dm.num(scalpel.usesLeft));
        Assert.InRange(uses, 2f, 4f);
        r.Command(() => Waiting.Detach(sm.item_interaction(bob, scalpel)));
        r.Step(5 * Second);
        Assert.True(feed.Any("You extract a sliver from"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.Equal(uses - 1, r.In(() => Dm.num(scalpel.usesLeft)));
        var sliver = r.In(() => Dm.each<obj_item_nuke_core_supermatter_sliver>(range(1, sm)).Single());
        Assert.True(r.In(() => Dm.truthy(sm.supermatter_sliver_removed)));

        // the scalpel does not dust it; the tongs pick it up
        r.In(() => Assert.Equal(ITEM_INTERACT_BLOCKING, Waiting.NoSleep(sliver.item_interaction(bob, scalpel))));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(scalpel)));
        var tongs = Held<obj_item_hemostat_supermatter>(r, bob);
        r.In(() => Waiting.NoSleep(sliver.item_interaction(bob, tongs)));
        r.In(() =>
        {
            Assert.Same(sliver, tongs.sliver);
            Assert.Same(tongs, sliver.loc);
            Assert.Equal("supermatter_tongs_loaded", tongs.icon_state);
        });
        Assert.True(feed.Any("You carefully pick up"));

        // into the bin, which seals after five seconds
        var bin = r.In(() => Dm.@new<obj_item_nuke_core_container_supermatter>(bob.loc));
        r.In(() => Waiting.NoSleep(tongs.interact_with_atom(bin, bob)));
        r.In(() =>
        {
            Assert.Same(bin, sliver.loc);
            Assert.Null(tongs.sliver);
            Assert.Equal("core_container_loaded", bin.icon_state);
        });
        r.Step(6 * Second);
        Assert.Equal("core_container_sealed", r.In(() => bin.icon_state));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/deconstruct.ogg");

        Assert.False(r.In(() => Dm.truthy(steal.check_completion())));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(tongs)));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(bin)));
        Assert.True(r.In(() => Dm.truthy(steal.check_completion())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASliverTouchedByAnythingElseTurnsBothToDust()
    {
        var (r, feed, bob) = Room(17103);
        var sliver = r.In(() => Dm.@new<obj_item_nuke_core_supermatter_sliver>(locate(4, 4, 1)));
        var crowbar = Held<obj_item_crowbar>(r, bob);
        r.In(() => Assert.Equal(FALSE, sliver.can_be_pulled(bob)));
        r.In(() => Waiting.NoSleep(sliver.item_interaction(bob, crowbar)));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(sliver)));
        Assert.True(r.In(() => QDELETED(crowbar)));
        Assert.True(feed.Any("burst into dust!"));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/supermatter.ogg");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACardedAiIsAFunctionalAiWhileItLivesAndTheDestroyObjectiveTargetsIt()
    {
        var (r, _, bob) = Room(17104);
        mob_living_carbon_human alice = r.Join(5, 5, "Alice");
        var ai = Aiize(r, alice);

        // destroy the AI: the station's AI is the target
        datum_objective_destroy destroy = r.In(() =>
        {
            datum_objective_destroy o = Dm.@new<datum_objective_destroy>();
            o.owner = bob.mind;
            Waiting.NoSleep(o.find_target());
            return o;
        });
        Assert.Same(r.In(() => ai.mind), r.In(() => destroy.target));
        Assert.Equal(r.In(() => Dm.text("Destroy [], the experimental AI.", ai.mind.name)), r.In(() => destroy.explanation_text));
        Assert.False(r.In(() => Dm.truthy(destroy.check_completion())));

        // the functional AI: a card holding the live AI
        datum_objective_steal steal = Steal<datum_objective_item_steal_functionalai>(r, bob);
        Assert.True(r.In(() => Dm.@in(typeof(obj_item_mod_control_pre_equipped_nuclear), ((datum_objective_item)steal.targetinfo).altitems)));
        var card = Held<obj_item_aicard>(r, bob);
        r.Command(() => Waiting.Detach(card.interact_with_atom(ai, bob)));
        r.Step(Second);
        Assert.Same(ai, r.In(() => card.AI));
        Assert.True(r.In(() => Dm.truthy(steal.check_completion())));

        r.In(() => Waiting.NoSleep(ai.death()));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(steal.check_completion())));
        Assert.True(r.In(() => Dm.truthy(destroy.check_completion())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSyndiCardBringsInASyndicateAiAndTheDiskWidensItsReach()
    {
        var (r, _, bob) = Room(17105);
        datum_antagonist_nukeop op = r.In(() =>
        {
            // the toy room has no nukie base: it stands in loaded, with no reservation (as SyndicateN2cTests)
            SSmapping.loaded_lazy_templates ??= Dm.list();
            SSmapping.loaded_lazy_templates[LAZY_TEMPLATE_KEY_NUKIEBASE] = TRUE;
            var none = Dm.list();
            none.Add(new object[] { null });
            ((datum_lazy_template)GLOB.lazy_templates[LAZY_TEMPLATE_KEY_NUKIEBASE]).reservations = none;
            var made = Dm.@new<datum_antagonist_nukeop>();
            made.send_to_spawnpoint = FALSE;
            Waiting.NoSleep(bob.mind.add_antag_datum(made));
            return made;
        });
        r.Step(Second);
        mob_living_carbon_human ginaBody = r.Join(7, 4, "Gina");
        client gina = ginaBody.client;
        r.In(() => ginaBody.ghostize(TRUE));
        r.Step(2);
        var ghost = Assert.IsType<mob_dead_observer>(r.In(() => gina.mob));

        var card = Held<obj_item_aicard_syndie_loaded>(r, bob);
        r.Command(() => Waiting.Detach(card.on_poll_concluded(bob, op, ghost)));
        r.Step(Second);
        var ai = r.In(() => card.AI);
        Assert.IsType<mob_living_silicon_ai_weak_syndie>(ai);
        r.In(() =>
        {
            Assert.Same(ai, gina.mob);
            Assert.NotNull(ai.mind.has_antag_datum(typeof(datum_antagonist_nukeop)));
            Assert.True(Dm.@in("Syndicate AI", ai.mind.special_roles));
            Assert.False(Dm.truthy(ai.control_disabled));
            Assert.Equal(1f, ai.interaction_range);
        });
        Assert.Contains("syndicard-full", r.In(() => Dm.each(card.overlays).Select(o => o is string s ? s : Dm.str((o as DmAppearance)?.icon_state)).ToList()));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/machines/chime.ogg");

        // the upgrade disk on the card: two more tiles of reach
        var disk = r.In(() => Dm.@new<obj_item_disk_computer_syndie_ai_upgrade>(bob.loc));
        r.In(() => Waiting.NoSleep(disk.pre_attack(card, bob)));
        Assert.Equal(3f, r.In(() => ai.interaction_range));
        Assert.True(r.In(() => QDELETED(disk)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APlasmamanOperativeGetsThePlasmamanKit()
    {
        var (r, _, bob) = Room(17106);
        r.In(() => bob.set_species(typeof(datum_species_plasmaman)));
        r.Step(2);
        // the operative datum equips through the species registry (equip_species_outfit), as tg's
        r.In(() => Waiting.NoSleep(bob.equip_species_outfit(typeof(datum_outfit_syndicate))));
        r.Step(2);
        r.In(() =>
        {
            Assert.IsType<obj_item_clothing_head_helmet_space_plasmaman_syndie>(bob.head);
            Assert.IsType<obj_item_clothing_under_plasmaman_syndicate>(bob.w_uniform);
        });
    }
}
