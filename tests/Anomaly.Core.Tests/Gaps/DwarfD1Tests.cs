using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.DwarfDefines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// Dwarf D1 (DV931, docs/ai/specs/dwarf.md 2.1): the species and its stat block. Each number of the stat block is measured on a real body
/// through tg's own procs (damage after armour, shocks, knockdowns, toxin, oxygen, stamina, heat, hunger, a welder's delay, climbing,
/// walking and floating), against the same body as a human; becoming a human again leaves no residue (risk 4), and lying down and standing
/// up keeps the 1.08 width (risk 1).
/// </summary>
public class DwarfD1Tests
{
    private const float Width = datum_species_dwarf.Width;

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, bob);
    }

    private static void Become(AudioRoom r, mob_living_carbon_human who, Type species)
    {
        r.In(() => who.set_species(species));
        r.Step(2);
    }

    private static void Heal(AudioRoom r, mob_living_carbon_human who)
    {
        r.In(() => Waiting.NoSleep(who.fully_heal(HEAL_ALL)));
        r.Step(1);
    }

    private static string Matrix(matrix m) => $"[{m.a} {m.b} {m.c} / {m.d} {m.e} {m.f}]";

    // How many ticks a timed call takes, started now and polled a tick at a time (at most maxTicks)
    private static int Ticks(AudioRoom r, Func<DmTask<object>> call, int maxTicks = 200)
    {
        DmTask<object> task = default;
        r.In(() =>
        {
            task = call();
            Waiting.Detach(task);
        });
        for (int t = 0; t <= maxTicks; t++)
        {
            if (r.In(() => task.IsCompleted))
                return t;
            r.Step(1);
        }
        return -1;
    }

    [Fact]
    public void Gain_and_loss_leave_every_physiology_key_the_width_the_traits_and_the_speed_as_a_humans()
    {
        var (r, bob) = Room(25101);
        DmList before = r.In(() => bob.physiology?.Copy());
        float slowdown = r.In(() => Dm.num(bob.cached_multiplicative_slowdown));
        Become(r, bob, typeof(datum_species_dwarf));
        r.In(() =>
        {
            Assert.IsType<datum_species_dwarf>(bob.dna.species);
            // the stat block, with the sober tier of the dwarven liver on top (D2: stamina 1.12, tools 1/0.9 more)
            foreach ((string key, float expected) in new[]
            {
                (BRUTE, 0.9f), (BURN, 0.9f), (TOX, 0.5f), (OXY, 1.35f), (STAMINA, 1.12f), (PHYS_COEFF_KNOCKDOWN, 0.75f),
                (PHYS_COEFF_HUNGER_MOD, 1.2f), (PHYS_COEFF_TOOL_SPEED, 1 / 1.15f / 0.9f),
            })
                Assert.Equal(expected, Dm.num(GET_PHYSIOLOGY(bob, key)), 4);
            Assert.Equal(1.38f, Dm.num(GET_PHYSIOLOGY(bob, PHYS_COEFF_ELEC_CONDUCTIVITY)), 4); // the species' siemens_coeff
            foreach (string trait in new[] { TRAIT_DWARF, TRAIT_STUBBY_BODY, TRAIT_STRONG_STOMACH, TRAIT_PASSTABLE, TRAIT_USES_SKINTONES })
                Assert.True(HAS_TRAIT(bob, trait), trait);
            var m = (matrix)bob.transform;
            Assert.Equal((Width, 0f, 0f, 0f, 1f, 0f), (m.a, m.b, m.c, m.d, m.e, m.f));
            Assert.Equal(HUMAN_HEIGHT_DWARF, bob.mob_height);
            Assert.True(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf))));
            Assert.True(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf_floating))));
        });

        Become(r, bob, typeof(datum_species_human));
        r.In(() =>
        {
            Assert.IsType<datum_species_human>(bob.dna.species);
            foreach ((string key, float _) in datum_species_dwarf.Physiology)
                Assert.Equal(1f, Dm.num(GET_PHYSIOLOGY(bob, key)), 4);
            // no key left behind (tg's MODIFY_PHYSIOLOGY removes a key back at 1)
            Assert.Equal(Dm.length(before), Dm.length(bob.physiology));
            foreach (string trait in new[] { TRAIT_DWARF, TRAIT_STUBBY_BODY, TRAIT_STRONG_STOMACH, TRAIT_PASSTABLE })
                Assert.False(HAS_TRAIT(bob, trait), trait);
            var m = (matrix)bob.transform;
            Assert.True(Math.Abs(m.a - 1f) < 1e-5f && Math.Abs(m.e - 1f) < 1e-5f && m.b == 0f && m.d == 0f, Matrix(m));
            Assert.NotEqual(HUMAN_HEIGHT_DWARF, bob.mob_height);
            Assert.False(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf))));
            Assert.False(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_dwarf_floating))));
            Assert.Equal(slowdown, Dm.num(bob.cached_multiplicative_slowdown), 4);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_dwarf_who_lies_down_and_stands_up_is_still_one_and_eight_hundredths_wide()
    {
        var (r, bob) = Room(25102);
        Become(r, bob, typeof(datum_species_dwarf));
        r.In(() => Waiting.NoSleep(bob.set_resting(TRUE, silent: TRUE, instant: TRUE)));
        r.Step(Second);
        r.In(() =>
        {
            Assert.NotEqual(0f, bob.lying_angle);
            var m = (matrix)bob.transform;
            // turned on its side, the 1.08 is now along the screen's y
            Assert.True(Math.Abs(Math.Sqrt(m.a * m.a + m.d * m.d) - Width) < 1e-4 && Math.Abs(Math.Sqrt(m.b * m.b + m.e * m.e) - 1) < 1e-4, Matrix(m));
        });
        r.In(() => Waiting.NoSleep(bob.set_resting(FALSE, silent: TRUE, instant: TRUE)));
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.Equal(0f, bob.lying_angle);
            var m = (matrix)bob.transform;
            Assert.True(Math.Abs(m.a - Width) < 1e-4f && Math.Abs(m.e - 1f) < 1e-4f && Math.Abs(m.b) < 1e-4f && Math.Abs(m.d) < 1e-4f, Matrix(m));
        });
        // and a dwarf who was lying when he stopped being one is plain human-sized once up
        r.In(() => Waiting.NoSleep(bob.set_resting(TRUE, silent: TRUE, instant: TRUE)));
        r.Step(Second);
        Become(r, bob, typeof(datum_species_human));
        r.In(() => Waiting.NoSleep(bob.set_resting(FALSE, silent: TRUE, instant: TRUE)));
        r.Step(3 * Second);
        r.In(() =>
        {
            var m = (matrix)bob.transform;
            Assert.True(Math.Abs(m.a - 1f) < 1e-4f && Math.Abs(m.e - 1f) < 1e-4f && Math.Abs(m.b) < 1e-4f && Math.Abs(m.d) < 1e-4f, Matrix(m));
        });
    }

    [Fact]
    public void A_dwarf_with_dwarfism_is_shorter_still_and_each_loss_steps_back()
    {
        var (r, bob) = Room(25111);
        float Height() => r.In(() => bob.mob_height);
        void Dwarfism(bool on) => r.In(() =>
        {
            if (on)
                Waiting.NoSleep(bob.dna.add_mutation(typeof(datum_mutation_dwarfism), MUTATION_SOURCE_ACTIVATED));
            else
                Waiting.NoSleep(bob.dna.remove_mutation(typeof(datum_mutation_dwarfism), MUTATION_SOURCE_ACTIVATED));
        });
        // the height filters a limb gets at this height: the sizes of tg's Gnome cuts
        List<float> Cuts() => r.In(() =>
        {
            var chest = (obj_item_bodypart)bob.get_bodypart(BODY_ZONE_CHEST);
            var limb = Dm.each(Waiting.NoSleep(chest.get_limb_icon(FALSE)) as DmList).OfType<image>().First();
            return Dm.each_cast<DmList>(limb.filter_data ?? Dm.list()).Where(d => Dm.str(d["type"]) == "displace").Select(d => Dm.num(d["size"])).OrderBy(x => x).ToList();
        });

        // a human with tg's dwarfism: tg's dwarf height, unchanged
        Dwarfism(true);
        Assert.Equal(HUMAN_HEIGHT_DWARF, Height());
        Assert.Equal(new List<float> { 2, 3 }, Cuts());
        Dwarfism(false);
        Assert.Equal(HUMAN_HEIGHT_MEDIUM, Height());

        // a dwarf; with dwarfism the Gnome cut once more (4 and 6: 10 of 29 rows), its offsets twice the dwarf's
        Become(r, bob, typeof(datum_species_dwarf));
        Assert.Equal(HUMAN_HEIGHT_DWARF, Height());
        Dwarfism(true);
        Assert.Equal(HUMAN_HEIGHT_DWARF_DWARFISM, Height());
        Assert.Equal(new List<float> { 4, 6 }, Cuts());
        Assert.Equal(-10f, r.In(() => Dm.num(((DmList)GLOB.human_heights_to_offsets[bob.mob_height])[UPPER_BODY])));
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_PASSTABLE)));
        // the mutation goes: back to dwarf height
        Dwarfism(false);
        Assert.Equal(HUMAN_HEIGHT_DWARF, Height());
        Assert.Equal(new List<float> { 2, 3 }, Cuts());

        // the species goes with the mutation still on: tg's dwarfism height on the new species; then the mutation goes too: a human again
        Dwarfism(true);
        Assert.Equal(HUMAN_HEIGHT_DWARF_DWARFISM, Height());
        Become(r, bob, typeof(datum_species_human));
        Assert.Equal(HUMAN_HEIGHT_DWARF, Height());
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_PASSTABLE)), "tg's dwarfism keeps passtable");
        // and a dwarf who gains the species while he has the mutation is shorter still at once
        Become(r, bob, typeof(datum_species_dwarf));
        Assert.Equal(HUMAN_HEIGHT_DWARF_DWARFISM, Height());
        Become(r, bob, typeof(datum_species_human));
        Dwarfism(false);
        Assert.Equal(HUMAN_HEIGHT_MEDIUM, Height());
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_PASSTABLE)));

        // the character preview's whole-mannequin filter (preferences_setup.dm:129) follows the same height
        var dummy = r.In(() => Dm.@new<mob_living_carbon_human_dummy>(locate(6, 4, 1)));
        r.In(() =>
        {
            dummy.set_species(typeof(datum_species_dwarf));
            Waiting.NoSleep(dummy.dna.add_mutation(typeof(datum_mutation_dwarfism), MUTATION_SOURCE_ACTIVATED));
            dummy.apply_height_filter_to_self();
            Assert.Equal(HUMAN_HEIGHT_DWARF_DWARFISM, dummy.mob_height);
            Assert.Equal(new List<float> { 4, 6 }, Dm.each_cast<DmList>(dummy.filter_data).Where(d => Dm.str(d["type"]) == "displace").Select(d => Dm.num(d["size"])).OrderBy(x => x).ToList());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_transform_reset_while_a_dwarf_leaves_no_narrow_human_and_a_dwarf_made_as_one_walks_under_tables()
    {
        var (r, bob) = Room(25110);
        Become(r, bob, typeof(datum_species_dwarf));
        // the polymorph belt's spell, taken away, sets its wearer's transform back to matrix() (polymorph_belt.dm:127-130)
        var belt = r.In(() => Dm.@new<obj_item_polymorph_belt>(bob.loc));
        var spell = r.In(() => Dm.@new<datum_action_cooldown_spell_shapeshift_polymorph_belt>(belt));
        r.In(() => Waiting.NoSleep(spell.Grant(bob)));
        r.In(() => Waiting.NoSleep(spell.Remove(bob)));
        r.In(() => Assert.Equal(1f, ((matrix)bob.transform).a, 4));
        Become(r, bob, typeof(datum_species_human));
        r.In(() =>
        {
            var m = (matrix)bob.transform;
            Assert.True(Math.Abs(m.a - 1f) < 1e-4f && Math.Abs(m.e - 1f) < 1e-4f, "no 1/1.08 left behind: " + Matrix(m));
        });

        // a dwarf made as one (tg's species subtype): his species comes before human/Initialize registers on_dwarf_trait, which the
        // species runs itself: the dwarf height and passtable
        var made = r.In(() => Dm.@new<mob_living_carbon_human_species_dwarf>(locate(6, 4, 1)));
        r.Step(2);
        r.In(() =>
        {
            Assert.IsType<datum_species_dwarf>(made.dna.species);
            Assert.Equal(HUMAN_HEIGHT_DWARF, made.mob_height);
            Assert.True(HAS_TRAIT(made, TRAIT_PASSTABLE));
            Assert.Equal(Width, ((matrix)made.transform).a, 4);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Damage_after_armour_shocks_knockdowns_toxin_oxygen_and_stamina_follow_the_stat_block()
    {
        var (r, bob) = Room(25103);
        float Shock(mob_living_carbon_human who)
        {
            Heal(r, who);
            r.In(() => Waiting.NoSleep(who.electrocute_act(20, "a test", 1, Dm.bitor(Dm.bitor(SHOCK_NOSTUN, SHOCK_SUPPRESS_MESSAGE), SHOCK_NO_HUMAN_ANIM))));
            return r.In(() => Dm.num(who.get_fire_loss()));
        }
        float humanShock = Shock(bob);
        Assert.True(humanShock > 0, "the human was not shocked");

        Become(r, bob, typeof(datum_species_dwarf));
        Heal(r, bob);
        // brute 10 through 50% armour is 5, and the dwarf takes 0.9 of that
        r.In(() => Waiting.NoSleep(bob.apply_damage(10, BRUTE, BODY_ZONE_CHEST, blocked: 50)));
        Assert.Equal(4.5f, r.In(() => Dm.num(bob.get_brute_loss())), 3);
        Heal(r, bob);
        r.In(() => Waiting.NoSleep(bob.apply_damage(10, BURN, BODY_ZONE_CHEST)));
        Assert.Equal(9f, r.In(() => Dm.num(bob.get_fire_loss())), 3);

        // a shock nets 1.35x a human's through the real path: siemens 1.38, and the burn spread over the limbs (tg's take_overall_damage
        // hands each limb's 0.9 cut on to the next limb, so only the last limb's share is really cut)
        float dwarfShock = Shock(bob);
        Assert.InRange(dwarfShock / humanShock, 1.33f, 1.37f);

        Heal(r, bob);
        r.In(() => Waiting.NoSleep(bob.adjust_tox_loss(10)));
        Assert.Equal(5f, r.In(() => Dm.num(bob.get_tox_loss())), 3);
        r.In(() => Waiting.NoSleep(bob.adjust_oxy_loss(10)));
        Assert.Equal(13.5f, r.In(() => Dm.num(bob.get_oxy_loss())), 3);
        r.In(() => Waiting.NoSleep(bob.adjust_stamina_loss(10)));
        Assert.Equal(11.2f, r.In(() => Dm.num(bob.get_stamina_loss())), 3);

        Heal(r, bob);
        r.In(() => Waiting.NoSleep(bob.Knockdown(10 * SECONDS)));
        Assert.Equal(7.5f * SECONDS, r.In(() => Dm.num(bob.AmountKnockdown())), 1);
    }

    [Fact]
    public void Heat_damage_starts_above_373_kelvin_and_hunger_runs_one_and_a_fifth_as_fast()
    {
        var (r, bob) = Room(25104);
        float Burn(float core)
        {
            Heal(r, bob);
            return r.In(() =>
            {
                bob.coretemperature = core;
                bob.bodytemperature = core;
                Waiting.NoSleep(((datum_species)bob.dna.species).body_temperature_damage(bob, 1));
                return Dm.num(bob.get_fire_loss());
            });
        }
        float Hunger()
        {
            return r.In(() =>
            {
                var stomach = (obj_item_organ_stomach)bob.get_organ_slot(ORGAN_SLOT_STOMACH);
                Waiting.NoSleep(bob.set_nutrition(NUTRITION_LEVEL_FED));
                bob.satiety = 0;
                Waiting.NoSleep(stomach.handle_hunger(bob, 2));
                return NUTRITION_LEVEL_FED - bob.nutrition;
            });
        }
        Assert.True(Burn(360) > 0, "a human burns at 360 K");
        float humanHunger = Hunger();
        Assert.True(humanHunger > 0);

        Become(r, bob, typeof(datum_species_dwarf));
        Assert.Equal(0f, Burn(360));
        Assert.Equal(0f, Burn(373.15f)); // at the limit: tg burns only above it (coretemperature > bodytemp_heat_damage_limit)
        Assert.True(Burn(373.25f) > 0, "a dwarf burns just above 373.15 K");
        Assert.Equal(1.2f * humanHunger, Hunger(), 3);
    }

    [Fact]
    public void A_welder_works_faster_in_a_dwarfs_hands_but_other_timed_actions_and_climbing_do_not()
    {
        var (r, bob) = Room(25105);
        turf floor = r.In(() => locate(5, 4, 1));
        obj_item_weldingtool welder = r.In(() => Dm.@new<obj_item_weldingtool_largetank>(bob.loc));
        r.In(() =>
        {
            welder.set_welding(TRUE);
            Waiting.NoSleep(bob.put_in_active_hand(welder));
        });
        obj_structure_rack rack = r.In(() => Dm.@new<obj_structure_rack>(locate(4, 5, 1)));
        r.Step(2);
        var climbable = r.In(() => (datum_element_climbable)SSdcs.GetElement(Dm.list(typeof(datum_element_climbable))));
        const float Delay = 23; // deciseconds; a dwarf's tool takes 20
        int Weld() => Ticks(r, () => welder.use_tool(floor, bob, Delay));
        int Wait() => Ticks(r, () => do_after(bob, Delay, floor));
        int Climb()
        {
            int started = -1;
            r.In(() =>
            {
                Waiting.Detach(climbable.climb_structure(rack, bob));
                started = (int)Dm.num(LAZYLEN(bob.do_afters));
            });
            Assert.Equal(1, started);
            int t = 0;
            while (t < 200 && r.In(() => Dm.num(LAZYLEN(bob.do_afters))) > 0)
            {
                r.Step(1);
                t++;
            }
            r.Step(2);
            Assert.Same(rack.loc, r.In(() => bob.loc)); // he climbed onto the rack
            r.In(() =>
            {
                Waiting.NoSleep(bob.SetStun(0)); // the climb's stun
                Waiting.NoSleep(bob.forceMove(locate(4, 4, 1)));
            });
            r.Step(2);
            return t;
        }

        int humanWeld = Weld(), humanWait = Wait(), humanClimb = Climb();
        Become(r, bob, typeof(datum_species_dwarf));
        // at his shift-start drunkenness (Tier 1) the dwarven liver adds no sober tool penalty (D2): the species' own speed
        r.In(() =>
        {
            Waiting.NoSleep(bob.set_drunk_effect(STOUT_SPAWN_DRUNK));
            // the drink's good moodlet would lift his sanity and with it tg's high-sanity action speed (mood.dm:656), a tenth off
            // every do_after from the next mood tick on: not the species' speed this compares
            bob.clear_mood_event("drunk");
            Waiting.NoSleep(((obj_item_organ_liver_dwarf)bob.get_organ_slot(ORGAN_SLOT_LIVER)).update_tier(bob));
            Waiting.NoSleep(bob.put_in_active_hand(welder));
        });
        int dwarfWeld = Weld(), dwarfWait = Wait(), dwarfClimb = Climb();
        string times = $"weld {humanWeld}/{dwarfWeld} wait {humanWait}/{dwarfWait} climb {humanClimb}/{dwarfClimb}";

        Assert.True(Math.Abs(humanWeld - humanWait) <= 1, times); // a human's welder takes its delay, as a plain do_after
        Assert.True(Math.Abs(dwarfWeld - humanWeld / 1.15f) <= 1, times); // the tool's delay times 1/1.15
        Assert.True(Math.Abs(dwarfWait - humanWait) <= 1, times); // a plain do_after is not a tool
        Assert.True(Math.Abs(dwarfClimb - humanClimb * 1.5f) <= 2, times); // TRAIT_STUBBY_BODY
    }

    [Fact]
    public void A_dwarf_walks_at_nine_tenths_and_pushes_off_at_six_tenths_only_while_floating()
    {
        var (r, bob) = Room(25106);
        // tg's shipped RUN_DELAY, which the server writes (ServerConfig.DefaultRunDelay); the 0.17 is 0.90x at that run delay
        r.In(() => Waiting.NoSleep(config.Set(typeof(datum_config_entry_number_movedelay_run_delay), 1.5f)));
        r.Step(2);
        (float Walk, float Float) Slowdowns() => r.In(() =>
        {
            bob.update_movespeed();
            float walk = Dm.num(bob.cached_multiplicative_slowdown);
            bob.movement_type = Dm.num(Dm.bitor(bob.movement_type, FLOATING));
            bob.update_movespeed();
            float floating = Dm.num(bob.cached_multiplicative_slowdown);
            bob.movement_type = Dm.num(Dm.bitand(bob.movement_type, ~FLOATING));
            bob.update_movespeed();
            return (walk, floating);
        });
        (float humanWalk, float humanFloat) = Slowdowns();
        Become(r, bob, typeof(datum_species_dwarf));
        (float dwarfWalk, float dwarfFloat) = Slowdowns();
        Assert.Equal(humanWalk + 0.17f, dwarfWalk, 4);
        Assert.Equal(humanFloat + 1f, dwarfFloat, 4);
        // the capsule moves 0.5 / cached_multiplicative_slowdown tiles a tick (DV15), so the speed ratio is the slowdowns' inverse ratio;
        // the human's slowdown is the config's run delay (mob_walk_run) and whatever else he carries
        Assert.Equal(0.9f, humanWalk / dwarfWalk, 2);
        Assert.Equal(0.6f, humanFloat / dwarfFloat, 2);
    }

    [Fact]
    public void A_dwarf_eats_off_the_floor_without_disgust_or_germs_and_has_the_dwarven_tongue_and_liver()
    {
        var r = new AudioRoom(11, 9, seed: 25107);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human dan = r.Join(6, 4, "Dan");
        r.Step(Second);
        Become(r, dan, typeof(datum_species_dwarf));
        var slice = r.In(() => Dm.@new<obj_item_food_breadslice_plain>(locate(5, 5, 1)));
        r.Step(6 * Second); // the floor's germs (germ_sensitive.dm:92)
        var germs = r.In(() => slice.GetComponent(typeof(datum_component_infective)) as datum_component_infective);
        Assert.NotNull(germs);
        r.In(() =>
        {
            Assert.NotNull(bob.mob_mood);
            germs.try_infect_eat(slice, bob, bob);
            germs.try_infect_eat(slice, dan, dan);
            Assert.NotNull(bob.mob_mood.mood_events["disgust"]); // the human is disgusted
            Assert.Null(dan.mob_mood?.mood_events?["disgust"]);
            Assert.Equal(0, (int)Dm.num(Dm.length(dan.diseases)));

            var tongue = Assert.IsType<obj_item_organ_tongue_dwarf>(dan.get_organ_slot(ORGAN_SLOT_TONGUE));
            Assert.Equal(0f, Dm.num(Dm.bitand(tongue.disliked_foodtypes, Dm.bitor(RAW, GROSS))));
            Assert.NotEqual(0f, Dm.num(Dm.bitand(((obj_item_organ_tongue)bob.get_organ_slot(ORGAN_SLOT_TONGUE)).disliked_foodtypes, Dm.bitor(RAW, GROSS))));
            var liver = Assert.IsType<obj_item_organ_liver_dwarf>(dan.get_organ_slot(ORGAN_SLOT_LIVER));
            Assert.Equal(200f, liver.maxHealth);
            Assert.Equal(100f, ((obj_item_organ)bob.get_organ_slot(ORGAN_SLOT_LIVER)).maxHealth);
        });
    }

    [Fact]
    public void Character_setup_offers_the_dwarf_with_tgs_dwarf_beard_and_its_page()
    {
        var r = new AudioRoom(11, 9, seed: 25108);
        r.In(() =>
        {
            ((datum_config_entry)config.entries_by_type[typeof(datum_config_entry_keyed_list_roundstart_races)]).config_entry_value =
                Dm.list(Dm.kv(SPECIES_HUMAN, TRUE), Dm.kv(SPECIES_DWARF, TRUE));
            GLOB.roundstart_races = Dm.list();
            ((datum_preference_choiced)GLOB.preference_entries[typeof(datum_preference_choiced_species)]).cached_values = null;
        });
        r.In(() =>
        {
            Assert.Contains(SPECIES_DWARF, Dm.each(get_selectable_species()).Select(Dm.str));
            var prefs = Dm.@new<datum_preferences>(Dm.@new<datum_client_interface>());
            prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_species)], SPECIES_DWARF);
            var beard = (datum_preference_choiced)GLOB.preference_entries[typeof(datum_preference_choiced_facial_hairstyle)];
            object value = beard.create_informed_default_value(prefs);
            Assert.Equal(datum_species_dwarf.Beard, value);
            Assert.Equal(value, beard.create_random_value(prefs));
            // a real accessory: one of the preference's choices, in tg's accessory list, and it round-trips through the preferences
            Assert.Contains(value, Dm.each(beard.get_choices()));
            Assert.IsType<datum_sprite_accessory_facial_hair_dwarf>(SSaccessories.facial_hairstyles_list[value]);
            Assert.True(Dm.truthy(prefs.write_preference(beard, value)));
            Assert.Equal(value, prefs.read_preference(typeof(datum_preference_choiced_facial_hairstyle)));
            // a randomized dwarf character reads its beard back (an invalid default would CRASH in read_preference)
            var random = Dm.@new<datum_preferences>(Dm.@new<datum_client_interface>());
            random.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_species)], SPECIES_DWARF);
            random.randomise_appearance_prefs(Dm.bitand(ALL, ~RANDOMIZE_SPECIES));
            Assert.Equal(typeof(datum_species_dwarf), random.read_preference(typeof(datum_preference_choiced_species)));
            Assert.Equal(datum_species_dwarf.Beard, random.read_preference(typeof(datum_preference_choiced_facial_hairstyle)));

            var dwarf = (datum_species)GLOB.species_prototypes[typeof(datum_species_dwarf)];
            Assert.Equal("Dwarf", Dm.str(dwarf.name));
            Assert.Equal("Dwarves", Dm.str(dwarf.plural_form));
            Assert.NotNull(dwarf.get_species_description());
            Assert.True(Dm.length(dwarf.get_species_lore() as DmList) >= 1);
            var perks = (DmList)dwarf.create_pref_unique_perks();
            var names = Dm.each_cast<DmList>(perks).Select(p => Dm.str(p[SPECIES_PERK_NAME])).ToList();
            Assert.Contains("Stout Frame", names);
            Assert.Contains("Short Legs", names);
            // tg's generic perks see the shock coefficient and the heat limit
            var all = Dm.each_cast<DmList>((DmList)dwarf.create_pref_damage_perks()).Concat(Dm.each_cast<DmList>((DmList)dwarf.create_pref_temperature_perks()))
                .Select(p => Dm.str(p[SPECIES_PERK_NAME])).ToList();
            Assert.Contains("Shock Vulnerability", all);
            Assert.Contains("Heat Resilience", all);
        });

        // the species page's preview wears the dwarf beard, on its head
        mob_living_carbon_human dummy = r.Dummy(4, 4);
        r.In(() =>
        {
            dummy.set_species(typeof(datum_species_dwarf));
            Waiting.NoSleep(((datum_species)dummy.dna.species).prepare_human_for_preview(dummy));
            Assert.Equal(datum_species_dwarf.Beard, dummy.facial_hairstyle);
            Assert.IsType<datum_sprite_accessory_facial_hair_dwarf>(SSaccessories.facial_hairstyles_list[dummy.facial_hairstyle]);
            Assert.Equal(datum_species_dwarf.Beard, ((obj_item_bodypart_head)dummy.get_bodypart(BODY_ZONE_HEAD)).facial_hairstyle);
        });
        r.AssertNoRuntimes();
    }
}
