namespace Anomaly.Client.Shared;

/// <summary>
/// DEVIATION(DV789): tg's inventory button at its own place at the bottom left of the human HUD (the worn tab) and the block of tg's clothing slots
/// it opens above it. Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
/// </summary>
public static class WornBlock
{
    /// <summary>The screen entry id the HUD pick reports for the worn tab, which is ours, not a tg entry (<see cref="LiveHud.IsOurs"/>).</summary>
    public const long TabId = -6001;

    // tg's inventory toggle's place (code/__DEFINES/hud.dm ui_inventory)
    private static readonly ScreenLocSpec ToggleLoc = ScreenLoc.TryParse("WEST:6,SOUTH:5", out ScreenLocSpec toggle) ? toggle : default;

    /// <summary>
    /// The block's cells: tg's toggleable clothing slots (the ones tg's inventory toggle shows and hides), each at its column and row from the top in
    /// tg's own arrangement (code/__DEFINES/hud.dm ui_glasses, ui_head; ui_neck, ui_mask, ui_ears; ui_iclothing, ui_oclothing, ui_gloves; ui_shoes),
    /// by tg's slot ids (__DEFINES/inventory.dm).
    /// </summary>
    public static readonly (uint Slot, int Column, int Row)[] Cells =
    {
        (1u << 3, 0, 0), (1u << 6, 1, 0), // ITEM_SLOT_EYES, ITEM_SLOT_HEAD
        (1u << 12, 0, 1), (1u << 5, 1, 1), (1u << 4, 2, 1), // ITEM_SLOT_NECK, ITEM_SLOT_MASK, ITEM_SLOT_EARS
        (1u << 1, 0, 2), (1u << 0, 1, 2), (1u << 2, 2, 2), // ITEM_SLOT_ICLOTHING, ITEM_SLOT_OCLOTHING, ITEM_SLOT_GLOVES
        (1u << 7, 1, 3), // ITEM_SLOT_FEET
    };

    private const int Columns = 3, Rows = 4;

    /// <summary>
    /// The tab, a cell of the bar's size with its bottom left at tg's own place, and the block above it, left-aligned with it, while
    /// <paramref name="open"/> (empty, with no cell, while closed): tg's clothing slots in cells of the bar's size a storage gap apart, at the bottom
    /// row's unit (<see cref="LiveHud.BandUnit"/>), so the bar's scale sizes them with the hands. The block's cells are smaller where they would
    /// reach the hands' row (its first slot cell or the left hand) or the top-left action row.
    /// </summary>
    public static (HudRect Tab, HudRect Block, float Cell, float Gap, float Unit) Places(in HudMetrics metrics, bool open)
    {
        float u = LiveHud.BandUnit(metrics), cell = MathF.Round(UiTokens.HotbarSlot * u), gap = MathF.Round(UiTokens.StorageCellGap * u);
        float panelGap = MathF.Round(UiTokens.StoragePanelGap * u);
        HudRect toggle = ScreenLoc.Place(ToggleLoc, metrics, 32, 32, 0, 0, out _);
        var tab = new HudRect(toggle.Left, toggle.Bottom - cell, cell, cell);
        if (!open)
            return (tab, default, 0f, gap, u);
        float a = UiTokens.ActionsUnit(metrics), actionsBottom = MathF.Round(UiTokens.ScreenMargin * a) + MathF.Round(UiTokens.HotbarSlot * a);
        HandsLayout row = LiveHud.Hands(metrics, true, true);
        float rowLeft = Math.Min(row.Left.Left, row.Hotbar.Left); // ui-overhaul.md section 10: the bar's first slot cell stands left of the hands
        float side = MathF.Floor(Math.Min(Math.Min(cell, (rowLeft - panelGap - tab.Left - (Columns - 1) * gap) / Columns),
            (tab.Top - 2 * panelGap - actionsBottom - (Rows - 1) * gap) / Rows));
        (float width, float height) = (Columns * side + (Columns - 1) * gap, Rows * side + (Rows - 1) * gap);
        return (tab, new HudRect(tab.Left, tab.Top - panelGap - height, width, height), side, gap, u * side / cell);
    }

    /// <summary>Where the block <paramref name="block"/> (cells of <paramref name="cell"/>, <paramref name="gap"/> apart) shows tg's worn slot <paramref name="slotId"/>; empty for another slot or a closed block.</summary>
    public static HudRect CellOf(HudRect block, float cell, float gap, uint slotId)
    {
        if (cell <= 0f)
            return default;
        foreach ((uint slot, int column, int row) in Cells)
        {
            if (slot == slotId)
                return new HudRect(block.Left + column * (cell + gap), block.Top + row * (cell + gap), cell, cell);
        }
        return default;
    }
}
