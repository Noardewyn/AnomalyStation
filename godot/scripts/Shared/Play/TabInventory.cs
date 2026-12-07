using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// ui-overhaul.md section 12, slice 4A: the Tab inventory on the human HUD. Engine-free: no Godot API here (it is compiled into
// tests/Anomaly.Server.Tests too). Under Tab the chat window is docked as the left column, and the middle column holds the character panel: the own
// sprite facing the viewer with tg's worn slots round it by body position. The slots are tg's own screen entries re-placed; the sprite is ours.
// DEVIATION(DV694): the character panel is not tg's (its native inventory panel is gone); the sprite takes clicks as the health doll does.
// The overlay opens with the inventory key (I) only, so a machine's window freeing the cursor does not open it; Tab frees the cursor and shows no
// overlay (TabPressed, InventoryPressed).

/// <summary>Where the Tab inventory's parts go this frame, screen pixels (<see cref="TabInventory.Layout"/>).</summary>
/// <param name="Chat">The chat window's docked place (the left column); empty where it has no room.</param>
/// <param name="Sprite">The square the own sprite's 32 x 32 icon square fills; empty where the panel is left out.</param>
/// <param name="SpriteScale">Screen pixels per tg pixel of the sprite: a whole number.</param>
/// <param name="Cells">The worn slots' cells in <see cref="TabInventory.CellOf"/>'s order; null where the panel is left out.</param>
/// <param name="CellUnit">Screen pixels per reference pixel of the cells (the bar's unit, less where they were made smaller to fit).</param>
/// <param name="Column">Slice 4B-2: the right column the storage panels stand in (<see cref="StorageColumn"/>); empty where it has no room.</param>
/// <param name="Middle">Slice 4D-1: the middle column cut clear of what stands there (the box the character panel is centred in); the strip view puts the storages there.</param>
public readonly record struct TabInventoryLayout(HudRect Chat, HudRect Sprite, int SpriteScale, HudRect[] Cells, float CellUnit, HudRect Column = default, HudRect Middle = default)
{
    /// <summary>Slice 4D-1: the middle and right columns taken as one, cut clear of what stands there: the strip panel's place where the right column is too narrow for it.</summary>
    public HudRect Both { get; init; }

    /// <summary>The see-through backing behind the sprite and the cells (<see cref="UiTokens.StoragePanelBack"/>), inside <see cref="Middle"/>; empty where the panel is left out.</summary>
    public HudRect Backing { get; init; }

    /// <summary>Whether the character panel is shown.</summary>
    public bool Shown => Cells != null && Sprite.Width > 0f;

    /// <summary>The cell of the worn slot number <paramref name="cell"/> (<see cref="TabInventory.CellOf"/>); empty for none or without the panel.</summary>
    public HudRect CellAt(int cell) => Shown && cell >= 0 && cell < Cells.Length ? Cells[cell] : default;
}

/// <summary>The Tab inventory's layout and rules (ui-overhaul.md section 12, slice 4A).</summary>
public static class TabInventory
{
    /// <summary>The screen entry id the HUD pick reports for the own sprite, which is ours, not a tg entry: below zero, as the storage panels' cells are.</summary>
    public const long SpriteId = -100;

    /// <summary>
    /// tg's worn slots in the panel (__DEFINES/inventory.dm), in the order of <see cref="TabInventoryLayout.Cells"/>: above the sprite a row of the
    /// ears, the head and the eyes, under it the mask, under that the neck; left of the sprite, top to bottom, the suit, the uniform and the gloves;
    /// right of it the back, suit storage and the belt; under it the shoes. Those three are also the bottom bar's cells (ui-overhaul.md section 10:
    /// tg's six bottom slots, shown in both places; the pockets and the ID slot only on the bar); the strip view places a target's by this arrangement.
    /// </summary>
    private static readonly uint[] SlotOrder =
    {
        1u << 4, 1u << 6, 1u << 3, // ITEM_SLOT_EARS, ITEM_SLOT_HEAD, ITEM_SLOT_EYES
        1u << 5, 1u << 12, // ITEM_SLOT_MASK, ITEM_SLOT_NECK
        1u << 0, 1u << 1, 1u << 2, // ITEM_SLOT_OCLOTHING, ITEM_SLOT_ICLOTHING, ITEM_SLOT_GLOVES
        1u << 10, 1u << 14, 1u << 9, // ITEM_SLOT_BACK, ITEM_SLOT_SUITSTORE, ITEM_SLOT_BELT
        1u << 7, // ITEM_SLOT_FEET
    };

