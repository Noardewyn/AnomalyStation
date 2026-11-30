using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// A blood decal's lazily made holder holds its blood with that blood's DNA (blood.dm:127), so a cup scoops a sample of it; blood
/// splashed onto a decal whose holder already exists joins the holder (blood_types.dm:91), and blood of a DNA it already has is tg's
/// division by zero.
/// </summary>
public class BloodDecalReagentTests
{
    [Fact]
    public void A_pool_holds_its_blood_and_DNA_and_a_beaker_scoops_the_sample()
    {
        var r = new AudioRoom(9, 9, seed: 9711);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() =>
        {
            var pool = Dm.@new<obj_effect_decal_cleanable_blood>(locate(5, 4, 1));
            string dna = Dm.str(Assert.Single(Dm.each(GET_ATOM_BLOOD_DNA(pool))));
            float expected = Dm.num(round(pool.bloodiness * BLOOD_TO_UNITS_MULTIPLIER, CHEMICAL_VOLUME_ROUNDING));
            Assert.True(expected > 0);

            var holder = Assert.IsType<datum_reagents>(Waiting.NoSleep(pool.lazy_init_reagents()));
            var blood = Assert.IsType<datum_reagent_blood>(holder.has_reagent(typeof(datum_reagent_blood)));
            Assert.Equal((expected, dna), (blood.volume, Dm.str((blood.data as DmList)?[BLOOD_DATA_DNA])));

            var beaker = Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(4, 4, 1));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Dm.num(Waiting.NoSleep(pool.item_interaction(bob, beaker))));
            var sample = Assert.IsType<datum_reagent_blood>(((datum_reagents)beaker.reagents).has_reagent(typeof(datum_reagent_blood)));
            Assert.Equal((expected, dna), (sample.volume, Dm.str((sample.data as DmList)?[BLOOD_DATA_DNA])));
            Assert.True(QDELETED(pool));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Blood_added_to_a_pool_with_a_holder_joins_the_holder()
    {
        var r = new AudioRoom(9, 9, seed: 9712);
        r.In(() =>
        {
            var pool = Dm.@new<obj_effect_decal_cleanable_blood>(locate(5, 4, 1));
            var holder = (datum_reagents)Waiting.NoSleep(pool.lazy_init_reagents());
            // the holder is made full, so empty it first, as a scoop would
            Waiting.NoSleep(holder.remove_all(holder.total_volume));
            Assert.Equal(0f, holder.total_volume);
            float joined = Dm.num(round(pool.bloodiness * BLOOD_TO_UNITS_MULTIPLIER, CHEMICAL_VOLUME_ROUNDING)); // one earlier DNA: / (2 - 1)

            Waiting.NoSleep(pool.add_blood_DNA(Dm.list(Dm.kv("dna-of-alice", random_human_blood_type()))));
            Assert.Equal(joined, Dm.num(holder.get_reagent_amount(typeof(datum_reagent_blood))));
        });
        r.AssertNoRuntimes();
    }

    // blood_types.dm:95 divides by the decal's DNA count less one: blood of a DNA the pool already has leaves the count at 1, and tg's
    // division by zero is a runtime error, with nothing added (translation-rules: Dm.div)
    [Fact]
    public void Blood_of_the_same_DNA_on_a_pool_with_a_holder_is_tgs_division_by_zero_and_adds_nothing()
    {
        var r = new AudioRoom(9, 9, seed: 9713);
        r.In(() =>
        {
            var pool = Dm.@new<obj_effect_decal_cleanable_blood>(locate(5, 4, 1));
            DmList dna = (DmList)GET_ATOM_BLOOD_DNA(pool);
            object key = Assert.Single(Dm.each(dna));
            var holder = (datum_reagents)Waiting.NoSleep(pool.lazy_init_reagents());
            Waiting.NoSleep(holder.remove_all(holder.total_volume / 2)); // a partial scoop
            float left = Dm.num(holder.get_reagent_amount(typeof(datum_reagent_blood)));

            Exception thrown = Record.Exception(() => Waiting.NoSleep(pool.add_blood_DNA(Dm.list(Dm.kv(key, dna[key])))));
            Assert.Contains("Division by zero", thrown?.ToString() ?? "");
            Assert.Equal(1f, GET_ATOM_BLOOD_DNA_LENGTH(pool));
            Assert.Equal(left, Dm.num(holder.get_reagent_amount(typeof(datum_reagent_blood))));
        });
    }
}
