using System.Linq;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// DEVIATION(DV1080): ui-overhaul.md section 20 (package 6a), not in tg: the anatomical focus. While its key is held, the mob under the crosshair shows tg's body zones on its own
// picture: every pixel of a zone is painted in the zone's colour over the picture, the zone under the crosshair more strongly and outlined, and a tag
// names each zone beside the picture. It selects and locks nothing: the zone still comes from where the player looks (BodyZoneAim).

/// <summary>An 8-bit sRGB colour (the fills are blended into the picture by <see cref="AnatomicalFocus.Tint"/>).</summary>
public readonly record struct FocusColour(byte R, byte G, byte B);

/// <summary>What the focus shows for a mob (<see cref="AnatomicalFocus.KindOf"/>).</summary>
public enum FocusKind : byte
{
    /// <summary>Nothing: not a living mob, or a carbon whose picture has no zone map yet (package 6b).</summary>
    None,

    /// <summary>The body zones, painted over the picture.</summary>
    Zones,

    /// <summary>A living mob with no body zones in tg (a basic mob, a silicon): its whole picture is the one target.</summary>
    WholeBody,
}

/// <summary>The side of its picture a zone's tag goes on.</summary>
public enum TagSide : byte
{
    Left,
    Right,
}

public static class AnatomicalFocus
{
    /// <summary>The fill of every zone but the one under the crosshair (section 20: 38 %).</summary>
    public const double FillOpacity = 0.38;

    /// <summary>The fill of the zone under the crosshair (section 20: 62 %).</summary>
    public const double HoveredOpacity = 0.62;

    /// <summary>The fill of a lost body part's area: evenly faint in the zone's colour (section 20: about 35 %).</summary>
    public const double MissingOpacity = 0.35;

    /// <summary>
    /// The dashes of a lost area's outline, on its edge pixels: a pixel is on the dash when (x + y) modulo <see cref="DashPeriod"/> is below
    /// <see cref="DashOn"/>, so the dash is 2 pixels on and 1 off along a row or a column.
    /// </summary>
    public const int DashPeriod = 3, DashOn = 2;

    /// <summary>How far the focus reaches (section 20: 15 m).</summary>
    public const double ReachMetres = 15;

    /// <summary>The least distance between two tags of one side, in pixels (section 20: 30 px).</summary>
    public const double TagSpacing = 30;

    /// <summary>A zone whose centre is within this many picture pixels of the picture's middle is one of the middle zones (the side rule).</summary>
    public const double MiddleTolerance = 1;

    /// <summary>The outline of the zone under the crosshair, along its border (#38D9F5).</summary>
    public static readonly FocusColour Outline = new(0x38, 0xD9, 0xF5);

    /// <summary>
    /// The colour of a zone's fill (section 20): head #FFE156, eyes #C77DFF, mouth #FF8FAB, chest #38D9F5, groin #8FD694, both arms #FFA62B,
    /// both legs #7AA2FF. False for None.
    /// </summary>
    public static bool TryColourOf(AimZone zone, out FocusColour colour)
    {
        colour = zone switch
        {
            AimZone.Head => new FocusColour(0xFF, 0xE1, 0x56),
            AimZone.Eyes => new FocusColour(0xC7, 0x7D, 0xFF),
            AimZone.Mouth => new FocusColour(0xFF, 0x8F, 0xAB),
            AimZone.Chest => new FocusColour(0x38, 0xD9, 0xF5),
            AimZone.Groin => new FocusColour(0x8F, 0xD6, 0x94),
            AimZone.LeftArm or AimZone.RightArm => new FocusColour(0xFF, 0xA6, 0x2B),
            AimZone.LeftLeg or AimZone.RightLeg => new FocusColour(0x7A, 0xA2, 0xFF),
            _ => default,
        };
        return zone != AimZone.None;
    }

    /// <summary>The tag's words for a zone (section 20: the left and right are the mob's own).</summary>
    public static string LabelOf(AimZone zone) => zone switch
    {
        AimZone.Head => "HEAD",
        AimZone.Eyes => "EYES",
        AimZone.Mouth => "MOUTH",
        AimZone.Chest => "CHEST",
        AimZone.Groin => "GROIN",
        AimZone.LeftArm => "L ARM",
        AimZone.RightArm => "R ARM",
        AimZone.LeftLeg => "L LEG",
        AimZone.RightLeg => "R LEG",
        _ => "",
    };

