namespace Anomaly.Protocol;

// Protocol version 102 (protocol.md section 106): a pipe's gas colour (NetField.GasColour).
// - entity record: extension bit 5 (32) set: [varuint colour], never 0
// - change record: [varuint colour], 0 when the pipe has none now
// A colour is 0x01RRGGBB: bit 24 marks it, so black (an empty pipenet, tg's COLOR_BLACK) is not "none".

public static partial class Codec
{
    private const byte EntityExtGasColour = 32;

    private static void WriteGasColour(ref WireWriter w, uint colour)
    {
        if (colour != 0 && (colour & 0xFF000000u) != 0x01000000u)
            throw Bad("a gas colour is not 0x01RRGGBB");
        w.WriteVarUInt(colour);
    }

    private static uint ReadGasColour(ref WireReader r)
    {
        ulong colour = r.ReadVarUInt();
        if (colour != 0 && (colour & 0xFFFFFFFFFF000000ul) != 0x01000000ul)
            throw Bad("a gas colour is not 0x01RRGGBB");
        return (uint)colour;
    }
}
