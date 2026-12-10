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
/// The neutral and positive quirks (datums/quirks/neutral_quirks, positive_quirks) with their preferences, the poster boy's
/// posters (poster_motivational.dm), the empath's component and the spacer's status effects.
/// </summary>
public class NeutralAndPositiveQuirkTests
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

    private static readonly string[] NeutralNames =
    {
        "Smooth-Headed", "Deviant Tastes", "Fundamentally Evil", "Foreigner", "Gamer", "Heterochromatic", "Monochromacy",
        "Ageusia", "Ananas Aversion", "Ananas Affinity", "Photographer", "Phobia", "Shifty Eyes", "Thanatorenasia",
        "Transhumanist", "Vegetarian",
    };

    private static readonly string[] PositiveNames =
    {
        "Alcohol Tolerance", "Bilingual", "Chip Connector", "Chipped", "Clown Enjoyer", "Death Mimicry", "Drunken Resilience",
        "Empath", "Freerunning", "Friendly", "Jolly", "Keen Nose", "Light Step", "Mime Fan", "Musician", "Poster Boy",
        "Pyromania", "Self-Aware", "Settler", "Signer", "Skittish", "Spacer", "Strong Stomach", "Tagger", "Throwing Arm",
        "Voracious",
    };

    [Fact]
    public void Every_neutral_and_positive_quirk_is_offered_and_adds_and_removes_clean()
    {
        var (r, _) = Room(18358);
        DmList quirks = r.In(() => SSquirks.get_quirks());
        foreach (string name in NeutralNames.Concat(PositiveNames))
            Assert.True(Dm.@in(name, quirks), name);

        foreach (string name in NeutralNames.Concat(PositiveNames))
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
    public void The_taste_quirks_change_the_tongue_and_put_it_back()
    {
        var (r, bob) = Room(18359);
        var tongue = r.In(() => (obj_item_organ_tongue)bob.get_organ_slot(ORGAN_SLOT_TONGUE));
        float liked = tongue.liked_foodtypes, disliked = tongue.disliked_foodtypes;
        Add(r, bob, typeof(datum_quirk_deviant_tastes));
        Assert.Equal(disliked, tongue.liked_foodtypes);
        Assert.Equal(liked, tongue.disliked_foodtypes);
        r.In(() => bob.remove_quirk(typeof(datum_quirk_deviant_tastes)));
        r.Step();
        Assert.Equal(liked, tongue.liked_foodtypes);

        Add(r, bob, typeof(datum_quirk_pineapple_hater));
        Assert.True(Dm.truthy(Dm.bitand(tongue.disliked_foodtypes, PINEAPPLE)));
        Add(r, bob, typeof(datum_quirk_gamer));
        Assert.Equal((float)JUNKFOOD, tongue.liked_foodtypes);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_language_quirks_block_common_and_teach_a_second_language()
    {
        var (r, bob) = Room(18360);
        Add(r, bob, typeof(datum_quirk_foreigner));
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.can_speak_language(typeof(datum_language_common))));
            Assert.True(Dm.truthy(bob.has_language(typeof(datum_language_uncommon))));
            bob.remove_quirk(typeof(datum_quirk_foreigner));
        });
        r.Step();
        r.In(() => Assert.True(Dm.truthy(bob.can_speak_language(typeof(datum_language_common)))));

        // the preference names the language; understood only at half strength when it is not spoken
        r.In(() =>
        {
            bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_language)], "Galactic Uncommon");
            bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_toggle_language_speakable)], FALSE);
            bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_language_skill)], "50%");
        });
        Add(r, bob, typeof(datum_quirk_bilingual));
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.has_language(typeof(datum_language_uncommon), UNDERSTOOD_LANGUAGE)));
            var understanding = (DmList)bob.get_language_holder().mutual_understanding[typeof(datum_language_uncommon)];
            Assert.Equal(50f, Dm.num(understanding[LANGUAGE_QUIRK]));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_look_quirks_shave_the_head_colour_one_eye_and_grey_the_view()
    {
        var (r, bob) = Room(18361);
        var feed = Listen(r);
        r.In(() => bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_color_heterochromatic)], "#00ff00"));
        Add(r, bob, typeof(datum_quirk_heterochromatic));
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.eye_color_heterochromatic));
            Assert.Equal("#00ff00", bob.eye_color_right);
            Assert.Equal("#00ff00", ((obj_item_organ_eyes)bob.get_organ_slot(ORGAN_SLOT_EYES)).eye_color_right);
        });

        Add(r, bob, typeof(datum_quirk_monochromatic));
        r.In(() => Assert.Contains(Dm.each<object>(bob.client_colours), c => c is datum_client_colour_monochrome));

        r.In(() => bob.set_hairstyle("Bob Hair", update: TRUE));
        Add(r, bob, typeof(datum_quirk_item_quirk_bald));
        r.In(() =>
        {
            Assert.Equal("Bald", bob.hairstyle);
            var wig = Dm.locate<obj_item_clothing_head_wig_natural>((DmList)bob.get_all_contents());
            Assert.NotNull(wig);
            Assert.Equal("Bob Hair", wig.hairstyle);
        });
        r.In(() => bob.remove_quirk(typeof(datum_quirk_item_quirk_bald)));
        r.Step();
        r.In(() => Assert.Equal("Bob Hair", bob.hairstyle));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_gamer_cheers_a_win_and_falls_into_withdrawal_without_games()
    {
        var (r, bob) = Room(18362);
        Add(r, bob, typeof(datum_quirk_gamer));
        r.In(() => bob.SEND_SIGNAL(COMSIG_MOB_WON_VIDEOGAME, Dm.list(bob)));
        r.Step();
        r.In(() => Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("gamer_won"))));
        r.Step(15 * 60 * Second + Second);
        r.In(() => Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("gamer_withdrawal"))));
        r.In(() => bob.SEND_SIGNAL(COMSIG_MOB_PLAYED_VIDEOGAME, Dm.list(bob)));
        r.Step();
        r.In(() => Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("gamer_withdrawal"))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_transhumanist_gets_a_robotic_part_and_loses_it_with_the_quirk()
    {
        var (r, bob) = Room(18363);
        r.In(() => bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_trans_prosthetic)], "Left Arm"));
        Add(r, bob, typeof(datum_quirk_transhumanist));
        r.In(() =>
        {
            Assert.IsType<obj_item_bodypart_arm_left_robot>(bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("transhumanist_bodypart")));
            bob.remove_quirk(typeof(datum_quirk_transhumanist));
        });
        r.Step();
        r.In(() =>
        {
            Assert.IsNotType<obj_item_bodypart_arm_left_robot>(bob.get_bodypart(BODY_ZONE_L_ARM));
            Assert.False(Dm.truthy(bob.mob_mood.has_mood_of_category("transhumanist_bodypart")));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_body_quirks_change_the_height_the_speed_and_the_heart()
    {
        var (r, bob) = Room(18364);
        Add(r, bob, typeof(datum_quirk_settler));
        r.In(() =>
        {
            Assert.Equal((float)HUMAN_HEIGHT_SHORTEST, Dm.num(bob.mob_height));
            Assert.True(HAS_TRAIT_FROM(bob, TRAIT_STUBBY_BODY, QUIRK_TRAIT));
            Assert.NotNull(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_settler)));
            bob.remove_quirk(typeof(datum_quirk_settler));
        });
        r.Step();
        r.In(() => Assert.Equal((float)HUMAN_HEIGHT_MEDIUM, Dm.num(bob.mob_height)));

        Add(r, bob, typeof(datum_quirk_friendly));
        r.In(() =>
        {
            var heart = (obj_item_organ_heart)bob.get_organ_slot(ORGAN_SLOT_HEART);
            var heart_reagents = (datum_reagents)heart.reagents;
            Assert.Equal(20f, heart_reagents.maximum_volume);
            Assert.True(Dm.truthy(heart_reagents.has_reagent(typeof(datum_reagent_love))));
            Assert.EndsWith(". It radiates loving warmth", heart.beat_noise);
        });

        Add(r, bob, typeof(datum_quirk_pyromania));
        r.In(() => Assert.Equal(0.67f, Dm.num(GET_PHYSIOLOGY(bob, PHYS_COEFF_HEAT)), 3));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_spacer_grows_taller_and_feels_well_in_space()
    {
        var (r, bob) = Room(18365);
        Add(r, bob, typeof(datum_quirk_spacer_born));
        r.In(() =>
        {
            // no preference read: a random height of the two
            Assert.Contains(Dm.num(bob.mob_height), new[] { (float)HUMAN_HEIGHT_TALLEST, (float)HUMAN_HEIGHT_TALLER });
            Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_spacer_gravity_wellness))));
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("spacer")));
            Assert.Equal(0.66f, Dm.num(GET_PHYSIOLOGY(bob, PHYS_COEFF_COLD)), 3);
            bob.remove_quirk(typeof(datum_quirk_spacer_born));
        });
        r.Step();
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_spacer))));
            Assert.Equal((float)HUMAN_HEIGHT_MEDIUM, Dm.num(bob.mob_height));
            Assert.Equal(1f, Dm.num(GET_PHYSIOLOGY(bob, PHYS_COEFF_COLD)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_drunk_heal_and_the_empath_read_people()
    {
        var (r, bob) = Room(18366);
        Add(r, bob, typeof(datum_quirk_drunkhealing));
        r.In(() =>
        {
            Waiting.Detach(bob.adjust_brute_loss(30));
            Waiting.Detach(bob.set_drunk_effect(50));
        });
        r.Step();
        float before = r.In(() => Dm.num(bob.get_brute_loss()));
        r.Step(5 * Second);
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) < before);

        Add(r, bob, typeof(datum_quirk_empath));
        r.In(() => Assert.NotNull(bob.GetComponent(typeof(datum_component_empathy))));
        var other = r.Dummy(4, 4);
        r.In(() => Waiting.Detach(other.adjust_oxy_loss(20)));
        r.Step();
        DmList text = r.In(() => (DmList)Waiting.NoSleep(other.examine(bob)));
        Assert.Contains(Dm.each<object>(text).Select(Dm.str), s => s.Contains("winded"));
        r.In(() => bob.remove_quirk(typeof(datum_quirk_empath)));
        r.Step();
        r.In(() => Assert.Null(bob.GetComponent(typeof(datum_component_empathy))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_item_quirks_give_their_items()
    {
        var (r, bob) = Room(18367);
        Add(r, bob, typeof(datum_quirk_item_quirk_signer));
        Add(r, bob, typeof(datum_quirk_item_quirk_clown_enjoyer));
        Add(r, bob, typeof(datum_quirk_item_quirk_tagger));
        Add(r, bob, typeof(datum_quirk_chip_connector));
        r.In(() =>
        {
            DmList all = (DmList)bob.get_all_contents();
            Assert.NotNull(bob.GetComponent(typeof(datum_component_sign_language)));
            Assert.NotNull(Dm.locate<obj_item_clothing_gloves_radio>(all));
            Assert.NotNull(Dm.locate<obj_item_clothing_accessory_clown_enjoyer_pin>(all));
            Assert.NotNull(Dm.locate<obj_item_toy_crayon_spraycan>(all));
            Assert.NotNull(bob.get_organ_by_type(typeof(obj_item_organ_cyberimp_brain_connector)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_poster_boy_gets_his_department_posters_and_a_hung_poster_cheers_the_crew()
    {
        var (r, bob) = Room(18368);
        r.In(() => bob.mind.set_assigned_role((datum_job)SSjob.get_job_type(typeof(datum_job_station_engineer))));
        Add(r, bob, typeof(datum_quirk_item_quirk_poster_boy));
        obj_item_storage_box_posterbox box = r.In(() => Dm.locate<obj_item_storage_box_posterbox>((DmList)bob.get_all_contents()));
        Assert.NotNull(box);
        r.In(() =>
        {
            var posters = Dm.each<obj_item_poster_quirk>(box.contents).ToList();
            Assert.Equal(3, posters.Count);
            Assert.Single(posters, p => p is obj_item_poster_quirk_crew_random);
            Assert.Equal(2, posters.Count(p => Dm.eq(p.quirk_poster_department, ACCOUNT_ENG)));
        });

        // a civilian gets three crew posters instead
        var civ = r.Dummy(6, 6);
        r.In(() =>
        {
            Waiting.NoSleep(civ.mind_initialize());
            civ.mind.set_assigned_role((datum_job)SSjob.get_job_type(typeof(datum_job_assistant)));
            var civ_box = Dm.@new<obj_item_storage_box_posterbox>(civ.loc);
            civ_box.add_quirk_posters(civ.mind);
            Assert.Equal(3, Dm.each<obj_item_poster_quirk_crew_random>(civ_box.contents).Count());
        });

        // hung on a wall, the crew poster cheers whoever examines it
        r.In(() =>
        {
            var hung = Dm.@new<obj_structure_sign_poster_quirk_crew_hang>(locate(3, 6, 1));
            Waiting.Detach(hung.on_placed_poster(bob));
        });
        r.Step();
        r.In(() =>
        {
            var hung = Dm.locate<obj_structure_sign_poster_quirk>(locate(3, 6, 1));
            hung._SendSignal(COMSIG_ATOM_EXAMINE, Dm.list(hung, bob, Dm.list()));
            Assert.True(Dm.truthy(bob.mob_mood.has_mood_of_category("poster_mood")));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_quirk_preference_shows_only_with_its_quirk()
    {
        var (r, bob) = Room(18369);
        r.In(() =>
        {
            datum_preferences prefs = bob.client.prefs;
            var language = (datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_language)];
            var height = (datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_spacer_height)];
            var chip = (datum_preference_choiced)GLOB.preference_entries[typeof(datum_preference_choiced_chipped)];
            prefs.all_quirks = Dm.list();
            Assert.False(Dm.truthy(language.is_accessible(prefs)));
            Assert.False(Dm.truthy(height.is_accessible(prefs)));
            prefs.all_quirks = Dm.list("Bilingual", "Spacer");
            Assert.True(Dm.truthy(language.is_accessible(prefs)));
            Assert.True(Dm.truthy(height.is_accessible(prefs)));
            Assert.Equal("Extra Tall", height.create_default_value());
            Assert.Equal(13f, chip.init_possible_values().len); // Random and the twelve chips
            var langs = ((datum_preference_choiced)language).init_possible_values();
            Assert.Equal("Random", langs[1]);
            Assert.Equal("Galactic Uncommon", langs[2]);
        });

        // the phobia quirk gives the chosen fear as a trauma nothing cures
        r.In(() => bob.client.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_choiced_phobia)], "spiders"));
        Add(r, bob, typeof(datum_quirk_phobia));
        r.In(() =>
        {
            var trauma = Dm.locate<datum_brain_trauma_mild_phobia>(((obj_item_organ_brain)bob.get_organ_slot(ORGAN_SLOT_BRAIN)).traumas);
            Assert.NotNull(trauma);
            Assert.Equal("spiders", trauma.phobia_type);
            bob.remove_quirk(typeof(datum_quirk_phobia));
        });
        r.Step();
        r.In(() => Assert.Null(Dm.locate<datum_brain_trauma_mild_phobia>(((obj_item_organ_brain)bob.get_organ_slot(ORGAN_SLOT_BRAIN)).traumas)));
        r.AssertNoRuntimes();
    }
}
