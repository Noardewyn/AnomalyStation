using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// Package T, slice T4a (docs/ai/specs/ui-overhaul.md section 8, DV30): the zone of every pixel of a body picture, the eyes, the mouth and the groin
// included. tg's own regions are those of its targeting doll (screen_objects.dm, /atom/movable/screen/zone_sel/proc/get_zone_at), whose doll is the
// human sprite seen from the front: on it the head is drawn in rows 23 to 29 and columns 12 to 20, and get_zone_at's eyes are rows 25 to 27, columns
// 15 to 17 (14 to 18 on row 26), its mouth rows 23 and 24, columns 15 to 17, its groin rows 10 to 13. Here they are placed relative to the head and
// the chest as they are drawn in the frame, so a short, a tall or a non-human body keeps them on its face and hips. Hands and feet are no regions:
// nothing in tg reads its precise hand and foot zones as a selected zone, so they stay part of the arm and the leg.
// Package 6b: a picture that tg draws as one image (a xenomorph) has its zones painted by hand (AuthoredZoneMaps); the same map type serves both.

/// <summary>
/// The zone of each pixel of a body picture's untransformed icon square in one frame (tg's icon coordinates, 1 to <see cref="Width"/> and
/// 1 to <see cref="Height"/> from the lower left): the body part drawn on top there, refined by tg's eyes, mouth and groin. Made once per picture
/// and frame (<see cref="BodyZoneAim.ZoneMap"/>); a click or a look is then a lookup.
/// </summary>
public sealed class BodyZoneMap
{
    /// <summary>The icon square's side of a human body picture (tg's 32 pixels).</summary>
    public const int Side = AppearanceCompositor.DefaultIconSize;

    // tg's get_zone_at, relative to the head's top row t and middle column c: the eyes t-4 to t-2 (and c-2, c+2 on t-3), the mouth t-6 and t-5
    private const int EyesTop = 2, EyesBottom = 4, EyeLine = 3, MouthTop = 5, MouthBottom = 6;

    // tg's groin: the chest's lowest four rows (get_zone_at's rows 10 to 13)
    private const int GroinRows = 4;

    // A head shorter than this (its rows, top to bottom) has no room for a mouth and two eye lines: it stays head, with no face derived
    private const int MinFaceRows = 5;

    private readonly AimZone[] _zones;

    // The pixels whose zone is a missing body part's (no picture is drawn there), null when the body has none missing
    private readonly bool[] _absent;

    private BodyZoneMap(AimZone[] zones, int width, int height, bool[] absent)
    {
        (_zones, Width, Height, _absent) = (zones, width, height, absent);
    }

    /// <summary>The icon square's width in pixels (32 for a human).</summary>
    public int Width { get; }

    /// <summary>The icon square's height in pixels.</summary>
    public int Height { get; }

    /// <summary>The zone at tg's (<paramref name="x"/>, <paramref name="y"/>) of the untransformed icon square; None outside it or where no body part is drawn.</summary>
    public AimZone At(int x, int y) => x >= 1 && x <= Width && y >= 1 && y <= Height ? _zones[Index(x, y)] : AimZone.None;

    /// <summary>Whether the zone at (<paramref name="x"/>, <paramref name="y"/>) is a missing body part's: its area has no picture of its own.</summary>
    public bool IsAbsent(int x, int y) => _absent != null && x >= 1 && x <= Width && y >= 1 && y <= Height && _absent[Index(x, y)];

    private int Index(int x, int y) => x - 1 + (y - 1) * Width;

    /// <summary><see cref="Build(AimZone[], int, int, byte, AimZone[], bool)"/> for a human body picture (32 by 32).</summary>
    public static BodyZoneMap Build(AimZone[] onTop, byte dir, AimZone[] absentParts = null) => Build(onTop, Side, Side, dir, absentParts);

