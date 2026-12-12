using Anomaly.Client.Shared.Play;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 114 (DV1358; docs/ai/specs/protocol.md section 118): a light's pulse bit round trips, a light flags byte past it is
/// refused, and the client's pulse follows the reconnaissance platform's two loops (alpha 255 to 150 in 2 s, scale 1 to 1.25 in 3 s, then
/// 0.75 to 1.25).
/// </summary>
public class ProtocolV114Tests
{
    [Fact]
    public void TheVersionIsAtLeast114() => Assert.True(ProtocolVersion.Current >= 114);

    private static MapGrid Grid(bool pulse)
    {
        MapGrid grid = Msg.FlatMap(1, 1);
        grid.FlagRuns.Add(new TurfRun(1, 0));
        grid.BaseLightRuns.Add(new TurfRun(1, 0));
        grid.Starlight = new LightState(4f, 2f, 0xC81919FFu, true, 360f, 0, 1f, 0.5f, 0f, 2, Pulse: pulse);
        return grid;
    }

    [Fact]
    public void ALightsPulseRoundTripsAndABitPastItIsRefused()
    {
        byte[] pulsing = Codec.Encode(Grid(true));
        Assert.True(Codec.TryDecode(pulsing, out MapGrid back, out ProtocolError error), error.ToString());
        Assert.True(back.Starlight.Pulse);
        Assert.True(back.Starlight.On);
        Assert.False(back.Starlight.Flicker);
        Assert.True(Codec.TryDecode(Codec.Encode(Grid(false)), out MapGrid still, out _));
        Assert.False(still.Starlight.Pulse);

        byte[] plain = Codec.Encode(Grid(false));
        Assert.Equal(plain.Length, pulsing.Length);
        int flags = Enumerable.Range(0, plain.Length).Single(i => plain[i] != pulsing[i]); // the flags byte alone differs
        Assert.Equal(9, pulsing[flags]); // on, and bit 3
        pulsing[flags] |= 16;
        Assert.False(Codec.TryDecode(pulsing, out MapGrid _, out _));
    }

    [Fact]
    public void ThePulseFollowsTheTablesTwoLoops()
    {
        Assert.Equal(1, LightPulse.Brightness(0), 6);
        Assert.Equal(150.0 / 255.0, LightPulse.Brightness(2), 6); // the alpha's low after 2 s
        Assert.Equal(1, LightPulse.Brightness(4), 6); // and back at 255 after 4 s
        Assert.Equal(1, LightPulse.Scale(0), 6);
        Assert.Equal(1.25, LightPulse.Scale(3), 6); // the first leg grows to 1.25
        Assert.Equal(0.75, LightPulse.Scale(6), 6); // then shrinks to 0.75
        Assert.Equal(1.25, LightPulse.Scale(9), 6);
        Assert.True(LightPulse.Scale(1.4) < LightPulse.Scale(1.6), "the first leg grows");
        for (double t = 0; t < 20; t += 0.05)
        {
            Assert.InRange(LightPulse.Brightness(t), 150.0 / 255.0 - 1e-9, 1 + 1e-9);
            Assert.InRange(LightPulse.Scale(t), 0.75 - 1e-9, 1.25 + 1e-9);
        }
    }
}
