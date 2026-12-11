using System.Linq;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// The owner's play test (2026-10-09), DV30: a click on a carbon's picture aims at the body part under the crosshair. tg draws a
// carbon from one image per body part (bodypart.dm's get_limb_icon: icon states "<limb id>_<zone>[_<gender>]", the hands
// "<limb id>_l_hand" and "_r_hand", from one of tg's limb files, LimbIcons); the part whose own image is opaque at tg's icon-x/icon-y
// of the click, the one drawn on top in the compositor's order (package T, slice T2), is the aimed zone, refined by tg's eyes, mouth and groin
// (slice T4a, BodyZoneMap). Clothing covers the parts but does not change which one is under the point.

/// <summary>Which body zone of a carbon's picture lies under a pixel of it.</summary>
public static class BodyZoneAim
{
    /// <summary>
    /// The zone of the body part drawn at tg's (<paramref name="iconX"/>, <paramref name="iconY"/>) of the picture of
    /// <paramref name="root"/> in direction <paramref name="dir"/>; None when no body part is there or the pixel is absent. The root's own
    /// transform (a lying body is turned about the icon's centre and moved) is undone for the point, so the parts are looked up where they
    /// were before tg turned them.
    /// </summary>
    public static AimZone ZoneAt(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, byte dir, byte iconX, byte iconY)
    {
        if (iconX == 0 || iconY == 0)
            return AimZone.None;
        return ZoneAtPixel(tables, compositor, root, dir, iconX, iconY);
    }

    /// <summary>
    /// <see cref="ZoneAt"/> at any pixel of the picture, in tg's icon coordinates not clamped to the icon square (a giant's turned picture
    /// reaches past it: icon-y 36 is the top of its head). Package T, slice T4a: the nine zones of <see cref="BodyZoneMap"/> (the eyes, the
    /// mouth and the groin included; <see cref="BodyZoneMap.LimbOf"/> gives the six-zone limb).
    /// </summary>
    public static AimZone ZoneAtPixel(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, byte dir, int iconX, int iconY)
        => ZoneAtPixel(tables, compositor, root, ZoneMap(tables, compositor, root, dir), iconX, iconY);

    /// <summary><see cref="ZoneAtPixel(IAppearanceSource, AppearanceCompositor, TableRef, byte, int, int)"/> with the frame's map already made (<see cref="ZoneMap"/>, a caller's cache).</summary>
    public static AimZone ZoneAtPixel(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, BodyZoneMap map, int iconX, int iconY)
    {
        if (map == null || tables == null || compositor == null || !TryBack(tables, compositor, root, out Affine back) || !TrySource(back, iconX, iconY, out int sourceX, out int sourceY))
            return AimZone.None;
        return map.At(sourceX, sourceY);
    }

    /// <summary>
    /// Package T, slice T4a: the zone map of <paramref name="root"/>'s picture in direction <paramref name="dir"/>: each body part composed once,
    /// the one drawn on top at each pixel of the untransformed icon square (slice T2's order), refined by tg's eyes, mouth and groin
    /// (<see cref="BodyZoneMap.Build"/>). A body part the body lacks (a head, an arm, a leg) gets its area from its own limb picture, taken from a body part
    /// the body has (<see cref="AbsentParts"/>): a missing part is no picture in the frame, but it is aimed at. Null when the picture has no
    /// body-part pictures (a simple mob, a silicon, a xenomorph). The caller keeps it per picture and frame.
    /// </summary>
    public static BodyZoneMap ZoneMap(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, byte dir)
    {
        if (tables == null || compositor == null || root.IsNone || !tables.TryGetAppearance(root, out AppearanceEntry entry))
            return null;
        List<TableRef> limbs = entry.OverlayCount == 0 ? new List<TableRef>() : Parts(tables, entry, LimbZone);
        if (limbs.Count == 0)
            return AuthoredMap(tables, compositor, entry, dir);
        const int side = BodyZoneMap.Side;
        var onTop = new AimZone[side * side]; // the untransformed icon square, (x - 1) + (y - 1) * side
        foreach (TableRef reference in limbs) // the one drawn on top first
        {
            if (!tables.TryGetAppearance(reference, out AppearanceEntry part) || !compositor.TryCompose(tables, reference, dir, 0, out ComposedRaster limb) || limb.Image == null)
                continue;
            AimZone zone = LimbZone(tables.ResolveResource(part.Icon), tables.ResolveString(part.IconState));
            for (int y = 1; y <= side; y++)
                for (int x = 1; x <= side; x++)
                    if (onTop[x - 1 + (y - 1) * side] == AimZone.None && OpaqueAt(limb, x, y))
                        onTop[x - 1 + (y - 1) * side] = zone;
        }
        return BodyZoneMap.Build(onTop, dir, AbsentParts(tables, compositor, limbs, dir));
    }