    /// <summary>How many worn slots the panel has.</summary>
    public const int CellCount = 12;

    /// <summary>The panel's cell (0 to 11) of tg's slot <paramref name="slotId"/>; -1 for a slot the panel does not show (the pockets, the ID slot, a hand).</summary>
    public static int CellOf(uint slotId) => Array.IndexOf(SlotOrder, slotId);

    // tg's action buttons at the top left: the first row of listed buttons and, under it whenever the mob has any action, the palette button
    // (action_group.dm palette/refresh_actions: ui_action_palette_offset(0)); its place is the least the Tab inventory keeps clear of
    private static readonly ScreenLocSpec ActionPalette = ScreenLoc.TryParse("WEST+0:23,NORTH-1:5", out ScreenLocSpec spec) ? spec : default;

    /// <summary>
    /// The Tab inventory's places on the human HUD under Tab, depending on the screen and the scale, the bottom row (<paramref name="hands"/>), the
    /// vitals (<paramref name="vitals"/>, their pictures and every place a chip can take) and tg's entries still drawn (<paramref name="tgDrawn"/>:
    /// the action buttons at the top left, the combat toggle and the Tab row at the bottom right, tg's status column with the reduced vitals):
    /// <list type="bullet">
    /// <item><description>the chat column: from the screen's left edge to <see cref="UiTokens.OverlayLeftShare"/> of its width, from
    /// <see cref="UiTokens.ChatRowGap"/> under tg's action buttons (the first row and the palette button under it, whether shown or not, or the lowest
    /// of tg's entries, the vitals' pictures or the chips' places over the column where there are more) down to that gap over the bottom row's top
    /// line (the active hand box's) or over the highest of them standing in the column's lower half; empty (the chat stays undocked) where nothing
    /// is left between;</description></item>
    /// <item><description>the character panel on its see-through backing (<see cref="TabInventoryLayout.Backing"/>), centred in the middle column (<see cref="UiTokens.OverlayLeftShare"/> to
    /// <see cref="UiTokens.OverlayRightShare"/> of the width) between the same top and bottom, and clear of everything above: the sprite at
    /// <see cref="UiTokens.TabSpritePixels"/> screen pixels per tg pixel at the reference size, a whole number, the slots round it as cells of the
    /// bar's size, <see cref="UiTokens.TabCellGap"/> apart and <see cref="UiTokens.TabSpriteGap"/> from the sprite. Where it does not fit the sprite
    /// steps down a whole number at a time, then the cells (and their gaps) are made smaller, down to <see cref="UiTokens.TabCellMinPixels"/>; below
    /// that the panel is left out.</description></item>
    /// </list>
    /// Everything at whole pixels.
    /// </summary>
    public static TabInventoryLayout Layout(in HudMetrics metrics, in HandsLayout hands, in LiveHudLayout vitals, IReadOnlyList<HudRect> tgDrawn, int chips = LiveHud.MaxChips)
    {
        float u = UiTokens.Unit(metrics), gap = MathF.Round(UiTokens.ChatRowGap * u);
        float split = MathF.Round(UiTokens.OverlayLeftShare * metrics.Width), end = MathF.Round(UiTokens.OverlayRightShare * metrics.Width);
        float firstRow = MathF.Ceiling(ScreenLoc.Place(ActionPalette, metrics, 32, 32, 0, 0, out _).Bottom);
        // the bottom row's top line: the active hand's box, whichever hand is active, so nothing moves with a swap
        float rowTop = MathF.Floor(hands.Hotbar.Bottom - MathF.Round(UiTokens.HandActive * hands.Unit));
        float half = metrics.Height / 2f;

        // whatever else stands on the screen: tg's entries still drawn, the vitals and every place a chip can take (a portrait screen's chips left of
        // the vitals reach into the left columns)
        var obstacles = new List<HudRect>(tgDrawn);
        obstacles.Add(vitals.Doll);
        if (vitals.Vitals)
        {
            obstacles.Add(vitals.Health);
            obstacles.Add(vitals.Mood);
            obstacles.Add(vitals.Stamina);
        }
        // the places of `chips` chips (the caller's room for them: the most there can be, or those shown with a column's worth at least, so a
        // narrow screen keeps its storage column)
        for (int n = 0; n <= chips; n++)
            obstacles.AddRange(LiveHud.AlertStack(metrics, n, vitals));

        // the chat column, under what stands over it in the top half and over what stands in it in the bottom half; left undocked (empty) where
        // nothing is left between
        float chatTop = firstRow, chatBottom = rowTop;
        foreach (HudRect r in obstacles)
        {
            if (r.Width <= 0f || r.Height <= 0f || r.Right <= 0f || r.Left >= split)
                continue;
            if (r.Top < half)
                chatTop = Math.Max(chatTop, MathF.Ceiling(r.Bottom));
            else
                chatBottom = Math.Min(chatBottom, MathF.Floor(r.Top));
        }
        chatTop += gap;
        chatBottom -= gap;
        HudRect chat = chatBottom > chatTop ? new HudRect(0f, chatTop, split, chatBottom - chatTop) : default;

        // slice 4B-2: the right column, from the middle column's end (and a gap) to the vitals' left edge, from the chat column's top line to the gap
        // over the bottom row, cut clear of the same
        float columnRight = MathF.Floor(Math.Min(metrics.Width, LiveHud.LeftOfVitals(vitals, metrics)));
        HudRect column = Clear(Span(end + gap, chat.Height > 0f ? chat.Top : firstRow + gap, columnRight, rowTop - gap), obstacles, gap);
        // slice 4D-1: the middle and right columns as one, cut clear of the same (the strip panel where the right column is too narrow for it)
        HudRect both = Clear(Span(split, chat.Height > 0f ? chat.Top : firstRow + gap, columnRight, rowTop - gap), obstacles, gap);

        // the middle column, cut clear of the same
        var box = new HudRect(split, firstRow + gap, end - split, rowTop - gap - (firstRow + gap));
        box = Clear(box, obstacles, gap);
        if (box.Width <= 0f || box.Height <= 0f)
            return new TabInventoryLayout(chat, default, 0, null, 0f, column) { Both = both };

        // the panel at TabPanelGrowth of the bar's size, stepping down from there where it does not fit
        float full = MathF.Round(LiveHud.BarCell(hands, 1).Width * UiTokens.TabPanelGrowth);
        int first = Math.Max(1, (int)Math.Round(UiTokens.TabSpritePixels * UiTokens.TabPanelGrowth * UiTokens.Unit(metrics), MidpointRounding.AwayFromZero));
        // on a lower screen the whole panel steps down: the sprite a tg pixel at a time and the cells with it, in the same proportion
        for (int s = first; s >= 1; s--)
        {
            float cell = Math.Max(UiTokens.TabCellMinPixels, MathF.Round(full * s / first));
            if (TryPanel(box, s, cell, out HudRect sprite, out HudRect[] cells, out HudRect backing))
                return new TabInventoryLayout(chat, sprite, s, cells, cell / UiTokens.HotbarSlot, column, box) { Both = both, Backing = backing };
        }
        for (float side = MathF.Round(full / first) - 1f; side >= UiTokens.TabCellMinPixels; side--)
        {
            if (TryPanel(box, 1, side, out HudRect sprite, out HudRect[] cells, out HudRect backing))
                return new TabInventoryLayout(chat, sprite, 1, cells, side / UiTokens.HotbarSlot, column, box) { Both = both, Backing = backing };
        }
        return new TabInventoryLayout(chat, default, 0, null, 0f, column, box) { Both = both };
    }

