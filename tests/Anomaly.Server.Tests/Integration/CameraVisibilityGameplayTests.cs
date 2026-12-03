using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The camera net follows what hides a tile, through the real server: Alice is made the AI; a camera looks along a corridor through an
/// airlock. With the airlock closed the tile behind it is static in her client's camera masks; the airlock opens and the tile is clear;
/// it closes and the static comes back (set_opacity's SScameras.update_visibility, lighting_atom.dm:88).
/// </summary>
public class CameraVisibilityGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    [Fact]
    public void The_AIs_camera_view_loses_and_regains_the_tile_behind_an_airlock_as_it_closes_and_opens()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15151, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var human = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(10);
        int bootRuntimes = w.World.RuntimeErrorCount;
        Do(w, () =>
        {
            (get_area(locate(10, 10, 1)) as area).requires_power = FALSE; // the room has no APC
            Waiting.NoSleep(human.forceMove(locate(6, 6, 1)));
        });
        w.Run(Second);
        // tg's admin Make AI, where she stands
        Do(w, () => Waiting.Detach(human.AIize(human.client, FALSE)));
        w.Run(2 * Second);
        var ai = w.MobOf(alice) as mob_living_silicon_ai;
        Assert.NotNull(ai);
        var (camera, door) = In(w, () =>
        {
            ai.builtInCamera?.toggle_cam(null, 0); // only the corridor's camera sees
            return (Dm.@new<obj_machinery_camera>(locate(4, 12, 1)), Dm.@new<obj_machinery_door_airlock>(locate(8, 12, 1)));
        });
        Do(w, () => ai.eyeobj.setLoc(locate(10, 12, 1)));
        w.Run(2 * Second);
        ReplicaWorld sees = alice.Session.Replica;
        Assert.NotEmpty(sees.StaticChunks);
        Assert.False(sees.IsObscured(6, 12, 1), "the camera sees the corridor before the airlock");
        Assert.True(sees.IsObscured(10, 12, 1), "the closed airlock hides the tile behind it");

        Do(w, () => Waiting.Detach(door.open()));
        w.Run(2 * Second);
        Assert.False(In(w, () => Dm.truthy(door.opacity)));
        Assert.False(sees.IsObscured(10, 12, 1), "the open airlock lets the camera see the tile");

        Do(w, () => Waiting.Detach(door.close()));
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.truthy(door.opacity)));
        Assert.True(sees.IsObscured(10, 12, 1), "closed again, the tile is static");
        output.WriteLine($"camera {In(w, () => camera.c_tag)}; static chunks {sees.StaticChunks.Count}");
        Assert.True(bootRuntimes == w.World.RuntimeErrorCount, w.Err.ToString());
    }
}
