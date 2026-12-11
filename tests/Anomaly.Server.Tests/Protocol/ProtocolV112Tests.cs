using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 112 (D430 question 2, docs/ai/specs/protocol.md section 116): tg's minimap blips.</summary>
public class ProtocolV112Tests
{
    [Fact]
    public void TheBlipsRoundTrip()
    {
        var m = new MinimapBlipsMessage { Z = 2 };
        m.Blips.Add(new MinimapBlip(1, 255, "icons/ui_icons/minimap/map_blips_large.dmi", "nuke_on", true, "nuclear fission explosive"));
        m.Blips.Add(new MinimapBlip(40, 7, "icons/ui_icons/minimap/map_blips.dmi", "syndicate", false, "Operative"));
        m.Blips.Add(new MinimapBlip(2, 2, null, null, false, null));
        byte[] bytes = Codec.Encode(m);
        Assert.Equal(MessageId.MinimapBlips, (MessageId)bytes[0]);
        Assert.True(Codec.TryDecode(bytes, out MinimapBlipsMessage decoded, out ProtocolError error), error.ToString());
        Assert.Equal(2, decoded.Z);
        Assert.Equal(m.Blips[0], decoded.Blips[0]);
        Assert.Equal(m.Blips[1], decoded.Blips[1]);
        Assert.Equal(bytes, Codec.Encode(decoded));
        Assert.True(Codec.TryDecode(Codec.Encode(new MinimapBlipsMessage { Z = 1 }), out MinimapBlipsMessage empty, out _));
        Assert.Empty(empty.Blips);
    }

    [Fact]
    public void ABlipOffTheMapABadFlagOrATrailingByteIsRefused()
    {
        var off = new MinimapBlipsMessage { Z = 1 };
        off.Blips.Add(new MinimapBlip(0, 5, "i", "s", false, "x"));
        Assert.Throws<ProtocolException>(() => Codec.Encode(off));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new MinimapBlipsMessage { Z = Limits.MaxMapLevels + 1 }));

        var one = new MinimapBlipsMessage { Z = 1 };
        one.Blips.Add(new MinimapBlip(5, 5, "", "", true, "a"));
        byte[] bytes = Codec.Encode(one);
        byte[] flag = (byte[])bytes.Clone();
        flag[7] = 2; // [id][z][count][x][y][icon ""][state ""][large]
        Assert.False(Codec.TryDecode(flag, out MinimapBlipsMessage _, out _));
        Assert.False(Codec.TryDecode([.. bytes, 0], out MinimapBlipsMessage _, out _));
        Assert.False(Codec.TryDecode(bytes.AsSpan(0, bytes.Length - 1), out MinimapBlipsMessage _, out _));
    }
}
