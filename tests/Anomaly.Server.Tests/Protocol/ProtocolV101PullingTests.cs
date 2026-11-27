using Anomaly.Core.Motion;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 101 (DV533): the own parameters' pulled world id round-trips after the handhold flags byte (bit 4), and a negative one is refused.</summary>
public class ProtocolV101PullingTests
{
    [Fact]
    public void ThePulledWorldIdRoundTrips()
    {
        foreach (long pulling in new[] { 0L, 1L, 123456789012L })
        {
            var d = new Delta { Tick = 4, Own = new OwnBlock { HasMotion = true, Motion = MotionState.AtTile(5, 5, 1), Params = MotionParams.DefaultRun with { SteersByHandhold = true, Pulling = pulling } } };
            Assert.True(Codec.TryDecode(Codec.Encode(d), out Delta back, out ProtocolError error), error.ToString());
            Assert.Equal((pulling, true), (back.Own.Params.Pulling, back.Own.Params.SteersByHandhold));
        }
        var bad = new Delta { Tick = 4, Own = new OwnBlock { HasMotion = true, Motion = MotionState.AtTile(5, 5, 1), Params = MotionParams.DefaultRun with { Pulling = -1 } } };
        Assert.Throws<ProtocolException>(() => Codec.Encode(bad));
    }
}
