using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Character;

/// <summary>
/// The negative quirks (datums/quirks/negative_quirks) with their preferences (the glasses, the blindfold colour, the
/// hallucination cap) and the fluoride stare's manual blinking (components/manual_blinking.dm).
/// </summary>
public class NegativeQuirkTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static void Add(AudioRoom r, mob_living who, Type quirk)
    {
        r.In(() => Waiting.Detach(who.add_quirk(quirk)));
        r.Step();
        Assert.True(r.In(() => Dm.truthy(who.has_quirk(quirk))), quirk.Name);
    }

    private static void Remove(AudioRoom r, mob_living who, Type quirk)
    {
        r.In(() => who.remove_quirk(quirk));
        r.Step();
    }

    // the quirk's items: worn, carried, or at the feet when no slot takes them (give_item_to_holder's fallback)
    private static T Owned<T>(mob_living who) where T : class
        => Dm.locate<T>((DmList)who.get_all_contents()) ?? Dm.locate<T>(((atom)who.loc).contents);

    private static obj_item_organ_brain Brain(mob_living_carbon who) => (obj_item_organ_brain)who.get_organ_slot(ORGAN_SLOT_BRAIN);

    private static void SetPref(AudioRoom r, mob_living_carbon_human who, Type preference, object value)
        => r.In(() => who.client.prefs.write_preference((datum_preference)GLOB.preference_entries[preference], value));

    private static readonly string[] NegativeNames =
    {
        "All Nighter", "Bad Back", "Blind", "Blood Deficiency", "Body Purist", "Brain Tumor", "Eradicative Chronic Illness",
        "Claustrophobia", "Cursed", "Deaf", "Depression", "Fluoride Stare", "Glass Jaw", "Hypersensitive", "Immunodeficiency",
        "Indebted", "Reality Dissociation Syndrome", "Limper", "Monophobia", "Narcolepsy", "Nearsighted", "Numb", "Nyctophobia",
        "Photophobia", "Stormtrooper Aim", "Touchy", "Tin Man",
    };

    [Fact]
    public void Every_ported_negative_quirk_is_offered_and_adds_and_removes_clean()
    {
        var (r, _) = Room(18420);
        DmList quirks = r.In(() => SSquirks.get_quirks());
        foreach (string name in NegativeNames)
            Assert.True(Dm.@in(name, quirks), name);

        foreach (string name in NegativeNames)
        {
            Type type = (Type)quirks[name];
            mob_living_carbon_human who = r.Dummy(5, 5);
            r.In(() => Waiting.Detach(who.mind_initialize()));
            Add(r, who, type);
            r.Step(Second);
            r.In(() =>
            {
                Assert.Equal(TRUE, Dm.num(who.remove_quirk(type)));
                Assert.False(Dm.truthy(who.has_quirk(type)), name);
                qdel(who);
            });
            r.Step();
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_sight_quirks_blind_and_blur_and_give_the_chosen_blindfold_and_glasses()
    {
        var (r, bob) = Room(18421);
        SetPref(r, bob, typeof(datum_preference_color_blindfold_color), "#ff0000");
        Add(r, bob, typeof(datum_quirk_item_quirk_blindness));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.is_blind()));
            var blindfold = Dm.locate<obj_item_clothing_glasses_blindfold_white>((DmList)bob.get_all_contents());
            Assert.NotNull(blindfold);
            Assert.Equal(TRUE, blindfold.colored_before);
            Assert.Equal("#ff0000", Dm.str(blindfold.color));
            qdel(blindfold); // the blindfold blinds too
            bob.remove_quirk(typeof(datum_quirk_item_quirk_blindness));
        });
        r.Step();
        r.In(() => Assert.False(Dm.truthy(bob.is_blind())));

        SetPref(r, bob, typeof(datum_preference_choiced_glasses), "Thin");
        Add(r, bob, typeof(datum_quirk_item_quirk_nearsighted));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.is_nearsighted()));
            Assert.NotNull(Owned<obj_item_clothing_glasses_regular_thin>(bob));
        });
        Remove(r, bob, typeof(datum_quirk_item_quirk_nearsighted));
        r.In(() => Assert.False(Dm.truthy(bob.is_nearsighted())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_illness_quirks_damage_the_brain_drain_blood_and_give_their_medicine()
    {
        var (r, bob) = Room(18422);
        Add(r, bob, typeof(datum_quirk_item_quirk_brainproblems));
        float before = r.In(() => Dm.num(bob.get_organ_loss(ORGAN_SLOT_BRAIN)));
        r.Step(10 * Second);
        Assert.True(r.In(() => Dm.num(bob.get_organ_loss(ORGAN_SLOT_BRAIN))) >= before + 1); // 0.2 a second
        r.In(() => Assert.NotNull(Owned<obj_item_storage_pill_bottle_mannitol_braintumor>(bob)));
        Remove(r, bob, typeof(datum_quirk_item_quirk_brainproblems));

        Add(r, bob, typeof(datum_quirk_item_quirk_chronic_illness));
        r.In(() =>
        {
            Assert.NotNull(Dm.locate<datum_disease_chronic_illness>(bob.diseases));
            Assert.NotNull(Owned<obj_item_storage_pill_bottle_sansufentanyl>(bob));
            Assert.NotNull(Owned<obj_item_healthanalyzer_simple_disease>(bob));
        });

        Add(r, bob, typeof(datum_quirk_blooddeficiency));
        float blood = r.In(() => Dm.num(bob.get_blood_volume()));
        r.Step(20 * Second);
        float after = r.In(() => Dm.num(bob.get_blood_volume()));
        Assert.True(after < blood, $"{after} < {blood}");
        Assert.True(after >= BLOOD_VOLUME_SAFE + 1);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_trauma_quirks_give_their_traumas_and_fears()
    {
        var (r, bob) = Room(18423);
        Add(r, bob, typeof(datum_quirk_monophobia));
        Add(r, bob, typeof(datum_quirk_item_quirk_narcolepsy));
        Add(r, bob, typeof(datum_quirk_insanity));
        Add(r, bob, typeof(datum_quirk_claustrophobia));
        Add(r, bob, typeof(datum_quirk_nyctophobia));
        r.In(() =>
        {
            DmList traumas = Brain(bob).traumas;
            Assert.NotNull(Dm.locate<datum_brain_trauma_severe_monophobia>(traumas));
            Assert.NotNull(Dm.locate<datum_brain_trauma_severe_narcolepsy_permanent>(traumas));
            var hallucinations = Dm.locate<datum_brain_trauma_mild_hallucinations>(traumas);
            Assert.NotNull(hallucinations);
            Assert.Equal("Reality Dissociation Syndrome", hallucinations.name);
            Assert.Equal(TRAUMA_RESILIENCE_ABSOLUTE, hallucinations.resilience);
            Assert.NotNull(bob.GetComponent(typeof(datum_component_fearful)));
            Assert.NotNull(Owned<obj_item_storage_pill_bottle_prescription_stimulant>(bob));
        });
        Remove(r, bob, typeof(datum_quirk_monophobia));
        Remove(r, bob, typeof(datum_quirk_item_quirk_narcolepsy));
        Remove(r, bob, typeof(datum_quirk_claustrophobia));
        r.In(() =>
        {
            DmList traumas = Brain(bob).traumas;
            Assert.Null(Dm.locate<datum_brain_trauma_severe_monophobia>(traumas));
            Assert.Null(Dm.locate<datum_brain_trauma_severe_narcolepsy_permanent>(traumas));
            Assert.NotNull(bob.GetComponent(typeof(datum_component_fearful))); // the nyctophobia's source is still there
        });
        Remove(r, bob, typeof(datum_quirk_nyctophobia));
        r.In(() => Assert.Null(bob.GetComponent(typeof(datum_component_fearful))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_mood_quirks_change_the_mood()
    {
        var (r, bob) = Room(18424);
        Add(r, bob, typeof(datum_quirk_hypersensitive));
        r.In(() => Assert.Equal(1.5f, bob.mob_mood.mood_modifier));
        Remove(r, bob, typeof(datum_quirk_hypersensitive));
        r.In(() => Assert.Equal(1f, bob.mob_mood.mood_modifier));

        // a cybernetic heart sours the body purist's mood, and taking it out lifts it again
        Add(r, bob, typeof(datum_quirk_body_purist));
        r.In(() => Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("body_purist"))));
        r.In(() => Waiting.Detach(Dm.@new<obj_item_organ_heart_cybernetic>().Insert(bob, special: TRUE)));
        r.Step();
        r.In(() => Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("body_purist"))));
        r.In(() => Assert.Equal(1f, bob.get_quirk(typeof(datum_quirk_body_purist)) is datum_quirk_body_purist q ? q.cybernetics_level : -1));

        // a backpack worn hurts the bad back
        Add(r, bob, typeof(datum_quirk_badback));
        r.In(() => Assert.Equal(bob.back is obj_item_storage_backpack, Dm.truthy(bob.mob_mood.has_mood_of_category("back_pain"))));

        Add(r, bob, typeof(datum_quirk_all_nighter));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("all_nighter")));
            var head = (obj_item_bodypart_head)bob.get_bodypart(BODY_ZONE_HEAD);
            Assert.NotNull(Dm.locate<datum_bodypart_overlay_simple_bags>(head.bodypart_overlays));
            Waiting.Detach(bob.SetSleeping(10 * Second));
        });
        r.Step(3 * Second);
        r.In(() =>
        {
            // asleep, the sleep bank fills: the eye bags and the bad mood go
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("all_nighter")));
            var head = (obj_item_bodypart_head)bob.get_bodypart(BODY_ZONE_HEAD);
            Assert.Null(Dm.locate<datum_bodypart_overlay_simple_bags>(head.bodypart_overlays));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_glass_jaw_knocks_out_on_a_hard_blow_to_the_head()
    {
        var (r, bob) = Room(18425);
        Add(r, bob, typeof(datum_quirk_glass_jaw));
        r.In(() => Waiting.NoSleep(bob.apply_damage(4, BRUTE, BODY_ZONE_HEAD))); // under 5: never
        r.Step();
        r.In(() => Assert.False(Dm.truthy(bob.IsUnconscious())));
        r.In(() => Waiting.NoSleep(bob.apply_damage(30, BURN, BODY_ZONE_HEAD))); // not brute: never
        r.Step();
        r.In(() => Assert.False(Dm.truthy(bob.IsUnconscious())));
        r.In(() => Waiting.NoSleep(bob.apply_damage(100, BRUTE, BODY_ZONE_HEAD))); // a blunt 100: always
        r.Step();
        r.In(() => Assert.True(Dm.truthy(bob.IsUnconscious())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_body_quirks_swap_the_organs_numb_the_pain_and_dim_the_eyes()
    {
        var (r, bob) = Room(18426);
        Add(r, bob, typeof(datum_quirk_tin_man));
        r.In(() =>
        {
            Assert.IsType<obj_item_organ_heart_cybernetic_surplus>(bob.get_organ_slot(ORGAN_SLOT_HEART));
            Assert.IsType<obj_item_organ_lungs_cybernetic_surplus>(bob.get_organ_slot(ORGAN_SLOT_LUNGS));
            Assert.IsType<obj_item_organ_liver_cybernetic_surplus>(bob.get_organ_slot(ORGAN_SLOT_LIVER));
            Assert.IsType<obj_item_organ_stomach_cybernetic_surplus>(bob.get_organ_slot(ORGAN_SLOT_STOMACH));
        });

        Add(r, bob, typeof(datum_quirk_numb));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_ANALGESIA));
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_grouped_screwy_hud_fake_healthy)));
        });
        Remove(r, bob, typeof(datum_quirk_numb));
        r.In(() => Assert.False(HAS_TRAIT(bob, TRAIT_ANALGESIA)));

        var eyes = r.In(() => (obj_item_organ_eyes)bob.get_organ_slot(ORGAN_SLOT_EYES));
        float protect = eyes.flash_protect;
        Add(r, bob, typeof(datum_quirk_photophobia));
        Assert.Equal(max(protect - 1, FLASH_PROTECTION_HYPER_SENSITIVE), eyes.flash_protect);
        Remove(r, bob, typeof(datum_quirk_photophobia));
        Assert.Equal(protect, eyes.flash_protect);

        Add(r, bob, typeof(datum_quirk_item_quirk_limper));
        r.In(() =>
        {
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_limp_quirk)));
            Assert.NotNull(Owned<obj_item_cane>(bob));
        });
        Add(r, bob, typeof(datum_quirk_cursed));
        r.In(() => Assert.NotNull(bob.GetComponent(typeof(datum_component_omen))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_stormtrooper_aim_widens_the_spread_and_the_touchy_examine_only_up_close()
    {
        var (r, bob) = Room(18427);
        Add(r, bob, typeof(datum_quirk_poor_aim));
        DmList spread = Dm.list(0f, 5f);
        r.In(() => bob.SEND_SIGNAL(COMSIG_MOB_FIRED_GUN, Dm.list(bob, null, null, null, null, spread)));
        Assert.Equal(10f, Dm.num(spread[MIN_BONUS_SPREAD_INDEX]));
        Assert.Equal(40f, Dm.num(spread[MAX_BONUS_SPREAD_INDEX]));

        Add(r, bob, typeof(datum_quirk_touchy));
        var far = r.Dummy(7, 7);
        var near = r.Dummy(3, 5);
        r.Step();
        r.In(() =>
        {
            Assert.Equal(COMSIG_MOB_CANCEL_CLICKON, Dm.num(bob.SEND_SIGNAL(COMSIG_CLICK_SHIFT, Dm.list(bob, far))));
            Assert.NotEqual(COMSIG_MOB_CANCEL_CLICKON, Dm.num(bob.SEND_SIGNAL(COMSIG_CLICK_SHIFT, Dm.list(bob, near))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_fluoride_stare_dries_the_eyes_until_saline_is_dropped_in()
    {
        var (r, bob) = Room(18428);
        Add(r, bob, typeof(datum_quirk_item_quirk_fluoride_stare));
        var blinking = r.In(() => (datum_component_manual_blinking)bob.GetComponent(typeof(datum_component_manual_blinking)));
        Assert.NotNull(blinking);
        var saline = r.In(() => Owned<obj_item_reagent_containers_cup_bottle_salglu_solution>(bob));
        var dropper = r.In(() => Owned<obj_item_reagent_containers_dropper>(bob));
        Assert.NotNull(saline);
        Assert.NotNull(dropper);
        r.In(() => Assert.True(HAS_TRAIT(bob, TRAIT_NO_EYELIDS)));
        var eyes = r.In(() => (obj_item_organ_eyes)bob.get_organ_slot(ORGAN_SLOT_EYES));
        // tg's quirk gives a 3 minute warning and 30 seconds of grace before the eyes wither
        r.Step(3 * 60 * Second + 35 * Second);
        Assert.True(eyes.damage > 0, "the dry eyes take damage");
        Assert.Equal(TRUE, blinking.warn_dying);

        // no eyelids: the blink emote is refused (human/emote.dm:243), only saline wets the eyes
        r.In(() => Waiting.Detach(bob.emote("blink")));
        r.Step();
        Assert.Equal(TRUE, blinking.warn_dying);
        r.In(() => bob.SEND_SIGNAL(COMSIG_MOB_REAGENTS_DROPPED_INTO_EYES, Dm.list(bob, bob, dropper, saline.reagents, 1f)));
        Assert.Equal(FALSE, blinking.warn_dying);
        r.In(() => Assert.True(Dm.num(blinking.last_blink) >= world.time - Second));

        Remove(r, bob, typeof(datum_quirk_item_quirk_fluoride_stare));
        r.In(() => Assert.Null(bob.GetComponent(typeof(datum_component_manual_blinking))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_negative_quirk_preference_shows_only_with_its_quirk()
    {
        var (r, bob) = Room(18429);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            var glasses = (datum_preference_choiced)GLOB.preference_entries[typeof(datum_preference_choiced_glasses)];
            var blindfold = (datum_preference)GLOB.preference_entries[typeof(datum_preference_color_blindfold_color)];
            var rds = (datum_preference)GLOB.preference_entries[typeof(datum_preference_toggle_rds_limit)];
            prefs.all_quirks = Dm.list();
            Assert.False(Dm.truthy(glasses.is_accessible(prefs)));
            Assert.False(Dm.truthy(blindfold.is_accessible(prefs)));
            Assert.False(Dm.truthy(rds.is_accessible(prefs)));
            prefs.all_quirks = Dm.list("Nearsighted", "Blind", "Reality Dissociation Syndrome");
            Assert.True(Dm.truthy(glasses.is_accessible(prefs)));
            Assert.True(Dm.truthy(blindfold.is_accessible(prefs)));
            Assert.True(Dm.truthy(rds.is_accessible(prefs)));
            Assert.Equal("Random", glasses.create_default_value());
            Assert.Equal(COLOR_WHITE, blindfold.create_default_value());
            DmList values = glasses.init_possible_values();
            Assert.Equal(7f, values.len); // the six frames and Random
            Assert.Equal("Random", values[7]);
            Assert.NotNull(glasses.icon_for("Thin"));
        });
        r.AssertNoRuntimes();
    }

    // tg: code/modules/unit_tests/quirks.dm:40  blood_deficiency_mail (here: SSquirks runs in this room, not in the unit test harness's)
    [Fact]
    public void The_blood_deficiency_mails_the_blood_bag_of_the_holders_blood()
    {
        var (r, bob) = Room(18430);
        var species_to_test = new (Type Species, Type Bag)[]
        {
            (typeof(datum_species_human), typeof(obj_item_reagent_containers_blood_o_minus)),
            (typeof(datum_species_lizard), typeof(obj_item_reagent_containers_blood_lizard)),
            (typeof(datum_species_ethereal), typeof(obj_item_reagent_containers_blood_ethereal)),
            (typeof(datum_species_skeleton), null), // Anyone with noblood should not get a blood bag
            (typeof(datum_species_jelly), typeof(obj_item_reagent_containers_blood_toxin)),
        };
        var dummy = r.In(() => Dm.@new<mob_living_carbon_human_consistent>(locate(5, 5, 1)));
        r.Step();
        Add(r, dummy, typeof(datum_quirk_blooddeficiency));
        r.In(() =>
        {
            var quirk = (datum_quirk_blooddeficiency)dummy.get_quirk(typeof(datum_quirk_blooddeficiency));
            Assert.True(Dm.@in(typeof(obj_item_reagent_containers_blood_o_minus), quirk.mail_goodies));
            Type last_bag = typeof(obj_item_reagent_containers_blood_o_minus);
            foreach (var (species, bag) in species_to_test.Skip(1)) // setting the human again would randomize it
            {
                dummy.set_species(species);
                if (bag != null)
                {
                    Assert.True(Dm.@in(bag, quirk.mail_goodies), species.Name);
                    Assert.Equal(1f, length(quirk.mail_goodies));
                }
                else
                    Assert.Equal(0f, length(quirk.mail_goodies));
                if (last_bag != null)
                    Assert.False(Dm.@in(last_bag, quirk.mail_goodies), species.Name);
                last_bag = bag;
            }
        });
        r.AssertNoRuntimes();
    }
}
