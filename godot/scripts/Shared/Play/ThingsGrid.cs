namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// docs/ai/specs/ui-overhaul.md 18, "Things here": a grid instead of a second wheel. The panel beside the crosshair that lists the pile under the
// wheel's target (Hud/ThingsGridView draws it, GameScene.ThingsHere runs it): its layout, the hit test, the scroll and the number keys.
// "The Tab inventory's Nearby strip becomes the same grid": how many rows the Nearby panel shows (NearbyRows; StorageColumn.Layout places it).

/// <summary>
/// Where the "Things here" panel's parts are this frame (screen pixels): the panel, its header and footer, the first visible row
/// (<see cref="Top"/>) of <see cref="Rows"/> shown, the cells' size and gap at <see cref="Scale"/>, and the scroll bar's track and thumb (empty when
/// every row is shown).
/// </summary>
public readonly record struct ThingsGridLayout(HudRect Panel, HudRect Header, HudRect Footer, int Count, int Top, int Rows, int MaxTop, float GridLeft,
    float GridTop, float Cell, float Gap, HudRect Track, HudRect Thumb, float Scale)
{
    /// <summary>The cell of visible place <paramref name="visible"/> (0 at the top left, row by row).</summary>
    public HudRect CellAt(int visible)
        => new(GridLeft + visible % ThingsGrid.Columns * (Cell + Gap), GridTop + visible / ThingsGrid.Columns * (Cell + Gap), Cell, Cell);

    /// <summary>The item index shown at visible place <paramref name="visible"/>, -1 for none (past the last item, or not a visible place).</summary>
    public int ItemAt(int visible) => visible < 0 || visible >= Rows * ThingsGrid.Columns || Top * ThingsGrid.Columns + visible >= Count
        ? -1 : Top * ThingsGrid.Columns + visible;
}

/// <summary>The "Things here" grid's geometry (ui-overhaul.md 18): numbers of a window 720 lines high at 100 % UI scale, scaled as the wheel's.</summary>
public static class ThingsGrid
{
    /// <summary>The cells across, the rows shown before the rest scroll, and how many visible cells carry a number key.</summary>
    public const int Columns = 5, VisibleRows = 4, Numbered = 9;

    /// <summary>The most things listed (the pile's first ones).</summary>
    public const int MaxItems = UiTokens.StorageMaxCells;

    // the mockup's numbers at 720 lines: the panel 62 right of the crosshair; a header of 30 and the grid 8 under it; cells of 46, 4 apart, 12 in
    // from the panel's sides; a footer of 52; the scroll bar 3 wide, 7 in from the right edge
    private const float Offset = 62f, Header = 30f, GridGap = 8f, CellSide = 46f, CellGap = 4f, Pad = 12f, FooterHeight = 52f, Bar = 3f, BarIn = 7f, Edge = 4f;

    /// <summary>All the rows the items fill.</summary>
    public static int TotalRows(int count) => (Math.Clamp(count, 0, MaxItems) + Columns - 1) / Columns;

    /// <summary>The first visible row kept from 0 to the last place that still fills the shown rows.</summary>
    public static int ClampTop(int top, int count) => Math.Clamp(top, 0, Math.Max(0, TotalRows(count) - VisibleRows));

    /// <summary>The first visible row after <paramref name="steps"/> wheel steps (positive: down, a row each) from <paramref name="top"/>.</summary>
    public static int Scrolled(int top, int steps, int count) => ClampTop(top + steps, count);