    /// <summary>
    /// ui-overhaul.md section 20 (anatomical focus): the zone of each pixel of <paramref name="picture"/> (the composed picture of
    /// <paramref name="root"/>, row-major from the top, the same pixels as its raster), the body part and region drawn there with the root's
    /// placement undone as <see cref="BodyMask"/> does; None where no body part is drawn or the pixel lies outside the icon square. Null when
    /// <paramref name="map"/> is null (no body parts). <paramref name="missing"/> marks the pixels of a lost body part's area (the map's IsAbsent),
    /// null with the zones. The caller keeps both per picture and frame.
    /// </summary>
    public static AimZone[] PictureZones(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, ComposedRaster picture, BodyZoneMap map, out bool[] missing)
    {
        missing = null;
        if (map == null || tables == null || compositor == null || picture?.Image == null || !TryBack(tables, compositor, root, out Affine back))
            return null;
        Raster image = picture.Image;
        var zones = new AimZone[image.Width * image.Height];
        missing = new bool[zones.Length]; // the area of a lost body part (BodyZoneMap.IsAbsent), by pixel as zones
        for (int fromBottom = 0; fromBottom < image.Height; fromBottom++)
            for (int col = 0; col < image.Width; col++)
                if (TrySource(back, col - picture.OriginX + 1, fromBottom - picture.OriginY + 1, out int sx, out int sy))
                {
                    int index = (image.Height - 1 - fromBottom) * image.Width + col;
                    zones[index] = map.At(sx, sy);
                    missing[index] = map.IsAbsent(sx, sy);
                }
        return zones;
    }

    /// <summary>
    /// Package T, slice T1 (docs/ai/specs/ui-overhaul.md section 8): the hit mask of a mob built from body-part pictures, for the pick: a
    /// raster of <paramref name="picture"/>'s size and origin (the composed picture of <paramref name="root"/> in direction
    /// <paramref name="dir"/>) whose alpha is 255 on the pixels that are drawn and where <see cref="ZoneAtPixel(IAppearanceSource, AppearanceCompositor, TableRef, byte, int, int)"/> finds a body part (the
    /// root's placement undone: a giant's or a lying body's parts reach past the icon square, a seated one's are raised), 0 elsewhere: clothes, hair, a backpack or a held item outside the body are not hit, a body part under clothes is. A missing part's area
    /// (<see cref="BodyZoneMap.IsAbsent"/>) is hit too, where nothing is drawn, once the body's own parts are drawn at all. Null when
    /// the picture has no body-part pictures (a simple mob, a silicon, a xenomorph): the whole picture is hit. Each body part is composed
    /// once; the caller keeps the mask per picture.
    /// </summary>
    public static Raster BodyMask(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, byte dir, ComposedRaster picture)
        => BodyMask(tables, compositor, root, picture, ZoneMap(tables, compositor, root, dir));

