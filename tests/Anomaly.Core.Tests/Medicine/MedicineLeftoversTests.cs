using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Medicine;

/// <summary>
/// tg's medicine and chemistry pieces: romerol plants a dormant zombie infection that raises its dead host; the health analyzer's
/// husk lines and time since death; the sequence scanner reads a body's mutations; eye damage into nearsightedness and blindness;
/// hitting a brain fails it; the cigarette swallowed on a heavy hit chokes; the lungs' bronchodilation alerts; a disabled hand drops
/// what it holds; the pest killer kills a bug; the backpack chemical injector; a mutation toxin turns a human into a moth; oil
/// blood and other easy ignite things burn up under a hot tool; water wets a hairless hide.
/// </summary>
public class MedicineLeftoversTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, bob);
    }

    private static void Inject(AudioRoom r, mob_living target, Type reagent, float amount) => r.In(() =>
    {
        var holder = Dm.@new<datum_reagents>(100);
        Waiting.NoSleep(holder.add_reagent(reagent, amount));
        Waiting.NoSleep(holder.trans_to(target, amount, methods: INJECT));
    });

    [Fact]
    public void RomerolInABodyThatDiesRaisesItAsAZombie()
    {
        var (r, bob) = Room(15801);
        Inject(r, bob, typeof(datum_reagent_romerol), 1);
        Assert.IsType<obj_item_organ_zombie_infection_nodamage>(r.In(() => bob.get_organ_slot(ORGAN_SLOT_ZOMBIE)));

        // a second dose plants no second tumour
        Assert.Equal(FALSE, r.In(() => Dm.@new<datum_reagent_romerol>().can_infect(bob, 5, INGEST)));

        // the tumour is dormant: it does not hurt a living host
        float tox = r.In(() => Dm.num(bob.get_tox_loss()));
        r.Step(10 * Second);
        Assert.Equal(tox, r.In(() => Dm.num(bob.get_tox_loss())));

        r.In(() => Waiting.NoSleep(bob.death()));
        Assert.Equal(DEAD, r.In(() => bob.stat));
        // revive_time_max is 70 seconds
        r.Step(75 * Second);
        Assert.NotEqual(DEAD, r.In(() => bob.stat));
        Assert.True(r.In(() => Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_zombie)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRomerolKitIsSold()
    {
        var (r, _) = Room(15802);
        Assert.False(r.In(() => UplinkWaits.ContainsKey(typeof(datum_uplink_item_stealthy_weapons_romerol_kit))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheAnalyzerShowsTheHuskCauseAndTheTimeSinceDeath()
    {
        var (r, bob) = Room(15803);
        mob_living_carbon_human carol = r.Join(6, 4, "Carol");
        r.Step(Second);
        r.In(() => bob.become_husk(BURN));
        string advanced = r.In(() => Dm.str(healthscan(carol, bob, SCANNER_VERBOSE, SCANPOWER_ADVANCED, FALSE)));
        Assert.Contains("Subject has been husked by severe burns.", advanced, StringComparison.Ordinal);
        string normal = r.In(() => Dm.str(healthscan(carol, bob, SCANNER_VERBOSE, SCANPOWER_BASIC, FALSE)));
        Assert.Contains("Subject has been husked.", normal, StringComparison.Ordinal);

        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(120 * Second);
        string dead = r.In(() => Dm.str(healthscan(carol, bob, SCANNER_VERBOSE, SCANPOWER_BASIC, FALSE)));
        Assert.Contains("Time of Death:", dead, StringComparison.Ordinal);
        Assert.Contains("Subject died 2 minutes ago.", dead, StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSequenceScannerSavesABodysMutations()
    {
        var (r, bob) = Room(15804);
        var feed = Listen(r);
        mob_living_carbon_human carol = r.Join(6, 4, "Carol");
        r.Step(Second);
        var scanner = r.In(() => Dm.@new<obj_item_sequence_scanner>(carol.loc));
        r.In(() => scanner.gene_scan(bob, carol));
        Assert.True(r.In(() => LAZYLEN(scanner.buffer)) > 0);
        Assert.True(feed.Any("DNA sequence has been saved to buffer."));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EyeDamageBringsNearsightednessThenBlindness()
    {
        var (r, bob) = Room(15805);
        var eyes = r.In(() => (obj_item_organ_eyes)bob.get_organ_slot(ORGAN_SLOT_EYES));
        Assert.False(r.In(() => Dm.truthy(bob.is_nearsighted_from(EYE_DAMAGE))));

        // past the low threshold (20): nearsighted, drawn as the impaired fullscreen
        r.In(() => Waiting.NoSleep(eyes.apply_organ_damage(25)));
        r.Step(Second);
        Assert.True(r.In(() => Dm.truthy(bob.is_nearsighted_from(EYE_DAMAGE))));
        Assert.IsType<atom_movable_screen_fullscreen_impaired>(r.In(() => bob.screens?["nearsighted"]));

        // at the maximum (50) the eyes fail and the body is blind
        r.In(() => Waiting.NoSleep(eyes.apply_organ_damage(50)));
        r.Step(Second);
        Assert.True(r.In(() => Dm.truthy(bob.is_blind_from(EYE_DAMAGE))));

        // healed below the low threshold, the eyes see again
        r.In(() => Waiting.NoSleep(eyes.set_organ_damage(0)));
        r.Step(Second);
        Assert.False(r.In(() => Dm.truthy(bob.is_blind_from(EYE_DAMAGE))));
        Assert.False(r.In(() => Dm.truthy(bob.is_nearsighted_from(EYE_DAMAGE))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void HittingABrainFailsItAndItFeelsItsDamage()
    {
        var (r, bob) = Room(15806);
        var brain = r.In(() => Dm.@new<obj_item_organ_brain>(bob.loc));
        var toolbox = r.In(() => Dm.@new<obj_item_storage_toolbox>(bob.loc));
        Assert.Equal("", r.In(() => Dm.str(brain.feel_for_damage(TRUE))));
        r.In(() => Waiting.NoSleep(brain.attackby(toolbox, bob)));
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(brain.organ_flags, ORGAN_FAILING))));
        Assert.Contains("Your brain hurts a lot.", r.In(() => Dm.str(brain.feel_for_damage(TRUE))), StringComparison.Ordinal);
        Assert.Contains("It aches incessantly.", r.In(() => Dm.str(brain.feel_for_damage(FALSE))), StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASwallowedCigaretteChokesUntilItIsVomitedUp()
    {
        var (r, bob) = Room(15807);
        var cig = r.In(() =>
        {
            var c = Dm.@new<obj_item_cigarette>(bob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(c, ITEM_SLOT_MASK, disable_warning: TRUE, bypass_equip_delay_self: TRUE))));
            return c;
        });
        r.In(() => cig.on_forcesay(bob, TRUE));
        var choke = r.In(() => bob.has_status_effect(typeof(datum_status_effect_choke)) as datum_status_effect_choke);
        Assert.NotNull(choke);
        Assert.Same(bob, r.In(() => cig.loc));
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_MUTE)));
        r.Step(2 * Second);
        Assert.True(r.In(() => bob.losebreath) > 0);

        // removing the effect throws the cigarette up
        r.In(() => bob.remove_status_effect(typeof(datum_status_effect_choke)));
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_MUTE)));
        Assert.NotSame(bob, r.In(() => cig.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLungsShowTheBronchodilationAlerts()
    {
        var (r, bob) = Room(15808);
        var lungs = r.In(() => (obj_item_organ_lungs)bob.get_organ_slot(ORGAN_SLOT_LUNGS));
        r.In(() => lungs.adjust_received_pressure_mult(0.5f));
        Assert.IsType<atom_movable_screen_alert_bronchodilated>(r.In(() => bob.alerts?[ALERT_BRONCHODILATION]));
        r.In(() => lungs.adjust_received_pressure_mult(-1f));
        Assert.IsType<atom_movable_screen_alert_bronchoconstricted>(r.In(() => bob.alerts?[ALERT_BRONCHODILATION]));
        r.In(() => lungs.adjust_received_pressure_mult(0.5f));
        Assert.Null(r.In(() => bob.alerts?[ALERT_BRONCHODILATION]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ADisabledHandDropsWhatItHolds()
    {
        var (r, bob) = Room(15809);
        var wrench = r.In(() =>
        {
            var w = Dm.@new<obj_item_wrench>(bob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_l_hand(w))));
            return w;
        });
        r.In(() => Waiting.NoSleep(((obj_item_bodypart)bob.get_bodypart(BODY_ZONE_L_ARM)).set_disabled(TRUE)));
        Assert.Same(bob.loc, r.In(() => wrench.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void PestKillerKillsABug()
    {
        var (r, bob) = Room(15810);
        var roach = r.In(() => Dm.@new<mob_living_basic_cockroach>(locate(6, 4, 1)));
        r.In(() =>
        {
            var holder = Dm.@new<datum_reagents>(100);
            Waiting.NoSleep(holder.add_reagent(typeof(datum_reagent_toxin_pestkiller), 10));
            Waiting.NoSleep(holder.expose(roach, TOUCH));
        });
        Assert.True(r.In(() => Dm.truthy(roach.has_status_effect(typeof(datum_status_effect_bugkiller_death)))));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(roach) || roach.stat == DEAD));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheBackpackInjectorFeedsItsWearer()
    {
        var (r, bob) = Room(15811);
        var tank = r.In(() =>
        {
            var t = Dm.@new<obj_item_reagent_containers_chemtank>(bob.loc);
            Waiting.NoSleep(((datum_reagents)t.reagents).add_reagent(typeof(datum_reagent_medicine_salglu_solution), 100));
            Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(t, ITEM_SLOT_BACK, disable_warning: TRUE, bypass_equip_delay_self: TRUE))));
            return t;
        });
        r.In(() => tank.turn_on());
        r.Step(4 * Second);
        Assert.True(r.In(() => Dm.num(((datum_reagents)tank.reagents).total_volume)) < 100);
        // taken off, it turns off
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(tank)));
        r.Step(Second);
        Assert.Equal(0f, r.In(() => tank.on));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMothMutationToxinMakesAMoth()
    {
        var (r, bob) = Room(15812);
        r.In(() =>
        {
            Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_mutationtoxin_moth), 10));
            ((datum_reagent)((datum_reagents)bob.reagents).has_reagent(typeof(datum_reagent_mutationtoxin_moth))).current_cycle = 30;
        });
        r.Step(3 * Second);
        Assert.IsType<datum_species_moth>(r.In(() => bob.dna.species));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEasyIgniteThingBurnsUpUnderAHotToolAndWaterWetsAHide()
    {
        var (r, _) = Room(15813);
        var blood = r.In(() =>
        {
            var b = Dm.@new<obj_effect_decal_cleanable_blood>(locate(6, 6, 1));
            Waiting.NoSleep(b.AddElement(typeof(datum_element_easy_ignite)));
            return b;
        });
        // a decal's fire_act deletes it without the signal (decal.dm:36): a hot tool lights it
        var bob = r.Join(6, 5, "Lighter");
        r.Step(Second);
        var lighter = r.In(() => Dm.@new<obj_item_lighter>(bob.loc));
        r.In(() => lighter.set_lit(TRUE));
        r.In(() => Waiting.NoSleep(blood.base_item_interaction(bob, lighter, Dm.list())));
        Assert.True(r.In(() => QDELETED(blood)));
        Assert.NotNull(r.In(() => Dm.locate<obj_effect_hotspot>(locate(6, 6, 1))));

        var hide = r.In(() => Dm.@new<obj_item_stack_sheet_hairlesshide>(locate(2, 2, 1), 3));
        r.In(() =>
        {
            var holder = Dm.@new<datum_reagents>(100);
            Waiting.NoSleep(holder.add_reagent(typeof(datum_reagent_water), 10));
            Waiting.NoSleep(holder.expose(hide, TOUCH));
        });
        Assert.True(r.In(() => QDELETED(hide)));
        Assert.Equal(3f, r.In(() => Dm.num(Dm.locate<obj_item_stack_sheet_wethide>(locate(2, 2, 1))?.amount)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTypesMadeLiveCreateAndDestroy()
    {
        var (r, bob) = Room(15814);
        Type[] atoms =
        {
            typeof(obj_item_reagent_containers_chemtank), typeof(obj_item_reagent_containers_hypospray_cmo),
        };
        foreach (Type t in atoms)
        {
            Assert.False(t.IsDefined(typeof(DmInertAttribute), inherit: false), t.Name + " is still inert");
            r.In(() =>
            {
                var a = (atom)Dm.@new(t, bob.loc);
                Assert.False(QDELETED(a));
                qdel(a);
            });
        }
        Type[] datums =
        {
            typeof(datum_reagent_romerol), typeof(datum_element_bugkiller_reagent), typeof(datum_status_effect_bugkiller_death),
            typeof(datum_status_effect_choke), typeof(datum_element_easy_ignite), typeof(datum_element_art_commoner),
            typeof(datum_emote_brain_alarm), typeof(datum_emote_brain_whistle),
        };
        foreach (Type t in datums)
            Assert.False(t.IsDefined(typeof(DmInertAttribute), inherit: false), t.Name + " is still inert");
        r.Step(Second);
        r.AssertNoRuntimes();
    }
}
