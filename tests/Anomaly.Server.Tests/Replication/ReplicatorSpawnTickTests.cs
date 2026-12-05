using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Replication;

/// <summary>
/// A spawn record's LastMoveTick (replication.md: the tick in which X, Y or Z last changed, or the entity appeared) is the tick a thing that
/// never moves was made, in the tick it is made and in any later record: the blob carpet (DV916) rises only the tiles made in the last half
/// second by it, and an older tile a client only now gets (a late join here) keeps its old tick.
/// </summary>
public class ReplicatorSpawnTickTests
{
    [Fact]
    public void AThingMadeNowSpawnsWithTheTickItWasMadeAndKeepsItForALateJoiner()
    {
        V2Run run = V2Run.Quiet(size: 14, cellSweep: 100000);
        SessionView alice = run.Connect("Alice", run.In(() => Dm.@new<mob>(run.Turf(3, 3))));
        // the world as the replicator found it appeared at its attach, long before anything made later
        long attach = run.World.World.Tick;

        obj box = run.In(() => Dm.@new<obj>(run.Turf(5, 5)));
        run.Step();
        long made = run.World.World.Tick;
        Assert.True(made > attach);
        EntityState spawned = Wire.DecodeDelta(run.LastFrame).Spawned.Single(e => e.Id == box.dm_id);
        Assert.Equal(made, spawned.LastMoveTick);
        Assert.True(alice.Replica.TryGet(box.dm_id, out ReplicaEntity seen));
        Assert.Equal(made, seen.State.LastMoveTick);

        // two seconds on, a player who joins now gets the box with the tick it was made, not the tick he joined
        for (int i = 0; i < 40; i++)
            run.Step();
        SessionView bob = run.Connect("Bob", run.In(() => Dm.@new<mob>(run.Turf(4, 4))));
        Assert.True(bob.Replica.Tick - made >= 40);
        Assert.True(bob.Replica.TryGet(box.dm_id, out ReplicaEntity late));
        Assert.Equal(made, late.State.LastMoveTick);
        // and the things that were there before anything was made carry a tick no later than that
        Assert.All(Wire.DecodeSnapshot(bob.Bytes[1]).Entities.Where(e => e.Id < box.dm_id && e.Id != alice.Avatar.dm_id), e => Assert.True(e.LastMoveTick <= made));
    }
}
