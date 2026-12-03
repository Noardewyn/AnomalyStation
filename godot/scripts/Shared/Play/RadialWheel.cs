using System;
using System.Collections.Generic;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// docs/ai/specs/ui-overhaul.md 18, "The wheel": the client's own wheel (Hud/Radial) as one ring of sectors, a centre disc and every entry's label
// outside the ring. This is its geometry and its colours; the aim stays RadialModel's (IndexAt picks by direction alone).

/// <summary>
/// The wheel's colours by role (#rrggbb), from the interface theme (<see cref="InterfaceColors"/>); Classic, which has none, uses the wheel's own.
/// <see cref="Ink"/> is the colour drawn on <see cref="Accent"/> (the aimed sector's icon, the aimed label's text).
/// </summary>
public readonly record struct WheelColors(string Background, string Border, string Control, string Text, string Dim, string Accent, string Ink, string Danger)
{
    /// <summary>The rim of a sector that is one of tg's clicks on the target (<see cref="RadialKind.Hint"/>), the same in every theme.</summary>
    public const string Teal = "#58c7a6";

    /// <summary>The two inks: dark on a light accent, white on a dark one.</summary>
    public const string DarkInk = "#14110a", LightInk = "#ffffff";

    /// <summary>The ink is dark where the accent's luminance is above this.</summary>
    public const double LightAccent = 0.55;

    /// <summary>A theme's wheel colours: the theme's roles, or the wheel's own for Classic.</summary>
    public static WheelColors Of(UiTheme theme)
    {
        if (InterfaceColors.Of(theme) is InterfaceColors c)
            return new(c.PanelBackground, c.PanelBorder, c.Control, c.Text, c.DimText, c.Accent, InkOn(c.Accent), c.Danger);
        return new("#10151c", "#5b6b80", "#1b2430", "#eef2f6", "#9aa7b5", "#f2d94d", InkOn("#f2d94d"), "#d9534f");
    }

    /// <summary>The ink for an accent: dark when the accent is light (<see cref="Luminance"/> above <see cref="LightAccent"/>), white otherwise.</summary>
    public static string InkOn(string accent) => Luminance(accent) > LightAccent ? DarkInk : LightInk;

    /// <summary>The luma of a colour (#rrggbb): Rec. 709's weights on its sRGB channels, 0 to 1.</summary>
    public static double Luminance(string hex)
    {
        (double r, double g, double b) = Rgb(hex);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    /// <summary>The channels of a colour (#rrggbb), 0 to 1.</summary>
    public static (double R, double G, double B) Rgb(string hex)
    {
        uint v = Convert.ToUInt32(hex.TrimStart('#'), 16);
        return (((v >> 16) & 255) / 255.0, ((v >> 8) & 255) / 255.0, (v & 255) / 255.0);
    }
}

/// <summary>
/// The wheel's sizes: the numbers are those of a window 720 lines high at 100 %, scaled by the screen's height and the wheels' own size option
/// (PlayOptions.RadialScale, not the HUD's UI scale), so the wheel keeps its share of the screen at every resolution.
/// </summary>
public readonly record struct WheelSizes(float Scale)
{
    /// <summary>
    /// The sizes on a <paramref name="screenWidth"/> x <paramref name="screenHeight"/> screen at <paramref name="size"/> (kept from 0.5 to 2), made
    /// smaller where the screen cannot hold the largest wheel at that size: a column of <see cref="RadialWheel.MaxEntries"/> labels or a centred
    /// label above and below the ring in its height, the ring and a label of <see cref="LabelBudget"/> each side in its width
    /// (<see cref="RadialWheel.CentreNear"/>'s margins), so every label box stays on the screen.
    /// </summary>
    public static WheelSizes For(float screenWidth, float screenHeight, float size)
    {
        float wanted = Math.Clamp(size, 0.5f, 2f) * screenHeight / 720f;
        var unit = new WheelSizes(1f);
        (float marginX, float marginY) = RadialWheel.Margins(unit);
        return new(Math.Min(wanted, Math.Min(screenHeight / (2f * marginY), screenWidth / (2f * marginX))));
    }

    /// <summary>The centre disc's radius.</summary>
    public float Disc => 70f * Scale;

    /// <summary>The ring's inner and outer radius.</summary>
    public float Inner => 80f * Scale;

    public float Outer => 146f * Scale;

    /// <summary>How far the aimed sector lifts outward.</summary>
    public float Lift => 10f * Scale;

    /// <summary>The gap between two sectors (pixels along the arc).</summary>
    public float Gap => 3f * Scale;

    /// <summary>The circle the labels stand on, 20 px outside the ring.</summary>
    public float LabelRadius => 166f * Scale;

    /// <summary>A label box's height and the least distance between two boxes' centres in a column.</summary>
    public float Row => 22f * Scale;

    public float Pitch => 25f * Scale;

    /// <summary>A label box's padding left and right, and the space between its label and its chord.</summary>
    public float PadX => 7f * Scale;

    public float ChordGap => 7f * Scale;

    /// <summary>How far a column's box stands out from the label circle.</summary>
    public float ColumnGap => 8f * Scale;

    /// <summary>The least distance kept between a label box and the screen's edge.</summary>
    public float Edge => 10f * Scale;

    /// <summary>The widest label box <see cref="RadialWheel.CentreNear"/> leaves room for beside the ring.</summary>
    public float LabelBudget => 200f * Scale;

    public float LabelFont => 14f * Scale;

    public float ChordFont => 11f * Scale;

    /// <summary>The centre disc's words: the target's name (nothing aimed), the aimed entry's label, the name over it, the chord chip.</summary>
    public float TitleFont => 15f * Scale;

    public float AimedFont => 16f * Scale;

    public float NameFont => 10f * Scale;

    public float HintFont => 11f * Scale;

    /// <summary>The outer edge of a lifted sector: no label box comes closer to the centre.</summary>
    public float Reach => Outer + Lift;
}

/// <summary>A label box outside the ring: its rectangle, its side (1 right, -1 left, 0 centred above or below the ring).</summary>
public readonly record struct WheelLabel(int Index, float Left, float Top, float Width, float Height, int Side)
{
    public float Right => Left + Width;

    public float Bottom => Top + Height;

    /// <summary>Where the leader line from the sector meets the box: the middle of its edge toward the ring (none for a centred box).</summary>
    public (float X, float Y) Attach => (Side < 0 ? Right : Left, Top + Height / 2f);
}

/// <summary>The wheel's geometry: sector angles, the label boxes, the centre that keeps a wheel and its labels on the screen.</summary>
public static class RadialWheel
{
    /// <summary>The most entries a wheel holds: <c>Limits.MaxContextHints</c> (24) of tg's plus the fixed ones (six over a turf).</summary>
    public const int MaxEntries = 30;

    /// <summary>The middle of sector <paramref name="index"/> of <paramref name="count"/> (radians, y down): the first at the top, clockwise, as RadialModel.PositionOf.</summary>
    public static double Mid(int index, int count) => (-90.0 + 360.0 * index / Math.Max(1, count)) * Math.PI / 180.0;

    /// <summary>The angle one sector spans (radians).</summary>
    public static double Span(int count) => 2.0 * Math.PI / Math.Max(1, count);

    /// <summary>The chord shown with an entry: a hint's (tg's click), and Examine's Shift-left click; none for the other fixed entries.</summary>
    public static string ChordOf(in RadialEntry entry) => entry.Kind == RadialKind.Examine ? (entry with { Kind = RadialKind.Hint }).Chord : entry.Chord;

    /// <summary>
    /// The label boxes of a wheel centred at (<paramref name="cx"/>, <paramref name="cy"/>), one per entry, each <paramref name="widths"/>[i] wide.
    /// Eight entries or fewer stand beside their sectors (the top and bottom ones centred above and below the ring); more form two columns, the
    /// first half of the entries on the right and the rest on the left. A column is pushed apart so no two boxes overlap and kept centred on the
    /// ring's height, then moved onto the screen; a box never comes closer to the centre than a lifted sector's edge.
    /// </summary>
    public static WheelLabel[] Place(float cx, float cy, IReadOnlyList<float> widths, WheelSizes s, float screenWidth, float screenHeight)
    {
        int n = widths.Count;
        var labels = new WheelLabel[n];
        var y = new float[n];
        var side = new int[n];
        for (int i = 0; i < n; i++)
        {
            double mid = Mid(i, n);
            double ux = Math.Cos(mid), uy = Math.Sin(mid);
            bool centred = n <= 8 && Math.Abs(ux) < 0.2;
            side[i] = centred ? 0 : n <= 8 ? (ux >= 0 ? 1 : -1) : (i < n / 2.0 ? 1 : -1);
            y[i] = cy + (float)uy * (centred ? s.LabelRadius + s.Row / 2f + 2f * s.Scale : s.LabelRadius);
            if (centred)
            {
                float top = Math.Clamp(y[i] - s.Row / 2f, s.Edge, Math.Max(s.Edge, screenHeight - s.Edge - s.Row));
                float left = Math.Clamp(cx - widths[i] / 2f, s.Edge, Math.Max(s.Edge, screenWidth - s.Edge - widths[i]));
                labels[i] = new WheelLabel(i, left, top, widths[i], s.Row, 0);
            }
        }
        foreach (int column in new[] { 1, -1 })
        {
            var order = new List<int>();
            for (int i = 0; i < n; i++)
                if (side[i] == column)
                    order.Add(i);
            if (order.Count == 0)
                continue;
            order.Sort((a, b) => y[a] != y[b] ? y[a].CompareTo(y[b]) : a.CompareTo(b));
            // pushed apart downward, then moved back up by the mean push so the column stays centred where its sectors are
            float pushed = 0f;
            for (int k = 1; k < order.Count; k++)
            {
                float want = Math.Max(y[order[k]], y[order[k - 1]] + s.Pitch);
                pushed += want - y[order[k]];
                y[order[k]] = want;
            }
            float shift = pushed / order.Count;
            // then onto the screen: down from the top edge, up from the bottom edge (a column taller than the screen keeps its top on it)
            float last = y[order[^1]] - shift + s.Row / 2f;
            if (last > screenHeight - s.Edge)
                shift += last - (screenHeight - s.Edge);
            float first = y[order[0]] - shift - s.Row / 2f;
            if (first < s.Edge)
                shift -= s.Edge - first;
            foreach (int i in order)
            {
                y[i] -= shift;
                float dy = y[i] - cy;
                float rx = Math.Abs(dy) < s.LabelRadius ? MathF.Sqrt(s.LabelRadius * s.LabelRadius - dy * dy) : 0f;
                // clear of a lifted sector: the box's nearest point to the centre stays outside the ring's reach
                float vy = Math.Max(0f, Math.Abs(dy) - s.Row / 2f);
                float clear = MathF.Sqrt(Math.Max(0f, s.Reach * s.Reach - vy * vy)) + s.Edge;
                float x = Math.Max(rx + s.ColumnGap, clear);
                float left = column > 0 ? cx + x : cx - x - widths[i];
                left = Math.Clamp(left, s.Edge, Math.Max(s.Edge, screenWidth - s.Edge - widths[i]));
                labels[i] = new WheelLabel(i, left, y[i] - s.Row / 2f, widths[i], s.Row, column);
            }
        }
        return labels;
    }

    /// <summary>
    /// The centre for a wheel opened at (<paramref name="x"/>, <paramref name="y"/>) (the inventory's, at the pointer), moved in from the screen's
    /// edges so the ring and its labels stay on it: room for a label of <see cref="WheelSizes.LabelBudget"/> beside the ring, and above and
    /// below for a centred label or a column of <see cref="MaxEntries"/> entries. A screen too small for that gets its middle.
    /// </summary>
    public static (float X, float Y) CentreNear(float x, float y, float screenWidth, float screenHeight, WheelSizes s)
    {
        (float marginX, float marginY) = Margins(s);
        float cx = screenWidth <= 2f * marginX ? screenWidth / 2f : Math.Clamp(x, marginX, screenWidth - marginX);
        float cy = screenHeight <= 2f * marginY ? screenHeight / 2f : Math.Clamp(y, marginY, screenHeight - marginY);
        return (cx, cy);
    }

    /// <summary>How far from the screen's edges a wheel's centre stays to keep the ring and its labels on it (<see cref="CentreNear"/>).</summary>
    public static (float X, float Y) Margins(WheelSizes s)
    {
        int rows = (MaxEntries + 1) / 2;
        return (s.LabelRadius + s.ColumnGap + s.LabelBudget + s.Edge,
            Math.Max(s.LabelRadius + s.Row + 2f * s.Scale, (rows - 1) * s.Pitch / 2f + s.Row / 2f) + s.Edge);
    }

    /// <summary>
    /// Eases each sector's lift toward 1 for the aimed one (<paramref name="aimed"/>) and 0 for the rest over <paramref name="seconds"/>: 40 % of
    /// the way per frame at 60 frames a second, snapped once within 0.02. True while any lift still moves.
    /// </summary>
    public static bool Ease(float[] lift, int aimed, double seconds)
    {
        float step = 1f - (float)Math.Pow(0.6, Math.Clamp(seconds, 0.0, 0.25) * 60.0);
        bool moving = false;
        for (int i = 0; i < lift.Length; i++)
        {
            float want = i == aimed ? 1f : 0f;
            lift[i] = Math.Abs(want - lift[i]) < 0.02f ? want : lift[i] + (want - lift[i]) * step;
            moving |= lift[i] != want;
        }
        return moving;
    }

    /// <summary>
    /// <paramref name="text"/> wrapped by words to lines no wider than <paramref name="max"/> (as <paramref name="measure"/> says), at most
    /// <paramref name="lines"/> of them; when words are left over, the last line ends in an ellipsis. A single word wider than a line stays whole.
    /// </summary>
    public static List<string> Wrap(string text, float max, Func<string, float> measure, int lines = 2)
    {
        var result = new List<string>();
        string[] words = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int w = 0;
        while (w < words.Length && result.Count < lines)
        {
            string line = words[w++];
            while (w < words.Length && measure(line + " " + words[w]) <= max)
                line += " " + words[w++];
            result.Add(line);
        }
        if (w < words.Length && result.Count > 0)
        {
            string last = result[^1];
            while (last.Length > 1 && measure(last + "…") > max)
                last = last[..^1].TrimEnd();
            result[^1] = last + "…";
        }
        return result;
    }
}