    /// <summary>
    /// The picture with its zones painted over it: <paramref name="zones"/> is <see cref="BodyZoneAim.PictureZones"/>'s zone of each pixel of
    /// <paramref name="picture"/> (row-major from the top). A pixel of a zone is blended with the zone's colour at <see cref="FillOpacity"/>, the
    /// zone under the crosshair (<paramref name="hovered"/>) at <see cref="HoveredOpacity"/>; its pixels on the border with another zone or the
    /// outside are <see cref="Outline"/> instead. A pixel no body part covers, or a clear one, keeps its colour. Returns a new raster.
    /// <paramref name="missing"/> (optional, the same index) marks a lost body part's area: where the picture is see-through there, the pixel is
    /// drawn in the zone's colour at <see cref="MissingOpacity"/>, and an edge pixel of the area (a neighbour that is outside the picture or not
    /// lost) is drawn solid on the dashes (<see cref="DashPeriod"/>), the outline, in the zone's colour, or <see cref="Outline"/> when the zone is
    /// hovered. A pixel the picture draws over a lost area (clothes) gets its zone's ordinary fill.
    /// </summary>
    public static Raster Tint(Raster picture, AimZone[] zones, AimZone hovered, bool[] missing = null)
    {
        int width = picture.Width, height = picture.Height;
        if (zones == null || zones.Length != width * height || (missing != null && missing.Length != zones.Length))
            throw new ArgumentException("the zones do not match the picture", nameof(zones));
        byte[] pixels = (byte[])picture.Pixels.Clone();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int index = y * width + x, at = index * 4;
                AimZone zone = zones[index];
                if (zone == AimZone.None)
                    continue;
                bool clear = picture.Pixels[at + 3] == 0;
                bool lost = clear && missing != null && missing[index];
                if (clear && !lost)
                    continue;
                bool isHovered = zone == hovered;
                if (lost)
                {
                    if (TryColourOf(zone, out FocusColour lostColour))
                    {
                        if (IsLostEdge(missing, width, height, x, y) && (x + y) % DashPeriod < DashOn)
                            SetPixel(pixels, at, isHovered ? Outline : lostColour, 255);
                        else
                            SetPixel(pixels, at, lostColour, (byte)Math.Round(255 * MissingOpacity));
                    }
                    continue;
                }
                if (isHovered && OnBorder(zones, width, height, x, y, zone))
                {
                    Blend(pixels, at, Outline, 1);
                    continue;
                }
                if (TryColourOf(zone, out FocusColour colour))
                    Blend(pixels, at, colour, isHovered ? HoveredOpacity : FillOpacity);
            }
        return new Raster(width, height, pixels);
    }

    /// <summary>The zones whose area is lost (the zones of the pixels in <paramref name="missing"/>): their tags say so (section 20).</summary>
    public static HashSet<AimZone> MissingZones(AimZone[] zones, bool[] missing)
    {
        var lost = new HashSet<AimZone>();
        if (zones != null && missing != null)
            for (int i = 0; i < zones.Length && i < missing.Length; i++)
                if (missing[i] && zones[i] != AimZone.None)
                    lost.Add(zones[i]);
        return lost;
    }

    /// <summary>A zone's tag words: its name, and "MISSING" after it when its area is lost (section 20).</summary>
    public static string TagOf(AimZone zone, bool missing) => missing ? LabelOf(zone) + " MISSING" : LabelOf(zone);

    /// <summary>
    /// Where each zone's tag line ends: the centre of the zone's pixels, in picture pixels from the top left (x and y of a pixel's centre are its
    /// column and row plus a half), or the zone's pixel nearest that centre when the centre lies outside the zone (a bent limb). Zones with no pixel
    /// are not in the result.
    /// </summary>
    public static Dictionary<AimZone, (double X, double Y)> Anchors(AimZone[] zones, int width, int height)
    {
        if (zones == null || zones.Length != width * height)
            throw new ArgumentException("the zones do not match the picture", nameof(zones));
        var sums = new Dictionary<AimZone, (double X, double Y, int N)>();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                AimZone zone = zones[y * width + x];
                if (zone == AimZone.None)
                    continue;
                (double X, double Y, int N) sum = sums.GetValueOrDefault(zone);
                sums[zone] = (sum.X + x + 0.5, sum.Y + y + 0.5, sum.N + 1);
            }
        var anchors = new Dictionary<AimZone, (double X, double Y)>();
        foreach ((AimZone zone, (double X, double Y, int N) sum) in sums)
        {
            double cx = sum.X / sum.N, cy = sum.Y / sum.N;
            int col = (int)Math.Floor(cx), row = (int)Math.Floor(cy);
            if (col >= 0 && col < width && row >= 0 && row < height && zones[row * width + col] == zone)
            {
                anchors[zone] = (cx, cy);
                continue;
            }
            double best = double.PositiveInfinity;
            (double X, double Y) nearest = default;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (zones[y * width + x] != zone)
                        continue;
                    double dx = x + 0.5 - cx, dy = y + 0.5 - cy, d = dx * dx + dy * dy;
                    if (d < best)
                        (best, nearest) = (d, (x + 0.5, y + 0.5));
                }
            anchors[zone] = nearest;
        }
        return anchors;
    }

    /// <summary>
    /// The tag side of a zone whose centre is <paramref name="x"/> (picture pixels): left when left of <paramref name="middle"/> (the picture's
    /// middle, its width over two), right when right of it. Of the middle zones the mouth and the groin go left and the rest right.
    /// </summary>
    public static TagSide SideOf(AimZone zone, double x, double middle)
    {
        if (x < middle - MiddleTolerance)
            return TagSide.Left;
        if (x > middle + MiddleTolerance)
            return TagSide.Right;
        return zone is AimZone.Mouth or AimZone.Groin ? TagSide.Left : TagSide.Right;
    }

    /// <summary>
    /// The vertical places of one side's tags: each wants its own <c>Wanted</c> (the line's end's height on the screen, smaller is higher), and no two
    /// are nearer than <paramref name="spacing"/>. The tags are placed top to bottom by their <c>Height</c> (the body part's height above the feet,
    /// larger is higher). Returns the places in the order given.
    /// </summary>
    public static double[] Stack(IReadOnlyList<(double Height, double Wanted)> tags, double spacing = TagSpacing)
    {
        var result = new double[tags.Count];
        double previous = double.NegativeInfinity;
        foreach (int i in Enumerable.Range(0, tags.Count).OrderByDescending(i => tags[i].Height).ThenBy(i => i))
        {
            result[i] = Math.Max(tags[i].Wanted, previous + spacing);
            previous = result[i];
        }
        return result;
    }

    /// <summary>
    /// What the focus shows for a mob of <paramref name="typePath"/> whose picture has a zone map (<paramref name="zoneMap"/>): its zones; a living mob
    /// with none in tg (not a carbon) is the whole body; a carbon with no zone map (a xenomorph, drawn as one picture) shows nothing (package 6b).
    /// </summary>
    public static FocusKind KindOf(string typePath, bool zoneMap)
    {
        if (typePath == null || !typePath.StartsWith("/mob/living", StringComparison.Ordinal))
            return FocusKind.None;
        if (zoneMap)
            return FocusKind.Zones;
        return typePath.StartsWith("/mob/living/carbon", StringComparison.Ordinal) ? FocusKind.None : FocusKind.WholeBody;
    }

    /// <summary>
    /// The mob the focus shows this frame: <paramref name="aimed"/>, the mob the crosshair picks (0 for none), when the key is <paramref name="held"/>,
    /// the mob is a living one (<c>/mob/living</c>; a vehicle is not) and it is within <see cref="ReachMetres"/>; otherwise 0.
    /// </summary>
    public static long Target(bool held, long aimed, string typePath, double distance)
        => held && aimed != 0 && typePath != null && typePath.StartsWith("/mob/living", StringComparison.Ordinal) && distance <= ReachMetres ? aimed : 0;

    // A pixel of the zone whose neighbour (left, right, up or down) is outside the picture or another zone.
    private static bool OnBorder(AimZone[] zones, int width, int height, int x, int y, AimZone zone)
    {
        int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i], ny = y + dy[i];
            if (nx < 0 || ny < 0 || nx >= width || ny >= height || zones[ny * width + nx] != zone)
                return true;
        }
        return false;
    }

    // dst = src + (colour - src) * opacity, per colour channel, rounded; the alpha stays.
    private static void Blend(byte[] pixels, int at, FocusColour colour, double opacity)
    {
        pixels[at] = Mix(pixels[at], colour.R, opacity);
        pixels[at + 1] = Mix(pixels[at + 1], colour.G, opacity);
        pixels[at + 2] = Mix(pixels[at + 2], colour.B, opacity);
    }

    private static byte Mix(byte source, byte colour, double opacity) => (byte)Math.Round(source + (colour - source) * opacity);

    // A lost area's pixel: the colour and the alpha set outright (the picture has no colour there to blend with).
    private static void SetPixel(byte[] pixels, int at, FocusColour colour, byte alpha) => (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (colour.R, colour.G, colour.B, alpha);

    // A lost pixel with a neighbour outside the picture or not lost: the area's edge, where its outline is drawn.
    private static bool IsLostEdge(bool[] missing, int width, int height, int x, int y)
    {
        int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
        for (int i = 0; i < 4; i++)
        {
            int nx = x + dx[i], ny = y + dy[i];
            if (nx < 0 || ny < 0 || nx >= width || ny >= height || !missing[ny * width + nx])
                return true;
        }
        return false;
    }
}
