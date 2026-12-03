using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 103 (DV890): the mob a mob rides in a spawn and a change, checked (0 none, never the rider itself), and the replica keeps it.
/// </summary>
public class ProtocolV103MountTests
{
    private const string Human = "/mob/living/carbon/human";

    [Fact]
    public void AMountRoundTripsInASpawnAndAChangeAndIsChecked()
    {
        Snapshot s = Msg.Snapshot(10, 0, 0, new[] { Human }, Msg.State(4, 0, 3, 8) with { Mount = 5 });
        Assert.True(Codec.TryDecode(Codec.Encode(s), out Snapshot back, out ProtocolError error), error.ToString());
        Assert.Equal(5, back.Entities[0].Mount);
        Assert.True(Codec.TryDecode(Codec.Encode(Msg.Snapshot(10, 0, 0, new[] { Human }, Msg.State(4, 0, 3, 8))), out Snapshot plain, out error), error.ToString());
        Assert.Equal(0, plain.Entities[0].Mount);

        foreach (long mount in new[] { 5L, 1L << 40, 0L })
        {
            Delta d = Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.Mount, Mount = mount } });
            Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta got, out error), error.ToString());
            Msg.AssertEqual(d, got);
            Assert.Equal(mount, got.Changed[0].Mount);
        }
        Assert.Throws<ProtocolException>(() => Codec.Encode(Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.Mount, Mount = 4 } })));
        Assert.Throws<ProtocolException>(() => Codec.Encode(Msg.Snapshot(10, 0, 0, new[] { Human }, Msg.State(4, 0, 3, 8) with { Mount = 4 })));
        Assert.Throws<ProtocolException>(() => Codec.Encode(Msg.Snapshot(10, 0, 0, new[] { Human }, Msg.State(4, 0, 3, 8) with { Mount = -1 })));
    }

    [Fact]
    public void TheReplicaKeepsTheMobARiderRides()
    {
        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        world.Apply(Msg.Snapshot(10, 0, 0, new[] { Human }, Msg.State(4, 0, 3, 8) with { Mount = 5 }));
        Assert.True(world.TryGet(4, out ReplicaEntity e));
        Assert.Equal(5, e.State.Mount);
        world.Apply(Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.Mount, Mount = 0 } }));
        Assert.True(world.TryGet(4, out e));
        Assert.Equal(0, e.State.Mount);
    }
}
