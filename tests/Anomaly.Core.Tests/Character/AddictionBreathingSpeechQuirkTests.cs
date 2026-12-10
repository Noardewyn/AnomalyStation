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
/// The last negative quirks (datums/quirks/negative_quirks): the junkie, the smoker and the alcoholic with their favourite drug,
/// brand and drink, asthma with its attacks and its surgery, the common second language and social anxiety, with their
/// preferences.
/// </summary>
public class AddictionBreathingSpeechQuirkTests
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
        // the client, as the round start passes it: the junkie reads his drug in add_to_holder, before the holder is set
        r.In(() => Waiting.Detach(who.add_quirk(quirk, who.client)));
        r.Step();
        Assert.True(r.In(() => Dm.truthy(who.has_quirk(quirk))), quirk.Name);
    }

    private static T Owned<T>(mob_living who) where T : class
        => Dm.locate<T>((DmList)who.get_all_contents()) ?? Dm.locate<T>(((atom)who.loc).contents);

    private static void SetPref(AudioRoom r, mob_living_carbon_human who, Type preference, object value)
        => r.In(() => who.client.prefs.write_preference((datum_preference)GLOB.preference_entries[preference], value));

    private static readonly string[] Names = { "Junkie", "Smoker", "Alcoholic", "Asthma", "Common Second Language", "Social Anxiety" };

    [Fact]
    public void Every_quirk_is_offered_and_adds_and_removes_clean()
    {
        var (r, _) = Room(18441);
        DmList quirks = r.In(() => SSquirks.get_quirks());
        foreach (string name in Names)
            Assert.True(Dm.@in(name, quirks), name);

        foreach (string name in Names)
        {
            Type type = (Type)quirks[name];
            // a joined player: losing a hallucinogen addiction clears the blur off his HUD's game plane (a dummy has no HUD)
            mob_living_carbon_human who = r.Join(5, 5, "Q" + name.Replace(" ", ""));
            Add(r, who, type);
            r.Step(Second);
            r.In(() =>
            {
                Assert.Equal(TRUE, Dm.num(who.remove_quirk(type)));
                Assert.False(Dm.truthy(who.has_quirk(type)), name);
            });
            r.Step();
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_junkie_is_addicted_to_the_chosen_drug_and_carries_its_pills()
    {
        var (r, bob) = Room(18442);
        SetPref(r, bob, typeof(datum_preference_choiced_junkie), "Morphine");
        Add(r, bob, typeof(datum_quirk_item_quirk_addict_junkie));
        r.In(() =>
        {
            var quirk = (datum_quirk_item_quirk_addict_junkie)bob.get_quirk(typeof(datum_quirk_item_quirk_addict_junkie));
            Assert.Equal(typeof(datum_reagent_medicine_morphine), quirk.reagent_type);
            Assert.Equal(1000f, Dm.num(LAZYACCESS(bob.mind.addiction_points, typeof(datum_addiction_opioids))));
            var bottle = Owned<obj_item_storage_pill_bottle>(bob);
            Assert.NotNull(bottle);
            List<obj_item_reagent_containers_applicator_pill> pills = Dm.each<obj_item_reagent_containers_applicator_pill>(bottle.contents).ToList();
            Assert.Equal(7, pills.Count);
            Assert.All(pills, p => Assert.Equal(3f, Dm.num(((datum_reagents)p.reagents).get_reagent_amount(typeof(datum_reagent_medicine_morphine)))));
            Assert.Single(pills.Select(p => p.icon_state).Distinct());
        });

        // the quirk takes the addiction away with it
        r.In(() => bob.remove_quirk(typeof(datum_quirk_item_quirk_addict_junkie)));
        r.Step();
        r.In(() => Assert.Equal(0f, Dm.num(LAZYACCESS(bob.mind.addiction_points, typeof(datum_addiction_opioids)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_smoker_gets_the_chosen_brand_a_lighter_and_smoker_lungs_and_minds_a_wrong_brand()
    {
        var (r, bob) = Room(18443);
        string brand = r.In(() => (string)GLOB.possible_smoker_addictions[4]);
        Type pack = r.In(() => (Type)GLOB.possible_smoker_addictions[brand]);
        SetPref(r, bob, typeof(datum_preference_choiced_smoker), brand);
        Add(r, bob, typeof(datum_quirk_item_quirk_addict_smoker));
        var quirk = r.In(() => (datum_quirk_item_quirk_addict_smoker)bob.get_quirk(typeof(datum_quirk_item_quirk_addict_smoker)));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_SMOKER));
            Assert.Equal(pack, quirk.drug_container_type);
            Assert.NotNull(Dm.locate_type(pack, bob.get_all_contents()) ?? Dm.locate_type(pack, ((atom)bob.loc).contents));
            Assert.NotNull(Owned<obj_item_lighter_greyscale>(bob));
            Assert.IsType<obj_item_organ_lungs_smoker_lungs>(bob.get_organ_slot(ORGAN_SLOT_LUNGS));
            Assert.True(Dm.num(LAZYACCESS(bob.mind.addiction_points, typeof(datum_addiction_nicotine))) > 0);
        });

        // a cigarette of another brand in the mouth sours the mood; the favourite brand clears it
        Type favourite = r.In(() => (Type)Dm.initial(pack, (obj_item_storage_fancy p) => p.spawn_type));
        Type other = favourite == typeof(obj_item_cigarette_robust) ? typeof(obj_item_cigarette_carp) : typeof(obj_item_cigarette_robust);
        r.In(() => Waiting.Detach(bob.equip_to_slot_or_del((obj_item)Dm.@new(other, bob.loc), ITEM_SLOT_MASK)));
        r.Step();
        r.In(() =>
        {
            quirk.next_process = 0;
            quirk.process(2);
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("wrong_cigs")));
            qdel(bob.wear_mask);
        });
        r.Step();
        r.In(() => Waiting.Detach(bob.equip_to_slot_or_del((obj_item)Dm.@new(favourite, bob.loc), ITEM_SLOT_MASK)));
        r.Step();
        r.In(() =>
        {
            quirk.next_process = 0;
            quirk.process(2);
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("wrong_cigs")));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_alcoholic_gets_the_chosen_bottle_a_weaker_liver_and_minds_another_drink()
    {
        var (r, bob) = Room(18444);
        float liverHealth = r.In(() => ((obj_item_organ_liver)bob.get_organ_slot(ORGAN_SLOT_LIVER)).maxHealth);
        SetPref(r, bob, typeof(datum_preference_choiced_alcoholic), "Griffeater Gin");
        Add(r, bob, typeof(datum_quirk_item_quirk_addict_alcoholic));
        var quirk = r.In(() => (datum_quirk_item_quirk_addict_alcoholic)bob.get_quirk(typeof(datum_quirk_item_quirk_addict_alcoholic)));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_HEAVY_DRINKER));
            Assert.Equal(typeof(datum_reagent_consumable_ethanol_gin), quirk.favorite_alcohol);
            Assert.NotNull(Owned<obj_item_reagent_containers_cup_glass_bottle_gin>(bob));
            Assert.Equal(liverHealth * 0.75f, ((obj_item_organ_liver)bob.get_organ_slot(ORGAN_SLOT_LIVER)).maxHealth, 3);

            quirk.check_brandy(bob, Dm.@new<datum_reagent_consumable_ethanol_vodka>());
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("wrong_alcohol")));
            quirk.check_brandy(bob, Dm.@new<datum_reagent_consumable_ethanol_gin>());
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("wrong_alcohol")));
        });

        // the gin itself, drunk: the liver's reagent tick reaches the quirk
        r.In(() =>
        {
            Waiting.NoSleep(bob.add_mood_event("wrong_alcohol", typeof(datum_mood_event_wrong_brandy)));
            Waiting.NoSleep(((datum_reagents)bob.reagents).add_reagent(typeof(datum_reagent_consumable_ethanol_gin), 5));
        });
        r.Step(4 * Second);
        r.In(() => Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("wrong_alcohol"))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Asthma_inflames_the_windpipe_and_the_inhaler_the_surgery_and_a_full_heal_relieve_it()
    {
        var (r, bob) = Room(18445);
        Add(r, bob, typeof(datum_quirk_item_quirk_asthma));
        var quirk = r.In(() => (datum_quirk_item_quirk_asthma)bob.get_quirk(typeof(datum_quirk_item_quirk_asthma)));
        obj_item_organ_lungs lungs = r.In(() => (obj_item_organ_lungs)bob.get_organ_slot(ORGAN_SLOT_LUNGS));
        r.In(() =>
        {
            Assert.NotNull(Owned<obj_item_inhaler_albuterol_asthma>(bob));
            Assert.True(quirk.next_attack_cooldown > world.time);

            // 200 of 500: the lungs take 1 - 200 / 450 of the pressure
            quirk.adjust_inflammation(200, silent: TRUE);
            Assert.Equal(200f, quirk.inflammation, 3);
            Assert.Equal(1 - 200f / 450f, lungs.received_pressure_mult, 3);

            // smoke: 7.5 a second
            bob._SendSignal(COMSIG_CARBON_EXPOSED_TO_SMOKE, Dm.list(bob, 2));
            Assert.Equal(215f, quirk.inflammation, 3);
        });

        // the bronchial dilatation takes 75 away, a success or a failure; inhaled albuterol takes 12 away at once
        mob_living_carbon_human doctor = r.Dummy(4, 4);
        r.In(() =>
        {
            var op = Dm.@new<datum_surgery_operation_organ_asthmatic_bypass>();
            Assert.True(Dm.truthy(op.state_check(lungs)));
            float before = quirk.inflammation;
            Waiting.NoSleep(op.on_success(lungs, doctor, Dm.@new<obj_item_retractor>(doctor.loc), Dm.list()));
            Assert.Equal(before - 75, quirk.inflammation, 3);
            quirk.adjust_albuterol_levels(5);
            Assert.Equal(before - 87, quirk.inflammation, 3);
        });

        // a full heal of the organs resets it
        r.In(() => Waiting.NoSleep(bob.fully_heal(HEAL_ORGANS)));
        r.Step();
        r.In(() =>
        {
            Assert.Equal(0f, quirk.inflammation);
            Assert.Equal(1f, ((obj_item_organ_lungs)bob.get_organ_slot(ORGAN_SLOT_LUNGS)).received_pressure_mult);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_asthma_attack_infects_the_asthmatic_and_its_end_starts_the_next_cooldown()
    {
        var (r, bob) = Room(18446);
        Add(r, bob, typeof(datum_quirk_item_quirk_asthma));
        var quirk = r.In(() => (datum_quirk_item_quirk_asthma)bob.get_quirk(typeof(datum_quirk_item_quirk_asthma)));
        r.In(() =>
        {
            r.World.Rng.Reseed(18446, 1);
            quirk.do_asthma_attack();
            Assert.NotNull(quirk.current_attack);
            Assert.Contains(quirk.current_attack, Dm.each<datum_disease>(bob.diseases));
            Assert.StartsWith("Asthma attack (", quirk.current_attack.name);
        });

        // cured, the attack is gone and the next one waits 90 to 150 seconds; each attack's name carries its severity
        r.In(() => Waiting.NoSleep(quirk.current_attack.cure()));
        r.Step();
        r.In(() =>
        {
            Assert.Null(quirk.current_attack);
            Assert.True(quirk.next_attack_cooldown >= world.time + 900);
        });

        // a moderate attack at its fourth stage inflames the windpipe by 4 a second
        r.In(() =>
        {
            var moderate = Dm.@new<datum_disease_asthma_attack_moderate>();
            Assert.Equal("Asthma attack (Moderate)", moderate.name);
            Waiting.NoSleep(moderate.infect(bob, make_copy: FALSE));
            moderate.stage = 4;
            float before = quirk.inflammation;
            Assert.True(Dm.truthy(Waiting.NoSleep(moderate.stage_act(2))));
            Assert.Equal(before + 8, quirk.inflammation, 3);
        });

        // no attack on someone without the quirk
        mob_living_carbon_human ann = r.Dummy(5, 5);
        r.In(() => Assert.False(Dm.truthy(Waiting.NoSleep(Dm.@new<datum_disease_asthma_attack_minor>().try_infect(ann)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Common_is_a_second_language_and_a_low_sanity_speaks_the_native_one()
    {
        var (r, bob) = Room(18447);
        SetPref(r, bob, typeof(datum_preference_choiced_csl_strength), "50%");
        Add(r, bob, typeof(datum_quirk_csl));
        var quirk = r.In(() => (datum_quirk_csl)bob.get_quirk(typeof(datum_quirk_csl)));
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.has_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE)));
            Assert.True(Dm.truthy(bob.has_language(typeof(datum_language_uncommon), SPOKEN_LANGUAGE)));
            Assert.Equal(50f, Dm.num(((DmList)bob.get_partially_understood_languages())[typeof(datum_language_common)]));
            Assert.Equal(typeof(datum_language_uncommon), quirk.native_language);
        });

        DmList SayArgs()
        {
            DmList say = Dm.list();
            for (int i = 0; i < SPEECH_MODS; i++)
                Dm.append(ref say, (object)null);
            say[SPEECH_MESSAGE] = "hello";
            say[SPEECH_LANGUAGE] = typeof(datum_language_common);
            say[SPEECH_MODS] = Dm.list();
            return say;
        }
        r.In(() =>
        {
            DmList calm = SayArgs();
            quirk.translate_parts(bob, calm);
            Assert.Equal(typeof(datum_language_common), calm[SPEECH_LANGUAGE]);

            bob.mob_mood.sanity = 25;
            DmList upset = SayArgs();
            quirk.translate_parts(bob, upset);
            Assert.Equal(typeof(datum_language_uncommon), upset[SPEECH_LANGUAGE]);
            Assert.Equal(40f, Dm.num(((DmList)((DmList)upset[SPEECH_MODS])[LANGUAGE_MUTUAL_BONUS])[typeof(datum_language_uncommon)]));
        });

        // the quirk gone, Common comes back
        r.In(() => bob.remove_quirk(typeof(datum_quirk_csl)));
        r.Step();
        r.In(() => Assert.True(Dm.truthy(bob.has_language(typeof(datum_language_common), UNDERSTOOD_LANGUAGE))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Social_anxiety_stutters_more_among_people_and_eye_contact_unnerves()
    {
        var (r, bob) = Room(18448);
        Add(r, bob, typeof(datum_quirk_social_anxiety));
        var quirk = r.In(() => (datum_quirk_social_anxiety)bob.get_quirk(typeof(datum_quirk_social_anxiety)));
        r.In(() =>
        {
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_speech_stutter_anxiety)));
            Assert.Equal(0f, quirk.calculate_mood_mod());
        });

        // two people with minds within three tiles
        mob_living_carbon_human ann = r.Join(4, 4, "Ann");
        mob_living_carbon_human cid = r.Join(3, 5, "Cid");
        r.Step(Second);
        r.In(() =>
        {
            float mod = quirk.calculate_mood_mod();
            Assert.True(mod >= 25, "two listeners: " + mod);
            var stutter = (datum_status_effect_speech_stutter_anxiety)bob.has_status_effect(typeof(datum_status_effect_speech_stutter_anxiety));
            stutter.handle_message(bob, Dm.list("hello", "hello", Dm.list(), TRUE));
            Assert.Equal(Dm.clamp(mod * 0.5f, 5, 50), stutter.stutter_prob, 3);
        });

        // eye contact: a quarter of the time it unnerves and blocks the examine's own line
        r.In(() =>
        {
            r.World.Rng.Reseed(18448, 1);
            object blocked = null;
            for (int i = 0; i < 40 && blocked == null; i++)
                blocked = quirk.eye_contact(bob, ann, TRUE);
            Assert.Equal((object)COMSIG_BLOCK_EYECONTACT, blocked);
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("anxiety_eyecontact")));
        });

        // the quirk gone, the stutter goes with it
        r.In(() => bob.remove_quirk(typeof(datum_quirk_social_anxiety)));
        r.Step();
        r.In(() => Assert.Null(bob.has_status_effect(typeof(datum_status_effect_speech_stutter_anxiety))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_preferences_show_only_with_their_quirks()
    {
        var (r, bob) = Room(18449);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            var pairs = new (Type Pref, string Quirk, float Values)[]
            {
                (typeof(datum_preference_choiced_junkie), "Junkie", 6),
                (typeof(datum_preference_choiced_smoker), "Smoker", 10),
                (typeof(datum_preference_choiced_alcoholic), "Alcoholic", 27),
                (typeof(datum_preference_choiced_csl_strength), "Common Second Language", 3),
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
            Assert.Equal("75%", ((datum_preference_choiced)GLOB.preference_entries[typeof(datum_preference_choiced_csl_strength)]).create_default_value());
            // the smoker's brands lose their \improper
            Assert.All(Dm.each((DmList)GLOB.possible_smoker_addictions).Select(k => (string)k), k => Assert.DoesNotContain('\uE001', k));
            Assert.Equal(typeof(datum_reagent_drug_methamphetamine), GLOB.possible_junkie_addictions["Methamphetamine"]);
        });
        r.AssertNoRuntimes();
    }
}
