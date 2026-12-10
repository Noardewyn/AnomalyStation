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
/// The personalities (datums/personality/): their reactions and moods, the moodlet in an area, the preference, the
/// subsystem's random pick, the sites that read a personality (the fear, the art, the operative) and the Erratic quirk.
/// </summary>
public class PersonalityTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 11, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static datum_personality Of(Type type) => (datum_personality)SSpersonalities.personalities_by_type[type];

    private static object Mood(mob_living who, string category) => who.mob_mood.mood_events[category];

    private static object[] Keys(object list) => Dm.each((DmList)list).ToArray();

    [Fact]
    public void Every_personality_adds_and_removes_clean()
    {
        var (r, bob) = Room(18490);
        r.In(() =>
        {
            foreach (Type type in Dm.each<Type>(SSpersonalities.personalities_by_type))
            {
                Waiting.NoSleep(bob.add_personality(type));
                Assert.True(Dm.truthy(HAS_PERSONALITY(bob, type)), type.Name);
            }
            Assert.Equal(40f, Dm.length(bob.personalities));
            bob.clear_personalities();
            Assert.False(Dm.truthy(LAZYLEN(bob.personalities)));
            Assert.Equal(1f, bob.mob_mood.mood_modifier, 3);
            Assert.Equal(1f, bob.mob_mood.negative_moodlet_length_modifier, 3);
            Assert.Equal(1f, bob.mob_mood.positive_moodlet_length_modifier, 3);
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_moodlet_in_area)));
        });
        r.Step(Second * 3);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_mood_power_and_length_personalities_change_the_mood_modifiers()
    {
        var (r, bob) = Room(18491);
        r.In(() =>
        {
            var mood = bob.mob_mood;
            (Type type, Func<float> read, float delta)[] cases =
            {
                (typeof(datum_personality_apathetic), () => mood.mood_modifier, -0.2f),
                (typeof(datum_personality_sensitive), () => mood.mood_modifier, 0.2f),
                (typeof(datum_personality_resilient), () => mood.negative_moodlet_length_modifier, -0.2f),
                (typeof(datum_personality_brooding), () => mood.negative_moodlet_length_modifier, 0.2f),
                (typeof(datum_personality_hopeful), () => mood.positive_moodlet_length_modifier, 0.2f),
                (typeof(datum_personality_pessimistic), () => mood.positive_moodlet_length_modifier, -0.2f),
            };
            foreach (var (type, read, delta) in cases)
            {
                float before = read();
                Waiting.NoSleep(bob.add_personality(type));
                Assert.Equal(before + delta, read(), 3);
                bob.remove_personality(type);
                Assert.Equal(before, read(), 3);
            }
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_paranoid_counts_the_people_around_and_the_loyalist_sees_the_company_signs()
    {
        var (r, bob) = Room(18492);
        r.In(() =>
        {
            var paranoid = (datum_personality_paranoid)Of(typeof(datum_personality_paranoid));
            Waiting.NoSleep(bob.add_personality(paranoid.type));
            paranoid.on_tick(bob, 2);
            Assert.IsType<datum_mood_event_paranoid_alone>(Mood(bob, "paranoia_personality"));
        });
        r.Dummy(5, 4);
        r.In(() =>
        {
            var paranoid = (datum_personality_paranoid)Of(typeof(datum_personality_paranoid));
            paranoid.on_tick(bob, 2);
            Assert.IsType<datum_mood_event_paranoid_one_on_one>(Mood(bob, "paranoia_personality"));
            bob.remove_personality(paranoid.type);
            Assert.Null(Mood(bob, "paranoia_personality"));

            var loyalist = (datum_personality_nt)Of(typeof(datum_personality_nt_loyalist));
            Waiting.NoSleep(bob.add_personality(loyalist.type));
            loyalist.on_tick(bob, 2);
            Assert.Null(Mood(bob, "nt_personality"));
            Dm.@new<obj_structure_sign_nanotrasen>(locate(6, 6, 1));
            loyalist.on_tick(bob, 2);
            Assert.IsType<datum_mood_event_nt_loyalist>(Mood(bob, "nt_personality"));
            bob.remove_personality(loyalist.type);
            Assert.Null(Mood(bob, "nt_personality"));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_aloof_dislikes_a_helping_hand()
    {
        var (r, bob) = Room(18493);
        var helper = r.Dummy(4, 4);
        r.In(() =>
        {
            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_aloof)));
            Assert.True(HAS_TRAIT(bob, TRAIT_BADTOUCH));
            // at neutral sanity or below the touch is very bad
            bob._SendSignal(COMSIG_CARBON_HELP_ACT, Dm.list(bob, helper));
            Assert.IsType<datum_mood_event_very_bad_touch>(Mood(bob, "bad_touch"));
            bob.mob_mood.sanity = SANITY_GREAT;
            bob._SendSignal(COMSIG_LIVING_GET_PULLED, Dm.list(bob, helper));
            Assert.IsType<datum_mood_event_bad_touch>(Mood(bob, "bad_touch"));
            Assert.NotNull(Dm.locate<obj_effect_temp_visual_annoyed>(((atom)bob.loc).contents));
            bob.remove_personality(typeof(datum_personality_aloof));
            Assert.False(HAS_TRAIT(bob, TRAIT_BADTOUCH));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_analytical_enjoys_their_departments_area_and_the_lazy_the_bar()
    {
        var (r, bob) = Room(18494);
        r.In(() =>
        {
            bob.mind.set_assigned_role(SSjob.get_job_type(typeof(datum_job_station_engineer)) as datum_job);
            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_department_analytical)));
            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_slacking_lazy)));
            var engineering = Dm.@new<area_station_engineering_main>();
            var bar = Dm.@new<area_station_service_bar>();
            var t1 = (turf)locate(6, 4, 1);
            var t2 = (turf)locate(8, 4, 1);
            t1.change_area((area)t1.loc, engineering);
            t2.change_area((area)t2.loc, bar);
            Waiting.NoSleep(bob.forceMove(t1));
            Assert.IsType<datum_mood_event_enjoying_department_area>(Mood(bob, "moodlet_in_area_/datum/mood_event/enjoying_department_area"));
            Waiting.NoSleep(bob.forceMove(t2));
            Assert.Null(Mood(bob, "moodlet_in_area_/datum/mood_event/enjoying_department_area"));
            Assert.IsType<datum_mood_event_slacking_off_lazy>(Mood(bob, "moodlet_in_area_/datum/mood_event/slacking_off_lazy"));
            bob.clear_personalities();
            Assert.Null(Mood(bob, "moodlet_in_area_/datum/mood_event/slacking_off_lazy"));
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_moodlet_in_area)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_fear_and_the_framing_read_the_personalities_and_the_operative_is_callous()
    {
        var (r, bob) = Room(18495);
        r.In(() => Waiting.Detach(bob.add_quirk(typeof(datum_quirk_nyctophobia))));
        r.Step();
        r.In(() =>
        {
            var fear = (datum_component_fearful)bob.GetComponent(typeof(datum_component_fearful));
            Assert.Equal(1f, Dm.num(fear.get_fear_multiplier()), 3);
            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_brave)));
            Assert.Equal(0.75f, Dm.num(fear.get_fear_multiplier()), 3);
            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_cowardly)));
            Assert.Equal(0.75f * 1.25f, Dm.num(fear.get_fear_multiplier()), 3);

            Waiting.NoSleep(bob.add_personality(typeof(datum_personality_creative)));
            var canvas = Dm.@new<obj_item_canvas_twentyfour_twentyfour>(bob.loc);
            canvas.finalized = TRUE;
            var frame = Dm.@new<obj_structure_sign_painting_library>(locate(4, 5, 1));
            Waiting.NoSleep(bob.put_in_hands(canvas));
            Assert.Equal(TRUE, Waiting.NoSleep(frame.frame_canvas(bob, canvas)));
            Assert.IsType<datum_mood_event_creative_framing>(Mood(bob, "creative_framing"));
        });
        var op = r.Join(6, 6, "Operative");
        r.In(() =>
        {
            Dm.@new<obj_machinery_nuclearbomb_syndicate>(locate(8, 4, 1));
            var ruleset = Dm.@new<datum_dynamic_ruleset_roundstart_nukies>(SSdynamic.get_config());
            ruleset.selected_minds.Add(op.mind);
            DmList args = Waiting.NoSleep(ruleset.create_execute_args()) as DmList;
            Waiting.NoSleep(ruleset.assign_role(op.mind, Dm.each(args).ToArray()));
            Assert.NotNull(op.mind.has_antag_datum(typeof(datum_antagonist_nukeop)));
            Assert.True(Dm.truthy(HAS_PERSONALITY(op, typeof(datum_personality_callous))));
        });
    }

    [Fact]
    public void The_preference_keeps_known_keys_up_to_the_cap_and_applies_them()
    {
        var (r, bob) = Room(18496);
        r.In(() =>
        {
            var pref = (datum_preference)GLOB.preference_entries[typeof(datum_preference_personality)];
            Assert.Null(pref.deserialize(Dm.list(), bob.client.prefs));
            var kept = (DmList)pref.deserialize(Dm.list("callous", "nonsense", "brave", "lazy", "gourmand", "spiritual", "erudite", "athletic"), bob.client.prefs);
            Assert.Equal(new object[] { "callous", "brave", "lazy", "gourmand", "spiritual" }, Keys(kept));

            var random = (DmList)pref.create_random_value(bob.client.prefs);
            Assert.InRange(Dm.length(random), 1f, 5f);
            foreach (object key in Dm.each(random))
                Assert.IsAssignableFrom<datum_personality>(SSpersonalities.personalities_by_key[key]);

            Waiting.NoSleep(config.Set(typeof(datum_config_entry_flag_roundstart_traits), TRUE));
            pref.apply_to_human(bob, Dm.list("spiritual", "snob"), bob.client.prefs);
            Assert.True(HAS_TRAIT(bob, TRAIT_SPIRITUAL));
            Assert.True(HAS_TRAIT(bob, TRAIT_SNOB));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_incompatibility_check_keeps_tgs_inverted_test()
    {
        var (r, _) = Room(18497);
        r.In(() =>
        {
            // Introvert and extrovert share a group: refused only while nothing is picked yet (tg's inverted check).
            Assert.False(SSpersonalities.is_incompatible(Dm.list(typeof(datum_personality_introvert)), typeof(datum_personality_extrovert)));
            Assert.False(SSpersonalities.is_incompatible(null, typeof(datum_personality_extrovert)));
            var picked = SSpersonalities.select_random_personalities(3, 3);
            Assert.Equal(3f, Dm.length(picked));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_erratic_swings_to_a_random_personality_and_back()
    {
        var (r, bob) = Room(18498);
        r.In(() => Waiting.NoSleep(bob.add_personality(typeof(datum_personality_callous))));
        var feed = Listen(r);
        r.In(() => Waiting.Detach(bob.add_quirk(typeof(datum_quirk_erratic))));
        r.Step();
        r.In(() =>
        {
            var erratic = (datum_quirk_erratic)bob.get_quirk(typeof(datum_quirk_erratic));
            Assert.Equal(new object[] { typeof(datum_personality_callous) }, Keys(erratic.base_personalities));
            Assert.True(erratic.randomize_cooldown >= world.time + 5 * MINUTES - 1);

            erratic.randomize_cooldown = world.time;
            r.World.Rng.Reseed(18498, 1);
            erratic.process(2);
            Assert.Equal(1f, erratic.random_index);
            Assert.True(erratic.randomize_cooldown >= world.time + 6 * MINUTES);

            erratic.randomize_cooldown = world.time;
            erratic.process(2);
            Assert.Equal(0f, erratic.random_index);
            Assert.Equal(new object[] { typeof(datum_personality_callous) }, Keys(bob.personalities));

            erratic.randomize_cooldown = world.time;
            erratic.process(2);
            Assert.True(Dm.truthy(bob.remove_quirk(typeof(datum_quirk_erratic))));
            Assert.Equal(new object[] { typeof(datum_personality_callous) }, Keys(bob.personalities));
        });
        Assert.True(feed.Any("You feel... different."));
        Assert.True(feed.Any("You feel... normal."));
        Assert.True(feed.Any("Your personality is now: Callous."));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_page_picks_and_clears_personalities_up_to_the_cap()
    {
        var (r, bob) = Room(18499);
        r.In(() =>
        {
            var prefs = bob.client.prefs;
            DmList Pick(string path) => Dm.list(Dm.kv("personality_type", path));
            prefs.personality_clear_personalities(null, bob); // a joined test character's preferences are randomized
            foreach (string path in new[] { "callous", "brave", "slacking/lazy", "gourmand", "spiritual", "erudite" })
                Assert.Equal(TRUE, prefs.personality_handle_personality(Pick("/datum/personality/" + path), bob));
            Assert.Equal(new object[] { "callous", "brave", "lazy", "gourmand", "spiritual" },
                Keys(prefs.read_preference(typeof(datum_preference_personality))));
            prefs.personality_handle_personality(Pick("/datum/personality/brave"), bob);
            Assert.Equal(new object[] { "callous", "lazy", "gourmand", "spiritual" },
                Keys(prefs.read_preference(typeof(datum_preference_personality))));
            Assert.Equal(FALSE, prefs.personality_handle_personality(Pick("/datum/quirk/erratic"), bob));

            var selected = (DmList)prefs.personality_get_ui_data(bob)["selected_personalities"];
            Assert.Equal(typeof(datum_personality_callous), selected[1]);
            Assert.Equal(5f, Dm.num(prefs.personality_get_ui_static_data(bob)["max_personalities"]));
            var constant = prefs.personality_get_constant_data();
            Assert.Equal(40f, Dm.length(constant["personalities"]));
            Assert.NotNull(((DmList)constant["personality_incompatibilities"])["reaction_to_death"]);

            prefs.personality_clear_personalities(null, bob);
            Assert.Null(prefs.read_preference(typeof(datum_preference_personality)));
        });
        r.AssertNoRuntimes();
    }
}