    /// <summary><see cref="BodyMask(IAppearanceSource, AppearanceCompositor, TableRef, byte, ComposedRaster)"/> from the frame's map already made (<see cref="ZoneMap"/>); null when it is null.</summary>
    public static Raster BodyMask(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, ComposedRaster picture, BodyZoneMap map)
    {
        if (map == null || tables == null || compositor == null || picture?.Image == null || !TryBack(tables, compositor, root, out Affine back))
            return null;
        Raster image = picture.Image;
        var mask = new Raster(image.Width, image.Height);
        // the body's own parts: a drawn pixel only, so a mob drawn see-through (invisible) is not hit where its parts are
        bool bodyDrawn = false;
        for (int fromBottom = 0; fromBottom < image.Height; fromBottom++)
            for (int col = 0; col < image.Width; col++)
            {
                int alpha = ((image.Height - 1 - fromBottom) * image.Width + col) * 4 + 3;
                if (image.Pixels[alpha] >= BillboardMath.PickAlpha && TrySource(back, col - picture.OriginX + 1, fromBottom - picture.OriginY + 1, out int sx, out int sy)
                    && map.At(sx, sy) != AimZone.None && !map.IsAbsent(sx, sy))
                {
                    mask.Pixels[alpha] = 255;
                    bodyDrawn = true;
                }
            }
        // a missing part has no picture, so its area is hit (as the picture would be, were the part there) only once the body is drawn at all
        if (bodyDrawn)
            for (int fromBottom = 0; fromBottom < image.Height; fromBottom++)
                for (int col = 0; col < image.Width; col++)
                {
                    int alpha = ((image.Height - 1 - fromBottom) * image.Width + col) * 4 + 3;
                    if (TrySource(back, col - picture.OriginX + 1, fromBottom - picture.OriginY + 1, out int sx, out int sy) && map.IsAbsent(sx, sy))
                        mask.Pixels[alpha] = 255;
                }
        return mask;
    }

    // The inverse of the root's placement in the world picture (AppearanceCompositor.TryRootPlacement: its transform, a lying body turned about
    // the icon's centre and moved, then its pixel_w and pixel_z, a body raised by a stool or a table), so the parts are looked up where they were
    // before the compositor moved them.
    private static bool TryBack(IAppearanceSource tables, AppearanceCompositor compositor, TableRef root, out Affine back)
    {
        back = Affine.Identity;
        return compositor.TryRootPlacement(tables, root, out Affine placement) && placement.TryInvert(out back);
    }

    // The pixel of the untransformed icon square under tg's (iconX, iconY) of the picture (back: TryBack's). The point is the centre of the picture's
    // pixel, and nearest sampling puts that point's source under it. Whether that pixel is inside the square is the map's (BodyZoneMap.At), whose
    // size is the picture's (a human's 32, a queen's 64).
    private static bool TrySource(Affine back, int iconX, int iconY, out int sourceX, out int sourceY)
    {
        (double x, double y) = back.Apply(iconX - 0.5, iconY - 0.5);
        sourceX = (int)Math.Floor(x) + 1;
        sourceY = (int)Math.Floor(y) + 1;
        return true;
    }

    // Package 6b: a picture of no body-part pictures (a xenomorph) takes the zones painted for its frame (AuthoredZoneMaps), null when none is painted.
    private static BodyZoneMap AuthoredMap(IAppearanceSource tables, AppearanceCompositor compositor, AppearanceEntry entry, byte dir)
    {
        if (entry.Icon.IsNone)
            return null;
        // DEVIATION(DVnew-3): the picture's unpainted pixels (a xenomorph's tails, spikes) are no hit area: only the painted zones are, the rest of the
        // picture is not aimed at (the shot goes through to what is behind it).
        string icon = tables.ResolveResource(entry.Icon), state = tables.ResolveString(entry.IconState);
        // The zone map is the root state's own picture, so its frame is the one the root state draws for the viewer's dir, by its own count: a
        // one-direction root is south from every side, and a diagonal on a four-direction root is its horizontal side (IconSheet's index rule). The
        // appearance's largest count only picks the billboard's dir, which can be diagonal when an overlay has eight directions.
        int own = compositor.StateDirections(icon, state);
        byte frame = own == 0 ? dir : ByondDir.FromIndex(ByondDir.Index(dir, own));
        AuthoredZoneMap map = PaintedZoneMaps.Current.Find(icon, state, frame);
        return map != null && map.IsPainted ? BodyZoneMap.FromAuthored(map) : null;
    }

