using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Replication;
using Anomaly.Server.Tests.Integration;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Replication;

/// <summary>
/// A spawn record's LastMoveTick with the interest on (M10 slice C), on a real server and a real client: a thing made long ago that comes
/// into a client's interest as its player walks up to it spawns there with the tick it was made (long ago), and a thing made in view spawns
/// with the tick it is made, so the blob carpet (DV916) can tell a tile that just grew from one the client only now sees.
/// </summary>
public class ReplicatorSpawnTickInterestTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static turf Floor(RealHeadlessWorld w, int x, int y) => In(w, () => Enumerable.Range(0, 6)
        .SelectMany(r => Enumerable.Range(-r, 2 * r + 1).SelectMany(dx => Enumerable.Range(-r, 2 * r + 1).Select(dy => locate(x + dx, y + dy, 1) as turf)))
        .First(t => t is turf_open and not turf_open_space && !Dm.truthy(t.density)));

    [Fact]
    public void AnOldThingComingIntoInterestKeepsItsOldTickAndAThingMadeInViewSpawnsWithItsOwn()
    {
        using var w = new RealHeadlessWorld(config: new ServerConfig
        {
            Seed = 10501, RoomWidth = 64, RoomHeight = 64, RoomLayout = TestRoomLayout.Classic, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        }, interest: new InterestOptions { FarTiles = 8, FarLeaveTiles = 0 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        mob aliceMob = w.MobOf(alice);
        ReplicaWorld sees = alice.Session.Replica;
        var spawned = new Dictionary<long, EntityState>();
        sees.Spawned += e => spawned[e.Id] = e.State;

        turf here = Floor(w, 8, 8), far = Floor(w, 56, 56);
        In(w, () => Waiting.NoSleep(aliceMob.forceMove(here)));
        w.Run(Second);
        obj old = In(w, () => Dm.@new<obj>(far));
        long oldMade = w.World.Tick + 1; // made between ticks: the next tick's read finds it
        w.Run(3 * Second); // past the window, and the far thing out of her interest all along
        Assert.False(spawned.ContainsKey(old.dm_id), "the test needs the far thing out of Alice's interest at first");

        // she walks up to it: it comes into her interest now, made long before
        In(w, () => Waiting.NoSleep(aliceMob.forceMove(Floor(w, 54, 54))));
        for (int i = 0; i < 2 * Second && !spawned.ContainsKey(old.dm_id); i++)
            w.Run(1);
        Assert.True(spawned.ContainsKey(old.dm_id), "the old thing reached Alice's client");
        Assert.True(w.World.Tick - oldMade > 2 * Second);
        Assert.Equal(oldMade, spawned[old.dm_id].LastMoveTick);

        // a thing made beside her now spawns in her client with the tick it was made
        obj fresh = In(w, () => Dm.@new<obj>(Floor(w, 55, 54)));
        long freshMade = w.World.Tick + 1; // made between ticks: the next tick's read finds it
        for (int i = 0; i < Second && !spawned.ContainsKey(fresh.dm_id); i++)
            w.Run(1);
        Assert.True(spawned.ContainsKey(fresh.dm_id), "the new thing reached Alice's client");
        Assert.Equal(freshMade, spawned[fresh.dm_id].LastMoveTick);
    }
}
