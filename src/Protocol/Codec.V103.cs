namespace Anomaly.Protocol;

// Protocol version 103 (protocol.md section 107, DV890): the mob a mob rides (NetField.Mount), tg's buckled when it is a mob.
// - entity record: extension bit 6 (64) set: [varuint world id], never 0, never the entity itself
// - change record: [varuint world id], 0 when it rides none now
// The posture byte's buckled bit says whether a mob is buckled at all; this names the mob, which an object's host search
// (the client's DV573, by the tile) cannot tell from a passer-by on the carrier's tile.

public static partial class Codec
{
    private const byte EntityExtMount = 64;

    private static void WriteMount(ref WireWriter w, long mount, long id)
    {
        if (mount < 0 || mount != 0 && mount == id)
            throw Bad("a mount " + mount + " is negative or the rider itself");
        w.WriteVarUInt((ulong)mount);
    }

    private static long ReadMount(ref WireReader r, long id)
    {
        ulong mount = r.ReadVarUInt();
        if (mount > long.MaxValue || mount != 0 && (long)mount == id)
            throw Bad("a mount is out of range or the rider itself");
        return (long)mount;
    }
}
