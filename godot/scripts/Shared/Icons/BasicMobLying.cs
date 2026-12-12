using Anomaly.Client.Shared.Maptext;
using Anomaly.Client.Shared.World;
using Anomaly.Core.DmShim;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Icons;

// DEVIATION(DV1082): engine-free. A dead basic mob is sent lying on its side (ReplicatedFields.WirePosture); tg never turns a basic mob's
// picture (rotate_on_lying is FALSE for living mobs, living_defines.dm:80), so the client turns it by the posture's angle, as tg's
// update_transform turns a lying carbon. A dead basic mob whose picture is not taller than wide is drawn standing as it is (DrawnPosture).

/// <summary>The picture of a dead basic mob, turned on its side (DEVIATION(DV1082)).</summary>
public static class BasicMobLying
{
    private const string BasicPrefix = "/mob/living/basic/";

    /// <summary>
    /// <paramref name="look"/> as a copy turned on its side (<see cref="Turned"/>, in <paramref name="insets"/>) when a basic mob is drawn turned: it
    /// is <paramref name="turnable"/> (a mob, not drawn flat) and its posture says it lies limp. Otherwise <paramref name="look"/> itself.
    /// </summary>
    public static TableRef TurnedLook(VisInsets insets, IAppearanceSource tables, TableRef look, string typePath, byte posture, bool turnable)
    {
        int angle = turnable ? TurnOf(typePath, posture) : 0;
        if (angle == 0 || !tables.TryGetAppearance(look, out AppearanceEntry body))
            return look;
        return insets.WithTransform(look, Turned(body.Transform, angle));
    }

    /// <summary>
    /// The posture a mob is drawn and picked with. A dead basic mob (<see cref="IsLimpLying"/>) lies only when <paramref name="tall"/> says its picture
    /// is taller than wide; otherwise it is drawn standing, the posture main sends it (its picture is then not turned). <paramref name="tall"/> is
    /// asked only for such a mob.
    /// </summary>
    public static byte DrawnPosture(string typePath, byte posture, Func<bool> tall)
        => IsLimpLying(typePath, posture) && !tall()
            ? PostureBits.Encode(false, 0, incorporeal: PostureBits.IsIncorporeal(posture), buckled: PostureBits.IsBuckled(posture))
            : posture;

    /// <summary>True for a basic mob that lies limp: a dead one (the wire's "not conscious", <see cref="PostureBits.Limp"/>).</summary>
    public static bool IsLimpLying(string typePath, byte posture)
        => typePath != null && typePath.StartsWith(BasicPrefix, StringComparison.Ordinal) && PostureBits.IsLying(posture) && PostureBits.IsLimp(posture);

    /// <summary>
    /// True when <paramref name="picture"/> is taller than it is wide, by the bounds of its drawn (not fully clear) pixels. A picture with no
    /// drawn pixel is not tall.
    /// </summary>
    public static bool IsTall(Raster picture)
        => WorldMaptextPlacement.OpaqueBounds(picture) is MaskBounds bounds && bounds.Y1 - bounds.Y0 > bounds.X1 - bounds.X0;

    /// <summary>
    /// <see cref="IsTall"/> of the picture <paramref name="compositor"/> draws for <paramref name="look"/> facing <paramref name="dir"/> at
    /// <paramref name="seconds"/>: the picture after its own transform. False when the look draws nothing; null while one of its icons is still
    /// loading (IconLibrary.Background), when the answer is not known yet and must not be remembered.
    /// </summary>
    public static bool? IsTallPicture(AppearanceCompositor compositor, IAppearanceSource tables, TableRef look, byte dir, double seconds)
    {
        int misses = compositor.Library.PendingMisses;
        if (compositor.TryCompose(tables, look, dir, seconds, out ComposedRaster composed))
            return IsTall(composed.Image);
        return compositor.Library.PendingMisses != misses ? null : false;
    }

    /// <summary>
    /// The angle (90 or 270) a basic mob's picture is turned by, or 0 when it is not turned: not a basic mob (carbons are turned by the server's own
    /// transform), not lying, or lying but not limp. Limp is the wire's "not conscious": a live knocked-down basic mob (a cat) keeps tg's picture.
    /// </summary>
    private static int TurnOf(string typePath, byte posture)
        => IsLimpLying(typePath, posture) ? PostureBits.LyingAngle(posture) : 0;

    /// <summary>
    /// The transform (BYOND's six components) of a picture with <paramref name="transform"/> (null: none) turned <paramref name="angle"/> degrees
    /// clockwise by tg's <c>matrix.Turn</c>: the picture's own transform first, then the turn, so a scaled picture stays scaled.
    /// </summary>
    public static float[] Turned(float[] transform, int angle)
    {
        matrix turned = transform is { Length: 6 } t ? Dm.matrix(t[0], t[1], t[2], t[3], t[4], t[5]) : Dm.matrix();
        turned.Turn(angle);
        return new[] { turned.a, turned.b, turned.c, turned.d, turned.e, turned.f };
    }
}