    // The body-part overlays (zoneOf names a zone for them) of the picture, the one drawn on top first (package T, slice T2: the compositor's own order,
    // so where the legs overlap seen from the side the near leg tg draws over the far one is found; the list order alone found the far one).
    private static List<TableRef> Parts(IAppearanceSource tables, AppearanceEntry entry, Func<string, string, AimZone> zoneOf)
        => AppearanceCompositor.OverlaysOnTopFirst(tables, entry, overlay => zoneOf(tables.ResolveResource(overlay.Icon), tables.ResolveString(overlay.IconState)) != AimZone.None);

    // A body part: a picture from one of tg's limb files whose state names a zone (an item's "screwdriver_head" is not one).
    private static AimZone LimbZone(string resource, string state) => LimbIcons.IsLimbFile(resource) ? ZoneOfState(state) : AimZone.None;

    // The zones a body can lack and still be aimed at (ui-overhaul.md section 19): a missing chest is no body to aim at, so it is not one of them.
    private static readonly AimZone[] AbsentZones = { AimZone.Head, AimZone.LeftArm, AimZone.RightArm, AimZone.LeftLeg, AimZone.RightLeg };

    // DEVIATION(DV1078): tg's zone selector picks a lost limb's zone with no picture under the pointer; here the area is the limb picture the body's
    // other limb of its kind would have, or with none left the one of the chest's or head's file (tg has no picture of a stump, carbon_update_icons.dm).
    // The area of the body parts the body lacks, in the untransformed icon square (BodyZoneMap.Build's absentParts); null when none is found. A missing
    // part's picture is in the same limb file as a present part (its kind's first, see AbsentPicture), in the state that part would have with its zone
    // renamed, placed as the icon square draws it. Where a present part is drawn it keeps the pixel: BodyZoneMap.Build fills only the pixels no present part covers.
    private static AimZone[] AbsentParts(IAppearanceSource tables, AppearanceCompositor compositor, List<TableRef> limbs, byte dir)
    {
        var present = new List<(AimZone Zone, string Resource, string State)>();
        foreach (TableRef reference in limbs)
            if (tables.TryGetAppearance(reference, out AppearanceEntry part))
                present.Add((LimbZone(tables.ResolveResource(part.Icon), tables.ResolveString(part.IconState)), tables.ResolveResource(part.Icon), tables.ResolveString(part.IconState)));
        const int side = BodyZoneMap.Side;
        AimZone[] absent = null;
        foreach (AimZone missing in AbsentZones)
        {
            if (present.Exists(p => p.Zone == missing))
                continue;
            ComposedRaster picture = AbsentPicture(compositor, present, missing, dir);
            if (picture == null)
                continue;
            absent ??= new AimZone[side * side];
            for (int y = 1; y <= side; y++)
                for (int x = 1; x <= side; x++)
                    if (absent[x - 1 + (y - 1) * side] == AimZone.None && OpaqueAt(picture, x, y))
                        absent[x - 1 + (y - 1) * side] = missing;
        }
        return absent;
    }

    // The picture a missing part would be drawn with, at its frame in <paramref name="dir"/> from the file of a present part that can stand in for it: a
    // head from the chest (human_chest_m becomes human_head_m, the gender kept); an arm or a leg from the other limb of its kind, else from any other present
    // body part of the file (a body with no arm left gets its arms from the chest: human_chest_m gives the prefix, human_r_arm the state). The state must exist
    // in the file (IIcon.TryGetState, not the default state BYOND shows for a missing one): a body built otherwise gets no picture, so no area.
    private static ComposedRaster AbsentPicture(AppearanceCompositor compositor, List<(AimZone Zone, string Resource, string State)> present, AimZone missing, byte dir)
    {
        if (compositor.Library == null)
            return null;
        foreach ((AimZone zone, string resource, string state) in present.OrderBy(p => SameKind(p.Zone, missing) ? 0 : 1))
        {
            if (!CanStandIn(zone, missing))
                continue;
            string name = RenameZone(state, zone, missing);
            if (name != null && compositor.Library.TryGetIconNow(resource, out IIcon icon, out _) && icon.TryGetState(name, out IIconState frame))
                return new ComposedRaster { Image = frame.Get(ByondDir.Index(dir, frame.Dirs), frame.FrameAt(0)), OriginX = 0, OriginY = 0 };
        }
        return null;
    }

