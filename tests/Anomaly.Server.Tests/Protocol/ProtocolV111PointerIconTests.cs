using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 111 (MessagesV111.cs): tg's mouse pointer icon of the own client.</summary>
public class ProtocolV111PointerIconTests
{
    [Fact]
    public void The_pointer_icon_is_carried_and_a_bad_one_is_refused()
    {
        var pointer = new PointerIconMessage("icons/effects/mouse_pointers/weapon_pointer.dmi");
        byte[] bytes = Codec.Encode(pointer);
        Assert.True(Codec.TryDecode(bytes, out PointerIconMessage read, out ProtocolError error), error.ToString());
        Assert.Equal(pointer, read);
        Assert.Equal(bytes, Codec.Encode(read));

        // none is the null string, one byte after the id; an explicit empty string does not decode (it would not encode back the same)
        byte[] none = Codec.Encode(PointerIconMessage.None);
        Assert.Equal(new byte[] { (byte)MessageId.PointerIcon, 0 }, none);
        Assert.True(Codec.TryDecode(none, out read, out _));
        Assert.Equal(PointerIconMessage.None, read);
        Assert.False(Codec.TryDecode(new byte[] { (byte)MessageId.PointerIcon, 1 }, out PointerIconMessage _, out _));

        Assert.Throws<ProtocolException>(() => Codec.Encode(new PointerIconMessage(new string('a', Limits.MaxPointerIconPathBytes + 1))));
        Assert.False(Codec.TryDecode(bytes.Append((byte)0).ToArray(), out PointerIconMessage _, out _));
        Assert.False(Codec.TryDecode(bytes[..^1], out PointerIconMessage _, out _));
    }
}
