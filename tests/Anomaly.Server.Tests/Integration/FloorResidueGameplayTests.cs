using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public class FloorResidueGameplayTests(ITestOutputHelper output)
{
    [MetaServerFact]
    public void Butchering_ants_preserves_as_much_residue_on_one_tile_as_on_adjacent_tiles()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 63, TimeoutSteps = 12000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player player = w.Join("Alice");
        var butcher = (mob_living_carbon_human)w.MobOf(player);
        using (w.World.Enter())
        {
            var knife = Dm.@new<obj_item_knife>(butcher.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(butcher.put_in_active_hand(knife))));
        }
        player.Session.ToggleCombatMode();
        w.Run(20);

        ButcherOn(44);
        ButcherOn(45);
        float west = ResidueOn(44, materialize: false);
        float east = ResidueOn(45, materialize: false);
        Clear(44);
        Clear(45);

        ButcherOn(44);
        ButcherOn(44);
        float same = ResidueOn(44, materialize: false);
        Clear(44);

        ButcherOn(44);
        float materializedBefore = ResidueOn(44, materialize: true);
        ButcherOn(44);
        float materializedAfter = ResidueOn(44, materialize: true);
        output.WriteLine($"Adjacent {west} + {east}, same tile {same}, materialized {materializedBefore} to {materializedAfter}");
        Assert.Equal((15f, 15f, 30f, 15f, 30f), (west, east, same, materializedBefore, materializedAfter));
        long survivorId;
        using (w.World.Enter())
            survivorId = Assert.Single(Dm.each<obj_effect_decal_cleanable_ants>(locate(44, 155, 1))).dm_id;
        ReplicaWorld replica = player.Session.Replica;
        Assert.True(replica.TryGet(survivorId, out ReplicaEntity survivor));
        Assert.Contains(CrewOutfitTests.Icons(replica, survivor.State.Appearance), icon => icon.State == "ants_2");

        void ButcherOn(int x)
        {
            mob_living_basic_ant ant;
            using (w.World.Enter())
            {
                Assert.True(Dm.truthy(butcher.combat_mode));
                turf target = locate(x, 155, 1);
                Assert.IsAssignableFrom<turf_open>(target);
                Waiting.NoSleep(butcher.forceMove(locate(x - 1, 155, 1)));
                ant = Dm.@new<mob_living_basic_ant>(target);
                Waiting.NoSleep(ant.death());
            }
            w.Run(20);
            Assert.True(player.Session.Click(ant.dm_id, ClickButton.Left, ClickModifiers.None));
            w.Run(200);
            using (w.World.Enter())
                Assert.True(QDELETED(ant), "the ordinary knife action did not finish butchering");
        }

        float ResidueOn(int x, bool materialize)
        {
            using (w.World.Enter())
            {
                var patch = Assert.Single(Dm.each<obj_effect_decal_cleanable_ants>(locate(x, 155, 1)));
                if (!materialize)
                {
                    Assert.Null(patch.reagents);
                    return patch.reagent_amount;
                }
                var holder = Assert.IsType<datum_reagents>(Waiting.NoSleep(patch.lazy_init_reagents()));
                return Dm.num(holder.get_reagent_amount(typeof(datum_reagent_ants)));
            }
        }

        void Clear(int x)
        {
            using (w.World.Enter())
                qdel(Assert.Single(Dm.each<obj_effect_decal_cleanable_ants>(locate(x, 155, 1))));
            w.Run(20);
        }
    }
}