    /// <summary>The sprite's scale at this size before it steps down to fit: <see cref="UiTokens.TabSpritePixels"/> at the reference size, a whole number, at least 1.</summary>
    public static int FirstScale(in HudMetrics metrics) => Math.Max(1, (int)Math.Round(UiTokens.TabSpritePixels * UiTokens.Unit(metrics), MidpointRounding.AwayFromZero));

    // The largest part of `box` clear of every obstacle (each kept `gap` away): for each obstacle in it, the cut (above, below, left or right of
    // it) that keeps the most room. Empty where nothing is left.
    private static HudRect Clear(HudRect box, List<HudRect> obstacles, float gap)
    {
        for (int pass = 0; pass <= obstacles.Count; pass++)
        {
            bool cut = false;
            foreach (HudRect o in obstacles)
            {
                if (box.Width <= 0f || box.Height <= 0f)
                    return default;
                if (!Over(box, o))
                    continue;
                HudRect best = default;
                foreach (HudRect option in new[]
                {
                    Span(MathF.Ceiling(o.Right + gap), box.Top, box.Right, box.Bottom), Span(box.Left, box.Top, MathF.Floor(o.Left - gap), box.Bottom),
                    Span(box.Left, MathF.Ceiling(o.Bottom + gap), box.Right, box.Bottom), Span(box.Left, box.Top, box.Right, MathF.Floor(o.Top - gap)),
                })
                {
                    if (option.Width * option.Height > best.Width * best.Height)
                        best = option;
                }
                box = best;
                cut = true;
            }
            if (!cut)
                return box;
        }
        return box;
    }

