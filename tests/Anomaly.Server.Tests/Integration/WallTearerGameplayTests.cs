using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A mook (wall_tearer element) on a real server attacks a rock beside it, as its AI does: it tears the rock open in three stages,
/// the rock is mined away to its floor, and the tearing stops there without a runtime.
/// </summary>
public class WallTearerGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void A_mook_tears_a_rock_down_to_its_floor_and_stops()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 71, TimeoutSteps = 9000 });
        var runtimes = new List<string>();
        Action<Exception> sink = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.Message); sink?.Invoke(e); };
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(10);
        (var mook, int x, int y, int z) = In(w, () =>
        {
            foreach (int dir in new[] { EAST, WEST, NORTH, SOUTH })
                if (get_step(me, dir) is turf_open t && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density)))
                {
                    (int, int, int) cell = ((int)t.x, (int)t.y, (int)t.z); // a changed turf is a new one
                    Waiting.NoSleep(t.ChangeTurf(typeof(turf_closed_mineral_iron)));
                    var m = Dm.@new<mob_living_basic_mining_mook>(get_turf(me));
                    m.ai_controller = null; // the test makes the attack the AI would
                    return (m, cell.Item1, cell.Item2, cell.Item3);
                }
            throw new Xunit.Sdk.XunitException("no open tile beside Alice");
        });
        w.Run(Second);
        In(w, () => Waiting.Detach(mook.melee_attack(locate(x, y, z))));
        w.Run(10 * Second);
        Assert.True(In(w, () => locate(x, y, z) is turf_open), "the rock was not torn down");
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }
}