    private static bool CanStandIn(AimZone present, AimZone missing) => missing switch
    {
        AimZone.Head => present == AimZone.Chest,
        // an arm or a leg: any present body part of the file gives the prefix, and the other limb of its kind is tried first
        AimZone.LeftArm or AimZone.RightArm or AimZone.LeftLeg or AimZone.RightLeg => true,
        _ => false,
    };

    // The other limb of the missing part's kind: an arm for an arm, a leg for a leg.
    private static bool SameKind(AimZone present, AimZone missing) => missing switch
    {
        AimZone.LeftArm or AimZone.RightArm => present is AimZone.LeftArm or AimZone.RightArm,
        AimZone.LeftLeg or AimZone.RightLeg => present is AimZone.LeftLeg or AimZone.RightLeg,
        _ => false,
    };

    // The name tg's body part states give a zone ("human_" + name, with _m or _f after it for a head and a chest); null for a zone with none.
    private static string ZoneName(AimZone zone) => zone switch
    {
        AimZone.Head => "head",
        AimZone.Chest => "chest",
        AimZone.LeftArm => "l_arm",
        AimZone.RightArm => "r_arm",
        AimZone.LeftLeg => "l_leg",
        AimZone.RightLeg => "r_leg",
        _ => null,
    };

    // The state with the zone's name swapped for the other one: "human_l_arm" to "human_r_arm", "human_chest_m" to "human_head_m". The gender suffix is kept
    // for a head only (tg draws the head and the chest by gender, is_dimorphic; its arms and legs have none: "human_chest_m" to "human_r_arm"). Null when the state does not end in the zone's name
    // ("human_l_hand" is an arm's hand, not its arm).
    private static string RenameZone(string state, AimZone from, AimZone to)
    {
        string name = ZoneName(from), target = ZoneName(to);
        if (string.IsNullOrEmpty(state) || name == null || target == null)
            return null;
        int stem = state.EndsWith("_m", StringComparison.Ordinal) || state.EndsWith("_f", StringComparison.Ordinal) ? state.Length - 2 : state.Length;
        string body = state.Substring(0, stem);
        if (!body.EndsWith("_" + name, StringComparison.Ordinal))
            return null;
        return body.Substring(0, body.Length - name.Length) + target + (to == AimZone.Head ? state.Substring(stem) : "");
    }

    /// <summary>
    /// D183: the limb of the HUD's health doll (<paramref name="doll"/>, tg's <c>/atom/movable/screen/healthdoll</c>, one overlay per
    /// limb: <c>"head0"</c>, <c>"l_arm3"</c>, ...) drawn at tg's (<paramref name="iconX"/>, <paramref name="iconY"/>) of a click on it;
    /// None when no limb is there.
    /// </summary>
    public static AimZone DollZoneAt(IAppearanceSource tables, AppearanceCompositor compositor, TableRef doll, byte iconX, byte iconY)
    {
        if (tables == null || compositor == null || doll.IsNone || iconX == 0 || iconY == 0 || !tables.TryGetAppearance(doll, out AppearanceEntry entry))
            return AimZone.None;
        return Search(tables, compositor, entry, 2, iconX, iconY, (_, state) => DollZoneOfState(state));
    }

    /// <summary>
    /// Slice T5c (the eyes and the mouth on the health doll): the doll's <paramref name="limb"/> (<see cref="DollZoneAt"/>)
    /// at tg's (<paramref name="iconX"/>, <paramref name="iconY"/>) refined on the head by tg's own pixels of the zone selector (screen_objects.dm,
    /// <c>get_zone_at</c>): the eyes rows 25 to 27, columns 15 to 17, and columns 14 and 18 on row 26; the mouth rows 23 and 24, columns 15 to 17.
    /// For an item used on the doll and its hover pictures; the ctrl-click grasp takes the limb itself (tg's <c>get_bodypart</c> has no eyes or mouth).
    /// </summary>
    public static AimZone DollFaceAt(AimZone limb, int iconX, int iconY)
    {
        if (limb != AimZone.Head)
            return limb;
        if (iconX >= 15 && iconX <= 17 && (iconY == 23 || iconY == 24))
            return AimZone.Mouth;
        if (iconY == 26 && iconX >= 14 && iconX <= 18 || iconY >= 25 && iconY <= 27 && iconX >= 15 && iconX <= 17)
            return AimZone.Eyes;
        return AimZone.Head;
    }