    private static HudRect Span(float left, float top, float right, float bottom)
        => right > left && bottom > top ? new HudRect(left, top, right - left, bottom - top) : default;

    // The panel with the sprite at `scale` and cells of `side`, centred in `box` with its backing (BackingPad round the sprite and the cells): false
    // where the backing is larger than the box or the parts would overlap.
    private static bool TryPanel(HudRect box, int scale, float side, out HudRect sprite, out HudRect[] cells, out HudRect backing)
    {
        (sprite, cells, backing) = (default, null, default);
        float pad = BackingPad(side);
        if (!Arrangement(scale, side, out HudRect[] at, out HudRect bounds, out _, out _) || bounds.Width + 2 * pad > box.Width || bounds.Height + 2 * pad > box.Height)
            return false;
        // the sprite's top left on the screen, so the whole panel is centred in the box at whole pixels
        float x = MathF.Floor(box.Left + (box.Width - bounds.Width) / 2f) - bounds.Left, y = MathF.Floor(box.Top + (box.Height - bounds.Height) / 2f) - bounds.Top;
        float p = HudMetrics.IconPixels * scale;
        sprite = new HudRect(x, y, p, p);
        cells = new HudRect[CellCount];
        for (int i = 0; i < CellCount; i++)
            cells[i] = new HudRect(x + at[i].Left, y + at[i].Top, side, side);
        backing = new HudRect(x + bounds.Left - pad, y + bounds.Top - pad, bounds.Width + 2 * pad, bounds.Height + 2 * pad);
        return true;
    }

    /// <summary>The room between the character panel's backing and the sprite and cells it holds, for cells of <paramref name="side"/> (<see cref="UiTokens.CharacterBackPad"/> scaled with them).</summary>
    public static float BackingPad(float side) => Math.Max(1f, MathF.Round(UiTokens.CharacterBackPad * side / UiTokens.HotbarSlot));

