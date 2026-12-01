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
/// Station life and cargo: the radioactive nebula's fake irradiation, its exposure and the shielders' strength, the spawn immunity;
/// the wardrobe's stock, hand-outs and recycling; the multiple lives of Ian's adventure; the cargo packs' own fills; and the
/// lifecycle of the machines made live with them (the flatpacker, the mail sorter, the nebula shielders).
/// </summary>
public class StationLifeCargoTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static datum_station_trait_nebula_hostile_radiation Nebula(AudioRoom r) => r.In(() =>
    {
        var trait = Dm.@new<datum_station_trait_nebula_hostile_radiation>();
        Dm.append(ref SSstation.station_traits, trait);
        SSradioactive_nebula.radioactive_nebula = trait;
        return trait;
    });

    [Fact]
    public void TheNebulaGlowsOnObjectsAndIrradiatesPeopleWhileTheImmunityAndTheShieldersProtect()
    {
        var (r, bob) = Room(16402);
        var trait = Nebula(r);

        // an object in the nebula glows green; leaving takes the glow off
        var crowbar = r.In(() => Dm.@new<obj_item_crowbar>(bob.loc));
        r.In(() => SSradioactive_nebula.fake_irradiate(crowbar));
        Assert.NotNull(r.In(() => crowbar.get_filter(GLOW_NEBULA)));
        r.In(() => SSradioactive_nebula.fake_unirradiate(crowbar));
        Assert.Null(r.In(() => crowbar.get_filter(GLOW_NEBULA)));

        // a person gets the exposure and its alert, and is irradiated once the exposure's first check passes
        r.In(() => SSradioactive_nebula.fake_irradiate(bob));
        var exposure = r.In(() => bob.GetComponent(typeof(datum_component_radioactive_exposure)) as datum_component_radioactive_exposure);
        Assert.NotNull(exposure);
        Assert.NotNull(r.In(() => bob.alerts[ALERT_RADIOACTIVE_AREA]));
        r.In(() => exposure.irradiation_chance = 100);
        r.Step((int)(NEBULA_RADIATION_MINIMUM_EXPOSURE_TIME / 10f * Second) + Second);
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_IRRADIATED)));

        // the spawn immunity: radiation immune for its minute
        var (r2, alice) = Room(16403);
        r2.In(() => Waiting.NoSleep(alice.apply_status_effect(typeof(datum_status_effect_radiation_immunity_radnebula))));
        Assert.True(r2.In(() => HAS_TRAIT(alice, TRAIT_RADIMMUNE)));
        r2.In(() => alice.remove_status_effect(typeof(datum_status_effect_radiation_immunity_radnebula)));
        Assert.False(r2.In(() => HAS_TRAIT(alice, TRAIT_RADIMMUNE)));

        // the emergency shielder blocks the whole nebula; it is counted while it stands on a station level
        r.In(() =>
        {
            // the toy room has no z-level traits: say its first level is the station's (is_station_level's cache)
            GLOB.station_levels_cache.len = 1;
            GLOB.station_levels_cache[1] = TRUE;
        });
        var shield = r.In(() => Dm.@new<obj_machinery_nebula_shielding_emergency_radiation>(get_step(bob, EAST)));
        r.Step(2);
        Assert.Equal(999f, r.In(() => Dm.num(Waiting.NoSleep(trait.get_shielding_level()))));
        r.In(() => qdel(shield));
        Assert.Equal(0f, r.In(() => Dm.num(Waiting.NoSleep(trait.get_shielding_level()))));
    }

    [Fact]
    public void TheWardrobeStocksATypeHandsItOutRequeuesItAndTakesItBack()
    {
        var (r, bob) = Room(16404);
        r.In(() =>
        {
            SSwardrobe.canonize_type(typeof(obj_item_crowbar), 1);
            SSwardrobe.hard_refresh_queue();
        });
        Assert.Equal(2f, r.In(() => Dm.num(SSwardrobe.order_list[typeof(obj_item_crowbar)])));
        r.In(() =>
        {
            SSwardrobe.state = SS_RUNNING; // as the MC sets it before fire (MC_TICK_CHECK pauses a subsystem that is not running)
            Waiting.NoSleep(SSwardrobe.stock_wardrobe());
            SSwardrobe.state = SS_IDLE;
        });
        DmList stock = r.In(() => (SSwardrobe.preloaded_stock[typeof(obj_item_crowbar)] as DmList)?[WARDROBE_STOCK_CONTENTS] as DmList);
        Assert.Equal(2, stock.len);
        Assert.False(r.In(() => Dm.@in(typeof(obj_item_crowbar), SSwardrobe.order_list)));

        // a hand-out comes from the stock, moved to its place, and is queued again
        var stocked = stock[2];
        var given = r.In(() => Waiting.NoSleep(SSwardrobe.provide_type(typeof(obj_item_crowbar), bob.loc as atom)) as obj_item);
        Assert.Same(stocked, given);
        Assert.Same(r.In(() => bob.loc), given.loc);
        Assert.Equal(1f, r.In(() => SSwardrobe.stock_hit));
        Assert.Equal(1f, r.In(() => Dm.num(SSwardrobe.order_list[typeof(obj_item_crowbar)])));

        // recycled, it goes back into the stock in nullspace; a type the wardrobe never stocked is deleted
        r.In(() => Waiting.NoSleep(SSwardrobe.recycle_object(given)));
        Assert.Null(given.loc);
        Assert.False(r.In(() => QDELETED(given)));
        Assert.Equal(2, stock.len);
        var wrench = r.In(() => Dm.@new<obj_item_wrench>(bob.loc));
        r.In(() => Waiting.NoSleep(SSwardrobe.recycle_object(wrench)));
        Assert.True(r.In(() => QDELETED(wrench)));

        // a job outfit lists its preloaded items, the job's bags and skirt among them
        DmList preload = r.In(() => Dm.@new<datum_outfit_job_assistant>().get_types_to_preload() as DmList);
        Assert.Contains(typeof(obj_item_storage_backpack_satchel_leather), Dm.each(preload));
        Assert.Contains(typeof(obj_item_clothing_shoes_sneakers_black), Dm.each(preload));
    }

    [Fact]
    public void ACorgiWithExtraLivesComesBackAsANewCorgiUntilTheLivesRunOut()
    {
        var (r, bob) = Room(16405);
        var dog = r.In(() => Dm.@new<mob_living_basic_pet_dog_corgi>(get_step(bob, EAST)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(dog.AddComponent(typeof(datum_component_multiple_lives), 1)));
        string examine = r.In(() => string.Join("\n", Dm.each(Waiting.NoSleep(dog.examine(dog)) as DmList).Select(Dm.str)));
        Assert.Contains("1 extra lives left", examine);
        r.In(() => Waiting.NoSleep(dog.death()));
        r.Step(2);
        var next = r.In(() => Dm.each<mob_living_basic_pet_dog_corgi>(get_step(bob, EAST)).Single(d => d != dog));
        Assert.NotEqual(DEAD, r.In(() => next.stat));
        Assert.True(r.In(() => HAS_TRAIT(dog, TRAIT_DONT_WRITE_MEMORY)));
        // the last life is spent: the new corgi has no component left
        Assert.Null(r.In(() => next.GetComponent(typeof(datum_component_multiple_lives))));
    }

    [Fact]
    public void ThePacksFillTheirCratesWithTheirOwnContents()
    {
        var (r, bob) = Room(16406);
        turf spot = r.In(() => get_step(bob, WEST) as turf);
        var parrots = r.In(() => Waiting.NoSleep(Dm.@new<datum_supply_pack_critter_parrot>().generate(spot)) as obj);
        r.Step(2);
        Assert.Equal(5, r.In(() => Dm.each<mob_living_basic_parrot>(parrots).Count()));

        var mafia = r.In(() => Waiting.NoSleep(Dm.@new<datum_supply_pack_imports_mafia>().generate(spot)) as obj);
        Assert.Equal(4, r.In(() => Dm.each<obj_item_virgin_mary>(mafia).Count()));

        var pizza = r.In(() => Waiting.NoSleep(Dm.@new<datum_supply_pack_organic_pizza>().generate(spot)) as obj);
        Assert.Equal(5, r.In(() => Dm.each<obj_item_pizzabox>(pizza).Count()));

        var corpse = r.In(() => Waiting.NoSleep(Dm.@new<datum_supply_pack_imports_dumpstercorpse>().generate(spot)) as obj);
        Assert.Equal(DEAD, r.In(() => Dm.locate<mob_living_carbon_human>(corpse).stat));

        DmList anomalies = r.In(() => Dm.@new<datum_supply_pack_science_raw_anomaly>().generate_supply_packs());
        Assert.True(anomalies.len > 0);
        Assert.Contains("Contains the raw core of a", r.In(() => ((datum_supply_pack)anomalies[1]).desc));
    }

    [Fact]
    public void TheMachinesMadeLiveAreBuiltAndDestroyedCleanly()
    {
        var (r, bob) = Room(16407);
        Type[] types =
        {
            typeof(obj_machinery_flatpacker), typeof(obj_machinery_mailsorter), typeof(obj_machinery_nebula_shielding_radiation),
            typeof(obj_machinery_nebula_shielding_emergency_radiation), typeof(obj_effect_landmark_flaps_install),
        };
        foreach (Type t in types)
        {
            var made = r.In(() => Dm.@new(t, get_step(bob, NORTH)) as atom);
            r.Step(2);
            Assert.False(r.In(() => QDELETED(made)), t.Name);
            r.In(() => qdel(made));
            r.Step(2);
            Assert.True(r.In(() => QDELETED(made)), t.Name);
        }
        Assert.Equal(0, r.World.RuntimeErrorCount);
    }
}
