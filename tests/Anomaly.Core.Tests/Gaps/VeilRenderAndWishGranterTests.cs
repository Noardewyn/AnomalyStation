using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The veil renders and the wish granter in a booted toy room: a render's one blow opens a rend that pours out its creatures
/// only while no mob stands on it and closes when it has poured them all or a null rod seals it; the veil render's rend opens a
/// tear in reality, a stage-four singularity that eats what comes within three tiles, and a telekinetic touch on it breaks the
/// mind and kills ten seconds later. The wish granter stirs at the first touch, grants the second (the avatar's hijack objective
/// and four mutations), spurns antagonists and lies silent once spent; its gift revives the dead.
/// </summary>
public class VeilRenderAndWishGranterTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(6, 4, "Bob");
        r.In(() => Waiting.NoSleep(bob.fully_replace_character_name(bob.real_name, "Bob")));
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T item = r.In(() =>
        {
            if (who.get_active_held_item() is obj_item held)
                Waiting.NoSleep(who.dropItemToGround(held));
            var made = Dm.@new<T>(who.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(made))));
            return made;
        });
        r.Step(2);
        return item;
    }

    private static string Chat(Feed feed) => string.Join(" | ", feed.Chat.Select(c => c.Html));

    [Fact]
    public void TheVealRendersBlowOpensARendOfTwentyCowsOnlyOnce()
    {
        var (r, feed, bob) = Room(18160);
        var blade = Hold<obj_item_veilrender_vealrender>(r, bob);
        r.In(() => Waiting.NoSleep(blade.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("hums with power as Bob deals a blow to hunger itself!"), Chat(feed));
        var rend = r.In(() => Assert.Single(Dm.each<obj_effect_rend>(world)));
        r.In(() =>
        {
            Assert.Same(get_turf(bob), rend.loc);
            Assert.Equal(typeof(mob_living_basic_cow), rend.spawn_path);
            Assert.Equal(20, rend.spawn_amt_left);
            Assert.Equal("Reverberates with the sound of ten thousand moos.", rend.desc);
            Assert.Equal(0, blade.charges);
        });

        // the blade is spent
        r.In(() => Waiting.NoSleep(blade.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("The unearthly energies that powered the blade are now dormant."), Chat(feed));
        Assert.Equal(1, r.In(() => Dm.each<obj_effect_rend>(world).Count()));

        // nothing comes out while Bob stands in the rend
        r.Step(3 * Second);
        Assert.Equal(0, r.In(() => Dm.each<mob_living_basic_cow>(world).Count()));

        r.In(() =>
        {
            Waiting.NoSleep(bob.forceMove(locate(2, 2, 1)));
            rend.process();
            var cow = Assert.Single(Dm.each<mob_living_basic_cow>(world));
            Assert.Same(rend.loc, cow.loc);
            Assert.Equal(19, rend.spawn_amt_left);
            // the cow it poured out blocks the next one until it walks off
            rend.process();
            Assert.Single(Dm.each<mob_living_basic_cow>(world));
            Waiting.NoSleep(cow.forceMove(locate(10, 2, 1)));
            rend.spawn_amt_left = 1;
            Assert.Equal(PROCESS_KILL, rend.process());
            Assert.Equal(2, Dm.each<mob_living_basic_cow>(world).Count());
            Assert.True(QDELETED(rend));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ANullRodSealsTheRendAndOtherToolsDoNot()
    {
        var (r, feed, bob) = Room(18161);
        var blade = Hold<obj_item_veilrender_honkrender>(r, bob);
        r.In(() => Waiting.NoSleep(blade.attack_self(bob)));
        var rend = r.In(() => Assert.Single(Dm.each<obj_effect_rend>(world)));
        r.In(() =>
        {
            Assert.Equal(typeof(mob_living_basic_clown), rend.spawn_path);
            Assert.Equal(10, rend.spawn_amt_left);
            var wrench = Dm.@new<obj_item_wrench>(bob.loc);
            Assert.Equal(NONE, Waiting.NoSleep(rend.item_interaction(bob, wrench)));
            Assert.False(QDELETED(rend));
            var rod = Dm.@new<obj_item_nullrod>(bob.loc);
            Assert.Equal(ITEM_INTERACT_SUCCESS, Waiting.NoSleep(rend.item_interaction(bob, rod)));
            Assert.True(QDELETED(rend));
        });
        r.Step(2);
        Assert.True(feed.Any("seals the tear in the fabric of reality with the null rod."), Chat(feed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheHonkHulkRenderPoursFiveClownHulks()
    {
        var (r, feed, bob) = Room(18162);
        var blade = Hold<obj_item_veilrender_honkrender_honkhulkrender>(r, bob);
        r.In(() => Waiting.NoSleep(blade.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("deals a blow to depression itself!"), Chat(feed));
        r.In(() =>
        {
            var rend = Assert.Single(Dm.each<obj_effect_rend>(world));
            Assert.Equal(typeof(mob_living_basic_clown_clownhulk), rend.spawn_path);
            Assert.Equal(5, rend.spawn_amt_left);
            Assert.Equal("Gently wafting with the sounds of mirthful grunting.", rend.desc);
            Waiting.NoSleep(bob.forceMove(locate(2, 2, 1)));
            rend.process();
            Assert.Single(Dm.each<mob_living_basic_clown_clownhulk>(world));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheVeilRendersRendOpensATearInRealityThatEatsWhatComesNear()
    {
        var (r, feed, bob) = Room(18163);
        var blade = Hold<obj_item_veilrender>(r, bob);
        r.In(() => Waiting.NoSleep(blade.attack_self(bob)));
        r.Step(2);
        Assert.True(feed.Any("deals a blow to reality itself!"), Chat(feed));
        obj_tear_in_reality tear = null;
        obj_item_wrench spanner = null;
        r.In(() =>
        {
            var rend = Assert.Single(Dm.each<obj_effect_rend>(world));
            Assert.Equal(typeof(obj_tear_in_reality), rend.spawn_path);
            Assert.Equal("You should run now.", rend.desc);
            Waiting.NoSleep(bob.forceMove(locate(1, 1, 1)));
            Assert.Equal(PROCESS_KILL, rend.process());
            Assert.True(QDELETED(rend));
            tear = Assert.Single(Dm.each<obj_tear_in_reality>(world));
            var singularity = Assert.IsType<datum_component_singularity>(tear.GetComponent(typeof(datum_component_singularity)));
            Assert.Equal(3, Dm.num(singularity.consume_range));
            Assert.Equal(STAGE_FOUR, Dm.num(singularity.singularity_size));
            Assert.False(Dm.truthy(singularity.roaming));
            spanner = Dm.@new<obj_item_wrench>(locate(7, 5, 1));
        });
        r.Step(3 * Second);
        Assert.True(r.In(() => QDELETED(spanner)), "the tear ate the wrench beside it");
        Assert.False(r.In(() => QDELETED(tear)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATelekineticTouchOnTheTearBreaksTheMindAndKillsTenSecondsLater()
    {
        var (r, feed, bob) = Room(18164);
        var tear = r.In(() =>
        {
            Waiting.NoSleep(bob.forceMove(locate(1, 1, 1)));
            var made = Dm.@new<obj_tear_in_reality>(locate(11, 7, 1));
            Assert.True(bob.mob_mood.sanity >= 15);
            return made;
        });
        object result = null;
        r.Command(() => Waiting.Detach(Run()));
        async DmTask Run() => result = await tear.attack_tk(bob);
        r.Step(Second);
        Assert.Equal(COMPONENT_CANCEL_ATTACK_CHAIN, result);
        Assert.True(feed.Any("OH GOD! NONE OF IT IS REAL!"), Chat(feed));
        r.In(() =>
        {
            Assert.True(bob.mob_mood.sanity < 5, "the sanity was zeroed (the mood regains a little each tick): " + bob.mob_mood.sanity);
            Assert.True(Dm.truthy(bob.has_trauma_type(typeof(datum_brain_trauma_severe))));
            Assert.NotEqual(DEAD, bob.stat);
        });
        r.Step(10 * Second);
        Assert.Equal(DEAD, r.In(() => bob.stat));

        // a broken mind (sanity under 15) gets nothing from a second touch
        var (r2, feed2, eve) = Room(18165);
        var tear2 = r2.In(() =>
        {
            Waiting.NoSleep(eve.forceMove(locate(1, 1, 1)));
            eve.mob_mood.sanity = 10;
            return Dm.@new<obj_tear_in_reality>(locate(11, 7, 1));
        });
        Assert.Equal(COMPONENT_CANCEL_ATTACK_CHAIN, r2.In(() => Waiting.NoSleep(tear2.attack_tk(eve))));
        r2.Step(2);
        Assert.False(feed2.Any("NONE OF IT IS REAL"));
        // only a carbon is touched
        Assert.Null(r2.In(() => Waiting.NoSleep(tear2.attack_tk(Dm.@new<mob_living_basic_cow>(locate(2, 2, 1))))));
        r.AssertNoRuntimes();
        r2.AssertNoRuntimes();
    }

    [Fact]
    public void TheWishGranterStirsThenGrantsItsAvatarAndLiesSilent()
    {
        var (r, feed, bob) = Room(18166);
        var granter = r.In(() => Dm.@new<obj_machinery_wish_granter>(locate(6, 5, 1)));
        r.In(() => Waiting.NoSleep(granter.attack_hand(bob)));
        r.Step(2);
        Assert.True(feed.Any("Your first touch makes the Wish Granter stir"), Chat(feed));
        Assert.Equal(1, r.In(() => granter.insisting));
        Assert.Null(r.In(() => bob.mind.has_antag_datum(typeof(datum_antagonist_wishgranter))));

        r.Command(() => Waiting.Detach(granter.attack_hand(bob)));
        r.Step(Second);
        Assert.True(feed.Any(". The Wish Granter answers."), Chat(feed));
        Assert.True(feed.Any("You are the avatar of the Wish Granter"), Chat(feed));
        Assert.True(feed.Any("You have a very bad feeling about this."), Chat(feed));
        Assert.True(feed.Any("you are free to murder as you please!"), Chat(feed));
        r.In(() =>
        {
            Assert.Equal(0, granter.charges);
            Assert.Equal(0, granter.insisting);
            var avatar = Assert.IsType<datum_antagonist_wishgranter>(bob.mind.has_antag_datum(typeof(datum_antagonist_wishgranter)));
            Assert.IsType<datum_objective_hijack>(Assert.Single(Dm.each<datum_objective>(avatar.objectives)));
            foreach (var mutation in new[] { typeof(datum_mutation_hulk), typeof(datum_mutation_xray), typeof(datum_mutation_adaptation_pressure), typeof(datum_mutation_telekinesis) })
                Assert.True(Dm.truthy(bob.dna.check_mutation(mutation)), mutation.Name);
        });

        r.In(() => Waiting.NoSleep(granter.attack_hand(bob)));
        r.Step(2);
        Assert.True(feed.Any("The Wish Granter lies silent."), Chat(feed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheWishGranterSpurnsAnAntagonist()
    {
        var (r, feed, bob) = Room(18167);
        r.Command(() => Waiting.Detach(bob.mind.add_antag_datum(typeof(datum_antagonist_survivalist))));
        r.Step(Second);
        var granter = r.In(() => Dm.@new<obj_machinery_wish_granter>(locate(6, 5, 1)));
        r.In(() => Waiting.NoSleep(granter.attack_hand(bob)));
        r.In(() => Waiting.NoSleep(granter.attack_hand(bob)));
        r.Step(2);
        Assert.Equal(2, feed.Chat.Count(c => c.Html != null && c.Html.Contains("Even to a heart as dark as yours", StringComparison.Ordinal)));
        r.In(() =>
        {
            Assert.Equal(1, granter.charges);
            Assert.Equal(0, granter.insisting);
            Assert.Null(bob.mind.has_antag_datum(typeof(datum_antagonist_wishgranter)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheWishGrantersGiftRaisesTheDeadAfterFiveSeconds()
    {
        var (r, feed, bob) = Room(18168);
        r.In(() =>
        {
            ADD_TRAIT(bob, TRAIT_NEVER_WOUNDED, "test");
            Waiting.NoSleep(bob.adjust_brute_loss(60));
        });
        r.Command(() => Waiting.Detach(bob.death()));
        r.Step(2);
        Assert.Equal(DEAD, r.In(() => bob.stat));
        r.Command(() => Waiting.Detach(bob.apply_status_effect(typeof(datum_status_effect_wish_granters_gift))));
        r.Step(2);
        Assert.True(feed.Any("Death is not your end!"), Chat(feed));
        r.Step(6 * Second);
        Assert.True(feed.Any("You have regenerated."), Chat(feed));
        r.In(() =>
        {
            Assert.NotEqual(DEAD, bob.stat);
            Assert.Equal(0, Dm.num(bob.get_brute_loss()), 0.5);
            Assert.Null(bob.has_status_effect(typeof(datum_status_effect_wish_granters_gift)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EveryNewTypeIsCreatedAndDestroyedCleanly()
    {
        var (r, _, _) = Room(18169);
        r.In(() =>
        {
            foreach (var type in new[] { typeof(obj_item_veilrender), typeof(obj_item_veilrender_vealrender), typeof(obj_item_veilrender_honkrender),
                         typeof(obj_item_veilrender_honkrender_honkhulkrender), typeof(obj_machinery_wish_granter) })
            {
                var made = (datum)Dm.@new(type, locate(2, 2, 1));
                qdel(made);
                Assert.True(QDELETED(made), type.Name);
            }
            var rend = Dm.@new<obj_effect_rend>(locate(2, 6, 1), typeof(mob_living_basic_cow), 3, "a test rend", FALSE);
            qdel(rend);
            Assert.True(QDELETED(rend));
        });
        r.AssertNoRuntimes();
    }
}