    /// <summary>
    /// The worn slots' arrangement round a sprite at <paramref name="scale"/> with cells of <paramref name="side"/> (<see cref="CellOf"/>'s order),
    /// relative to the sprite's top left: <paramref name="at"/>, the box round the sprite and the cells (<paramref name="bounds"/>), the gap between two
    /// cells (<paramref name="gap"/>) and between the sprite and the cells (<paramref name="spriteGap"/>), all scaled with the cells. False where the
    /// parts would overlap. Slice 4D-1: the strip panel places the target's cells by it too.
    /// </summary>
    public static bool Arrangement(int scale, float side, out HudRect[] at, out HudRect bounds, out float gap, out float spriteGap)
    {
        float k = side / UiTokens.HotbarSlot, p = HudMetrics.IconPixels * scale, c = side;
        float g = Math.Max(0f, MathF.Round(UiTokens.TabCellGap * k)), big = Math.Max(1f, MathF.Round(UiTokens.TabSpriteGap * k));
        (gap, spriteGap) = (g, big);
        // relative to the sprite's top left: the row of ears, head and eyes, the mask and the neck in a column above it, the shoes under it
        float headLeft = MathF.Floor((p - c) / 2f);
        float neckTop = -big - c, maskTop = neckTop - g - c, rowTop = maskTop - g - c;
        float columnTop = MathF.Floor((p - (3 * c + 2 * g)) / 2f);
        at = new HudRect[CellCount];
        at[0] = new HudRect(headLeft - g - c, rowTop, c, c);
        at[1] = new HudRect(headLeft, rowTop, c, c);
        at[2] = new HudRect(headLeft + c + g, rowTop, c, c);
        at[3] = new HudRect(headLeft, maskTop, c, c);
        at[4] = new HudRect(headLeft, neckTop, c, c);
        // the side columns clear of the head's column too, where the sprite is narrower than a cell (a scale of 1)
        float sideLeft = Math.Min(-big - c, headLeft - g - c), sideRight = Math.Max(p + big, headLeft + c + g);
        for (int i = 0; i < 3; i++)
        {
            at[5 + i] = new HudRect(sideLeft, columnTop + i * (c + g), c, c);
            at[8 + i] = new HudRect(sideRight, columnTop + i * (c + g), c, c);
        }
        at[11] = new HudRect(headLeft, p + big, c, c);
        var own = new HudRect(0f, 0f, p, p);
        float left = own.Left, top = own.Top, right = own.Right, bottom = own.Bottom;
        for (int i = 0; i < CellCount; i++)
        {
            (left, top, right, bottom) = (Math.Min(left, at[i].Left), Math.Min(top, at[i].Top), Math.Max(right, at[i].Right), Math.Max(bottom, at[i].Bottom));
            bool overlap = Over(at[i], own);
            for (int j = 0; j < i && !overlap; j++)
                overlap = Over(at[i], at[j]);
            if (overlap)
            {
                bounds = default;
                return false;
            }
        }
        bounds = new HudRect(left, top, right - left, bottom - top);
        return true;
    }

    private static bool Over(HudRect a, HudRect b)
        => a.Width > 0 && a.Height > 0 && b.Width > 0 && b.Height > 0 && a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    /// <summary>
    /// Where the chat window is docked: the layout's chat column while the inventory overlay is open (<paramref name="inventoryOpen"/>, DV694) on the human HUD
    /// (<paramref name="humanHud"/>) where the column has room; null otherwise (the window stands at its own place).
    /// </summary>
    public static HudRect? ChatDock(bool inventoryOpen, bool humanHud, in TabInventoryLayout layout)
        => inventoryOpen && humanHud && layout.Chat.Width > 0f && layout.Chat.Height > 0f ? layout.Chat : null;

