namespace Anomaly.Protocol;

// Version 111 (MessagesV111.cs, docs/ai/specs/protocol.md section 115):
//
//   PointerIcon (server to client, State): [u8 id = 42] [string icon, at most Limits.MaxPointerIconPathBytes, the null string for none]
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    /// <summary>Encodes a <see cref="PointerIconMessage"/> for the State channel.</summary>
    public static byte[] Encode(PointerIconMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var bytes = new byte[Limits.MaxPointerIconBytes];
        var w = new WireWriter(bytes);
        w.WriteMessageId(MessageId.PointerIcon);
        w.WriteString(string.IsNullOrEmpty(message.Icon) ? null : message.Icon, Limits.MaxPointerIconPathBytes); // none is the null string
        return bytes.AsSpan(0, Finish(ref w, Limits.MaxPointerIconBytes)).ToArray();
    }

    /// <summary>Decodes a <see cref="PointerIconMessage"/>.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out PointerIconMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.PointerIcon, Limits.MaxPointerIconBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            string icon = r.ReadString(Limits.MaxPointerIconPathBytes);
            if (icon != null && icon.Length == 0)
                throw Bad("a PointerIcon of an empty string (none is the null string)"); // decodes and encodes back to the same bytes
            r.ExpectEnd();
            value = new PointerIconMessage(icon ?? string.Empty);
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }
}
