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
/// The quirk system: the /datum/quirk base (_quirk.dm: add, remove, transfer, the holder's deletion), SSquirks (its lists, the
/// assignment from the preferences, the reroll, the balance filter), the hardcore random setup (preferences_setup.dm:28-82) and
/// the health analyzer's quirk lines (health_analyzer.dm:215).
/// </summary>
public class QuirkSystemTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static object Add(AudioRoom r, mob_living who, Type quirk, bool announce = true)
    {
        object result = null;
        r.In(() => Waiting.Detach(Run()));
        async DmTask Run() => result = await who.add_quirk(quirk, announce: announce ? TRUE : FALSE);
        r.Step();
        return result;
    }

    [Fact]
    public void The_subsystem_lists_the_ported_quirks_sorted_with_their_points_and_leaves_the_others_out()
    {
        var (r, _) = Room(18350);
        r.In(() =>
        {
            DmList quirks = SSquirks.get_quirks();
            Assert.Same(typeof(datum_quirk_clumsy), quirks["Clumsy"]);
            Assert.Equal(-8f, Dm.num(SSquirks.quirk_points["Clumsy"]));
            Assert.Equal(8f, Dm.num(SSquirks.quirk_points["Self-Aware"]));
            Assert.IsType<datum_quirk_mute>(SSquirks.quirk_prototypes[typeof(datum_quirk_mute)]);
            Assert.Equal(4f, Dm.num(SSquirks.hardcore_quirks[typeof(datum_quirk_mute)]));
            Assert.False(Dm.@in(typeof(datum_quirk_clumsy), SSquirks.hardcore_quirks)); // no hardcore value
            // a quirk whose own procs are not ported (still inert) is not offered
            Assert.True(Dm.@in("Erratic", quirks));
            Assert.False(Dm.@in(typeof(datum_quirk_item_quirk), SSquirks.quirk_prototypes)); // abstract

            // positive first, then negative, then neutral (cmp_quirk_asc)
            int Index(string name) => Dm.each<object>(quirks).Select(Dm.str).ToList().IndexOf(name);
            Assert.True(Index("Self-Aware") < Index("Clumsy"));
            Assert.True(Index("Clumsy") < Index("Vegetarian"));

            Assert.Equal(23f, GLOB.quirk_string_blacklist.len);
            Assert.Equal(new[] { "Alcohol Tolerance", "Light Drinker" }, Names((DmList)GLOB.quirk_string_blacklist[8]));
        });
        r.AssertNoRuntimes();
    }

    private static string[] Names(DmList list) => Dm.each<object>(list).Select(Dm.str).ToArray();

    [Fact]
    public void A_quirk_gives_its_trait_and_text_and_takes_them_back_when_removed()
    {
        var (r, bob) = Room(18351);
        var feed = Listen(r);
        Assert.Equal(TRUE, Dm.num(Add(r, bob, typeof(datum_quirk_clumsy))));
        r.In(() =>
        {
            Assert.True(HAS_TRAIT_FROM(bob, TRAIT_CLUMSY, QUIRK_TRAIT));
            Assert.True(Dm.truthy(bob.has_quirk(typeof(datum_quirk_clumsy))));
            var quirk = Assert.IsType<datum_quirk_clumsy>(bob.get_quirk(typeof(datum_quirk_clumsy)));
            Assert.Same(bob, quirk.quirk_holder);
            Assert.Equal("Clumsy", bob.get_quirk_string());
        });
        Assert.True(feed.Any("You feel your IQ sink"));
        // a second copy is refused
        Assert.Equal(FALSE, Dm.num(Add(r, bob, typeof(datum_quirk_clumsy))));
        // a quirk type that is not offered (the abstract item quirk, which has no name) is refused
        Assert.Equal(FALSE, Dm.num(Add(r, bob, typeof(datum_quirk_item_quirk))));

        r.In(() =>
        {
            var quirk = (datum_quirk)bob.get_quirk(typeof(datum_quirk_clumsy));
            Assert.Equal(TRUE, Dm.num(bob.remove_quirk(typeof(datum_quirk_clumsy))));
            Assert.True(QDELETED(quirk));
            Assert.Null(quirk.quirk_holder);
            Assert.False(HAS_TRAIT(bob, TRAIT_CLUMSY));
            Assert.Null(bob.quirks);
            Assert.Equal(FALSE, Dm.num(bob.remove_quirk(typeof(datum_quirk_clumsy))));
            Assert.Equal("None", bob.get_quirk_string());
            Assert.Equal("No issues have been declared.", bob.get_quirk_string(TRUE));
        });
        Assert.True(feed.Any("IQ went up"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_quirk_moves_with_a_transfer_and_dies_with_its_holder()
    {
        var (r, bob) = Room(18352);
        var other = r.Dummy(5, 4);
        Add(r, bob, typeof(datum_quirk_mute));
        datum_quirk mute = r.In(() => (datum_quirk)bob.get_quirk(typeof(datum_quirk_mute)));
        r.In(() => Waiting.Detach(bob.transfer_quirk_datums(other)));
        r.Step();
        r.In(() =>
        {
            Assert.Same(other, mute.quirk_holder);
            Assert.False(QDELETED(mute));
            Assert.False(HAS_TRAIT(bob, TRAIT_MUTE));
            Assert.True(HAS_TRAIT_FROM(other, TRAIT_MUTE, QUIRK_TRAIT));
            Assert.Null(bob.quirks);
            Assert.True(Dm.@in(mute, other.quirks));
            qdel(other);
        });
        r.Step();
        r.In(() => Assert.True(QDELETED(mute)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_preferences_quirks_are_assigned_and_an_unknown_name_is_dropped()
    {
        var (r, bob) = Room(18353);
        r.In(() =>
        {
            bob.client.prefs.all_quirks = Dm.list("Mute", "Self-Aware", "No Such Quirk");
            Waiting.Detach(SSquirks.AssignQuirks(bob, bob.client));
        });
        r.Step();
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_MUTE));
            Assert.True(HAS_TRAIT(bob, TRAIT_SELF_AWARE));
            Assert.Equal(2f, length(bob.quirks));
            Assert.Equal(new[] { "Mute", "Self-Aware" }, Names(bob.client.prefs.all_quirks));
            Assert.Equal(-4f + 8f, -bob.client.prefs.GetQuirkBalance() + Dm.num(SSquirks.default_quirk_points));
            Assert.Equal(1f, bob.client.prefs.GetPositiveQuirkCount());
        });
        Assert.Single(r.Room.Runtimes); // the stack_trace of the unknown name
    }

    [Fact]
    public void The_balance_filter_drops_positive_quirks_the_points_cannot_pay_for()
    {
        var (r, _) = Room(18354);
        r.In(() =>
        {
            Assert.True(Dm.truthy(SSquirks.points_enabled));
            Assert.Equal(2f, Dm.num(SSquirks.default_quirk_points));
            // two free points: Self-Aware (8) over Mute (-4) leaves the balance at +2, so the positive quirk goes
            DmList asked = Dm.list("Self-Aware", "Mute");
            Assert.Equal(new[] { "Mute" }, Names(SSquirks.filter_invalid_quirks(asked)));
            // Mute and Clumsy (-12) pay for Self-Aware (8): nothing changes and the same list comes back
            DmList paid = Dm.list("Self-Aware", "Mute", "Clumsy");
            Assert.Same(paid, SSquirks.filter_invalid_quirks(paid));
            // unknown names are dropped
            Assert.Equal(new[] { "Mute" }, Names(SSquirks.filter_invalid_quirks(Dm.list("Mute", "Nope"))));
            // with the points off, any balance passes
            SSquirks.points_enabled = FALSE;
            Assert.Same(asked, SSquirks.filter_invalid_quirks(asked));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_reroll_gives_at_least_three_quirks_and_keeps_the_ones_it_draws_again()
    {
        var (r, bob) = Room(18355);
        Add(r, bob, typeof(datum_quirk_mute));
        // the bilingual quirk picks one: the room's config gives no roundstart species languages (tg's quirk_validity sets it too)
        r.In(() => GLOB.uncommon_roundstart_languages = Dm.list(typeof(datum_language_uncommon)));
        r.In(() => r.World.Rng.Reseed(18355, 1));
        r.In(() => Waiting.Detach(SSquirks.randomise_quirks(bob)));
        r.Step();
        r.In(() =>
        {
            Assert.True(length(bob.quirks) >= 3, "rerolled " + length(bob.quirks));
            foreach (datum_quirk quirk in Dm.each<datum_quirk>(bob.quirks))
            {
                Assert.Same(bob, quirk.quirk_holder);
                Assert.True(Dm.@in(quirk.name, SSquirks.quirks));
            }
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_hardcore_random_draws_quirks_within_its_budget_and_scores_them()
    {
        var (r, bob) = Room(18356);
        float score = 0;
        r.In(() => r.World.Rng.Reseed(18356, 1));
        r.In(() => Waiting.Detach(bob.client.prefs.hardcore_random_setup(bob)));
        r.Step();
        r.In(() =>
        {
            DmList drawn = bob.client.prefs.all_quirks;
            Assert.True(length(drawn) > 0);
            foreach (object name in Dm.each(drawn))
            {
                var type = (Type)SSquirks.quirks[name];
                score += Dm.num(SSquirks.hardcore_quirks[type]);
            }
            Assert.True(score <= 35, "over the largest budget: " + score);
            Assert.Equal((float)Math.Pow(score, 1.2), bob.hardcore_survival_score, 3);
            var chest = (obj_item_bodypart)bob.get_bodypart(BODY_ZONE_CHEST);
            Assert.Contains(Dm.each<object>(chest.bodypart_overlays), o => o is datum_bodypart_overlay_simple_sixpack);
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_health_analyzer_lists_the_disabilities_by_their_weight()
    {
        var (r, bob) = Room(18357);
        var doctor = r.Dummy(4, 4);
        Add(r, bob, typeof(datum_quirk_mute)); // -4: minor
        Add(r, bob, typeof(datum_quirk_frail)); // -6: major
        Add(r, bob, typeof(datum_quirk_unstable)); // -10: major
        string basic = r.In(() => Dm.str(healthscan(doctor, bob, SCANNER_VERBOSE, SCANPOWER_BASIC, tochat: FALSE)));
        string advanced = r.In(() => Dm.str(healthscan(doctor, bob, SCANNER_VERBOSE, SCANPOWER_ADVANCED, tochat: FALSE)));
        Assert.Contains("Subject Major Disabilities: Frail, Unstable.", basic, StringComparison.Ordinal);
        Assert.DoesNotContain("Minor Disabilities", basic, StringComparison.Ordinal);
        Assert.Contains("Subject Minor Disabilities: Mute.", advanced, StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }
}