    /// <summary>The zone a health doll limb state names (<c>"head3"</c>, <c>"r_legDEAD"</c>, <see cref="HealthZones.TryParseState"/>), None for any other state.</summary>
    public static AimZone DollZoneOfState(string state)
        => HealthZones.TryParseState(state, out ZoneState zone) ? zone.Zone switch
        {
            "head" => AimZone.Head,
            "chest" => AimZone.Chest,
            "l_arm" => AimZone.LeftArm,
            "r_arm" => AimZone.RightArm,
            "l_leg" => AimZone.LeftLeg,
            "r_leg" => AimZone.RightLeg,
            _ => AimZone.None,
        } : AimZone.None;

    // zoneOf: the zone of an overlay from its icon resource and its state, None for a picture that is no body part. The part drawn on top at the pixel wins.
    private static AimZone Search(IAppearanceSource tables, AppearanceCompositor compositor, AppearanceEntry entry, byte dir, int iconX, int iconY, Func<string, string, AimZone> zoneOf)
    {
        if (entry.OverlayCount == 0)
            return AimZone.None;
        foreach (TableRef reference in Parts(tables, entry, zoneOf))
        {
            if (Opaque(tables, compositor, reference, dir, iconX, iconY) && tables.TryGetAppearance(reference, out AppearanceEntry part))
                return zoneOf(tables.ResolveResource(part.Icon), tables.ResolveString(part.IconState));
        }
        return AimZone.None;
    }

    private static bool Opaque(IAppearanceSource tables, AppearanceCompositor compositor, TableRef reference, byte dir, int iconX, int iconY)
    {
        return compositor.TryCompose(tables, reference, dir, 0, out ComposedRaster composed) && composed.Image != null && OpaqueAt(composed, iconX, iconY);
    }

    private static bool OpaqueAt(ComposedRaster composed, int iconX, int iconY)
    {
        Raster image = composed.Image;
        int col = composed.OriginX + iconX - 1;
        int fromBottom = composed.OriginY + iconY - 1;
        if (col < 0 || col >= image.Width || fromBottom < 0 || fromBottom >= image.Height)
            return false;
        int row = image.Height - 1 - fromBottom;
        return image.Pixels[(row * image.Width + col) * 4 + 3] >= BillboardMath.PickAlpha;
    }

    /// <summary>The zone a body part icon state names (<c>human_head_m</c>, <c>human_chest_f</c>, <c>human_l_arm</c>, <c>human_r_hand</c>, ...), None for any other state.</summary>
    public static AimZone ZoneOfState(string state)
    {
        if (string.IsNullOrEmpty(state))
            return AimZone.None;
        if (state.EndsWith("_m", StringComparison.Ordinal) || state.EndsWith("_f", StringComparison.Ordinal))
            state = state.Substring(0, state.Length - 2);
        if (state.EndsWith("_head", StringComparison.Ordinal)) return AimZone.Head;
        if (state.EndsWith("_chest", StringComparison.Ordinal)) return AimZone.Chest;
        if (state.EndsWith("_l_arm", StringComparison.Ordinal) || state.EndsWith("_l_hand", StringComparison.Ordinal)) return AimZone.LeftArm;
        if (state.EndsWith("_r_arm", StringComparison.Ordinal) || state.EndsWith("_r_hand", StringComparison.Ordinal)) return AimZone.RightArm;
        if (state.EndsWith("_l_leg", StringComparison.Ordinal)) return AimZone.LeftLeg;
        if (state.EndsWith("_r_leg", StringComparison.Ordinal)) return AimZone.RightLeg;
        return AimZone.None;
    }
}