    /// <summary>
    /// The map of a frame (<paramref name="dir"/>, BYOND's direction) from <paramref name="onTop"/>, the body part drawn on top at each pixel (six zones,
    /// index <c>(x - 1) + (y - 1) * width</c>). The head and the chest are where they are drawn on top. The eyes and the mouth are placed on the head (the
    /// front frame: about its middle column; the side frames: the three head pixels nearest the face's front edge on each row; from behind: none), the
    /// groin on the chest's lowest rows, and each applies only where that part is on top. <paramref name="absentParts"/> (same index; None where none)
    /// gives the area of the body parts the body lacks: it is added after those refinements, so a missing head gets no eyes and no mouth, and only where no
    /// present part is drawn.
    /// <paramref name="faceAtBottom"/>: the face's rows hang from the head's lower edge (the chin end: the mouth on its two lowest rows, the eyes on the
    /// three above them) instead of from its top edge (tg's doll, where the hair is the top). A body whose head has a crest above its face (a xenomorph
    /// queen's) needs this, or the eyes land on the crest. A 7-row human head gives the same rows either way.
    /// </summary>
    public static BodyZoneMap Build(AimZone[] onTop, int width, int height, byte dir, AimZone[] absentParts = null, bool faceAtBottom = false)
    {
        var zones = (AimZone[])onTop.Clone();
        if (Bounds(onTop, width, height, AimZone.Head, out int left, out int right, out int bottom, out int top) && top - bottom + 1 >= MinFaceRows)
        {
            (int first, int last, int eyesFrom, int eyeLine) = faceAtBottom
                ? (bottom, bottom + 4, bottom + 2, bottom + 3)
                : (top - MouthBottom, top - EyesTop, top - EyesBottom, top - EyeLine);
            for (int y = first; y <= last; y++)
            {
                AimZone zone = y >= eyesFrom ? AimZone.Eyes : AimZone.Mouth;
                switch (dir)
                {
                    case 2: // SOUTH: the face, as on tg's doll
                        int c = (left + right) / 2;
                        for (int x = c - 1; x <= c + 1; x++)
                            Paint(x, y, zone);
                        if (y == eyeLine)
                        {
                            Paint(c - 2, y, zone);
                            Paint(c + 2, y, zone);
                        }
                        break;
                    case 4: // EAST: the face is the head's east edge
                    case 8: // WEST: its west edge
                        int step = dir == 4 ? -1 : 1, edge = 0;
                        for (int x = dir == 4 ? width : 1; x >= 1 && x <= width; x += step)
                            if (y >= 1 && y <= height && onTop[(x - 1) + (y - 1) * width] == AimZone.Head)
                            {
                                edge = x;
                                break;
                            }
                        if (edge != 0)
                            for (int i = 0; i < 3; i++)
                                Paint(edge + i * step, y, zone);
                        break;
                    // NORTH (and anything else): the face cannot be seen, no eyes and no mouth
                }
            }
        }
        if (Bounds(onTop, width, height, AimZone.Chest, out _, out _, out int chestBottom, out _))
            for (int y = chestBottom; y < chestBottom + GroinRows && y <= height; y++)
                for (int x = 1; x <= width; x++)
                    if (onTop[(x - 1) + (y - 1) * width] == AimZone.Chest)
                        zones[(x - 1) + (y - 1) * width] = AimZone.Groin;
        bool[] absent = null;
        if (absentParts != null)
        {
            absent = new bool[width * height];
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] == AimZone.None && absentParts[i] != AimZone.None)
                    (zones[i], absent[i]) = (absentParts[i], true);
        }
        return new BodyZoneMap(zones, width, height, absent);

        void Paint(int x, int y, AimZone zone)
        {
            if (x >= 1 && x <= width && y >= 1 && y <= height && onTop[(x - 1) + (y - 1) * width] == AimZone.Head)
                zones[(x - 1) + (y - 1) * width] = zone;
        }
    }

    /// <summary>
    /// Package 6b: the map of an authored frame (<see cref="AuthoredZoneMaps"/>): its painted zones as they are. A frame with no eyes, mouth or groin
    /// painted gets those derived from its head and chest, the face hanging from the head's lower edge (<see cref="Build(AimZone[], int, int, byte, AimZone[], bool)"/>).
    /// </summary>
    public static BodyZoneMap FromAuthored(AuthoredZoneMap frame)
    {
        int width = frame.Width, height = frame.Height;
        var onTop = new AimZone[width * height];
        for (int y = 1; y <= height; y++)
            for (int x = 1; x <= width; x++)
                onTop[(x - 1) + (y - 1) * width] = (AimZone)frame.Zone(x - 1, y - 1);
        bool refined = Array.Exists(onTop, z => z is AimZone.Eyes or AimZone.Mouth or AimZone.Groin);
        return refined ? new BodyZoneMap(onTop, width, height, null) : Build(onTop, width, height, frame.Dir, faceAtBottom: true);
    }

    // The bounds of the pixels where part is on top; false when there are none.
    private static bool Bounds(AimZone[] onTop, int width, int height, AimZone part, out int left, out int right, out int bottom, out int top)
    {
        (left, right, bottom, top) = (width + 1, 0, height + 1, 0);
        for (int y = 1; y <= height; y++)
            for (int x = 1; x <= width; x++)
                if (onTop[(x - 1) + (y - 1) * width] == part)
                    (left, right, bottom, top) = (Math.Min(left, x), Math.Max(right, x), Math.Min(bottom, y), Math.Max(top, y));
        return right != 0;
    }

    /// <summary>The limb a zone belongs to, tg's <c>deprecise_zone</c>: the eyes and the mouth are the head's, the groin the chest's; any other zone is its own.</summary>
    public static AimZone LimbOf(AimZone zone) => zone switch
    {
        AimZone.Eyes or AimZone.Mouth => AimZone.Head,
        AimZone.Groin => AimZone.Chest,
        _ => zone,
    };
}
