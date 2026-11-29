using System.Text;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 101 (docs/ai/specs/protocol.md section 102): a window action too long for an Action goes as its params' JSON in
/// UiActPart messages; each part round-trips, the parts put back together give the params, and a part or params out of range is refused.
/// (The whole path through the real server: Integration/InstrumentImportGameplayTests.)
/// </summary>
public class ProtocolV101UiActPartTests
{
    [Fact]
    public void ALongActsPartsRoundTripAndGiveBackItsParams()
    {
        UiValue parameters = UiValue.ObjectOf(("entry", UiValue.Of(string.Concat(Enumerable.Repeat("Привет, C-E-G/2\n", 600)))));
        List<byte[]> parts = Codec.EncodeUiActParts(3, "submit", parameters);
        Assert.True(parts.Count > 1);
        var body = new List<byte>();
        foreach (byte[] bytes in parts)
        {
            Assert.True(bytes.Length <= Limits.MaxUiActPartMessageBytes);
            Assert.True(Codec.TryDecode(bytes, out UiActPart part, out ProtocolError error), error.ToString());
            Assert.Equal((3, "submit", body.Count), (part.Window, part.Action, part.Offset));
            Assert.Equal(bytes, Codec.Encode(part));
            body.AddRange(part.Bytes);
        }
        Assert.Equal(parameters.ToJson(), Codec.DecodeUiActParams(body.ToArray())!.ToJson());
    }

    [Fact]
    public void APartOrParamsOutOfRangeAreRefused()
    {
        byte[] json = Encoding.UTF8.GetBytes("{\"a\":1}");
        Assert.Throws<ProtocolException>(() => Codec.Encode(new UiActPart(0, "submit", json.Length, 0, json)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new UiActPart(1, "", json.Length, 0, json)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new UiActPart(1, "submit", json.Length, json.Length, json)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new UiActPart(1, "submit", Limits.MaxUiActLongBytes + 1, 0, json)));
        Assert.Throws<ProtocolException>(() => Codec.EncodeUiActParts(1, "submit", UiValue.ObjectOf(("t", UiValue.Of(new string('x', Limits.MaxUiActLongBytes))))));
        byte[] good = Codec.Encode(new UiActPart(1, "submit", json.Length, 0, json));
        Assert.False(Codec.TryDecode(good.AsSpan(0, good.Length - 1), out UiActPart _, out _));
        Assert.False(Codec.TryDecode(good.Concat(new byte[] { 0 }).ToArray(), out UiActPart _, out _));

        Assert.Null(Codec.DecodeUiActParams(Encoding.UTF8.GetBytes("[1,2]"))); // not an object
        Assert.Null(Codec.DecodeUiActParams(Encoding.UTF8.GetBytes("{\"a\":")));
        string deep = string.Concat(Enumerable.Repeat("{\"a\":", Limits.MaxUiDepth + 1)) + "1" + new string('}', Limits.MaxUiDepth + 1);
        Assert.Null(Codec.DecodeUiActParams(Encoding.UTF8.GetBytes(deep)));
    }
}
