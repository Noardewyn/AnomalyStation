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
/// The animals' blood type (blood_types.dm:255): a living mob that is not a carbon and has no slime, plant, reptile or humanoid
/// biotype bleeds Y- (blood.dm:529) and leaves "Animal DNA" in its blood (_atom.dm:522). GLOB.blood_types holds it and the
/// hemovores' V (blood_types.dm:251), as init_blood_types (_globalvars/lists/mobs.dm:72) registers every concrete blood type.
/// </summary>
public class AnimalBloodTypeTests
{
    private static List<obj_effect_decal_cleanable_blood> BloodOn(int x, int y) =>
        Dm.each_cast<atom>(locate(x, y, 1).contents).OfType<obj_effect_decal_cleanable_blood>().ToList();

    [Fact]
    public void EveryConcreteBloodTypeIsRegisteredWithTheAnimalsAndTheHemovores()
    {
        var r = new AudioRoom(5, 5, seed: 18000);
        r.In(() =>
        {
            var animal = Assert.IsType<datum_blood_type_animal>(GLOB.blood_types["Y-"]);
            Assert.Equal("Animal DNA", animal.dna_string);
            var vampire = Assert.IsType<datum_blood_type_universal_vampire>(GLOB.blood_types["V"]);
            Assert.Equal("Hemovore DNA", vampire.dna_string);
            // blood_types.dm:247: the universal kind takes every blood type, the hemovores' included
            Assert.Contains(typeof(datum_blood_type_animal), Dm.each(vampire.compatible_types).Cast<object>());
            Assert.Same(animal, get_blood_type(typeof(datum_blood_type_animal)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAnimalBleedsItsOwnBloodOntoTheFloor()
    {
        var r = new AudioRoom(9, 9, seed: 18001);
        var corgi = Place<mob_living_basic_pet_dog_corgi>(r, 4, 4);
        r.In(() =>
        {
            Assert.Same(GLOB.blood_types["Y-"], corgi.get_bloodtype());
            var dna = (DmList)corgi.get_blood_dna_list();
            Assert.Same(GLOB.blood_types["Y-"], dna["Animal DNA"]);
            Assert.Empty(BloodOn(4, 4));
            Waiting.NoSleep(corgi.add_splatter_floor(locate(4, 4, 1) as turf));
            var pool = Assert.Single(BloodOn(4, 4));
            Assert.Equal("Animal DNA", Dm.str(Assert.Single(Dm.each(GET_ATOM_BLOOD_DNA(pool)))));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHardBluntHitBloodiesTheWeaponAndTheFloorWithAnimalBlood()
    {
        // item_attack.dm:388: a brute hit of 40 or more always bloodies (prob(25 + damage * 2)): the weapon takes the mob's blood
        // and its turf gets a splatter.
        var r = new AudioRoom(9, 9, seed: 18002);
        var corgi = Place<mob_living_basic_pet_dog_corgi>(r, 4, 4);
        var attacker = r.Dummy(3, 4);
        var bat = Place<obj_item_melee_baseball_bat>(r, 3, 4);
        r.In(() =>
        {
            Assert.Equal(BRUTE, bat.damtype);
            Assert.True(Dm.truthy(Waiting.NoSleep(corgi.attack_effects(40, BODY_ZONE_CHEST, 0, bat, attacker))));
            Assert.Equal("Animal DNA", Dm.str(Assert.Single(Dm.each(GET_ATOM_BLOOD_DNA(bat)))));
            Assert.NotEmpty(BloodOn(4, 4));
        });
        r.AssertNoRuntimes();
    }
}
