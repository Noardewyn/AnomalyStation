using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 102 (DV822): a pipe's gas colour in a spawn and a change, checked (0 none, 0x01RRGGBB otherwise, black included), and the
/// replica keeps it.
/// </summary>
public class ProtocolV102GasColourTests
{
    private const uint Plasma = 0x01FFC0CBu, Black = 0x01000000u;

    [Fact]
    public void AGasColourRoundTripsInASpawnAndAChangeAndIsChecked()
    {
        Snapshot s = Msg.Snapshot(10, 0, 0, new[] { "/obj/machinery/atmospherics/pipe/smart" }, Msg.State(4, 0, 3, 8) with { GasColour = Black });
        Assert.True(Codec.TryDecode(Codec.Encode(s), out Snapshot back, out ProtocolError error), error.ToString());
        Assert.Equal(Black, back.Entities[0].GasColour);
        Assert.True(Codec.TryDecode(Codec.Encode(Msg.Snapshot(10, 0, 0, new[] { "/obj/item" }, Msg.State(4, 0, 3, 8))), out Snapshot plain, out error), error.ToString());
        Assert.Equal(0u, plain.Entities[0].GasColour);

        foreach (uint colour in new[] { Plasma, Black, 0u })
        {
            Delta d = Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.GasColour, GasColour = colour } });
            Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta got, out error), error.ToString());
            Msg.AssertEqual(d, got);
            Assert.Equal(colour, got.Changed[0].GasColour);
        }
        Assert.Throws<ProtocolException>(() => Codec.Encode(Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.GasColour, GasColour = 0x00FFC0CBu } })));
        Assert.Throws<ProtocolException>(() => Codec.Encode(Msg.Snapshot(10, 0, 0, new[] { "/obj/item" }, Msg.State(4, 0, 3, 8) with { GasColour = 0xFF000000u })));
    }

    [Fact]
    public void TheReplicaKeepsAPipesGasColour()
    {
        var world = new ReplicaWorld();
        world.Apply(Msg.FlatMap(16, 16));
        world.Apply(Msg.Snapshot(10, 0, 0, new[] { "/obj/machinery/atmospherics/pipe/smart" }, Msg.State(4, 0, 3, 8) with { GasColour = Black }));
        world.Apply(Msg.Delta(11, changed: new[] { new EntityChange { Id = 4, Mask = NetField.GasColour, GasColour = Plasma } }));
        Assert.True(world.TryGet(4, out ReplicaEntity e));
        Assert.Equal(Plasma, e.State.GasColour);
        world.Apply(Msg.Delta(12, changed: new[] { new EntityChange { Id = 4, Mask = NetField.GasColour, GasColour = 0 } }));
        Assert.True(world.TryGet(4, out e));
        Assert.Equal(0u, e.State.GasColour);
    }
}
