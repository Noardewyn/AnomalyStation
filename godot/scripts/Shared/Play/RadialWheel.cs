using System;
using System.Collections.Generic;
using System.Linq;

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

    /// <summary>A resting sector's and the centre disc's fill alpha at full opacity (the "Wheel opacity" option scales it).</summary>
    public const float FullFill = 0.86f;

    /// <summary>The fill alpha of a resting sector and of the centre disc at the opacity option's factor (kept from 0 to 1).</summary>
    public static float Fill(float opacity) => FullFill * Math.Clamp(opacity, 0f, 1f);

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

    /// <summary>A label box wrapped onto two lines where the screen leaves it too little width (<see cref="RadialWheel.Place"/>).</summary>
    public float RowTwo => 38f * Scale;

    /// <summary>The second line's distance below the first in a two-line box.</summary>
    public float LineStep => 16f * Scale;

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

/// <summary>
/// A label box outside the ring: its rectangle, its side (1 right, -1 left, 0 centred above or below the ring), and whether the screen left it too
/// little width for its label on one line, so it is narrower and two lines tall (<see cref="RadialWheel.WrapLabel"/> fills it).
/// </summary>
public readonly record struct WheelLabel(int Index, float Left, float Top, float Width, float Height, int Side, bool Wrapped = false)
{
    public float Right => Left + Width;

    public float Bottom => Top + Height;

    /// <summary>Where the leader line from the sector meets the box: the middle of its edge toward the ring (none for a centred box).</summary>
    public (float X, float Y) Attach => (Side < 0 ? Right : Left, Top + Height / 2f);
}

