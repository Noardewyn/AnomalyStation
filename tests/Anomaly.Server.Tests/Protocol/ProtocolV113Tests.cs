using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 113 (D430 question 2, docs/ai/specs/protocol.md section 117): tg's minimap display as a window and its mouse.</summary>
public class ProtocolV113Tests
{
    private static MinimapDisplayMessage Display()
    {
        var m = new MinimapDisplayMessage { Open = true, Z = 2, Floor = 1, CanDraw = true, ActiveTool = 1, Width = 4, Height = 3 };
        m.Blips.Add(new MinimapDisplayBlip(10, -4, 5, 2, "icons/ui_icons/minimap/map_blips.dmi", "syndicate", false, "Operative", 3));
        m.Blips.Add(new MinimapDisplayBlip(0, 0, 0, 0, null, null, true, null, 0));
        m.Labels.Add(new MinimapDisplayLabel(6, 2, "Armory"));
        m.Colours.Add(0xFF0000FF);
        m.DrawingRuns.Add(new TurfRun(5, 0));
        m.DrawingRuns.Add(new TurfRun(2, 1));
        m.DrawingRuns.Add(new TurfRun(5, 0));
        return m;
    }

    [Fact]
    public void TheDisplayRoundTrips()
    {
        MinimapDisplayMessage m = Display();
        byte[] bytes = Codec.Encode(m);
        Assert.Equal(MessageId.MinimapDisplay, (MessageId)bytes[0]);
        Assert.True(Codec.TryDecode(bytes, out MinimapDisplayMessage decoded, out ProtocolError error), error.ToString());
        Assert.Equal((true, 2, 1, true, 1, 4, 3), (decoded.Open, decoded.Z, decoded.Floor, decoded.CanDraw, decoded.ActiveTool, decoded.Width, decoded.Height));
        Assert.Equal(m.Blips, decoded.Blips);
        Assert.Equal(m.Labels, decoded.Labels);
        Assert.Equal(m.Colours, decoded.Colours);
        Assert.Equal(bytes, Codec.Encode(decoded));

        byte[] close = Codec.Encode(new MinimapDisplayMessage());
        Assert.Equal(2, close.Length);
        Assert.True(Codec.TryDecode(close, out MinimapDisplayMessage closed, out _));
        Assert.False(closed.Open);
    }

    [Fact]
    public void ADisplayOutOfItsRangesOrWithShortRunsIsRefused()
    {
        MinimapDisplayMessage tool = Display();
        tool.ActiveTool = Limits.MinimapDisplayTools + 1;
        Assert.Throws<ProtocolException>(() => Codec.Encode(tool));
        MinimapDisplayMessage wide = Display();
        wide.Width = Limits.MaxMinimapDisplaySide + 1;
        Assert.Throws<ProtocolException>(() => Codec.Encode(wide));
        MinimapDisplayMessage shortRuns = Display();
        shortRuns.DrawingRuns.RemoveAt(2);
        Assert.Throws<ProtocolException>(() => Codec.Encode(shortRuns));
        MinimapDisplayMessage badColour = Display();
        badColour.DrawingRuns[1] = new TurfRun(2, 2);
        Assert.Throws<ProtocolException>(() => Codec.Encode(badColour));

        byte[] bytes = Codec.Encode(Display());
        Assert.False(Codec.TryDecode([.. bytes, 0], out MinimapDisplayMessage _, out _));
        Assert.False(Codec.TryDecode(bytes.AsSpan(0, bytes.Length - 1), out MinimapDisplayMessage _, out _));
        byte[] open = (byte[])bytes.Clone();
        open[1] = 2;
        Assert.False(Codec.TryDecode(open, out MinimapDisplayMessage _, out _));
    }

    [Fact]
    public void TheInputRoundTripsAndAnUnknownKindIsRefused()
    {
        foreach (MinimapInputKind kind in Enum.GetValues<MinimapInputKind>())
        {
            var m = new MinimapInputMessage(kind, -3, Limits.MaxMinimapDisplaySide, kind == MinimapInputKind.Click);
            byte[] bytes = Codec.Encode(m);
            Assert.Equal(MessageId.MinimapInput, (MessageId)bytes[0]);
            Assert.True(Codec.TryDecode(bytes, out MinimapInputMessage decoded, out ProtocolError error), error.ToString());
            Assert.Equal(m, decoded);
        }
        Assert.Throws<ProtocolException>(() => Codec.Encode(new MinimapInputMessage((MinimapInputKind)9, 0, 0, false)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new MinimapInputMessage(MinimapInputKind.Drag, Limits.MaxMinimapDisplaySide + 1, 0, false)));
        byte[] good = Codec.Encode(new MinimapInputMessage(MinimapInputKind.Press, 1, 1, false));
        byte[] kind0 = (byte[])good.Clone();
        kind0[1] = 0;
        Assert.False(Codec.TryDecode(kind0, out MinimapInputMessage _, out _));
        Assert.False(Codec.TryDecode([.. good, 0], out MinimapInputMessage _, out _));
    }
}