    /// <summary>
    /// What a click on the own sprite (<paramref name="clicked"/>, the HUD pick's <see cref="SpriteId"/>) is, as a click on the health doll is
    /// (D183, DV72; <paramref name="zone"/> the part under the point, <see cref="BodyZoneAim"/>'s nine zones): Ctrl+click is a ctrl-click on the own
    /// mob aimed at the limb clicked (tg grasps it); with an item in the active hand a plain click is a click on the own mob aimed at the part
    /// clicked (the item used on oneself there); any other click is a click on tg's health doll <paramref name="dollEntry"/> (an empty hand's is tg's
    /// self-check), or nothing without one. Any other target is kept.
    /// </summary>
    public static ClickTarget SelfClick(in ClickTarget clicked, ClickModifiers modifiers, bool holdsItem, long ownEntity, long dollEntry, AimZone zone)
    {
        if (clicked.Kind != TargetKind.Screen || clicked.Id != SpriteId)
            return clicked;
        if (ownEntity != 0 && (modifiers & ClickModifiers.Ctrl) != 0)
            return new ClickTarget(TargetKind.Entity, ownEntity, 0, 0, 0, 0, 0, BodyZoneMap.LimbOf(zone));
        if (ownEntity != 0 && holdsItem && modifiers == ClickModifiers.None && zone != AimZone.None)
            return new ClickTarget(TargetKind.Entity, ownEntity, 0, 0, 0, 0, 0, zone);
        return dollEntry != 0 ? new ClickTarget(TargetKind.Screen, dollEntry, 0, 0, 0, 16, 16) : ClickTarget.None;
    }

    /// <summary>
    /// Where the whole composed <paramref name="picture"/> (its icon square's lower left corner at <paramref name="originX"/>,
    /// <paramref name="originY"/>) is drawn for the sprite's <paramref name="square"/>, so every opaque pixel of it stands inside the square: as
    /// <see cref="ScreenLoc.FitIcon"/> places it where it already does, moved by whole tg pixels where its opaque pixels reach past the square (a
    /// species set higher or lower in its icon, a hat), and made smaller only where they are larger than the square (a whole number of screen pixels
    /// per tg pixel while that is at least 1). <see cref="ScreenLoc.FitIcon"/>'s place for a picture with no opaque pixel.
    /// </summary>
    public static HudRect FitWhole(in HudRect square, Raster picture, int originX, int originY)
    {
        HudRect icon = ScreenLoc.FitIcon(square, picture.Width, picture.Height, originX, originY);
        // the opaque pixels' bounds: columns from the left, rows from the top of the picture
        int left = int.MaxValue, right = -1, top = int.MaxValue, bottom = -1;
        for (int row = 0; row < picture.Height; row++)
            for (int col = 0; col < picture.Width; col++)
            {
                if (picture.Pixels[(row * picture.Width + col) * 4 + 3] < BillboardMath.PickAlpha)
                    continue;
                (left, right, top, bottom) = (Math.Min(left, col), Math.Max(right, col), Math.Min(top, row), Math.Max(bottom, row));
            }
        if (right < 0)
            return icon;
        float k = icon.Width / picture.Width, w = right - left + 1, h = bottom - top + 1;
        float fit = Math.Min(k, Math.Min(square.Width / w, square.Height / h));
        if (fit < k)
            k = fit >= 1f ? MathF.Floor(fit) : fit;
        // the picture at scale k centred on the square's centre as FitIcon centres it, then moved by whole tg pixels until its opaque pixels are inside
        float x = MathF.Round(square.Left + square.Width / 2f - (originX + 16f) * k), y = MathF.Round(square.Bottom - square.Height / 2f - (picture.Height - originY - 16f) * k);
        float shiftX = Shift(x + left * k, x + (right + 1) * k, square.Left, square.Right, k);
        float shiftY = Shift(y + top * k, y + (bottom + 1) * k, square.Top, square.Bottom, k);
        return new HudRect(x + shiftX, y + shiftY, picture.Width * k, picture.Height * k);
    }

