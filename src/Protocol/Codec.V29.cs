namespace Anomaly.Protocol;

// Version 29 (the eye blur, MessagesV29.cs, protocol.md section 38): the private block's game plane.
//   flags bit 6: [tableref appearance] (a varuint (index << 1) | private, 0 for none)
//   version 110: then [varuint reference tick R] [animation] (Codec.V9.cs: the chains of the plane's filters, their start ticks counted
//   back from R, the latest of them; 0 tracks for none)

public static partial class Codec
{
    private const int OwnFlagGamePlane = 64;

    private static int MaxGamePlaneBytes(OwnBlock own) => 5 + 10 + MaxAnimationBytes(own.GamePlaneAnimation);

    private static void WriteGamePlane(ref WireWriter w, OwnBlock own)
    {
        WritePlainRef(ref w, own.GamePlane, true, Limits.MaxAppearanceTableEntries, "the game plane");
        EntityAnimation animation = own.GamePlane.IsNone ? null : own.GamePlaneAnimation;
        long reference = 0;
        if (animation?.Tracks != null)
            foreach (AnimationTrack t in animation.Tracks)
                if (t != null && t.StartTick > reference) reference = t.StartTick;
        w.WriteVarUInt((ulong)reference);
        WriteAnimation(ref w, animation, reference);
    }

    private static void ReadGamePlane(ref WireReader r, OwnBlock own)
    {
        own.GamePlaneChanged = true;
        own.GamePlane = ReadPlainRef(ref r, true, Limits.MaxAppearanceTableEntries, "the game plane");
        long reference = ReadNonNegativeLong(ref r, "the game plane's reference tick");
        own.GamePlaneAnimation = ReadAnimation(ref r, reference);
        if (own.GamePlane.IsNone && own.GamePlaneAnimation != null)
            throw Bad("an animation of no game plane");
    }
}
