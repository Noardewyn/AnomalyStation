namespace Anomaly.Protocol;

// Version 112 (MessagesV112.cs, docs/ai/specs/protocol.md section 116):
//
//   MinimapBlips (server to client, State): [u8 id = 43] [varuint z] [count]
//     ([varuint x] [varuint y] [string icon] [string state] [u8 large 0|1] [string name])...
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    /// <summary>Encodes a <see cref="MinimapBlipsMessage"/> for the State channel.</summary>
    public static byte[] Encode(MinimapBlipsMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        long bound = 1 + 5 + 5 + (long)message.Blips.Count
            * (5 + 5 + 5 + Limits.MaxMinimapBlipIconBytes + 5 + Limits.MaxMinimapBlipStateBytes + 1 + 5 + Limits.MaxMinimapBlipNameBytes);
        return EncodeToArray(bound, (Span<byte> buffer) => Encode(message, buffer));
    }

    private static int Encode(MinimapBlipsMessage m, Span<byte> destination)
    {
        if (m.Z is < 1 or > Limits.MaxMapLevels)
            throw Bad("a MinimapBlips level outside the map");
        var w = new WireWriter(destination);
        w.WriteMessageId(MessageId.MinimapBlips);
        w.WriteVarUInt((ulong)m.Z);
        w.WriteCount(m.Blips.Count, Limits.MaxMinimapBlips);
        foreach (MinimapBlip blip in m.Blips)
        {
            if (blip.X is < 1 or > Limits.MaxMapSize || blip.Y is < 1 or > Limits.MaxMapSize)
                throw Bad("a MinimapBlips blip outside the map");
            w.WriteVarUInt((ulong)blip.X);
            w.WriteVarUInt((ulong)blip.Y);
            w.WriteString(blip.Icon, Limits.MaxMinimapBlipIconBytes);
            w.WriteString(blip.State, Limits.MaxMinimapBlipStateBytes);
            w.WriteByte(blip.Large ? (byte)1 : (byte)0);
            w.WriteString(blip.Name, Limits.MaxMinimapBlipNameBytes);
        }
        return Finish(ref w, Limits.MaxOutboundMessageBytes);
    }

    /// <summary>Decodes a <see cref="MinimapBlipsMessage"/>: a level and blips on the map.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out MinimapBlipsMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.MinimapBlips, Limits.MaxOutboundMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            var m = new MinimapBlipsMessage { Z = ReadRanged(ref r, 1, Limits.MaxMapLevels, "a MinimapBlips level") };
            int count = r.ReadCount(Limits.MaxMinimapBlips, 6);
            for (int i = 0; i < count; i++)
            {
                int x = ReadRanged(ref r, 1, Limits.MaxMapSize, "a MinimapBlips blip's x");
                int y = ReadRanged(ref r, 1, Limits.MaxMapSize, "a MinimapBlips blip's y");
                string icon = r.ReadString(Limits.MaxMinimapBlipIconBytes);
                string state = r.ReadString(Limits.MaxMinimapBlipStateBytes);
                byte large = r.ReadByte();
                if (large > 1)
                    throw Bad("a MinimapBlips blip's large flag is not 0 or 1");
                m.Blips.Add(new MinimapBlip(x, y, icon, state, large == 1, r.ReadString(Limits.MaxMinimapBlipNameBytes)));
            }
            r.ExpectEnd();
            value = m;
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