    // How far a span from `low` to `high` moves to stand between `min` and `max`, in whole steps of `step` where it fits after them.
    private static float Shift(float low, float high, float min, float max, float step)
    {
        if (low < min)
            return Math.Min(MathF.Ceiling((min - low) / step) * step, max - high);
        if (high > max)
            return Math.Max(-MathF.Ceiling((high - max) / step) * step, min - low);
        return 0f;
    }

    /// <summary>
    /// DV694: Tab (cursor mode's key) pressed with cursor mode <paramref name="cursor"/> and the inventory overlay <paramref name="inventory"/>: what
    /// they become. Tab only frees the cursor, with no overlay; pressed again (cursor mode on for any reason, the inventory open or not) it returns
    /// to the view and closes the inventory.
    /// </summary>
    public static (bool Cursor, bool Inventory) TabPressed(bool cursor, bool inventory) => cursor ? (false, false) : (true, false);

    /// <summary>
    /// DV694: the inventory key (I by default) pressed: on the human HUD it opens the inventory overlay, freeing the cursor, or closes it and returns
    /// to the view; on another HUD (no inventory overlay) it does what Tab does, as it did before.
    /// </summary>
    public static (bool Cursor, bool Inventory) InventoryPressed(bool cursor, bool inventory, bool humanHud)
        => !humanHud ? TabPressed(cursor, inventory) : inventory ? (false, false) : (true, true);

    /// <summary>
    /// DV694: something tg opens that the inventory shows (a container opened or opened again, a strip window, a listed storage's window): on the
    /// human HUD the inventory opens with the cursor free; elsewhere nothing changes (such events only come on the human HUD).
    /// </summary>
    public static (bool Cursor, bool Inventory) InventoryEvent(bool cursor, bool inventory, bool humanHud) => humanHud ? (true, true) : (cursor, inventory);

    /// <summary>The words the pointer's prompt names a part of the sprite by; null for none.</summary>
    public static string PartName(AimZone zone) => zone switch
    {
        AimZone.Head => "Head",
        AimZone.Eyes => "Eyes",
        AimZone.Mouth => "Mouth",
        AimZone.Chest => "Chest",
        AimZone.Groin => "Groin",
        AimZone.LeftArm => "Left arm",
        AimZone.RightArm => "Right arm",
        AimZone.LeftLeg => "Left leg",
        AimZone.RightLeg => "Right leg",
        _ => null,
    };

    /// <summary>
    /// Whether the player taking damage (<paramref name="damaged"/>: the health doll shows more damage than before) closes the inventory overlay and
    /// returns to the view: only while the inventory is open (<paramref name="inventoryOpen"/>; cursor mode alone, Tab's, is not closed by damage, as
    /// before the inventory overlay existed), and not while the player types in a text field (<paramref name="typing"/>) or a window that needs the
    /// pointer is open (<paramref name="pointerWindow"/>).
    /// </summary>
    public static bool CloseOnDamage(bool damaged, bool inventoryOpen, bool typing, bool pointerWindow) => damaged && inventoryOpen && !typing && !pointerWindow;
}

/// <summary>
/// Keeps tg's inventory expanded on the human HUD (slice 4A), so tg's worn slots exist as screen entries under Tab: the client clicks tg's inventory
/// toggle once when it shows collapsed (tg's <c>toggle</c> state), and again only after it has shown expanded since (<c>toggle_active</c>: the server
/// collapsed it again, a new HUD).
/// </summary>
public sealed class InventoryExpander
{
    private long _clicked;

    /// <summary>
    /// The toggle entry to click this frame (0: none), given the toggle entry showing collapsed (<paramref name="collapsed"/>) or expanded
    /// (<paramref name="expanded"/>) now (0 where there is none).
    /// </summary>
    public long Next(long collapsed, long expanded)
    {
        if (expanded != 0)
        {
            _clicked = 0;
            return 0;
        }
        if (collapsed == 0 || collapsed == _clicked)
            return 0;
        _clicked = collapsed;
        return collapsed;
    }
}