/// <summary>A wheel as <see cref="RadialWheel.Fit"/> lays it out: the size it fits at, its centre, its label boxes.</summary>
public readonly record struct WheelFit(WheelSizes Sizes, float X, float Y, WheelLabel[] Labels);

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
    /// <see cref="ChordOf(in RadialEntry)"/> with the player's own key where the click is one of the bound actions (<see cref="KeyChips.ChordLabel"/>):
    /// Examine and Pull show V and H when those are their keys, not tg's Shift-LMB and Ctrl-LMB, which then do nothing. Null <paramref name="bindings"/>: tg's words.
    /// </summary>
    public static string ChordOf(in RadialEntry entry, KeyBindings bindings)
    {
        string tg = ChordOf(entry);
        if (bindings == null || tg.Length == 0)
            return tg;
        RadialEntry hint = entry.Kind == RadialKind.Examine ? entry with { Kind = RadialKind.Hint } : entry;
        return KeyChips.ChordLabel(bindings, hint.Button, hint.Modifiers, tg);
    }

    /// <summary>The side of the ring entry <paramref name="index"/> of <paramref name="count"/>'s label stands on (<see cref="WheelLabel.Side"/>).</summary>
    public static int SideOf(int index, int count)
    {
        double ux = Math.Cos(Mid(index, count));
        bool centred = count <= 8 && Math.Abs(ux) < 0.2;
        return centred ? 0 : count <= 8 ? (ux >= 0 ? 1 : -1) : (index < count / 2.0 ? 1 : -1);
    }

    /// <summary>
    /// The label boxes of a wheel centred at (<paramref name="cx"/>, <paramref name="cy"/>), one per entry, each <paramref name="widths"/>[i] wide.
    /// Eight entries or fewer stand beside their sectors (the top and bottom ones centred above and below the ring); more form two columns, the
    /// first half of the entries on the right and the rest on the left. A column is pushed apart so no two boxes overlap and kept centred on the
    /// ring's height, then moved onto the screen; a box never comes closer to the centre than a lifted sector's edge. A box the screen leaves too
    /// little width beside the ring is not moved back over the ring: it is made as wide as the room and two lines tall (<see cref="WheelLabel.Wrapped"/>).
    /// </summary>
    public static WheelLabel[] Place(float cx, float cy, IReadOnlyList<float> widths, WheelSizes s, float screenWidth, float screenHeight)
    {
        int n = widths.Count;
        var labels = new WheelLabel[n];
        var wrapped = new bool[n];
        // until nothing changes: a box found too wide for its room is wrapped (taller) and the columns are pushed apart again with the new heights,
        // which can narrow another box's room; wrapping only ever goes one way, so at most one pass per entry and a last one that wraps nothing
        for (int pass = 0; pass <= n; pass++)
        {
            var heights = new float[n];
            for (int i = 0; i < n; i++)
                heights[i] = wrapped[i] ? s.RowTwo : s.Row;
            float[] y = ColumnYs(n, cy, s, heights);
            bool again = false;
            for (int i = 0; i < n; i++)
            {
                int side = SideOf(i, n);
                float h = heights[i];
                if (side == 0)
                {
                    float room = Math.Max(1f, screenWidth - 2f * s.Edge);
                    float w = Math.Min(widths[i], room);
                    again |= w < widths[i] && !wrapped[i];
                    wrapped[i] |= w < widths[i];
                    float top = Math.Clamp(y[i] - h / 2f, s.Edge, Math.Max(s.Edge, screenHeight - s.Edge - h));
                    float left = Math.Clamp(cx - w / 2f, s.Edge, Math.Max(s.Edge, screenWidth - s.Edge - w));
                    labels[i] = new WheelLabel(i, left, top, w, h, 0, wrapped[i]);
                }
            }
            foreach (int column in new[] { 1, -1 })
            {
                var order = new List<int>();
                for (int i = 0; i < n; i++)
                    if (SideOf(i, n) == column)
                        order.Add(i);
                if (order.Count == 0)
                    continue;
                order.Sort((a, b) => y[a] != y[b] ? y[a].CompareTo(y[b]) : a.CompareTo(b));
                // onto the screen: down from the top edge, up from the bottom edge (a column taller than the screen keeps its top on it)
                float shift = 0f;
                float last = y[order[^1]] + heights[order[^1]] / 2f;
                if (last > screenHeight - s.Edge)
                    shift += last - (screenHeight - s.Edge);
                float first = y[order[0]] - shift - heights[order[0]] / 2f;
                if (first < s.Edge)
                    shift -= s.Edge - first;
                foreach (int i in order)
                {
                    float at = y[i] - shift, h = heights[i];
                    float dy = at - cy;
                    float rx = Math.Abs(dy) < s.LabelRadius ? MathF.Sqrt(s.LabelRadius * s.LabelRadius - dy * dy) : 0f;
                    // clear of a lifted sector: the box's nearest point to the centre stays outside the ring's reach
                    float vy = Math.Max(0f, Math.Abs(dy) - h / 2f);
                    float clear = MathF.Sqrt(Math.Max(0f, s.Reach * s.Reach - vy * vy)) + s.Edge;
                    float x = Math.Max(rx + s.ColumnGap, clear);
                    // the room between the ring's clearance and the screen's edge: a wider box is wrapped to it, never moved over the ring
                    float room = Math.Max(1f, column > 0 ? screenWidth - s.Edge - (cx + x) : cx - x - s.Edge);
                    float w = Math.Min(widths[i], room);
                    again |= w < widths[i] && !wrapped[i];
                    wrapped[i] |= w < widths[i];
                    float left = column > 0 ? cx + x : cx - x - w;
                    labels[i] = new WheelLabel(i, left, at - h / 2f, w, h, column, wrapped[i]);
                }
            }
            if (!again)
                break;
        }
        return labels;
    }

    // Each label's height centre (screen pixels) before the screen moves a column: on the label circle (a centred one above or below the ring),
    // each column pushed apart downward so its boxes (`heights`) keep a pitch's spacing, then moved back up by the mean push so it stays centred
    // where its sectors are.
    private static float[] ColumnYs(int n, float cy, WheelSizes s, IReadOnlyList<float> heights)
    {
        var y = new float[n];
        for (int i = 0; i < n; i++)
            y[i] = cy + (float)Math.Sin(Mid(i, n)) * (SideOf(i, n) == 0 ? s.LabelRadius + s.Row / 2f + 2f * s.Scale : s.LabelRadius);
        foreach (int column in new[] { 1, -1 })
        {
            var order = new List<int>();
            for (int i = 0; i < n; i++)
                if (SideOf(i, n) == column)
                    order.Add(i);
            if (order.Count == 0)
                continue;
            order.Sort((a, b) => y[a] != y[b] ? y[a].CompareTo(y[b]) : a.CompareTo(b));
            float pushed = 0f;
            for (int k = 1; k < order.Count; k++)
            {
                float want = Math.Max(y[order[k]], y[order[k - 1]] + (heights[order[k - 1]] + heights[order[k]]) / 2f + s.Pitch - s.Row);
                pushed += want - y[order[k]];
                y[order[k]] = want;
            }
            float shift = pushed / order.Count;
            foreach (int i in order)
                y[i] -= shift;
        }
        return y;
    }

    /// <summary>
    /// The centre for a wheel opened at (<paramref name="x"/>, <paramref name="y"/>) (the inventory's, at the pointer), moved in from the screen's
    /// edges so the ring and its labels stay on it: room beside the ring for the widest label of each side (<paramref name="widths"/>, the
    /// entries' label boxes; at least <see cref="WheelSizes.LabelBudget"/>), and above and below for a centred label or a column of
    /// <see cref="MaxEntries"/> entries. A screen too narrow for both sides' labels gets the centre where their room is shared out between them
    /// (the boxes are then wrapped, <see cref="Place"/>); one too low, its middle.
    /// </summary>
    public static (float X, float Y) CentreNear(float x, float y, float screenWidth, float screenHeight, WheelSizes s, IReadOnlyList<float> widths = null)
    {
        (float marginX, float marginY) = Margins(s);
        float right = marginX, left = marginX;
        int n = widths?.Count ?? 0;
        for (int i = 0; i < n; i++)
        {
            float need = s.LabelRadius + s.ColumnGap + widths[i] + s.Edge;
            int side = SideOf(i, n);
            if (side > 0)
                right = Math.Max(right, need);
            else if (side < 0)
                left = Math.Max(left, need);
        }
        // a screen too narrow for both: the side needing less gets what it needs (up to half the width), the other the rest, so labels that can
        // fit are not wrapped for one that cannot
        float cx = screenWidth > left + right ? Math.Clamp(x, left, screenWidth - right)
            : left <= right ? Math.Min(left, screenWidth / 2f) : screenWidth - Math.Min(right, screenWidth / 2f);
        float cy = screenHeight <= 2f * marginY ? screenHeight / 2f : Math.Clamp(y, marginY, screenHeight - marginY);
        return (cx, cy);
    }

    /// <summary>The share of the requested size each step of <see cref="Fit"/> takes off.</summary>
    public const float FitStep = 0.05f;

    /// <summary>
    /// ui-overhaul.md 18: the wheel laid out at the largest size not above <paramref name="start"/> (<see cref="WheelSizes.For"/>, the option's
    /// size and the cap) at which it is <see cref="Valid"/>, stepping down by <see cref="FitStep"/> of it to the option's 50 % floor; the floor's
    /// layout when even that does not fit (only a tiny screen). A wheel opened at a point (<paramref name="openedAt"/>, the inventory's) is centred
    /// by <see cref="CentreNear"/> at each size. A world wheel stays at the crosshair, at <paramref name="viewCentre"/> for a docked view or the screen's
    /// middle. <paramref name="widthsAt"/> measures the entries' label boxes at a size (the font follows it).
    /// </summary>
    public static WheelFit Fit(WheelSizes start, float screenWidth, float screenHeight, (float X, float Y)? openedAt, Func<WheelSizes, IReadOnlyList<float>> widthsAt,
        (float X, float Y)? viewCentre = null)
    {
        float floor = Math.Min(start.Scale, WheelSizes.For(screenWidth, screenHeight, 0.5f).Scale);
        for (int step = 0; ; step++)
        {
            var s = new WheelSizes(Math.Max(floor, start.Scale * (1f - FitStep * step)));
            IReadOnlyList<float> widths = widthsAt(s) ?? Array.Empty<float>();
            (float cx, float cy) = openedAt is { } at ? CentreNear(at.X, at.Y, screenWidth, screenHeight, s, widths) : viewCentre ?? (screenWidth / 2f, screenHeight / 2f);
            var fit = new WheelFit(s, cx, cy, Place(cx, cy, widths, s, screenWidth, screenHeight));
            if (s.Scale <= floor || Valid(fit.Labels, cx, cy, s, screenWidth, screenHeight))
                return fit;
        }
    }

    /// <summary>
    /// Whether a wheel's label boxes are a layout the client may draw: every box on the screen, none over another, none nearer the centre than a
    /// lifted sector's edge (<see cref="WheelSizes.Reach"/>), and every wrapped box two lines tall.
    /// </summary>
    public static bool Valid(IReadOnlyList<WheelLabel> labels, float cx, float cy, WheelSizes s, float screenWidth, float screenHeight)
    {
        const float e = 0.01f;
        for (int i = 0; i < labels.Count; i++)
        {
            WheelLabel a = labels[i];
            if (a.Left < -e || a.Top < -e || a.Right > screenWidth + e || a.Bottom > screenHeight + e || a.Wrapped && Math.Abs(a.Height - s.RowTwo) > e)
                return false;
            float dx = Math.Max(0f, Math.Max(a.Left - cx, cx - a.Right)), dy = Math.Max(0f, Math.Max(a.Top - cy, cy - a.Bottom));
            if (MathF.Sqrt(dx * dx + dy * dy) < s.Reach - e)
                return false;
            for (int j = i + 1; j < labels.Count; j++)
            {
                WheelLabel b = labels[j];
                if (a.Left < b.Right - e && b.Left < a.Right - e && a.Top < b.Bottom - e && b.Top < a.Bottom - e)
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// How far from the screen's edges a wheel's centre stays to keep the ring and its labels on it (<see cref="CentreNear"/>): beside the ring a
    /// label of <see cref="WheelSizes.LabelBudget"/>; above and below, the farthest any box of a wheel of 1 to <see cref="MaxEntries"/> entries
    /// reaches from the centre as <see cref="Place"/> lays the columns out (their push apart included), and the edge's gap. Every term grows
    /// linearly with the scale, so they are worked out once at scale 1 (<see cref="MarginsAt"/>) and scaled: the "Things here" grid asks for them
    /// every frame (<see cref="WheelSizes.For"/>).
    /// </summary>
    public static (float X, float Y) Margins(WheelSizes s) => (UnitMargins.X * s.Scale, UnitMargins.Y * s.Scale);

    private static readonly (float X, float Y) UnitMargins = MarginsAt(new WheelSizes(1f));

    /// <summary><see cref="Margins"/> worked out in full at <paramref name="s"/>'s scale (30 column layouts).</summary>
    internal static (float X, float Y) MarginsAt(WheelSizes s)
    {
        float reach = 0f;
        var rows = new float[MaxEntries];
        Array.Fill(rows, s.Row);
        for (int n = 1; n <= MaxEntries; n++)
            foreach (float at in ColumnYs(n, 0f, s, rows))
                reach = Math.Max(reach, Math.Abs(at) + s.Row / 2f);
        return (s.LabelRadius + s.ColumnGap + s.LabelBudget + s.Edge, reach + s.Edge);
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
    /// The ellipsis cuts whole characters (text elements: an emoji or a letter with its accents is never split).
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
            result[^1] = Ellipsized(result[^1], max, measure, true);
        return result;
    }

    /// <summary>
    /// <paramref name="text"/> cut by whole text elements until it and an ellipsis fit <paramref name="max"/> (at least one element is kept), with
    /// the ellipsis; with <paramref name="always"/> false, the text itself when it already fits.
    /// </summary>
    public static string Ellipsized(string text, float max, Func<string, float> measure, bool always = false)
    {
        text ??= string.Empty;
        if (!always && measure(text) <= max)
            return text;
        var elements = new System.Globalization.StringInfo(text);
        int keep = elements.LengthInTextElements;
        string cut = text;
        while (keep > 1 && measure(cut + "…") > max)
            cut = elements.SubstringByTextElements(0, --keep).TrimEnd();
        return cut + "…";
    }

    /// <summary>
    /// The lines of a label box the screen left too little width for its label and chord on one line (<see cref="WheelLabel.Wrapped"/>), each no
    /// wider than <paramref name="max"/>: the label wrapped by words onto the two lines, the chord after it on the second line (or alone on it after
    /// a one-line label); only what two lines still cannot hold is cut, with an ellipsis. Returns the lines of the label and whether the chord
    /// stands alone on the second line (else it follows the label's last line).
    /// </summary>
    public static (List<string> Lines, bool ChordAlone) WrapLabel(string label, string chord, float max, Func<string, float> measure, float chordWidth, float chordGap)
    {
        List<string> wrapped = Wrap(label, max, measure, 2);
        if (wrapped.Count == 0)
            wrapped.Add(string.Empty);
        // a single word wider than the box is cut too
        var lines = wrapped.Select(line => Ellipsized(line, max, measure)).ToList();
        if (string.IsNullOrEmpty(chord))
            return (lines, false);
        if (lines.Count == 1)
            return (lines, true);
        if (measure(lines[1]) + chordGap + chordWidth <= max)
            return (lines, false);
        // the chord needs room after the second line: the words left after the first line, cut to what is left beside the chord
        string[] words = (label ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string rest = string.Join(" ", words.Skip(wrapped[0].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length));
        return (new List<string> { lines[0], Ellipsized(rest, Math.Max(1f, max - chordGap - chordWidth), measure) }, false);
    }
}
