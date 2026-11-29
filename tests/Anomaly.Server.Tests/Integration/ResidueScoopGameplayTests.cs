using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>A player with a beaker in hand clicks a floor residue next to them on MetaStation and scoops it into the beaker.</summary>
public class ResidueScoopGameplayTests(ITestOutputHelper output)
{
    [MetaServerFact]
    public void Clicking_an_ash_pile_with_a_beaker_scoops_all_of_it()
    {
        using var rig = new Rig();
        var ash = rig.Residue<obj_effect_decal_cleanable_ash>(44);
        var beaker = rig.ClickWithBeaker(ash);
        using (rig.W.World.Enter())
        {
            Assert.True(QDELETED(ash), "the ash pile is still there");
            Assert.Equal(30f, Dm.num(((datum_reagents)beaker.reagents).get_reagent_amount(typeof(datum_reagent_ash))));
        }
    }

    [MetaServerFact]
    public void Clicking_a_blood_pool_with_a_beaker_takes_a_sample_with_its_DNA()
    {
        using var rig = new Rig();
        var pool = rig.Residue<obj_effect_decal_cleanable_blood>(45);
        string dna;
        using (rig.W.World.Enter())
            dna = Dm.str(Assert.Single(Dm.each(GET_ATOM_BLOOD_DNA(pool))));
        var beaker = rig.ClickWithBeaker(pool);
        using (rig.W.World.Enter())
        {
            var sample = Assert.IsType<datum_reagent_blood>(((datum_reagents)beaker.reagents).has_reagent(typeof(datum_reagent_blood)));
            output.WriteLine($"Blood sample {sample.volume}u of {(sample.data as DmList)?[BLOOD_DATA_DNA]}, pool DNA {dna}");
            Assert.Equal(dna, Dm.str((sample.data as DmList)?[BLOOD_DATA_DNA]));
            Assert.True(sample.volume > 0);
            Assert.True(QDELETED(pool), "the blood pool is still there");
        }
    }

    private sealed class Rig : IDisposable
    {
        public RealHeadlessWorld W { get; } = new(new LoopbackOptions { Seed = 97, TimeoutSteps = 12000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        private readonly RealHeadlessWorld.Player _player;
        private readonly mob_living_carbon_human _alice;

        public Rig()
        {
            _player = W.Join("Alice");
            _alice = (mob_living_carbon_human)W.MobOf(_player);
        }

        public void Dispose() => W.Dispose();

        /// <summary>A fresh residue of type T on the open tile (x, 155), with Alice standing just west of it.</summary>
        public T Residue<T>(int x) where T : obj_effect_decal_cleanable
        {
            T residue;
            using (W.World.Enter())
            {
                turf target = locate(x, 155, 1);
                Assert.IsAssignableFrom<turf_open>(target);
                Waiting.NoSleep(_alice.forceMove(locate(x - 1, 155, 1)));
                residue = Dm.@new<T>(target);
            }
            W.Run(20);
            return residue;
        }

        /// <summary>Puts an empty beaker in Alice's active hand and left-clicks the residue with it, out of combat mode.</summary>
        public obj_item_reagent_containers_cup_beaker ClickWithBeaker(obj_effect_decal_cleanable residue)
        {
            obj_item_reagent_containers_cup_beaker held;
            using (W.World.Enter())
            {
                Assert.False(Dm.truthy(_alice.combat_mode));
                held = Dm.@new<obj_item_reagent_containers_cup_beaker>(_alice.loc);
                Assert.True(Dm.truthy(Waiting.NoSleep(_alice.put_in_active_hand(held))));
            }
            W.Run(20);
            Assert.True(_player.Session.Click(residue.dm_id, ClickButton.Left, ClickModifiers.None));
            W.Run(40);
            return held;
        }
    }
}
