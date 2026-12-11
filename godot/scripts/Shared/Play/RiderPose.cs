using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// DEVIATION(DV890): tg draws a mob riding a mob by pixel offsets in the carrier's 2D plane (riding.dm:177: the rider's pixel_z, its layer by
// the carrier's dir). In 3D the rider's picture stands at its carrier's drawn spot (PoseSource), its 32-pixel frame raised as tg raises it,
// and, on a human (the fireman carry, the piggyback), on the carrier's back side whichever way he is seen from: tg's layer puts the rider
// behind a carrier facing the viewer and over one facing away, which in 3D is a place behind the carrier along his facing.
// Engine-free: compiled into the tests too.

/// <summary>Where a mob riding a mob (its mount, protocol version 103) is drawn on it (DV890).</summary>
public static class RiderPose
{
    /// <summary>
    /// The piggyback rider's place behind the carrier, in pixels of the picture: tg's offset of a rider on an east or west facing carrier
    /// (<c>/datum/component/riding/creature/human</c>, riding_mob.dm:293: -6 and 6), kept behind him whichever way he faces.
    /// </summary>
    public const int PiggybackBackPixels = 6;

    /// <summary>
    /// A body carried over the shoulders is centred on the carrier (tg's x offset 0) but drawn behind his front (tg's layer below a carrier
    /// facing the viewer): one pixel behind him, enough for the depth.
    /// </summary>
    public const int CarriedBackPixels = 1;

    /// <summary>Whether <paramref name="mountType"/> is a human, whose riders (the fireman carry, the piggyback) ride on his back.</summary>
    public static bool OnBack(string mountType)
        => mountType != null && mountType.StartsWith("/mob/living/carbon/human", StringComparison.Ordinal);

    /// <summary>
    /// How many pixels of its picture the rider's lowest drawn row is raised over the mount's lowest drawn row: tg places the rider's frame
    /// its <paramref name="pixelY"/> (a lying body's -6) plus its <paramref name="pixelZ"/> (the riding offset: 12 carried, 8 on the back)
    /// above the mount's frame, and each picture is drawn with its lowest drawn row on the floor (its <paramref name="riderTrimRows"/> and
    /// <paramref name="mountTrimRows"/> clear rows under it).
    /// </summary>
    public static int LiftPixels(int riderTrimRows, int mountTrimRows, int pixelY, int pixelZ)
        => riderTrimRows - mountTrimRows + pixelY + pixelZ;

    /// <summary>
    /// The rider's ground offset on a human mount, in pixels east and north: behind a carrier facing <paramref name="dir"/> (the rider's dir is
    /// his, tg's riding turns it), <see cref="CarriedBackPixels"/> for a body lying across his shoulders, <see cref="PiggybackBackPixels"/> for one
    /// upright on his back. (0, 0) for no direction.
    /// </summary>
    public static (float East, float North) Back(byte dir, bool lying)
    {
        float back = lying ? CarriedBackPixels : PiggybackBackPixels;
        float east = (dir & 4) != 0 ? -1f : (dir & 8) != 0 ? 1f : 0f;
        float north = (dir & 1) != 0 ? -1f : (dir & 2) != 0 ? 1f : 0f;
        float length = MathF.Sqrt(east * east + north * north);
        return length == 0f ? (0f, 0f) : (east / length * back, north / length * back);
    }

    /// <summary>
    /// How many pixels a standing mob's picture is raised by its own <paramref name="pixelZ"/> (tg's <c>add_offsets</c> z: a stool's sitter 4,
    /// a bar stool's 7, a plastic chair's 2, chair.dm:336, :376, :649). The picture is composed with that offset in it, then dropped to the
    /// floor by its <paramref name="trimRows"/> clear rows, which took the offset away again: it is given back, never more than the rows
    /// dropped (a picture drawn at the tile scale is not dropped and keeps its offset), and never below the floor.
    /// </summary>
    public static int SeatLiftPixels(int pixelZ, int trimRows) => Math.Clamp(pixelZ, 0, Math.Max(0, trimRows));

    /// <summary>The mob <paramref name="rider"/>'s state names as its mount (version 103), when the posture says it is buckled; 0 for none.</summary>
    public static long MountId(in EntityState rider) => PostureBits.IsBuckled(rider.Posture) && rider.Mount != rider.Id ? rider.Mount : 0;
}
