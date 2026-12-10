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
/// The negative quirks of the body and the items (datums/quirks/negative_quirks): the paraplegic and the hemiplegic, the
/// prosthetics and the quadruple amputee, the scarred eye, the family heirloom (with its component and the obsessed's heirloom
/// thief), the medicine and food allergies, prosopagnosia and pyrophobia, with their preferences.
/// </summary>
public class BodyAndItemQuirkTests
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

    private static void SetPref(AudioRoom r, mob_living_carbon_human who, Type preference, object value)
        => r.In(() => who.client.prefs.write_preference((datum_preference)GLOB.preference_entries[preference], value));

    private static readonly string[] BodyAndItemNames =
    {
        "Paraplegic", "Hemiplegic", "Quadruple Amputee", "Prosthetic Limb", "Prosthetic Organ", "Scarred Eye", "Family Heirloom",
        "Extreme Medicine Allergy", "Food Allergy", "Prosopagnosia", "Pyrophobia",
    };

    [Fact]
    public void Every_body_and_item_quirk_is_offered_and_adds_and_removes_clean()
    {
        var (r, _) = Room(18431);
        DmList quirks = r.In(() => SSquirks.get_quirks());
        foreach (string name in BodyAndItemNames)
            Assert.True(Dm.@in(name, quirks), name);

        foreach (string name in BodyAndItemNames)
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

    // tg: code/modules/unit_tests/quirks.dm:22  quirk_initial_medical_records (here: SSquirks runs in this room, not in the unit
    // test harness's, and a quirk that writes its record when added needs it)
    [Fact]
    public void Every_quirk_has_a_medical_record_once_added()
    {
        var (r, _) = Room(18440);
        foreach (Type quirk_type in r.In(() => Dm.each<Type>(valid_subtypesof(typeof(datum_quirk))).ToList()))
        {
            if (r.In(() => Dm.initial(quirk_type, (datum_quirk p) => p.medical_record_text)) != null)
                continue;
            if (!r.In(() => Dm.truthy(SSquirks.quirks[Dm.initial(quirk_type, (datum_quirk p) => p.name)])))
                continue; // not in the game yet (inert)
            mob_living_carbon_human patient = r.Dummy(5, 5);
            Add(r, patient, quirk_type);
            r.In(() =>
            {
                Assert.True((patient.get_quirk(quirk_type) as datum_quirk)?.medical_record_text != null, quirk_type.Name + " has no medical record description!");
                patient.remove_quirk(quirk_type);
                qdel(patient);
            });
            r.Step();
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_paraplegic_sits_in_a_wheelchair_and_the_amputee_choice_takes_the_legs()
    {
        var (r, bob) = Room(18432);
        Add(r, bob, typeof(datum_quirk_paraplegic));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_paraplegic))));
            Assert.IsType<obj_vehicle_ridden_wheelchair>(bob.buckled);
            Assert.NotNull(bob.get_bodypart(BODY_ZONE_L_LEG));
        });
        Remove(r, bob, typeof(datum_quirk_paraplegic));
        r.In(() => Assert.False(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_paraplegic)))));

        mob_living_carbon_human ann = r.Join(6, 4, "Ann");
        r.Step(Second);
        SetPref(r, ann, typeof(datum_preference_choiced_paraplegic), "Amputee");
        r.In(() => Waiting.Detach(ann.equip_to_slot_or_del(Dm.@new<obj_item_clothing_shoes_sneakers_black>(ann.loc), ITEM_SLOT_FEET)));
        Add(r, ann, typeof(datum_quirk_paraplegic));
        r.In(() =>
        {
            Assert.IsType<obj_vehicle_ridden_wheelchair>(ann.buckled);
            Assert.Null(ann.get_bodypart(BODY_ZONE_L_LEG));
            Assert.Null(ann.get_bodypart(BODY_ZONE_R_LEG));
            Assert.Null(ann.shoes);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_hemiplegic_side_follows_the_preference()
    {
        var (r, bob) = Room(18433);
        SetPref(r, bob, typeof(datum_preference_choiced_hemiplegic), "Left Side");
        Add(r, bob, typeof(datum_quirk_hemiplegic));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_hemiplegic_left))));
            Assert.False(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_hemiplegic_right))));
            var quirk = (datum_quirk)bob.get_quirk(typeof(datum_quirk_hemiplegic));
            Assert.Contains("on the left half", Dm.str(quirk.medical_record_text));
        });
        Remove(r, bob, typeof(datum_quirk_hemiplegic));
        r.In(() => Assert.False(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_hemiplegic)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_prosthetics_replace_the_chosen_limb_and_organ_and_give_them_back()
    {
        var (r, bob) = Room(18434);
        Add(r, bob, typeof(datum_quirk_quadruple_amputee));
        r.In(() =>
        {
            Assert.IsType<obj_item_bodypart_arm_left_robot_surplus>(bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.IsType<obj_item_bodypart_arm_right_robot_surplus>(bob.get_bodypart(BODY_ZONE_R_ARM));
            Assert.IsType<obj_item_bodypart_leg_left_robot_surplus>(bob.get_bodypart(BODY_ZONE_L_LEG));
            Assert.IsType<obj_item_bodypart_leg_right_robot_surplus>(bob.get_bodypart(BODY_ZONE_R_LEG));
        });
        Remove(r, bob, typeof(datum_quirk_quadruple_amputee));
        r.In(() =>
        {
            Assert.IsNotAssignableFrom<obj_item_bodypart_arm_left_robot>(bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.IsNotAssignableFrom<obj_item_bodypart_leg_right_robot>(bob.get_bodypart(BODY_ZONE_R_LEG));
        });

        SetPref(r, bob, typeof(datum_preference_choiced_prosthetic), "Right Leg");
        Add(r, bob, typeof(datum_quirk_prosthetic_limb));
        r.In(() =>
        {
            Assert.IsType<obj_item_bodypart_leg_right_robot_surplus>(bob.get_bodypart(BODY_ZONE_R_LEG));
            Assert.IsNotAssignableFrom<obj_item_bodypart_leg_left_robot>(bob.get_bodypart(BODY_ZONE_L_LEG));
            var quirk = (datum_quirk_prosthetic_limb)bob.get_quirk(typeof(datum_quirk_prosthetic_limb));
            Assert.Equal(BODY_ZONE_R_LEG, quirk.limb_zone);
            Assert.Equal("Patient uses a low-budget prosthetic on the right leg.", Dm.str(quirk.medical_record_text));
        });
        Remove(r, bob, typeof(datum_quirk_prosthetic_limb));
        r.In(() => Assert.IsNotAssignableFrom<obj_item_bodypart_leg_right_robot>(bob.get_bodypart(BODY_ZONE_R_LEG)));

        SetPref(r, bob, typeof(datum_preference_choiced_prosthetic_organ), "Lungs");
        var old_lungs = r.In(() => bob.get_organ_slot(ORGAN_SLOT_LUNGS));
        Add(r, bob, typeof(datum_quirk_prosthetic_organ));
        r.In(() =>
        {
            Assert.IsType<obj_item_organ_lungs_cybernetic_surplus>(bob.get_organ_slot(ORGAN_SLOT_LUNGS));
            var quirk = (datum_quirk_prosthetic_organ)bob.get_quirk(typeof(datum_quirk_prosthetic_organ));
            Assert.Same(old_lungs, quirk.old_organ);
            Assert.Null(quirk.old_organ.loc);
            Assert.Equal("lungs", quirk.slot_string);
        });
        Remove(r, bob, typeof(datum_quirk_prosthetic_organ));
        r.In(() => Assert.Same(old_lungs, bob.get_organ_slot(ORGAN_SLOT_LUNGS)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_scarred_eye_scars_the_chosen_eye_and_gives_the_eyepatch_or_the_blindfold()
    {
        var (r, bob) = Room(18435);
        SetPref(r, bob, typeof(datum_preference_choiced_scarred_eye), "Left Eye");
        Add(r, bob, typeof(datum_quirk_item_quirk_scarred_eye));
        r.In(() =>
        {
            Assert.Equal(LEFT_EYE_SCAR, Dm.num(bob.get_eye_scars()));
            var eyepatch = Owned<obj_item_clothing_glasses_eyepatch>(bob);
            Assert.NotNull(eyepatch);
            Assert.True(Dm.truthy(eyepatch.flipped)); // flipped over the left eye
        });
        Remove(r, bob, typeof(datum_quirk_item_quirk_scarred_eye));
        r.In(() => Assert.Equal(0f, Dm.num(bob.get_eye_scars())));

        mob_living_carbon_human ann = r.Join(6, 4, "Ann");
        r.Step(Second);
        SetPref(r, ann, typeof(datum_preference_choiced_scarred_eye), "Double");
        Add(r, ann, typeof(datum_quirk_item_quirk_scarred_eye));
        r.In(() =>
        {
            Assert.Equal(LEFT_EYE_SCAR | RIGHT_EYE_SCAR, Dm.num(ann.get_eye_scars()));
            Assert.NotNull(Owned<obj_item_clothing_glasses_blindfold_white>(ann));
            Assert.Null(Owned<obj_item_clothing_glasses_eyepatch>(ann));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_family_heirloom_is_marked_missed_when_lost_and_is_the_heirloom_thiefs_target()
    {
        var (r, bob) = Room(18436);
        Add(r, bob, typeof(datum_quirk_item_quirk_family_heirloom));
        var quirk = r.In(() => (datum_quirk_item_quirk_family_heirloom)bob.get_quirk(typeof(datum_quirk_item_quirk_family_heirloom)));
        var heirloom = r.In(() => quirk.heirloom?.resolve() as obj_item);
        Assert.NotNull(heirloom);
        r.In(() =>
        {
            var component = heirloom.GetComponent(typeof(datum_component_heirloom)) as datum_component_heirloom;
            Assert.NotNull(component);
            Assert.Same(bob.mind, component.owner);
            string family = Dm.str(bob.real_name).Split(' ')[^1]; // the last word of the name
            Assert.Equal(family, Dm.str(component.family_name));
            DmList examine = (DmList)Waiting.NoSleep(heirloom.examine(bob));
            Assert.Contains(Dm.each<object>(examine), l => Dm.str(l).Contains($"It is your precious {family} family heirloom"));
            if (!Dm.truthy(bob.contains(heirloom)))
                Waiting.Detach(bob.put_in_hands(heirloom));
        });
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("family_heirloom")));
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("family_heirloom_missing")));
        });

        // the obsessed's heirloom thief targets this very item, and loses the target when it is destroyed
        var objective = r.In(() =>
        {
            var o = Dm.@new<datum_objective_steal_heirloom_thief>();
            o.target = bob.mind;
            Waiting.Detach(o.find_target());
            return o;
        });
        r.In(() =>
        {
            Assert.Same(heirloom, objective.steal_target);
            Assert.Contains("family heirloom", Dm.str(objective.explanation_text));
        });

        r.In(() => Waiting.Detach(heirloom.forceMove(locate(7, 7, 1))));
        r.Step(3 * Second);
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("family_heirloom_missing")));
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("family_heirloom")));
            qdel(heirloom);
        });
        r.Step();
        r.In(() => Assert.Null(objective.steal_target));
        Remove(r, bob, typeof(datum_quirk_item_quirk_family_heirloom));
        r.In(() => Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("family_heirloom_missing"))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_medicine_allergy_poisons_on_an_allergen_unless_epinephrine_holds_it()
    {
        var (r, bob) = Room(18437);
        Add(r, bob, typeof(datum_quirk_item_quirk_allergic));
        var quirk = r.In(() => (datum_quirk_item_quirk_allergic)bob.get_quirk(typeof(datum_quirk_item_quirk_allergic)));
        r.In(() =>
        {
            Assert.Equal(6f, quirk.allergies.len);
            foreach (object chem in Dm.each<object>(quirk.allergies))
                Assert.False(Dm.@in(chem, GLOB.allergy_reagent_blacklist));
            Assert.StartsWith("Extreme ", Dm.str(quirk.name));
            Assert.NotNull(Owned<obj_item_clothing_accessory_dogtag_allergy>(bob));
            // a known allergen that heals no toxin, so the damage shows
            quirk.allergies = Dm.list(typeof(datum_reagent_medicine_inacusiate));
            Waiting.Detach(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_medicine_inacusiate), 15));
        });
        r.Step(4 * Second);
        r.In(() =>
        {
            Assert.True(Dm.num(bob.get_tox_loss()) > 0);
            Assert.True(Dm.truthy(((datum_reagents)bob.reagents).has_reagent(typeof(datum_reagent_toxin_histamine))));
            Waiting.Detach(((datum_reagents)bob.reagents).clear_reagents());
            Waiting.Detach(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_medicine_epinephrine), 15));
            Waiting.Detach(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_medicine_inacusiate), 15));
        });
        r.Step(4 * Second);
        r.In(() =>
        {
            Assert.False(Dm.truthy(((datum_reagents)bob.reagents).has_reagent(typeof(datum_reagent_toxin_histamine))));
            Assert.True(Dm.truthy(((datum_reagents)bob.reagents).has_reagent(typeof(datum_reagent_medicine_inacusiate)))); // held, not metabolized
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_food_allergy_takes_the_chosen_food_and_the_preferences_show_only_with_their_quirks()
    {
        var (r, bob) = Room(18438);
        SetPref(r, bob, typeof(datum_preference_choiced_food_allergy), "Meat");
        Add(r, bob, typeof(datum_quirk_item_quirk_food_allergic));
        r.In(() =>
        {
            Assert.Equal((float)MEAT, Dm.num(bob.get_allergic_foodtypes()));
            Assert.NotNull(Owned<obj_item_clothing_accessory_dogtag_allergy>(bob));
        });

        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            var pairs = new (Type Pref, string Quirk, float Values)[]
            {
                (typeof(datum_preference_choiced_paraplegic), "Paraplegic", 2),
                (typeof(datum_preference_choiced_hemiplegic), "Hemiplegic", 3),
                (typeof(datum_preference_choiced_prosthetic), "Prosthetic Limb", 5),
                (typeof(datum_preference_choiced_prosthetic_organ), "Prosthetic Organ", 5),
                (typeof(datum_preference_choiced_scarred_eye), "Scarred Eye", 4),
                (typeof(datum_preference_choiced_food_allergy), "Food Allergy", 11),
            };
            foreach (var (prefType, quirkName, count) in pairs)
            {
                var pref = (datum_preference_choiced)GLOB.preference_entries[prefType];
                prefs.all_quirks = Dm.list();
                Assert.False(Dm.truthy(pref.is_accessible(prefs)), prefType.Name);
                prefs.all_quirks = Dm.list(quirkName);
                Assert.True(Dm.truthy(pref.is_accessible(prefs)), prefType.Name);
                Assert.Equal(count, pref.init_possible_values().len);
            }
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Prosopagnosia_hides_the_faces_and_pyrophobia_brings_the_fear()
    {
        var (r, bob) = Room(18439);
        Add(r, bob, typeof(datum_quirk_prosopagnosia));
        Add(r, bob, typeof(datum_quirk_pyrophobia));
        r.In(() =>
        {
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_grouped_see_no_names_allow_ids)));
            Assert.NotNull(bob.GetComponent(typeof(datum_component_fearful)));
        });
        Remove(r, bob, typeof(datum_quirk_prosopagnosia));
        Remove(r, bob, typeof(datum_quirk_pyrophobia));
        r.In(() =>
        {
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_grouped_see_no_names_allow_ids)));
            Assert.Null(bob.GetComponent(typeof(datum_component_fearful)));
        });
        r.AssertNoRuntimes();
    }
}