    /// <summary>
    /// The panel for <paramref name="count"/> things on a <paramref name="screenWidth"/> x <paramref name="screenHeight"/> screen at
    /// <paramref name="size"/> (the wheels' size option, PlayOptions.RadialScale; <see cref="WheelSizes.For"/>), scrolled to row <paramref name="top"/> (kept in range): its left edge 62 px right of the screen's middle (the
    /// crosshair), centred on its height, as many rows as the things fill up to four, all of it moved onto the screen.
    /// </summary>
    public static ThingsGridLayout Layout(int count, int top, float screenWidth, float screenHeight, float size)
    {
        float s = WheelSizes.For(screenWidth, screenHeight, size).Scale;
        count = Math.Clamp(count, 0, MaxItems);
        int rows = Math.Max(1, Math.Min(VisibleRows, TotalRows(count)));
        int maxTop = Math.Max(0, TotalRows(count) - VisibleRows);
        top = ClampTop(top, count);
        float cell = CellSide * s, gap = CellGap * s;
        float width = Columns * cell + (Columns - 1) * gap + 2f * Pad * s;
        float height = (Header + GridGap + rows * (CellSide + CellGap) + FooterHeight) * s;
        float edge = Edge * s;
        float left = Math.Clamp(screenWidth / 2f + Offset * s, edge, Math.Max(edge, screenWidth - edge - width));
        float topY = Math.Clamp(screenHeight / 2f - height / 2f, edge, Math.Max(edge, screenHeight - edge - height));
        var panel = new HudRect(left, topY, width, height);
        float gridTop = topY + (Header + GridGap) * s;
        HudRect track = default, thumb = default;
        if (maxTop > 0)
        {
            float trackHeight = rows * (cell + gap) - gap;
            track = new HudRect(panel.Right - BarIn * s, gridTop, Bar * s, trackHeight);
            float thumbHeight = trackHeight * rows / TotalRows(count);
            thumb = new HudRect(track.Left, gridTop + (trackHeight - thumbHeight) * top / maxTop, track.Width, thumbHeight);
        }
        return new ThingsGridLayout(panel, new HudRect(left, topY, width, Header * s), new HudRect(left, panel.Bottom - FooterHeight * s, width, FooterHeight * s),
            count, top, rows, maxTop, left + Pad * s, gridTop, cell, gap, track, thumb, s);
    }

    /// <summary>The item index under the point (<paramref name="x"/>, <paramref name="y"/>), -1 off the cells (a gap, an empty place, outside).</summary>
    public static int HitTest(in ThingsGridLayout l, float x, float y)
    {
        float step = l.Cell + l.Gap;
        if (step <= 0f || x < l.GridLeft || y < l.GridTop)
            return -1;
        int column = (int)((x - l.GridLeft) / step), row = (int)((y - l.GridTop) / step);
        if (column >= Columns || row >= l.Rows || x - l.GridLeft - column * step >= l.Cell || y - l.GridTop - row * step >= l.Cell)
            return -1;
        return l.ItemAt(row * Columns + column);
    }

    /// <summary>The item number key <paramref name="number"/> (1 to 9) clicks: the visible cell numbered so, -1 for none.</summary>
    public static int KeyItem(in ThingsGridLayout l, int number) => number is >= 1 and <= Numbered ? l.ItemAt(number - 1) : -1;

    /// <summary>The number drawn in the corner of visible place <paramref name="visible"/>: 1 to 9 on the first nine, 0 (none) after.</summary>
    public static int NumberOf(int visible) => visible >= 0 && visible < Numbered ? visible + 1 : 0;

    /// <summary>Whether the player standing at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) is on the pile's tile or next to it.</summary>
    public static bool InReach(int x, int y, int z, int pileX, int pileY, int pileZ) => z == pileZ && Math.Abs(x - pileX) <= 1 && Math.Abs(y - pileY) <= 1;

    /// <summary>
    /// The Nearby panel's rows shown: the rows its <paramref name="count"/> items fill at <paramref name="perRow"/> to a row (one with none), as many
    /// as <paramref name="room"/> pixels hold (cells of <paramref name="side"/>, <paramref name="gap"/> apart), and always at least one.
    /// </summary>
    public static int NearbyRows(int count, int perRow, float room, float side, float gap)
    {
        int wanted = Math.Max(1, (Math.Clamp(count, 0, MaxItems) + Math.Max(1, perRow) - 1) / Math.Max(1, perRow));
        int fit = side + gap > 0f ? (int)MathF.Floor((room + gap) / (side + gap)) : 1;
        return Math.Clamp(fit, 1, wanted);
    }
}
