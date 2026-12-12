namespace Anomaly.Protocol;

// Version 113 (MessagesV113.cs, docs/ai/specs/protocol.md section 117):
//
//   MinimapDisplay (server to client, State): [u8 id = 44] [u8 open 0|1], and when open:
//     [varuint z] [varuint floor] [u8 can draw 0|1] [u8 active tool] [varuint width] [varuint height]
//     [count] ([varint pixel w] [varint pixel z] [varuint x] [varuint y] [string icon] [string state] [u8 large 0|1] [string name] [varuint layer])...
//     [count] ([varint pixel w] [varint pixel z] [string text])...
//     [count] ([u32 colour])... [runs over width * height: (varuint count, varuint value)...]
//   MinimapInput (client to server, State): [u8 id = 45] [u8 kind] [varint x] [varint y] [u8 right 0|1]
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    /// <summary>Encodes a <see cref="MinimapDisplayMessage"/> for the State channel.</summary>
    public static byte[] Encode(MinimapDisplayMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        long bound = 2 + 5 * 4 + 2 + 5 + (long)message.Blips.Count
            * (10 + 10 + 5 + 5 + 5 + Limits.MaxMinimapBlipIconBytes + 5 + Limits.MaxMinimapBlipStateBytes + 1 + 5 + Limits.MaxMinimapBlipNameBytes + 5)
            + 5 + (long)message.Labels.Count * (10 + 10 + 5 + Limits.MaxMinimapLabelBytes)
            + 5 + (long)message.Colours.Count * 4 + 5 + (long)message.DrawingRuns.Count * 10;
        return EncodeToArray(bound, (Span<byte> buffer) => Encode(message, buffer));
    }

    private static int Encode(MinimapDisplayMessage m, Span<byte> destination)
    {
        var w = new WireWriter(destination);
        w.WriteMessageId(MessageId.MinimapDisplay);
        w.WriteByte(m.Open ? (byte)1 : (byte)0);
        if (!m.Open)
        {
            if (m.Z != 0 || m.Blips.Count > 0 || m.Labels.Count > 0 || m.Colours.Count > 0 || m.DrawingRuns.Count > 0)
                throw Bad("a closed MinimapDisplay with a picture");
            return Finish(ref w, Limits.MaxOutboundMessageBytes);
        }
        if (m.Z is < 1 or > Limits.MaxMapLevels || m.Floor is < 0 or > Limits.MaxMapLevels || m.ActiveTool is < 0 or > Limits.MinimapDisplayTools
            || m.Width is < 1 or > Limits.MaxMinimapDisplaySide || m.Height is < 1 or > Limits.MaxMinimapDisplaySide)
            throw Bad("a MinimapDisplay outside its ranges");
        w.WriteVarUInt((ulong)m.Z);
        w.WriteVarUInt((ulong)m.Floor);
        w.WriteByte(m.CanDraw ? (byte)1 : (byte)0);
        w.WriteByte((byte)m.ActiveTool);
        w.WriteVarUInt((ulong)m.Width);
        w.WriteVarUInt((ulong)m.Height);
        w.WriteCount(m.Blips.Count, Limits.MaxMinimapBlips);
        foreach (MinimapDisplayBlip blip in m.Blips)
        {
            if (Math.Abs(blip.PixelW) > Limits.MaxMinimapDisplaySide || Math.Abs(blip.PixelZ) > Limits.MaxMinimapDisplaySide
                || blip.X is < 0 or > Limits.MaxMapSize || blip.Y is < 0 or > Limits.MaxMapSize || blip.Layer is < 0 or > Limits.MaxMinimapDisplayLayer)
                throw Bad("a MinimapDisplay blip outside its ranges");
            w.WriteVarInt(blip.PixelW);
            w.WriteVarInt(blip.PixelZ);
            w.WriteVarUInt((ulong)blip.X);
            w.WriteVarUInt((ulong)blip.Y);
            w.WriteString(blip.Icon, Limits.MaxMinimapBlipIconBytes);
            w.WriteString(blip.State, Limits.MaxMinimapBlipStateBytes);
            w.WriteByte(blip.Large ? (byte)1 : (byte)0);
            w.WriteString(blip.Name, Limits.MaxMinimapBlipNameBytes);
            w.WriteVarUInt((ulong)blip.Layer);
        }
        w.WriteCount(m.Labels.Count, Limits.MaxMinimapBlips);
        foreach (MinimapDisplayLabel label in m.Labels)
        {
            if (Math.Abs(label.PixelW) > Limits.MaxMinimapDisplaySide || Math.Abs(label.PixelZ) > Limits.MaxMinimapDisplaySide)
                throw Bad("a MinimapDisplay label outside its ranges");
            w.WriteVarInt(label.PixelW);
            w.WriteVarInt(label.PixelZ);
            w.WriteString(label.Text, Limits.MaxMinimapLabelBytes);
        }
        w.WriteCount(m.Colours.Count, Limits.MaxMinimapDrawingColours);
        foreach (uint colour in m.Colours)
            w.WriteUInt32(colour);
        WriteValueRuns(ref w, m.DrawingRuns, m.PixelCount, m.Colours.Count, "minimap drawing");
        return Finish(ref w, Limits.MaxOutboundMessageBytes);
    }

    /// <summary>Decodes a <see cref="MinimapDisplayMessage"/>: a close, or a display inside its ranges whose drawing runs cover its picture.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out MinimapDisplayMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.MinimapDisplay, Limits.MaxOutboundMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            var m = new MinimapDisplayMessage { Open = ReadFlag(ref r, "a MinimapDisplay's open flag") };
            if (m.Open)
            {
                m.Z = ReadRanged(ref r, 1, Limits.MaxMapLevels, "a MinimapDisplay level");
                m.Floor = ReadRanged(ref r, 0, Limits.MaxMapLevels, "a MinimapDisplay floor");
                m.CanDraw = ReadFlag(ref r, "a MinimapDisplay's drawing flag");
                m.ActiveTool = r.ReadByte();
                if (m.ActiveTool > Limits.MinimapDisplayTools)
                    throw Bad("a MinimapDisplay's unknown tool");
                m.Width = ReadRanged(ref r, 1, Limits.MaxMinimapDisplaySide, "a MinimapDisplay's width");
                m.Height = ReadRanged(ref r, 1, Limits.MaxMinimapDisplaySide, "a MinimapDisplay's height");
                int blips = r.ReadCount(Limits.MaxMinimapBlips, 10);
                for (int i = 0; i < blips; i++)
                {
                    int pixelW = ReadPixel(ref r), pixelZ = ReadPixel(ref r);
                    int x = ReadRanged(ref r, 0, Limits.MaxMapSize, "a MinimapDisplay blip's x");
                    int y = ReadRanged(ref r, 0, Limits.MaxMapSize, "a MinimapDisplay blip's y");
                    string icon = r.ReadString(Limits.MaxMinimapBlipIconBytes);
                    string state = r.ReadString(Limits.MaxMinimapBlipStateBytes);
                    bool large = ReadFlag(ref r, "a MinimapDisplay blip's large flag");
                    string name = r.ReadString(Limits.MaxMinimapBlipNameBytes);
                    int layer = ReadRanged(ref r, 0, Limits.MaxMinimapDisplayLayer, "a MinimapDisplay blip's layer");
                    m.Blips.Add(new MinimapDisplayBlip(pixelW, pixelZ, x, y, icon, state, large, name, layer));
                }
                int labels = r.ReadCount(Limits.MaxMinimapBlips, 3);
                for (int i = 0; i < labels; i++)
                {
                    int pixelW = ReadPixel(ref r), pixelZ = ReadPixel(ref r);
                    m.Labels.Add(new MinimapDisplayLabel(pixelW, pixelZ, r.ReadString(Limits.MaxMinimapLabelBytes)));
                }
                int colours = r.ReadCount(Limits.MaxMinimapDrawingColours, 4);
                for (int i = 0; i < colours; i++)
                    m.Colours.Add(r.ReadUInt32());
                ReadValueRuns(ref r, m.DrawingRuns, m.PixelCount, colours, "minimap drawing");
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

    /// <summary>Encodes a <see cref="MinimapInputMessage"/> for the State channel.</summary>
    public static byte[] Encode(MinimapInputMessage message)
        => EncodeToArray(1 + 1 + 10 + 10 + 1, (Span<byte> buffer) => Encode(message, buffer));

    private static int Encode(MinimapInputMessage m, Span<byte> destination)
    {
        if (m.Kind is < MinimapInputKind.Press or > MinimapInputKind.Close || Math.Abs(m.X) > Limits.MaxMinimapDisplaySide
            || Math.Abs(m.Y) > Limits.MaxMinimapDisplaySide)
            throw Bad("a MinimapInput outside its ranges");
        var w = new WireWriter(destination);
        w.WriteMessageId(MessageId.MinimapInput);
        w.WriteByte((byte)m.Kind);
        w.WriteVarInt(m.X);
        w.WriteVarInt(m.Y);
        w.WriteByte(m.Right ? (byte)1 : (byte)0);
        return Finish(ref w, Limits.MaxInboundMessageBytes);
    }

    /// <summary>Decodes a <see cref="MinimapInputMessage"/>: a known kind and a pixel inside the display's range.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out MinimapInputMessage value, out ProtocolError error)
    {
        value = default;
        if (!Begin(message, MessageId.MinimapInput, Limits.MaxInboundMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            byte kind = r.ReadByte();
            if (kind < (byte)MinimapInputKind.Press || kind > (byte)MinimapInputKind.Close)
                throw Bad("a MinimapInput of an unknown kind");
            int x = ReadPixel(ref r), y = ReadPixel(ref r);
            bool right = ReadFlag(ref r, "a MinimapInput's right flag");
            r.ExpectEnd();
            value = new MinimapInputMessage((MinimapInputKind)kind, x, y, right);
            return true;
        }
        catch (ProtocolException e)
        {
            value = default;
            error = e.Error;
            return false;
        }
    }

    private static int ReadPixel(ref WireReader r)
    {
        long pixel = r.ReadVarInt();
        if (pixel < -Limits.MaxMinimapDisplaySide || pixel > Limits.MaxMinimapDisplaySide)
            throw Bad("a minimap display pixel outside its range");
        return (int)pixel;
    }

    private static bool ReadFlag(ref WireReader r, string what)
    {
        byte flag = r.ReadByte();
        if (flag > 1)
            throw Bad(what + " is not 0 or 1");
        return flag == 1;
    }
}
