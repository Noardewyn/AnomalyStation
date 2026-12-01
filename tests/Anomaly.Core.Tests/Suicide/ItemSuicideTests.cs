using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Suicide;

/// <summary>
/// The items' own suicide acts (tg's <c>suicide_act</c>, asked by the suicide verb, client/verbs/suicide.dm:13): each held item
/// returns tg's damage type (or SHAME, MANUAL_SUICIDE, MANUAL_SUICIDE_NONLETHAL) with its message, sound and effect, and none
/// makes a runtime. The wrench beats, the welder seals, the signaler is eaten and kills its eater when signalled, the timer runs
/// out, the medical wrench dusts its believer; the guardian cannot suicide, nor an immobile carbon; reviving clears the flag.
/// </summary>
public class ItemSuicideTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() => (get_area(locate(4, 4, 1)) as area).requires_power = FALSE);
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item => (T)Hold(r, who, typeof(T));

    private static obj_item Hold(AudioRoom r, mob_living_carbon_human who, Type type)
    {
        obj_item item = r.In(() => (obj_item)Dm.@new(type, who.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(who.put_in_hands(item)));
        r.In(() => Assert.Same(item, who.get_active_held_item()));
        return item;
    }

    /// <summary>Runs the item's suicide_act on its own (it may sleep) and steps the world for the given time; returns what it returned.</summary>
    private static object Act(AudioRoom r, obj_item item, mob_living who, int ticks)
    {
        var box = new object[1];
        bool done = false;
        r.In(() => Waiting.Detach(Run(item, who, v => { box[0] = v; done = true; })));
        r.Step(ticks);
        Assert.True(done, item.type.Name + "'s suicide_act did not return");
        return box[0];
    }

    private static async DmTask Run(obj_item item, mob_living who, Action<object> done) => done(await item.suicide_act(who));

    /// <summary>Every suicide_act translated from tg with what it returns for a healthy human holding a fresh item.</summary>
    public static IEnumerable<object[]> Acts() => new (Type Type, object Expected)[]
    {
        (typeof(obj_item_storage_toolbox_mechanical), BRUTELOSS),
        (typeof(obj_item_storage_box), BRUTELOSS),
        (typeof(obj_item_weldingtool), FIRELOSS),
        (typeof(obj_item_wrench), BRUTELOSS),
        (typeof(obj_item_wrench_medical), OXYLOSS),
        (typeof(obj_item_screwdriver), BRUTELOSS),
        (typeof(obj_item_crowbar), BRUTELOSS),
        (typeof(obj_item_wirecutters), BRUTELOSS),
        (typeof(obj_item_tank_internals_oxygen), SHAME), // a full oxygen tank holds about 600 kPa: not enough
        (typeof(obj_item_tank_internals_emergency_oxygen_empty), SHAME),
        (typeof(obj_item_clothing_head_helmet_space), BRUTELOSS), // a warm room: he only beats himself with it
        (typeof(obj_item_extinguisher), SHAME), // the safety is on
        (typeof(obj_item_tank_jetpack_carbondioxide), OXYLOSS),
        (typeof(obj_item_pipe_quaternary), OXYLOSS | BRUTELOSS),
        (typeof(obj_item_assembly_igniter), FIRELOSS),
        (typeof(obj_item_grenade), BRUTELOSS),
        (typeof(obj_item_grenade_c4), null), // the C4 gibs its holder and returns nothing, as tg's
        (typeof(obj_item_storage_belt_utility), BRUTELOSS),
        (typeof(obj_item_reagent_containers_hypospray_medipen), OXYLOSS),
        (typeof(obj_item_reagent_containers_spray_cleaner), BRUTELOSS),
        (typeof(obj_item_reagent_containers_spray_pepper), OXYLOSS),
        (typeof(obj_item_storage_medkit_regular), BRUTELOSS),
        (typeof(obj_item_storage_medkit_fire), FIRELOSS),
        (typeof(obj_item_storage_medkit_toxin), TOXLOSS),
        (typeof(obj_item_storage_medkit_o2), OXYLOSS),
        (typeof(obj_item_storage_medkit_brute), BRUTELOSS),
        (typeof(obj_item_storage_pill_bottle), TOXLOSS),
        (typeof(obj_item_assembly_signaler), MANUAL_SUICIDE_NONLETHAL),
        (typeof(obj_item_assembly_signaler_anomaly_flux), MANUAL_SUICIDE_NONLETHAL),
        (typeof(obj_item_airlock_painter), TOXLOSS | OXYLOSS),
        (typeof(obj_item_reagent_containers_condiment), OXYLOSS),
        (typeof(obj_item_reagent_containers_condiment_saltshaker), TOXLOSS),
        (typeof(obj_item_newspaper), TOXLOSS),
        (typeof(obj_item_assembly_timer), MANUAL_SUICIDE),
    }.Select(x => new object[] { x.Type.Name, x.Expected });

    [Theory]
    [MemberData(nameof(Acts))]
    public void EveryItemsSuicideActReturnsTgsDamageTypeWithoutARuntime(string typeName, object expected)
    {
        Type type = typeof(obj_item).Assembly.GetType("Anomaly.Core.Tg." + typeName, throwOnError: true);
        var (r, feed, bob) = Room(15901);
        obj_item item = Hold(r, bob, type);
        object result = Act(r, item, bob, 12 * Second); // the longest: the pipe's twenty retches, half a second apart
        if (expected == null)
            Assert.Null(result);
        else
            Assert.Equal(Dm.num(expected), Dm.num(result));
        Assert.True(feed.Chat.Count > 0, typeName + " said nothing");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheWrenchBeatsItsHolderWithItsSound()
    {
        var (r, feed, bob) = Room(15902);
        mob_living_carbon_human alice = r.Join(5, 4, "Alice");
        r.Step(Second);
        var wrench = Hold<obj_item_wrench>(r, bob);
        Assert.Equal(BRUTELOSS, Dm.num(Act(r, wrench, bob, 2)));
        Assert.True(feed.Chat.Any(c => ReferenceEquals(c.Target, alice) && c.Html.Contains("self to death with the wrench!", StringComparison.Ordinal)));
        Assert.NotEmpty(r.Sounds.Of(alice, "sound/items/weapons/genhit.ogg"));

        // the verb's damage: tg's apply_suicide_damage puts the whole of 200 in the one type, then final_checkout kills the body
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.apply_suicide_damage(wrench, BRUTELOSS)))));
        r.In(() => Waiting.Detach(bob.final_checkout(wrench, apply_damage: FALSE)));
        r.Step(Second);
        Assert.Equal(DEAD, r.In(() => bob.stat));
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) >= 200 - 1);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATankOverAThousandKilopascalsBurstsItsHoldersHead()
    {
        var (r, feed, bob) = Room(15912);
        var tank = Hold<obj_item_tank_internals_oxygen>(r, bob);
        r.In(() => tank.air_contents.temperature = 2000); // over 1000 kPa
        r.In(() => Assert.True(Dm.num(tank.air_contents.return_pressure()) >= 1000));
        Assert.Equal(MANUAL_SUICIDE, Dm.num(Act(r, tank, bob, 2)));
        Assert.True(feed.Any("valve to"));
        r.Step(5 * Second); // inflate_gib's swelling, then the gib
        Assert.True(r.In(() => QDELETED(bob) || bob.stat == DEAD), "the holder burst");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheWelderSealsItsHolderShut()
    {
        var (r, feed, bob) = Room(15903);
        var welder = Hold<obj_item_weldingtool>(r, bob);
        Assert.Equal(FIRELOSS, Dm.num(Act(r, welder, bob, 2)));
        Assert.True(feed.Any("every orifice closed!"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEatenSignalerKillsItsEaterWhenSignalled()
    {
        var (r, feed, bob) = Room(15904);
        var signaler = Hold<obj_item_assembly_signaler>(r, bob);
        Assert.Equal(MANUAL_SUICIDE_NONLETHAL, Dm.num(Act(r, signaler, bob, 2)));
        Assert.True(feed.Any("If it is signaled,"));
        Assert.Null(r.In(() => signaler.loc)); // moved to nullspace
        Assert.Same(r.In(() => bob.mind), r.In(() => signaler.suicider));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/items/eatfood.ogg"));
        Assert.NotEqual(DEAD, r.In(() => bob.stat));

        // the signal on its code: the eater dies at once and the signaler is gone
        r.In(() => signaler.receive_signal(Dm.@new<datum_signal>(Dm.list(Dm.kv("code", signaler.code)))));
        r.Step(Second);
        Assert.True(feed.Any("receives a signal, killing"));
        Assert.Equal(DEAD, r.In(() => bob.stat));
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_SUICIDED)));
        Assert.True(r.In(() => QDELETED(signaler)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheTimersHolderDiesWhenItsTimeIsUp()
    {
        var (r, feed, bob) = Room(15905);
        var timer = Hold<obj_item_assembly_timer>(r, bob);
        r.In(() => timer.time = 3);
        Assert.Equal(MANUAL_SUICIDE, Dm.num(Act(r, timer, bob, 2)));
        Assert.True(feed.Any("looks at the timer and decides"));
        Assert.NotEqual(DEAD, r.In(() => bob.stat));
        r.Step(4 * Second);
        Assert.True(feed.Any("time is up!"));
        Assert.Equal(DEAD, r.In(() => bob.stat));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMedicalWrenchDustsItsBelieverAndRemembersHim()
    {
        var (r, feed, bob) = Room(15906);
        var wrench = Hold<obj_item_wrench_medical>(r, bob);
        string name = r.In(() => Dm.str(bob.real_name));
        Assert.Equal(OXYLOSS, Dm.num(Act(r, wrench, bob, 3 * Second)));
        Assert.True(feed.Any("is praying to the medical wrench to take"));
        Assert.NotEmpty(r.Sounds.Of(bob, "sound/effects/pray.ogg"));
        Assert.Equal(name, r.In(() => Dm.str(wrench.suicider)));
        r.Step(5 * Second); // the dust animation, then the body is deleted
        Assert.True(r.In(() => QDELETED(bob)), "the believer is dust");
        Assert.True(r.In(() => isturf(wrench.loc)), "the wrench dropped to the floor");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheEmptyExtinguisherAndTheSafetyShameTheirHolder()
    {
        var (r, feed, bob) = Room(15907);
        var extinguisher = Hold<obj_item_extinguisher>(r, bob);
        Assert.Equal(SHAME, Dm.num(Act(r, extinguisher, bob, 2)));
        Assert.True(feed.Any("The safety's still on!"));
        r.In(() => extinguisher.safety = FALSE);
        Assert.Equal(OXYLOSS, Dm.num(Act(r, extinguisher, bob, Second)));
        Assert.True(feed.Any("trying to extinguish the spark of life!"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGuardianAndAnImmobileBodyCannotSuicide()
    {
        var (r, feed, bob) = Room(15908);
        r.In(() => Waiting.NoSleep(bob.Paralyze(10 * SECONDS)));
        r.Step(1);
        r.In(() => Assert.False(Dm.truthy(bob.can_suicide())));
        Assert.True(feed.Any("You can't commit suicide whilst immobile!"));

        var guardian = r.In(() => Dm.@new<mob_living_basic_guardian>(locate(6, 4, 1)));
        r.In(() => Assert.False(Dm.truthy(guardian.can_suicide())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSuicideFlagMarksTheBrainAndARevivalClearsIt()
    {
        var (r, feed, bob) = Room(15909);
        var brain = r.In(() => (obj_item_organ_brain)bob.get_organ_slot(ORGAN_SLOT_BRAIN));
        r.In(() => bob.set_suicide(TRUE));
        Assert.True(r.In(() => Dm.truthy(brain.suicided)));
        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bob.revive(HEAL_ALL)));
        r.Step(2);
        Assert.NotEqual(DEAD, r.In(() => bob.stat));
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_SUICIDED)));
        Assert.False(r.In(() => Dm.truthy(brain.suicided)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABrainMobsSuicideIsOnlySeenAndDealsNoDamage()
    {
        var (r, feed, bob) = Room(15910);
        var brainmob = r.In(() => Dm.@new<mob_living_brain>(locate(5, 4, 1)));
        r.In(() => Assert.Contains("brain is growing dull and lifeless.", Dm.str(brainmob.get_visible_suicide_message())));
        r.In(() => Assert.False(Dm.truthy(Waiting.NoSleep(brainmob.apply_suicide_damage(null, BRUTELOSS)))));
        r.AssertNoRuntimes();
    }
}
