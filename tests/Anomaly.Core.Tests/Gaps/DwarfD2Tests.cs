using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// Dwarf D2 (DV931, docs/ai/specs/dwarf.md 2.2): Liquid Courage, the dwarven liver's tiers by tg's drunk value. The pacing of one mug of
/// ale (the Q6 decay knob); each tier's stamina, tool speed, hunger, stamina recovery, mood and heal, all taken back with no residue on a
/// tier change, the liver's removal and the species' loss; the Belly Slosh; only slurring of tg's drunk side effects; the flat Tier 3 gun
/// spread; the Ancestral Coma in place of the blackout; Drink It Off; the tiers follow the liver, not the species; and the spawn.
/// </summary>
public class DwarfD2Tests(ITestOutputHelper output)
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed, bool dwarf = true)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        if (dwarf)
        {
            r.In(() => bob.set_species(typeof(datum_species_dwarf)));
            r.Step(2);
        }
        return (r, bob);
    }

    private static obj_item_organ_liver_dwarf Liver(mob_living_carbon_human who) => (obj_item_organ_liver_dwarf)who.get_organ_slot(ORGAN_SLOT_LIVER);

    // Sets the drunk value and puts the liver in its tier at once (as its next life tick would)
    private static void Drunk(AudioRoom r, mob_living_carbon_human who, float value)
        => r.In(() =>
        {
            Waiting.NoSleep(who.set_drunk_effect(value));
            if (who.get_organ_slot(ORGAN_SLOT_LIVER) is obj_item_organ_liver_dwarf liver)
                Waiting.NoSleep(liver.update_tier(who));
        });

    private static float Phys(mob_living who, string key) => Dm.num(GET_PHYSIOLOGY(who, key));

    private static bool HasMood(mob_living who, Type type)
        => who.mob_mood?.mood_events != null && Dm.each(who.mob_mood.mood_events).Any(k => istype(who.mob_mood.mood_events[k], type));

    // Pours mugs of 50 u ale down him at once, from sober
    private static void Mugs(AudioRoom r, mob_living_carbon_human who, int mugs)
        => r.In(() =>
        {
            for (int i = 0; i < mugs; i++)
            {
                var mug = Dm.@new<datum_reagents>(100);
                Waiting.NoSleep(mug.add_reagent(typeof(datum_reagent_consumable_ethanol_ale), 50));
                Waiting.NoSleep(mug.trans_to(who, 50, methods: INGEST));
            }
        });

    [Fact]
    public void One_mug_of_ale_from_sober_peaks_in_tier_three_short_of_the_coma_and_gives_about_fifteen_minutes_of_tier_one_or_higher()
    {
        var (r, bob) = Room(25301);
        Mugs(r, bob, 1);
        var seconds = new int[5]; // tiers 0 to 3 and the coma
        float peak = 0;
        bool wasDrunk = false, coma = false;
        for (int s = 0; s < 60 * 60; s++)
        {
            r.Step(Second);
            float drunk = r.In(() => Dm.num(bob.get_drunk_amount()));
            peak = Math.Max(peak, drunk);
            seconds[drunk >= STOUT_COMA ? 4 : obj_item_organ_liver_dwarf.TierOf(drunk)]++;
            coma |= r.In(() => Liver(bob).in_coma);
            wasDrunk |= drunk >= STOUT_TIER_1;
            if (wasDrunk && drunk < STOUT_TIER_1)
                break;
        }
        float Minutes(int tier) => seconds[tier] / 60f;
        float tierOneOrHigher = Minutes(1) + Minutes(2) + Minutes(3) + Minutes(4);
        output.WriteLine($"one 50 u ale from sober (gain {STOUT_DRUNK_GAIN}): peak drunk {peak:F1}; minutes in tier 1 {Minutes(1):F1}, tier 2 {Minutes(2):F1}, "
            + $"tier 3 {Minutes(3):F1}, coma {Minutes(4):F1}; tier 1 or higher {tierOneOrHigher:F1}");
        Assert.True(wasDrunk, "the ale never made him drunk");
        Assert.InRange(tierOneOrHigher, 12f, 18f); // Q6: about 15 minutes a mug
        Assert.InRange(peak, STOUT_TIER_3, STOUT_COMA - 0.01f); // Brewer's Fury, not the coma
        Assert.False(coma);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Three_mugs_of_ale_back_to_back_still_reach_the_ancestral_coma()
    {
        var (r, bob) = Room(25314);
        Mugs(r, bob, 3);
        float peak = 0;
        int s = 0;
        for (; s < 20 * 60 && !r.In(() => Liver(bob).in_coma); s++)
        {
            r.Step(Second);
            peak = Math.Max(peak, r.In(() => Dm.num(bob.get_drunk_amount())));
        }
        output.WriteLine($"three mugs: coma after {s / 60f:F1} min, peak drunk {peak:F1}");
        Assert.True(r.In(() => Liver(bob).in_coma), $"no coma in 20 minutes (peak {peak})");
        Assert.True(r.In(() => Dm.truthy(bob.IsSleeping())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Each_tier_sets_its_stamina_tool_speed_hunger_recovery_and_mood_and_every_change_undoes_cleanly()
    {
        var (r, bob) = Room(25302);
        float speciesTool = 1 / 1.15f, speciesHunger = 1.2f, regen = r.In(() => bob.stamina_regen_time);
        float Stamina()
        {
            return r.In(() =>
            {
                Waiting.NoSleep(bob.set_stamina_loss(0));
                Waiting.NoSleep(bob.adjust_stamina_loss(10));
                float taken = Dm.num(bob.get_stamina_loss());
                Waiting.NoSleep(bob.set_stamina_loss(0));
                return taken;
            });
        }
        void Tier(int tier, float drunk, float stamina, float tool, float hunger, float regenTime)
        {
            Drunk(r, bob, drunk);
            r.In(() =>
            {
                Assert.Equal(tier, Liver(bob).tier);
                Assert.Equal(speciesTool * tool, Phys(bob, PHYS_COEFF_TOOL_SPEED), 4);
                Assert.Equal(speciesHunger * hunger, Phys(bob, PHYS_COEFF_HUNGER_MOD), 4);
                Assert.Equal(regenTime, bob.stamina_regen_time, 3);
                Assert.Equal(tier == 0, HasMood(bob, typeof(datum_mood_event_dwarf_dry_throat)));
                Assert.Equal(tier >= 1, HasMood(bob, typeof(datum_mood_event_drunk))); // tg's drunk moodlet, +3 to +6
                bool immune = Dm.truthy(bob.movespeed_mod_immunities?[Dm.text("[]", typeof(datum_movespeed_modifier_damage_slowdown))]);
                Assert.Equal(tier >= 3, immune);
            });
            Assert.Equal(stamina, Stamina(), 3);
        }
        Tier(0, 0, 11.2f, 1 / 0.9f, 1, regen); // Stone-Sober: 1.12 stamina, tools 10% slower, "dry throat" -3
        Assert.Equal(-3f, r.In(() => ((datum_mood_event)bob.mob_mood.mood_events[obj_item_organ_liver_dwarf.SoberMood]).mood_change));
        Tier(1, 20, 10f, 1, 1, regen);
        Tier(2, 50, 10f, 1 / 1.15f, 1, regen * 0.8f);
        Tier(3, 80, 10f, 1 / 1.15f, 2, regen * 0.8f);
        Tier(1, 20, 10f, 1, 1, regen); // straight down from Tier 3
        Tier(3, 70, 10f, 1 / 1.15f, 2, regen * 0.8f);
        Tier(0, 3, 11.2f, 1 / 0.9f, 1, regen);

        // Tier 3 shrugs off the damage slowdown; soft crit keeps its own
        float unhurt = r.In(() => Dm.num(bob.cached_multiplicative_slowdown));
        Drunk(r, bob, 80);
        r.In(() =>
        {
            Waiting.NoSleep(bob.adjust_brute_loss(60, forced: TRUE));
            Waiting.NoSleep(bob.updatehealth());
            Assert.True(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_damage_slowdown))));
            Assert.Equal(unhurt, Dm.num(bob.cached_multiplicative_slowdown), 3);
        });
        Drunk(r, bob, 20);
        r.In(() => Waiting.NoSleep(bob.updatehealth()));
        Assert.True(r.In(() => Dm.num(bob.cached_multiplicative_slowdown)) > unhurt + 0.5f, "below Tier 3 the wounds slow him again");
        r.In(() => Waiting.NoSleep(bob.fully_heal(HEAL_ALL)));

        // the liver out: no tier at all, only the species' own multipliers; back in: Tier 1 again
        Drunk(r, bob, 80);
        obj_item_organ_liver_dwarf liver = r.In(() => Liver(bob));
        r.In(() => Waiting.NoSleep(liver.Remove(bob)));
        r.In(() =>
        {
            Assert.Equal(-1, liver.tier);
            Assert.Equal(1f, Phys(bob, STAMINA), 4);
            Assert.Equal(speciesTool, Phys(bob, PHYS_COEFF_TOOL_SPEED), 4);
            Assert.Equal(speciesHunger, Phys(bob, PHYS_COEFF_HUNGER_MOD), 4);
            Assert.Equal(regen, bob.stamina_regen_time, 3);
            Assert.Null(bob.movespeed_mod_immunities);
        });
        r.In(() => Waiting.NoSleep(liver.Insert(bob)));
        r.In(() => Assert.Equal(3, liver.tier));

        // and a dwarf at Tier 3 who becomes a human keeps nothing of it
        DmList human = r.In(() =>
        {
            var h = Dm.@new<mob_living_carbon_human>(locate(6, 6, 1));
            return h.physiology?.Copy();
        });
        r.In(() => bob.set_species(typeof(datum_species_human)));
        r.Step(2);
        r.In(() =>
        {
            Assert.IsNotType<obj_item_organ_liver_dwarf>(bob.get_organ_slot(ORGAN_SLOT_LIVER));
            foreach (string key in new[] { STAMINA, PHYS_COEFF_TOOL_SPEED, PHYS_COEFF_HUNGER_MOD })
                Assert.Equal(1f, Phys(bob, key), 4);
            Assert.Equal(Dm.length(human), Dm.length(bob.physiology));
            Assert.Equal(regen, bob.stamina_regen_time, 3);
            Assert.Null(bob.movespeed_mod_immunities);
            Assert.False(HasMood(bob, typeof(datum_mood_event_dwarf_dry_throat)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Each_tier_heals_at_its_rate_and_the_belly_slosh_pauses_the_brute_and_burn_heal_for_six_seconds()
    {
        var (r, bob) = Room(25303);
        (float Brute, float Burn, float Stamina) Healed(float drunk)
        {
            Drunk(r, bob, drunk);
            return r.In(() =>
            {
                Waiting.NoSleep(bob.fully_heal(HEAL_DAMAGE));
                Waiting.NoSleep(bob.adjust_brute_loss(20, forced: TRUE));
                Waiting.NoSleep(bob.adjust_fire_loss(20, forced: TRUE));
                Waiting.NoSleep(bob.adjust_stamina_loss(30, forced: TRUE));
                Waiting.NoSleep(Liver(bob).on_life(2f));
                return (20 - Dm.num(bob.get_brute_loss()), 20 - Dm.num(bob.get_fire_loss()), 30 - Dm.num(bob.get_stamina_loss()));
            });
        }
        // two seconds of each tier: the issue's rates per second
        void Expect((float, float, float) rates, (float Brute, float Burn, float Stamina) got)
        {
            Assert.Equal(2 * rates.Item1, got.Brute, 3);
            Assert.Equal(2 * rates.Item2, got.Burn, 3);
            Assert.Equal(2 * rates.Item3, got.Stamina, 3);
        }
        Expect((0, 0, 0), Healed(0));
        Expect((0.10f, 0, 0.25f), Healed(20));
        Expect((0.20f, 0.10f, 0.40f), Healed(50));
        Expect((0.35f, 0.15f, 0.60f), Healed(80));

        // a hit of 5 or more brute (after armour) stops the brute and burn heal, not the stamina heal, for 6 seconds
        Drunk(r, bob, 80);
        r.In(() =>
        {
            Waiting.NoSleep(bob.fully_heal(HEAL_DAMAGE));
            Waiting.NoSleep(bob.adjust_fire_loss(20, forced: TRUE));
            Waiting.NoSleep(bob.adjust_stamina_loss(30, forced: TRUE));
            Waiting.NoSleep(bob.apply_damage(4, BRUTE, BODY_ZONE_CHEST)); // 4: the signal carries the damage after armour and before physiology (the dwarf takes 3.6): no slosh
        });
        float Tick(Func<float> loss) => r.In(() =>
        {
            float before = loss();
            Waiting.NoSleep(Liver(bob).on_life(2f));
            return before - loss();
        });
        Assert.Equal(0.3f, Tick(() => Dm.num(bob.get_fire_loss())), 3);
        r.In(() => Waiting.NoSleep(bob.apply_damage(6, BRUTE, BODY_ZONE_CHEST))); // 6 (5.4 taken): slosh
        Assert.Equal(0f, Tick(() => Dm.num(bob.get_fire_loss())), 3);
        Assert.Equal(1.2f, Tick(() => Dm.num(bob.get_stamina_loss())), 3);
        r.Step(5 * Second);
        Assert.Equal(0f, Tick(() => Dm.num(bob.get_fire_loss())), 3);
        r.Step(Second + 2);
        Assert.Equal(0.3f, Tick(() => Dm.num(bob.get_fire_loss())), 3);
        // a burn hit too
        r.In(() => Waiting.NoSleep(bob.apply_damage(10, BURN, BODY_ZONE_CHEST)));
        Assert.Equal(0f, Tick(() => Dm.num(bob.get_fire_loss())), 3);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_stout_liver_keeps_only_slurring_of_tgs_drunk_side_effects_where_a_human_gets_dizzy_blurred_and_poisoned()
    {
        (bool Dizzy, bool Blur, bool Confused, float Tox, bool Slurring) Effects(ulong seed, bool dwarf)
        {
            var (r, bob) = Room(seed, dwarf);
            for (int s = 0; s < 20; s++) // twenty seconds held between 80 and 90
            {
                r.In(() => Waiting.NoSleep(bob.set_drunk_effect(85)));
                r.Step(Second);
            }
            return r.In(() => (
                bob.has_status_effect(typeof(datum_status_effect_dizziness)) != null,
                bob.has_status_effect(typeof(datum_status_effect_eye_blur)) != null,
                bob.has_status_effect(typeof(datum_status_effect_confusion)) != null,
                Dm.num(bob.get_tox_loss()),
                bob.has_status_effect(typeof(datum_status_effect_speech_slurring_drunk)) != null));
        }
        var human = Effects(25304, dwarf: false);
        var dwarf = Effects(25305, dwarf: true);
        output.WriteLine($"human {human}, dwarf {dwarf}");
        Assert.True(human.Dizzy && human.Blur && human.Tox > 0 && human.Slurring, "tg's drunk effects on the human: " + human);
        Assert.False(dwarf.Dizzy || dwarf.Blur || dwarf.Confused, "the dwarf: " + dwarf);
        Assert.Equal(0f, dwarf.Tox);
        Assert.True(dwarf.Slurring);
    }

    [Fact]
    public void The_gun_spread_is_a_flat_eight_degrees_at_tier_three_and_none_below()
    {
        var (r, bob) = Room(25306);
        var (_, human) = Room(25307, dwarf: false);
        float Spread(AudioRoom room, mob_living_carbon_human who, float drunk)
        {
            room.In(() => Waiting.NoSleep(who.set_drunk_effect(drunk)));
            return room.In(() =>
            {
                var effect = (datum_status_effect_inebriated_drunk)who.has_status_effect(typeof(datum_status_effect_inebriated));
                DmList spread = Dm.list(0, 0);
                effect.drunk_gun_fired(who, null, null, null, null, spread);
                return Dm.num(spread[MAX_BONUS_SPREAD_INDEX]);
            });
        }
        Assert.Equal(0f, Spread(r, bob, 20));
        Assert.Equal(0f, Spread(r, bob, 60));
        Assert.Equal(8f, Spread(r, bob, 61));
        Assert.Equal(8f, Spread(r, bob, 85));
        Assert.Equal(35f, Spread(r, human, 70)); // tg's drunk value x 0.5
    }

    [Fact]
    public void Past_ninety_one_the_ancestral_coma_puts_him_to_sleep_twenty_seconds_heals_him_and_he_wakes_at_sixty()
    {
        var (r, bob) = Room(25308);
        r.In(() =>
        {
            Waiting.NoSleep(bob.adjust_brute_loss(60, forced: TRUE));
            Waiting.NoSleep(bob.adjust_fire_loss(20, forced: TRUE));
            Waiting.NoSleep(bob.set_drunk_effect(95));
        });
        int t = 0;
        while (t < 3 * Second && !r.In(() => Liver(bob).in_coma))
        {
            r.Step(1);
            t++;
        }
        Assert.True(r.In(() => Liver(bob).in_coma), "no coma");
        Assert.True(r.In(() => Dm.truthy(bob.IsSleeping())));
        float brute0 = r.In(() => Dm.num(bob.get_brute_loss())), burn0 = r.In(() => Dm.num(bob.get_fire_loss()));
        int slept = 0;
        while (slept < 40 * Second && r.In(() => Liver(bob).in_coma))
        {
            r.Step(1);
            slept++;
        }
        float brute1 = r.In(() => Dm.num(bob.get_brute_loss())), burn1 = r.In(() => Dm.num(bob.get_fire_loss()));
        float drunk = r.In(() => Dm.num(bob.get_drunk_amount()));
        output.WriteLine($"coma {slept / (float)Second:F1} s, brute {brute0} -> {brute1}, burn {burn0} -> {burn1}, drunk on waking {drunk}");
        Assert.InRange(slept, 20 * Second - 2, 22 * Second + 2); // 20 seconds, woken on the liver's next life tick
        Assert.False(r.In(() => Dm.truthy(bob.IsSleeping())));
        // 1.25 brute and 0.30 burn a second, ten life ticks of two seconds
        Assert.InRange(brute0 - brute1, 1.25f * 18, 1.25f * 22 + 0.01f);
        Assert.InRange(burn0 - burn1, 0.30f * 18, 0.30f * 22 + 0.01f);
        Assert.InRange(drunk, 58f, 60f); // set to 60 on waking
        // none of tg's blackout: no toxin, no brain damage, no blackout personality
        r.In(() =>
        {
            Assert.Equal(0f, Dm.num(bob.get_tox_loss()));
            Assert.Equal(0f, Dm.num(bob.get_organ_loss(ORGAN_SLOT_BRAIN)));
            Assert.False(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_split_personality_blackout))));
        });
        // awake at 60, no new coma
        r.Step(4 * Second);
        Assert.False(r.In(() => Liver(bob).in_coma));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Waking_from_the_coma_only_ever_sobers_him_to_sixty()
    {
        // a full heal in the coma takes the sleep and the drunkenness: he stays sober, not 60
        var (r, bob) = Room(25318);
        r.In(() =>
        {
            Waiting.NoSleep(bob.set_drunk_effect(95));
            Waiting.NoSleep(Liver(bob).on_life(2f));
            Assert.True(Liver(bob).in_coma);
            Waiting.NoSleep(bob.fully_heal(HEAL_ALL));
            Assert.False(Dm.truthy(bob.IsSleeping()));
            Assert.Equal(0f, Dm.num(bob.get_drunk_amount()));
            Waiting.NoSleep(Liver(bob).on_life(2f));
            Assert.False(Liver(bob).in_coma);
            Assert.Equal(0f, Dm.num(bob.get_drunk_amount()));
            Assert.Equal(0, Liver(bob).tier);
        });

        // sobered below 60 while asleep: he wakes where he is (30 less the decay), not at 60
        var (r2, other) = Room(25319);
        r2.In(() =>
        {
            Waiting.NoSleep(other.set_drunk_effect(95));
            Waiting.NoSleep(Liver(other).on_life(2f));
            Assert.True(Liver(other).in_coma);
            Waiting.NoSleep(other.set_drunk_effect(30));
        });
        int t = 0;
        while (t < 30 * Second && r2.In(() => Liver(other).in_coma))
        {
            r2.Step(1);
            t++;
        }
        float drunk = r2.In(() => Dm.num(other.get_drunk_amount()));
        output.WriteLine($"woke after {t / (float)Second:F1} s at drunk {drunk}");
        Assert.False(r2.In(() => Liver(other).in_coma));
        Assert.InRange(drunk, 24f, 30f);
        r.AssertNoRuntimes();
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void From_tier_one_venom_and_the_other_biological_poisons_purge_at_twice_the_rate()
    {
        var (r, bob) = Room(25309);
        float Purged(Type toxin)
        {
            return r.In(() =>
            {
                var blood = (datum_reagents)bob.reagents;
                Waiting.NoSleep(blood.clear_reagents());
                Waiting.NoSleep(blood.add_reagent(toxin, 10));
                Waiting.NoSleep(Liver(bob).on_life(2f));
                return 10 - Dm.num(blood.get_reagent_amount(toxin));
            });
        }
        foreach (Type toxin in obj_item_organ_liver_dwarf.PurgedToxins)
        {
            Drunk(r, bob, 0);
            float sober = Purged(toxin);
            Drunk(r, bob, 20);
            float drunk = Purged(toxin);
            output.WriteLine($"{toxin.Name}: sober {sober}, tier 1 {drunk}");
            Assert.True(sober > 0, toxin.Name);
            Assert.Equal(2 * sober, drunk, 3);
        }
        // another poison is not purged faster
        Drunk(r, bob, 0);
        float lexorinSober = Purged(typeof(datum_reagent_toxin_lexorin));
        Drunk(r, bob, 20);
        Assert.Equal(lexorinSober, Purged(typeof(datum_reagent_toxin_lexorin)), 3);
    }

    [Fact]
    public void A_human_with_a_dwarven_liver_gets_the_tiers_and_a_dwarf_with_a_human_liver_does_not()
    {
        var (r, human) = Room(25310, dwarf: false);
        var stout = r.In(() => Dm.@new<obj_item_organ_liver_dwarf>(human.loc));
        r.In(() => Waiting.NoSleep(stout.Insert(human, special: TRUE, movement_flags: DELETE_IF_REPLACED)));
        r.In(() =>
        {
            Assert.Same(stout, human.get_organ_slot(ORGAN_SLOT_LIVER));
            Assert.Equal(0, stout.tier);
            Assert.Equal(1.12f, Phys(human, STAMINA), 4);
            Assert.Equal(1 / 0.9f, Phys(human, PHYS_COEFF_TOOL_SPEED), 4);
            Assert.True(HAS_STOUT_LIVER(human));
        });
        Drunk(r, human, 20);
        r.In(() =>
        {
            Assert.Equal(1, stout.tier);
            Assert.Equal(1f, Phys(human, STAMINA), 4);
            Waiting.NoSleep(human.adjust_brute_loss(10, forced: TRUE));
            Waiting.NoSleep(stout.on_life(2f));
            Assert.Equal(9.8f, Dm.num(human.get_brute_loss()), 3);
        });
        r.In(() => Waiting.NoSleep(stout.Remove(human)));
        r.In(() =>
        {
            Assert.Equal(1f, Phys(human, STAMINA), 4);
            Assert.Equal(1f, Phys(human, PHYS_COEFF_TOOL_SPEED), 4);
        });

        var (r2, dwarf) = Room(25311);
        var plain = r2.In(() => Dm.@new<obj_item_organ_liver>(dwarf.loc));
        r2.In(() => Waiting.NoSleep(plain.Insert(dwarf, special: TRUE, movement_flags: DELETE_IF_REPLACED)));
        Drunk(r2, dwarf, 20);
        r2.In(() =>
        {
            Assert.Same(plain, dwarf.get_organ_slot(ORGAN_SLOT_LIVER));
            Assert.False(HAS_STOUT_LIVER(dwarf));
            Assert.Equal(1f, Phys(dwarf, STAMINA), 4); // no sober 1.12 either: that is the liver's
            Assert.Equal(1 / 1.15f, Phys(dwarf, PHYS_COEFF_TOOL_SPEED), 4); // the species' own
            Assert.False(HasMood(dwarf, typeof(datum_mood_event_dwarf_dry_throat)));
            Waiting.NoSleep(dwarf.adjust_brute_loss(10, forced: TRUE));
            Waiting.NoSleep(plain.on_life(2f));
            Assert.Equal(10f, Dm.num(dwarf.get_brute_loss()), 3);
        });
        // and tg's drunk side effects are back on him
        for (int s = 0; s < 10; s++)
        {
            r2.In(() => Waiting.NoSleep(dwarf.set_drunk_effect(60)));
            r2.Step(Second);
        }
        Assert.True(r2.In(() => dwarf.has_status_effect(typeof(datum_status_effect_dizziness)) != null));
    }

    [Fact]
    public void A_dwarf_starts_the_shift_at_tier_one_with_the_pewter_flask_of_ale_in_a_pocket_or_else_his_backpack()
    {
        var (r, bob) = Room(25312);
        r.In(() => Waiting.NoSleep(bob.equipOutfit(typeof(datum_outfit_job_assistant))));
        r.In(() =>
        {
            Assert.Equal(STOUT_SPAWN_DRUNK, Dm.num(bob.get_drunk_amount()), 3);
            Assert.Equal(1, Liver(bob).tier);
            var flask = Assert.IsType<obj_item_reagent_containers_cup_glass_flask_dwarf>(bob.r_store); // the pocket flask: right pocket first
            Assert.Equal("pewter flask", Dm.str(flask.name));
            Assert.Equal(60f, Dm.num(((datum_reagents)flask.reagents).maximum_volume));
            Assert.Equal(30f, Dm.num(((datum_reagents)flask.reagents).get_reagent_amount(typeof(datum_reagent_consumable_ethanol_ale))), 3);
            Assert.Null(Dm.locate<obj_item_reagent_containers_cup_glass_flask_dwarf>(bob.back.contents));
        });

        // the right pocket taken: the left; both taken: the backpack
        var species = r.In(() => (datum_species)bob.dna.species);
        obj_item_reagent_containers_cup_glass_flask_dwarf Again()
        {
            r.In(() => Waiting.NoSleep(species.post_equip_species_outfit(bob, FALSE)));
            return r.In(() => (obj_item_reagent_containers_cup_glass_flask_dwarf)(bob.l_store as obj_item_reagent_containers_cup_glass_flask_dwarf
                ?? Dm.locate<obj_item_reagent_containers_cup_glass_flask_dwarf>(bob.back.contents)));
        }
        var left = Again();
        r.In(() => Assert.Same(left, bob.l_store));
        r.In(() =>
        {
            qdel(left);
            Waiting.NoSleep(bob.equip_to_slot_or_del(Dm.@new<obj_item_pen>(bob.loc), ITEM_SLOT_LPOCKET));
        });
        var packed = Again();
        r.In(() =>
        {
            Assert.IsType<obj_item_pen>(bob.l_store);
            Assert.NotNull(packed);
            Assert.Same(bob.back, packed.loc);
        });

        // a human in the same outfit gets neither
        var (r2, human) = Room(25313, dwarf: false);
        r2.In(() => Waiting.NoSleep(human.equipOutfit(typeof(datum_outfit_job_assistant))));
        r2.In(() =>
        {
            Assert.Equal(0f, Dm.num(human.get_drunk_amount()));
            Assert.Null(human.r_store);
            Assert.Null(Dm.locate<obj_item_reagent_containers_cup_glass_flask_dwarf>(human.back.contents));
        });
    }

    [Fact]
    public void Bacchus_blessing_in_the_blood_brings_the_coma_before_ninety_one()
    {
        var (r, bob) = Room(25315);
        r.In(() =>
        {
            Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), 5));
            Waiting.NoSleep(Liver(bob).on_life(2f));
            Assert.True(Dm.num(bob.get_drunk_amount()) < STOUT_COMA, "drunk " + Dm.num(bob.get_drunk_amount()));
            Assert.True(Liver(bob).in_coma);
            Assert.True(Dm.truthy(bob.IsSleeping()));
        });
        // a plain drink at the same drunk value does not
        var (r2, other) = Room(25316);
        r2.In(() =>
        {
            Waiting.NoSleep(other.set_drunk_effect(80));
            Waiting.NoSleep(Liver(other).on_life(2f));
            Assert.False(Liver(other).in_coma);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Drink_it_off_never_empties_venom_before_its_own_metabolism_even_through_a_failing_tolerance()
    {
        var (r, bob) = Room(25317);
        Drunk(r, bob, 20);
        // 0.15 u: 0.05 purged, then tg's own 0.1; 0.09 u (one tick's metabolism or less): nothing purged, tg's own removal empties it
        foreach (float dose in new[] { 0.15f, 0.09f })
        {
            for (int i = 0; i < 40; i++) // venom's own 8% branch (it uses its holder) comes up within these ticks
            {
                float left = r.In(() =>
                {
                    var liver = Liver(bob);
                    Waiting.NoSleep(liver.set_organ_damage(195)); // tolerance 3 x 2.5% = 0.075: both doses are metabolized
                    var blood = (datum_reagents)bob.reagents;
                    Waiting.NoSleep(blood.clear_reagents());
                    Waiting.NoSleep(blood.add_reagent(typeof(datum_reagent_toxin_venom), dose));
                    Assert.Equal(1, liver.tier);
                    Waiting.NoSleep(liver.on_life(2f));
                    return Dm.num(blood.get_reagent_amount(typeof(datum_reagent_toxin_venom)));
                });
                Assert.Equal(0f, left, 3);
            }
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void One_who_cannot_sleep_gets_no_coma_and_no_coma_message_even_with_bacchus_blessing_and_without_it_his_drunkenness_only_decays()
    {
        foreach (bool bacchus in new[] { false, true })
        {
            var (r, bob) = Room(bacchus ? 25321UL : 25320UL);
            var chat = new ChatCapture();
            PresentationSinks.Of(r.World).Messages = chat;
            r.In(() =>
            {
                ADD_TRAIT(bob, TRAIT_SLEEPIMMUNE, "test"); // modafinil's, a changeling's adrenaline
                if (bacchus)
                    Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), 30));
                Waiting.NoSleep(bob.set_drunk_effect(95));
            });
            float last = 95;
            bool asleep = false, coma = false, sobered = false;
            for (int s = 0; s < 60; s++)
            {
                r.Step(Second);
                float drunk = r.In(() => Dm.num(bob.get_drunk_amount()));
                asleep |= r.In(() => Dm.truthy(bob.IsSleeping()));
                coma |= r.In(() => Liver(bob).in_coma);
                sobered |= !bacchus && drunk < last - 2; // a drop past the decay is the coma's wake (to 60)
                last = drunk;
            }
            int messages = chat.Html.Count(h => h.Contains("sleep with your ancestors", StringComparison.Ordinal));
            output.WriteLine($"bacchus {bacchus}: drunk after 60 s {last}, asleep {asleep}, coma {coma}, coma messages {messages}");
            Assert.False(asleep);
            Assert.False(coma);
            Assert.Equal(0, messages);
            Assert.False(sobered);
            if (!bacchus)
                Assert.InRange(last, 61f, 90f); // a minute of the slow decay alone (about 67); no wake to 60 and below
            r.AssertNoRuntimes();
        }
    }

    [Fact]
    public void A_mid_round_outfit_does_not_sober_a_drunk_dwarf_but_a_sober_one_gets_his_twenty()
    {
        var (r, bob) = Room(25322);
        var species = r.In(() => (datum_species)bob.dna.species);
        r.In(() =>
        {
            Waiting.NoSleep(bob.set_drunk_effect(85));
            Waiting.NoSleep(species.post_equip_species_outfit(bob, FALSE));
            Assert.Equal(85f, Dm.num(bob.get_drunk_amount()), 3);
        });
        var (r2, sober) = Room(25323);
        r2.In(() =>
        {
            Waiting.NoSleep(((datum_species)sober.dna.species).post_equip_species_outfit(sober, FALSE));
            Assert.Equal(STOUT_SPAWN_DRUNK, Dm.num(sober.get_drunk_amount()), 3);
            Assert.Equal(1, Liver(sober).tier);
        });
    }

    [Fact]
    public void After_a_coma_no_new_one_for_three_minutes_even_above_ninety_one_then_one_may_come_again()
    {
        var (r, bob) = Room(25324);
        var chat = new ChatCapture();
        PresentationSinks.Of(r.World).Messages = chat;
        Mugs(r, bob, 3);
        int t = 0;
        while (t < 10 * 60 * Second && !r.In(() => Liver(bob).in_coma))
        {
            r.Step(Second);
            t += Second;
        }
        Assert.True(r.In(() => Liver(bob).in_coma), "three mugs brought no coma");
        while (r.In(() => Liver(bob).in_coma))
            r.Step(Second);
        float woke = r.In(() => Dm.num(Dm.world.time));
        float peak = 0;
        // the three minutes after waking: the ale still in him takes him past 91 again, and no coma comes
        while (r.In(() => Dm.num(Dm.world.time)) < woke + STOUT_COMA_COOLDOWN - 2 * SECONDS)
        {
            r.Step(Second);
            peak = Math.Max(peak, r.In(() => Dm.num(bob.get_drunk_amount())));
            Assert.False(r.In(() => Liver(bob).in_coma), "a coma within the cooldown");
            Assert.False(r.In(() => Dm.truthy(bob.IsSleeping())));
        }
        output.WriteLine($"in the cooldown after the first coma: peak drunk {peak}, tier {r.In(() => Liver(bob).tier)}");
        Assert.True(peak >= STOUT_COMA, $"the ale took him past 91 in the cooldown (peak {peak})");
        Assert.Equal(1, chat.Html.Count(h => h.Contains("sleep with your ancestors", StringComparison.Ordinal)));
        // past the cooldown, at 91 or more, the next coma comes
        r.Step(4 * SECONDS * Second / 10);
        r.In(() => Waiting.NoSleep(bob.set_drunk_effect(95)));
        int wait = 0;
        while (wait < 5 * Second && !r.In(() => Liver(bob).in_coma))
        {
            r.Step(1);
            wait++;
        }
        Assert.True(r.In(() => Liver(bob).in_coma), "no coma after the cooldown");
        Assert.Equal(2, chat.Html.Count(h => h.Contains("sleep with your ancestors", StringComparison.Ordinal)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_dose_of_bacchus_blessing_brings_one_coma_and_one_message()
    {
        var (r, bob) = Room(25325);
        var chat = new ChatCapture();
        PresentationSinks.Of(r.World).Messages = chat;
        r.In(() => Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), 15)));
        bool Blessed() => r.In(() => Dm.truthy(((datum_reagents)bob.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing))));
        int comas = 0, seconds = 0, asleep = 0;
        bool was = false;
        while (seconds < 15 * 60 && Blessed())
        {
            r.Step(Second);
            seconds++;
            bool now = r.In(() => Liver(bob).in_coma);
            comas += now && !was ? 1 : 0;
            asleep += r.In(() => Dm.truthy(bob.IsSleeping())) ? 1 : 0;
            was = now;
        }
        int messages = chat.Html.Count(h => h.Contains("sleep with your ancestors", StringComparison.Ordinal));
        output.WriteLine($"15 u Bacchus' Blessing: in the blood {seconds} s, comas {comas}, messages {messages}, asleep {asleep} s");
        Assert.False(Blessed(), "the blessing never left the blood");
        Assert.Equal(1, comas);
        Assert.Equal(1, messages);
        Assert.InRange(asleep, 18, 24); // one 20-second coma
        r.AssertNoRuntimes();
    }

    // One body drinking servings of a drink at once from sober, a second at a time until he is sober again (at most 90 minutes): the peak, the
    // top tier, the minutes at Tier 1 or higher and the comas
    private static (float Peak, int Top, float Minutes, int Comas, List<(int Start, int End)> Spans) Pace(Type drink, float volume, int servings, ulong seed, bool dwarf = true,
        (Type Drink, float Volume)[] mixedIn = null, (int At, Type Drink, float Volume)? then = null)
    {
        var (r, bob) = Room(seed, dwarf);
        r.In(() =>
        {
            for (int i = 0; i < servings; i++)
            {
                var cup = Dm.@new<datum_reagents>(100);
                Waiting.NoSleep(cup.add_reagent(drink, volume));
                foreach ((Type other, float units) in mixedIn ?? []) // in the same glass
                    Waiting.NoSleep(cup.add_reagent(other, units));
                Waiting.NoSleep(cup.trans_to(bob, Dm.num(cup.total_volume), methods: INGEST));
            }
        });
        float peak = 0;
        int drunkSeconds = 0, comas = 0;
        var spans = new List<(int Start, int End)>(); // the seconds each coma started and ended
        bool wasDrunk = false, wasComa = false;
        for (int s = 0; s < 90 * 60; s++)
        {
            if (then is (int at, Type next, float units) && at == s)
                r.In(() =>
                {
                    var cup = Dm.@new<datum_reagents>(100);
                    Waiting.NoSleep(cup.add_reagent(next, units));
                    Waiting.NoSleep(cup.trans_to(bob, units, methods: INGEST));
                });
            r.Step(Second);
            float value = r.In(() => Dm.num(bob.get_drunk_amount()));
            peak = Math.Max(peak, value);
            drunkSeconds += value >= STOUT_TIER_1 ? 1 : 0;
            bool coma = dwarf && r.In(() => Liver(bob).in_coma);
            if (coma && !wasComa)
            {
                comas++;
                spans.Add((s, -1));
            }
            if (!coma && wasComa)
                spans[^1] = (spans[^1].Start, s);
            wasComa = coma;
            wasDrunk |= value >= STOUT_TIER_1;
            if ((wasDrunk && value < STOUT_TIER_1) || (s > 10 * 60 && !wasDrunk))
                break;
        }
        r.AssertNoRuntimes();
        return (peak, obj_item_organ_liver_dwarf.TierOf(peak), drunkSeconds / 60f, comas, spans);
    }

    [Fact]
    public void Stronger_drinks_keep_a_dwarf_drunk_longer_yet_no_single_serving_takes_him_from_sober_to_the_coma()
    {
        var drinks = new (string Name, Type Type)[]
        {
            ("beer 25", typeof(datum_reagent_consumable_ethanol_beer)),
            ("wine 35", typeof(datum_reagent_consumable_ethanol_wine)),
            ("ale 65", typeof(datum_reagent_consumable_ethanol_ale)),
            ("whiskey 75", typeof(datum_reagent_consumable_ethanol_whiskey)),
            ("absinthe 80", typeof(datum_reagent_consumable_ethanol_absinthe)),
            ("moonshine 95", typeof(datum_reagent_consumable_ethanol_moonshine)),
            ("stone cold stout 100", typeof(datum_reagent_consumable_ethanol_stone_cold_stout)),
            ("hooch 100", typeof(datum_reagent_consumable_ethanol_hooch)),
        };
        var fifty = new Dictionary<string, (float Peak, int Top, float Minutes, int Comas, List<(int Start, int End)> Spans)>();
        ulong seed = 25330;
        foreach ((string name, Type type) in drinks)
        {
            foreach (float volume in new[] { 15f, 50f })
            {
                var row = Pace(type, volume, 1, seed++);
                output.WriteLine($"{volume} u {name}: peak {row.Peak:F1}, top tier {row.Top}, tier 1+ {row.Minutes:F1} min, comas {row.Comas}");
                Assert.True(row.Peak < STOUT_COMA, $"{volume} u {name} peaks at {row.Peak}");
                Assert.Equal(0, row.Comas);
                if (volume == 50)
                    fifty[name] = row;
            }
        }
        var three = Pace(typeof(datum_reagent_consumable_ethanol_ale), 50, 3, seed++);
        output.WriteLine($"3 x 50 u ale 65: peak {three.Peak:F1}, top tier {three.Top}, tier 1+ {three.Minutes:F1} min, comas {three.Comas} "
            + $"({string.Join(", ", three.Spans.Select(c => $"{c.Start}-{c.End} s"))})");

        // stronger lasts longer: ale, whiskey, absinthe, moonshine, stout; each pinned loosely to its measured minutes, so a drift shows
        (string Name, float Minutes)[] order = [("ale 65", 15.9f), ("whiskey 75", 17.5f), ("absinthe 80", 18.4f), ("moonshine 95", 20.9f), ("stone cold stout 100", 21.7f)];
        for (int i = 0; i < order.Length; i++)
        {
            Assert.InRange(fifty[order[i].Name].Minutes, order[i].Minutes - 1, order[i].Minutes + 1);
            if (i > 0)
                Assert.True(fifty[order[i - 1].Name].Minutes < fifty[order[i].Name].Minutes, $"{order[i].Name} outlasts {order[i - 1].Name}");
        }
        Assert.InRange(fifty["stone cold stout 100"].Minutes, 20f, 24f);
        Assert.InRange(fifty["ale 65"].Minutes, 12f, 18f);
        // three mugs of ale bring comas again and again, each at least the cooldown after the last ended
        Assert.True(three.Comas >= 2, $"three mugs of ale: {three.Comas} comas");
        for (int i = 1; i < three.Spans.Count; i++)
            Assert.True(three.Spans[i].Start - three.Spans[i - 1].End >= STOUT_COMA_COOLDOWN / 10 - 2, $"coma {i + 1} came {three.Spans[i].Start - three.Spans[i - 1].End} s after the last");
    }

    [Fact]
    public void A_human_drinking_stone_cold_stout_gets_tgs_own_drunk_gain_and_decay()
    {
        var (r, human) = Room(25340, dwarf: false);
        r.In(() =>
        {
            var stomach = (obj_item_organ_stomach)human.get_organ_slot(ORGAN_SLOT_STOMACH);
            Waiting.NoSleep(((datum_reagents)stomach.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 30));
            Waiting.NoSleep(((datum_reagents)human.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 16));
            var stout = (datum_reagent_consumable_ethanol)((datum_reagents)human.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_stone_cold_stout));
            // tg's gain (alcohol_reagents.dm:79): sqrt(16) x 100 x ALCOHOL_RATE x ratio 0.5 x 2 s
            Waiting.NoSleep(stout.on_mob_life(human, 2f, 0.5f));
            Assert.Equal(4 * 100 * ALCOHOL_RATE * 0.5f * 2, Dm.num(human.get_drunk_amount()), 3);
            // tg's decay (drunk.dm:69) with the strong drink in him: 4% and 0.01
            Waiting.NoSleep(human.set_drunk_effect(50));
            var effect = (datum_status_effect_inebriated)human.has_status_effect(typeof(datum_status_effect_inebriated));
            Waiting.NoSleep(effect.tick(2f));
            Assert.Equal(50 - (0.01f + 50 * 0.04f), Dm.num(human.get_drunk_amount()), 3);
        });
        // the same in a dwarf: a strong drink counts as ale for the gain, times the gain factor, and while it is in him the decay is the
        // plain quarter; once it has left, the afterglow halves the decay for 20 s a point above ale's (35 x 20 s for stout)
        var (r2, dwarf) = Room(25341);
        r2.In(() =>
        {
            Waiting.NoSleep(((datum_reagents)dwarf.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 16));
            var stout = (datum_reagent_consumable_ethanol)((datum_reagents)dwarf.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_stone_cold_stout));
            Waiting.NoSleep(stout.on_mob_life(dwarf, 2f, 0.5f));
            Assert.Equal(4 * 65 * STOUT_DRUNK_GAIN * ALCOHOL_RATE * 0.5f * 2, Dm.num(dwarf.get_drunk_amount()), 3);
            var liver = Liver(dwarf);
            liver.update_afterglow(dwarf);
            Assert.Equal(100f, liver.afterglow_strength);
            Assert.False(liver.in_afterglow);
            Assert.Equal(1f, STOUT_DECAY_DIVISOR(dwarf));
            Waiting.NoSleep(dwarf.set_drunk_effect(50));
            var effect = (datum_status_effect_inebriated)dwarf.has_status_effect(typeof(datum_status_effect_inebriated));
            Waiting.NoSleep(effect.tick(2f));
            Assert.Equal(50 - (STOUT_DECAY_FLAT + 50 * STOUT_DECAY_RATE), Dm.num(dwarf.get_drunk_amount()), 3);

            Waiting.NoSleep(((datum_reagents)dwarf.reagents).clear_reagents());
            liver.update_afterglow(dwarf);
            Assert.True(liver.in_afterglow);
            Assert.Equal(Dm.num(Dm.world.time) + 35 * 20 * SECONDS, liver.afterglow_until, 1);
            Assert.Equal(STOUT_AFTERGLOW_SLOWING, STOUT_DECAY_DIVISOR(dwarf));
            Waiting.NoSleep(dwarf.set_drunk_effect(50));
            Waiting.NoSleep(effect.tick(2f));
            Assert.Equal(50 - (STOUT_DECAY_FLAT + 50 * STOUT_DECAY_RATE) / STOUT_AFTERGLOW_SLOWING, Dm.num(dwarf.get_drunk_amount()), 3);
        });
        // when it runs out, the afterglow ends and the strength resets
        r2.Step((int)(35 * 20 * SECONDS / 10 * Second) + 3 * Second);
        r2.In(() =>
        {
            Assert.False(Liver(dwarf).in_afterglow);
            Assert.Equal(0f, Liver(dwarf).afterglow_strength);
            Assert.Equal(1f, STOUT_DECAY_DIVISOR(dwarf));
        });
    }

    // Counts the comas over a time, stepping a second at a time; hold, when set, keeps the drunk value there before each step
    private static List<int> Comas(AudioRoom r, mob_living_carbon_human who, int seconds, float? hold = null, Func<bool> until = null)
    {
        var starts = new List<int>();
        bool was = r.In(() => Liver(who).in_coma);
        for (int s = 0; s < seconds && (until == null || !until()); s++)
        {
            if (hold is float value)
                r.In(() => Waiting.NoSleep(who.set_drunk_effect(value)));
            r.Step(Second);
            bool now = r.In(() => Liver(who).in_coma);
            if (now && !was)
                starts.Add(s);
            was = now;
        }
        return starts;
    }

    private static bool Blessed(AudioRoom r, mob_living who)
        => r.In(() => Dm.truthy(((datum_reagents)who.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing))));

    private static void Bless(AudioRoom r, mob_living who, float units)
        => r.In(() => Waiting.NoSleep(((datum_reagents)who.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), units)));

    [Fact]
    public void A_long_bacchus_dose_brings_one_bacchus_coma_yet_a_coma_at_ninety_one_still_comes_after_the_cooldown()
    {
        // held below 91, only the blessing itself could bring a coma: one for the whole dose, though it outlasts the cooldown
        var (r, bob) = Room(25350);
        Bless(r, bob, 45);
        List<int> held = Comas(r, bob, 15 * 60, hold: 30, until: () => !Blessed(r, bob));
        int heldFor = r.In(() => (int)(Dm.num(Dm.world.time) / 10));
        output.WriteLine($"45 u held at drunk 30: comas at {string.Join(", ", held)} s; blessed until about {heldFor} s of the room");
        Assert.Single(held);
        // (the dose did outlast the coma and the cooldown)
        Assert.True(heldFor > 20 + STOUT_COMA_COOLDOWN / 10 + 30, $"the dose left after {heldFor} s");

        // held at 95, the 91+ coma comes again after the cooldown while the blessing (spent) is still in him
        var (r2, other) = Room(25351);
        Bless(r2, other, 45);
        List<int> free = Comas(r2, other, 5 * 60, hold: 95);
        output.WriteLine($"45 u held at drunk 95: comas at {string.Join(", ", free)} s; still blessed {Blessed(r2, other)}");
        Assert.True(free.Count >= 2, "a 91+ coma after the cooldown");
        Assert.True(free[1] - free[0] >= 20 + STOUT_COMA_COOLDOWN / 10 - 2);
        Assert.True(Blessed(r2, other), "the second coma came while the blessing was still in him");
        r.AssertNoRuntimes();
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void A_dwarven_liver_whose_bacchus_coma_is_spent_still_gives_a_newly_blessed_body_its_coma()
    {
        var (r, bob) = Room(25352);
        Bless(r, bob, 45);
        Assert.Single(Comas(r, bob, 30, hold: 30));
        Comas(r, bob, (int)(STOUT_COMA_COOLDOWN / 10) + 10, hold: 30); // past the cooldown, still blessed, spent
        var liver = r.In(() => Liver(bob));
        Assert.True(Blessed(r, bob));
        r.In(() =>
        {
            Assert.True(liver.bacchus_spent);
            Assert.False(liver.in_coma);
        });
        // into another dwarf with his own blessing, sober
        var carl = r.In(() => Dm.@new<mob_living_carbon_human_species_dwarf>(locate(6, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Waiting.NoSleep(liver.Remove(bob));
            Waiting.NoSleep(liver.Insert(carl, special: TRUE, movement_flags: DELETE_IF_REPLACED));
            Assert.False(liver.bacchus_spent);
            Waiting.NoSleep(((datum_reagents)carl.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_bacchus_blessing), 10));
            Waiting.NoSleep(liver.on_life(2f));
            Assert.True(Dm.num(carl.get_drunk_amount()) < STOUT_COMA);
            Assert.True(liver.in_coma, "the new body's own dose brings its coma");
            Assert.True(Dm.truthy(carl.IsSleeping()));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_negative_boozepwr_drink_sobers_a_dwarf_as_much_as_a_human()
    {
        float Sobered(bool dwarf, ulong seed)
        {
            var (r, who) = Room(seed, dwarf);
            return r.In(() =>
            {
                Waiting.NoSleep(who.set_drunk_effect(50));
                Waiting.NoSleep(((datum_reagents)who.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_fanciulli), 16));
                var drink = (datum_reagent_consumable_ethanol)((datum_reagents)who.reagents).has_reagent(typeof(datum_reagent_consumable_ethanol_fanciulli));
                Waiting.NoSleep(drink.on_mob_life(who, 2f, 0.5f));
                return 50 - Dm.num(who.get_drunk_amount());
            });
        }
        float human = Sobered(false, 25353), dwarf = Sobered(true, 25354);
        output.WriteLine($"16 u fanciulli (boozepwr -10) from drunk 50: human -{human}, dwarf -{dwarf}");
        Assert.Equal(4 * 10 * ALCOHOL_RATE * 0.5f * 2, human, 3); // tg: sqrt(16) x 10 x ALCOHOL_RATE x ratio x 2 s
        Assert.Equal(human, dwarf, 3);
    }

    [Fact]
    public void Manly_dorf_and_mixed_drinks_stay_short_of_the_coma_as_the_afterglow_waits_for_all_drink_to_leave()
    {
        ulong seed = 25360;
        void NoComa(string what, (float Peak, int Top, float Minutes, int Comas, List<(int Start, int End)> Spans) row)
        {
            output.WriteLine($"{what}: peak {row.Peak:F1}, top tier {row.Top}, tier 1+ {row.Minutes:F1} min, comas {row.Comas}");
            Assert.True(row.Peak < STOUT_COMA, $"{what} peaks at {row.Peak}");
            Assert.Equal(0, row.Comas);
        }
        // tg's manly dorf drops to boozepwr 50 in a dwarf's blood (alcohol_reagents.dm) while its stomach copy stays at 100
        NoComa("50 u manly dorf", Pace(typeof(datum_reagent_consumable_ethanol_manly_dorf), 50, 1, seed++));
        NoComa("50 u ale + 1 u hooch in one glass", Pace(typeof(datum_reagent_consumable_ethanol_ale), 50, 1, seed++,
            mixedIn: [(typeof(datum_reagent_consumable_ethanol_hooch), 1)]));
        foreach (int at in new[] { 0, 60 }) // (later, the 5 u just adds to a mug's worth: at 300 s it peaks at 91.0, the edge of more drink)
            NoComa($"50 u ale, then 5 u whiskey at {at} s", Pace(typeof(datum_reagent_consumable_ethanol_ale), 50, 1, seed++,
                then: (at, typeof(datum_reagent_consumable_ethanol_whiskey), 5)));
    }

    [Fact]
    public void A_drop_of_a_strong_drink_gives_a_short_afterglow_and_a_shot_the_full_one()
    {
        float Afterglow(float units, ulong seed)
        {
            var (r, bob) = Room(seed);
            r.In(() =>
            {
                var cup = Dm.@new<datum_reagents>(100);
                Waiting.NoSleep(cup.add_reagent(typeof(datum_reagent_consumable_ethanol_hooch), units));
                Waiting.NoSleep(cup.trans_to(bob, units, methods: INGEST));
            });
            for (int s = 0; s < 20 * 60; s++)
            {
                r.Step(Second);
                if (r.In(() => Liver(bob).in_afterglow))
                    return r.In(() => (Liver(bob).afterglow_until - Dm.num(Dm.world.time)) / SECONDS) + 1; // started within the last second
            }
            return 0;
        }
        float full = (100 - STOUT_STRONG_FROM) * STOUT_AFTERGLOW_PER_POINT / SECONDS; // hooch 100: 700 s
        float drop = Afterglow(1, 25370), shot = Afterglow(15, 25371), mug = Afterglow(50, 25372);
        output.WriteLine($"hooch afterglow: 1 u {drop:F0} s, 15 u {shot:F0} s, 50 u {mug:F0} s (full {full} s)");
        Assert.InRange(drop, full / 15 * 0.8f - 2, full / 15 + 2); // about 1/15 of it
        Assert.InRange(shot, full * 0.97f, full + 2);
        Assert.InRange(mug, full - 2, full + 2);
    }

    [Fact]
    public void A_fresh_dwarven_liver_put_into_a_dwarf_in_the_coma_keeps_the_cooldown_after_he_wakes()
    {
        var (r, bob) = Room(25373);
        r.In(() =>
        {
            Waiting.NoSleep(bob.set_drunk_effect(95));
            Waiting.NoSleep(Liver(bob).on_life(2f));
            Assert.True(Liver(bob).in_coma);
            var old = Liver(bob);
            var fresh = Dm.@new<obj_item_organ_liver_dwarf>(bob.loc);
            Waiting.NoSleep(fresh.Insert(bob, special: TRUE, movement_flags: DELETE_IF_REPLACED));
            Assert.Same(fresh, bob.get_organ_slot(ORGAN_SLOT_LIVER));
            Assert.NotSame(old, fresh);
            Assert.True(Dm.truthy(bob.IsSleeping()));
        });
        // held at 95: the old sleep runs out (about 20 s), then three minutes with no coma, then the next one
        List<int> comas = Comas(r, bob, 20 + (int)(STOUT_COMA_COOLDOWN / 10) + 30, hold: 95);
        output.WriteLine($"comas of the fresh liver at {string.Join(", ", comas)} s");
        Assert.Single(comas);
        Assert.True(comas[0] >= 20 + STOUT_COMA_COOLDOWN / 10 - 4, $"the fresh liver's coma came at {comas[0]} s");
        r.AssertNoRuntimes();
    }

    // A drink, then a second one some seconds into its afterglow: the seconds spent in the afterglow in all, and the length it resumed with
    private static (int Seconds, float Resumed) Glow(Type first, float firstUnits, int into, Type second, float secondUnits, ulong seed,
        (Type Drink, float Units)? inPause = null)
    {
        var (r, bob) = Room(seed);
        void Drink(Type type, float units) => r.In(() =>
        {
            var cup = Dm.@new<datum_reagents>(100);
            Waiting.NoSleep(cup.add_reagent(type, units));
            Waiting.NoSleep(cup.trans_to(bob, units, methods: INGEST));
        });
        Drink(first, firstUnits);
        int glowing = 0;
        bool given = false, paused = false;
        float resumed = -1;
        for (int s = 0; s < 60 * 60; s++)
        {
            r.Step(Second);
            bool on = r.In(() => Liver(bob).in_afterglow);
            if (on)
                glowing++;
            if (paused && on && resumed < 0)
                resumed = r.In(() => (Liver(bob).afterglow_until - Dm.num(Dm.world.time)) / SECONDS) + 1;
            paused |= given && r.In(() => Liver(bob).afterglow_paused >= 0);
            if (given && paused && inPause is (Type more, float moreUnits) && resumed < 0)
            {
                Drink(more, moreUnits); // while the second drink still keeps it paused
                inPause = null;
            }
            if (!given && glowing == into)
            {
                Drink(second, secondUnits);
                given = true;
            }
            if (given && resumed >= 0 && r.In(() => Liver(bob).afterglow_strength == 0))
                break;
        }
        r.AssertNoRuntimes();
        return (glowing, resumed);
    }

    [Fact]
    public void A_drink_in_the_afterglow_pauses_it_and_only_a_strong_one_can_lengthen_it()
    {
        float stout = (100 - STOUT_STRONG_FROM) * STOUT_AFTERGLOW_PER_POINT / SECONDS; // 700 s, as hooch
        // a mug of beer three minutes in: paused while the beer is in him, then the rest; in all, stout's own afterglow
        var beer = Glow(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 50, 180, typeof(datum_reagent_consumable_ethanol_beer), 50, 25380);
        // a shot of hooch (as strong) three minutes in: the larger of the remainder and the shot's own length, the shot's
        var hooch = Glow(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 50, 180, typeof(datum_reagent_consumable_ethanol_hooch), 15, 25381);
        // whiskey's 200 s, then a shot of hooch a minute in: up to hooch's length
        var risen = Glow(typeof(datum_reagent_consumable_ethanol_whiskey), 50, 60, typeof(datum_reagent_consumable_ethanol_hooch), 15, 25382);
        output.WriteLine($"stout + beer at 180 s: {beer.Seconds} s in the afterglow, resumed with {beer.Resumed:F0} s");
        output.WriteLine($"stout + hooch at 180 s: {hooch.Seconds} s, resumed with {hooch.Resumed:F0} s");
        output.WriteLine($"whiskey + hooch at 60 s: {risen.Seconds} s, resumed with {risen.Resumed:F0} s");
        Assert.InRange(beer.Seconds, stout - 3, stout + 3);
        Assert.InRange(beer.Resumed, stout - 180 - 3, stout - 180 + 3);
        // the shot alone gives its own length: the full 700 s less what metabolized before the first look (about 691 s)
        Assert.InRange(hooch.Resumed, stout * 0.97f, stout + 3);
        Assert.InRange(hooch.Seconds, 180 + hooch.Resumed - 3, 180 + hooch.Resumed + 3);
        Assert.InRange(risen.Resumed, stout * 0.97f, stout + 3);
        Assert.InRange(risen.Seconds, 60 + risen.Resumed - 3, 60 + risen.Resumed + 3);

        // in a beer's pause, a drop of hooch lengthens it only to what the drop alone gives (about 47 s): the remainder stands; a shot of it,
        // to the shot's full length
        var drop = Glow(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 50, 180, typeof(datum_reagent_consumable_ethanol_beer), 50, 25383,
            inPause: (typeof(datum_reagent_consumable_ethanol_hooch), 1));
        var shot = Glow(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 50, 180, typeof(datum_reagent_consumable_ethanol_beer), 50, 25384,
            inPause: (typeof(datum_reagent_consumable_ethanol_hooch), 15));
        output.WriteLine($"stout + beer at 180 s + 1 u hooch in the pause: {drop.Seconds} s, resumed with {drop.Resumed:F0} s");
        output.WriteLine($"stout + beer at 180 s + 15 u hooch in the pause: {shot.Seconds} s, resumed with {shot.Resumed:F0} s");
        Assert.InRange(drop.Resumed, stout - 180 - 3, stout - 180 + 3);
        Assert.InRange(shot.Resumed, stout * 0.97f, stout + 3);
    }

    [Fact]
    public void A_flask_of_hooch_sipped_a_unit_at_a_time_as_each_afterglow_ends_adds_only_what_each_drop_gives()
    {
        var (r, bob) = Room(25385);
        void Drink(Type type, float units) => r.In(() =>
        {
            var cup = Dm.@new<datum_reagents>(100);
            Waiting.NoSleep(cup.add_reagent(type, units));
            Waiting.NoSleep(cup.trans_to(bob, units, methods: INGEST));
        });
        Drink(typeof(datum_reagent_consumable_ethanol_stone_cold_stout), 50);
        int glowing = 0, sips = 0, s = 0;
        bool started = false;
        for (; s < 3 * 60 * 60; s++)
        {
            r.Step(Second);
            bool on = r.In(() => Liver(bob).in_afterglow);
            glowing += on ? 1 : 0;
            started |= on;
            if (on && sips < 30 && r.In(() => Liver(bob).afterglow_until - Dm.num(Dm.world.time)) <= 4 * SECONDS)
            {
                Drink(typeof(datum_reagent_consumable_ethanol_hooch), 1);
                sips++;
            }
            if (started && sips == 30 && r.In(() => Liver(bob).afterglow_strength == 0))
                break;
        }
        float stout = (100 - STOUT_STRONG_FROM) * STOUT_AFTERGLOW_PER_POINT / SECONDS;
        output.WriteLine($"stout, then 30 u hooch a unit at a time: {glowing} s in the afterglow ({glowing - stout} s past stout's own {stout} s), over {s} s");
        Assert.Equal(30, sips);
        Assert.True(glowing - stout < 1500, $"the sips added {glowing - stout} s");
        Assert.InRange((glowing - stout) / 30f, 30f, 55f); // each drop about its own 700 / 15 s
        r.AssertNoRuntimes();
    }
}
