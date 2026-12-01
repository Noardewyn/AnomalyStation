using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.T2;
using Anomaly.Core.Tests.Tg.MultiZ;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.TurfElements;

/// <summary>
/// The tools' falling hazard (falling_hazard.dm, the wrench's, crowbar's, screwdriver's, welder's, wirecutters' and toolbox's
/// Initialize): a tool dropped down an open space hits the head of whoever stands below for its force times the levels it fell,
/// unless a helmet of 15 melee armor or more takes it; on the fixture tests/fixtures/maps/t2/multiz.dmm, open space at (3, 3, 2)
/// over (3, 3, 1).
/// </summary>
public class FallingToolTests
{
    [Fact]
    public void AWrenchDroppedDownAnOpenSpaceHitsTheHeadBelow()
    {
        World world = T2Maps.Boot("multiz", out TgTestWorld.Log log);
        using (world.Enter())
        {
            world.Rng.Reseed(15631, 1);
            mob_living_carbon_human bob = Dm.@new<mob_living_carbon_human>(locate(3, 3, 1));
            world.Step(2);
            var head = (obj_item_bodypart)bob.get_bodypart(BODY_ZONE_HEAD);
            float before = head.brute_dam;
            obj_item_wrench wrench = Dm.@new<obj_item_wrench>(locate(2, 2, 2));
            Waiting.NoSleep(wrench.forceMove(locate(3, 3, 2)));
            Assert.Same(locate(3, 3, 1), wrench.loc);
            world.Step(OpenSpaceTests.LandingTicks);
            // falling_hazard.dm:56: the wrench's force times one level, on the head
            Assert.Equal(Dm.num(wrench.force), head.brute_dam - before, 3);
            Assert.Empty(log.Runtimes);
        }
    }

    [Fact]
    public void AHardhatTakesAFallingToolboxAndEveryToolIsAHazard()
    {
        World world = T2Maps.Boot("multiz", out TgTestWorld.Log log);
        using (world.Enter())
        {
            world.Rng.Reseed(15632, 1);
            mob_living_carbon_human bob = Dm.@new<mob_living_carbon_human>(locate(3, 3, 1));
            var hat = Dm.@new<obj_item_clothing_head_utility_hardhat>(locate(3, 3, 1));
            Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(hat, ITEM_SLOT_HEAD))));
            world.Step(2);
            float before = Dm.num(bob.get_brute_loss());
            var toolbox = Dm.@new<obj_item_storage_toolbox_mechanical>(locate(2, 2, 2));
            Waiting.NoSleep(toolbox.forceMove(locate(3, 3, 2)));
            world.Step(OpenSpaceTests.LandingTicks);
            Assert.Equal(before, Dm.num(bob.get_brute_loss()));

            foreach (Type tool in new[] { typeof(obj_item_wrench), typeof(obj_item_crowbar), typeof(obj_item_screwdriver), typeof(obj_item_weldingtool), typeof(obj_item_wirecutters), typeof(obj_item_storage_toolbox) })
            {
                var made = (atom)Dm.@new(tool, locate(2, 2, 1));
                Assert.True(Dm.truthy(made._listen_lookup?[COMSIG_ATOM_ON_Z_IMPACT]), tool.Name + " is a falling hazard");
            }
            Assert.Empty(log.Runtimes);
        }
    }
}
