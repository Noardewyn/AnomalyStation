using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A connected player standing on a mass driver is thrown its whole range (tg's drive: throw_at the edge of the map, drive_range tiles),
/// not one tile: the player's own capsule must ride the throw.
/// </summary>
public class MassDriverGameplayTests(ITestOutputHelper output)
{
    [Fact]
    public void AMassDriverThrowsAConnectedPlayerItsWholeRange()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 31, TimeoutSteps = 2000 }, strict: false);
        var p = w.Join("Bob");
        var me = w.MobOf(p);
        obj_machinery_mass_driver driver;
        using (w.World.Enter())
        {
            ADD_TRAIT(me, TRAIT_GODMODE, "test");
            Waiting.NoSleep(me.AddElement(typeof(datum_element_forced_gravity), 1, TRUE)); // the toy room is in space: stand as on a station floor
            for (int x = 2; x <= 30; x++)
                for (int y = 8; y <= 12; y++)
                {
                    var floor = (turf_open)Waiting.NoSleep(locate(x, y, 1).ChangeTurf(typeof(turf_open_indestructible), flags: CHANGETURF_NO_AREA_CHANGE));
                    floor.air = SSair.parse_gas_string(AIRLESS_ATMOS) as datum_gas_mixture; // no wind off the room's edge
                }
            Waiting.NoSleep(me.forceMove(locate(4, 10, 1)));
            driver = Dm.@new<obj_machinery_mass_driver>(locate(4, 10, 1));
            Waiting.NoSleep(driver.setDir(EAST));
        }
        w.Run(20);
        using (w.World.Enter())
        {
            Assert.Equal((4f, 10f), (me.x, me.y));
            Waiting.Detach(driver.drive());
        }
        var path = new List<string>();
        for (int i = 0; i < 80; i++)
        {
            w.Run(1);
            using (w.World.Enter())
                path.Add(Dm.str(me.x) + (me.throwing != null ? "t" : ""));
        }
        output.WriteLine(string.Join(" ", path));
        using (w.World.Enter())
            Assert.True(me.x - 4 >= 8, $"the player flew only {me.x - 4} tiles: {string.Join(" ", path)}");
    }
}
