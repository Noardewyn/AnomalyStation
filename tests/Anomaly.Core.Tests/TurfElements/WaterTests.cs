using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.UnitTests;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.TurfElements;

/// <summary>
/// The water turfs (game/turfs/open/water.dm) and their elements: what enters is immersed (immerse.dm: the trait and the mask
/// filter), put out and wetted while it stays (watery_tile.dm); a container scoops the water (reagent_scoopable_atom.dm); deep water
/// slows a swimmer, drains his stamina on entry and every five seconds, and drowns him while he lies in it (swimming_tile.dm); the
/// hot spring washes and warms a bather and pleases him, or a water hater less (water.dm:213-318). A table on the water keeps what
/// stands on it dry (its TRAIT_IMMERSE_STOPPED).
/// </summary>
public class WaterTests
{
    private static AudioRoom Room(ulong seed, int x, int y, Type water)
    {
        var r = new AudioRoom(12, 10, seed: seed);
        r.In(() => (get_area(locate(5, 5, 1)) as area).requires_power = FALSE);
        r.In(() => Waiting.NoSleep(((turf)locate(x, y, 1)).ChangeTurf(water)));
        r.Step(2);
        return r;
    }

    private static void Walk(AudioRoom r, mob_living who, int x, int y)
    {
        r.In(() => Waiting.NoSleep(who.Move(locate(x, y, 1), get_dir(who, locate(x, y, 1)))));
        r.Step(2);
    }

    [Fact]
    public void ShallowWaterImmersesAndWetsWhoEntersAndLetsGoWhenHeLeaves()
    {
        var r = Room(15636, 5, 5, typeof(turf_open_water));
        var bob = r.Dummy(4, 5);
        Walk(r, bob, 5, 5);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(bob, TRAIT_IMMERSED));
            Assert.NotNull(bob.get_filter("immerse_mask"));
            Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_watery_tile_wetness))));
            Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_fire_handler_wet_stacks))));
            Assert.False(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_swimming))), "shallow water is no swimming tile");
        });
        Walk(r, bob, 4, 5);
        r.In(() =>
        {
            Assert.False(HAS_TRAIT(bob, TRAIT_IMMERSED));
            Assert.Null(bob.get_filter("immerse_mask"));
            Assert.False(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_watery_tile_wetness))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABeakerScoopsWaterAndTheBeachGivesSaltWater()
    {
        var r = Room(15637, 5, 5, typeof(turf_open_water));
        r.In(() => Waiting.NoSleep(((turf)locate(6, 6, 1)).ChangeTurf(typeof(turf_open_water_beach))));
        var bob = r.Dummy(5, 6);
        var beaker = r.In(() => Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(5, 6, 1)));
        r.In(() => Waiting.NoSleep(bob.put_in_active_hand(beaker)));
        r.In(() => Waiting.NoSleep(TgClicks.click_wrapper(bob, locate(5, 5, 1))));
        r.Step(2);
        float water = r.In(() => Dm.num(((datum_reagents)beaker.reagents).get_reagent_amount(typeof(datum_reagent_water), type_check: REAGENT_STRICT_TYPE)));
        Assert.InRange(water, 5f, 10f);
        r.In(() => Waiting.NoSleep(TgClicks.click_wrapper(bob, locate(6, 6, 1))));
        r.Step(2);
        r.In(() => Assert.InRange(Dm.num(((datum_reagents)beaker.reagents).get_reagent_amount(typeof(datum_reagent_water_salt))), 5f, 10f));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void DeepWaterSlowsASwimmerAndDrainsHisStamina()
    {
        var r = Room(15638, 5, 5, typeof(turf_open_water_no_planet_atmos_deep_lethal));
        var bob = r.Dummy(4, 5);
        float before = r.In(() => Dm.num(bob.get_stamina_loss()));
        r.World.Rng.Reseed(15638, 1);
        Walk(r, bob, 5, 5);
        r.In(() =>
        {
            Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_swimming))));
            Assert.True(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_swimming_deep))));
            // the lethal water exhausts every swimmer (exhaust_swimmer_prob 100): half of its 25 entry cost for a naked dummy
            Assert.Equal(before + 12.5f, Dm.num(bob.get_stamina_loss()), 2);
        });
        float entered = r.In(() => Dm.num(bob.get_stamina_loss()));
        r.Step(6 * Second);
        // one tick of the status (5 s): half of the water's 15 ticking cost
        r.In(() => Assert.True(Dm.num(bob.get_stamina_loss()) >= entered + 7f, "stamina " + Dm.num(bob.get_stamina_loss())));
        Walk(r, bob, 4, 5);
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_swimming))));
            Assert.False(Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_swimming_deep))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASwimmerLyingInDeepWaterDrowns()
    {
        var r = Room(15639, 5, 5, typeof(turf_open_water_no_planet_atmos_deep));
        var bob = r.Dummy(4, 5);
        Walk(r, bob, 5, 5);
        r.In(() => Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_swimming)))));
        float oxyStanding = r.In(() => Dm.num(bob.get_oxy_loss()));
        r.Step(6 * Second);
        Assert.Equal(oxyStanding, r.In(() => Dm.num(bob.get_oxy_loss())));
        r.In(() => Waiting.NoSleep(bob.set_body_position(LYING_DOWN)));
        r.Step(11 * Second);
        // swimming_tile.dm:160: two oxygen damage a second of the status's five-second ticks
        r.In(() => Assert.True(Dm.num(bob.get_oxy_loss()) >= oxyStanding + 10f, "oxy " + Dm.num(bob.get_oxy_loss())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATableInTheWaterKeepsItsClimberDry()
    {
        var r = Room(15640, 5, 5, typeof(turf_open_water));
        r.In(() => Dm.@new<obj_structure_table>(locate(5, 5, 1)));
        var bob = r.Dummy(5, 5);
        r.In(() =>
        {
            Assert.True(HAS_TRAIT(locate(5, 5, 1), TRAIT_IMMERSE_STOPPED));
            Assert.False(HAS_TRAIT(bob, TRAIT_IMMERSED));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHotSpringWarmsAndPleasesItsBatherAndAWaterHaterLess()
    {
        var r = Room(15641, 5, 5, typeof(turf_open_water_hot_spring));
        r.In(() => Waiting.NoSleep(((turf)locate(7, 5, 1)).ChangeTurf(typeof(turf_open_water_hot_spring))));
        var bob = r.Join(4, 5, "Bob");
        var cat = r.Join(7, 6, "Cat");
        r.In(() => ADD_TRAIT(cat, TRAIT_WATER_HATER, "test"));
        Walk(r, bob, 5, 5);
        Walk(r, cat, 7, 5);
        r.In(() =>
        {
            var spring = (turf_open_water_hot_spring)locate(5, 5, 1);
            Assert.Matches("^pool_[1-4]$", spring.icon_state);
            Assert.NotNull(spring.get_filter("hot_spring_waves"));
            Assert.True(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_washing_regen_hot_spring))));
            Assert.IsType<datum_mood_event_hot_spring>(bob.mob_mood?.mood_events["hot_spring"]);
            Assert.IsType<datum_mood_event_hot_spring_hater>(cat.mob_mood?.mood_events["hot_spring"]);
        });
        Walk(r, bob, 4, 5);
        r.In(() =>
        {
            Assert.False(Dm.truthy(bob.has_status_effect(typeof(datum_status_effect_washing_regen_hot_spring))));
            Assert.IsType<datum_mood_event_hot_spring_left>(bob.mob_mood?.mood_events["hot_spring"]);
        });
        r.AssertNoRuntimes();
    }
}
