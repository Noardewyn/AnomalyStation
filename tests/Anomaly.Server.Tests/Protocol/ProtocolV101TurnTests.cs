using Anomaly.Client.Shared;
using Anomaly.Core.Motion;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 101 (DV703): the own parameters' view turn round-trips after the pulled world id (bit 8), and the client eases to it once per ask.</summary>
public class ProtocolV101TurnTests
{
    [Fact]
    public void TheViewTurnRoundTrips()
    {
        foreach ((long pulling, byte seq, ushort yaw) in new[] { (0L, (byte)0, (ushort)0), (0L, (byte)1, (ushort)32768), (77L, (byte)255, (ushort)12345) })
        {
            var d = new Delta { Tick = 4, Own = new OwnBlock { HasMotion = true, Motion = MotionState.AtTile(5, 5, 1), Params = MotionParams.DefaultRun with { Pulling = pulling, TurnSeq = seq, TurnYaw = yaw } } };
            Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta back, out ProtocolError error), error.ToString());
            Assert.Equal((pulling, seq, seq == 0 ? (ushort)0 : yaw), (back.Own.Params.Pulling, back.Own.Params.TurnSeq, back.Own.Params.TurnYaw));
        }
    }

    [Fact]
    public void TheClientTurnsOncePerAskAndNotToTheAskFoundOnJoining()
    {
        var turn = new ViewTurn();
        Assert.Equal(1.0, turn.Step(3, 32768, 1.0, 0.016)); // found on joining: kept
        double yaw = 0;
        Assert.Equal(0.0, turn.Step(3, 32768, yaw, 0.016));
        // a new ask: south (compass 32768) is Godot's pi; eased there within about a third of a second, never overshooting
        double last = 0;
        for (int i = 0; i < 30; i++)
        {
            yaw = turn.Step(4, 32768, yaw, 1 / 60.0);
            Assert.True(Math.Abs(yaw) >= Math.Abs(last) - 1e-9);
            last = yaw;
        }
        Assert.Equal(Math.PI, Math.Abs(yaw), 3);
        Assert.False(turn.Turning);
        Assert.Equal(0.5, turn.Step(4, 32768, 0.5, 0.016)); // the same ask again: the mouse is free
    }
}
