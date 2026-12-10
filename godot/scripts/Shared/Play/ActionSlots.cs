using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// ui-overhaul.md section 15 (DV698): the actions menu's nine slots and its layout. Engine-free: no Godot API here (it is compiled into
// tests/Anomaly.Server.Tests too). The slots are the client's own: they name tg's action buttons (the server's Actions message, protocol version 100),
// and using a slot is tg's click on its button. Nothing is kept across a reconnect or a round: a slot lasts while the player has its action.

/// <summary>
/// The nine slots of the actions menu, Shift+1 to Shift+9: which of tg's action buttons each holds (0: empty). A button the player gets that was never
/// seen before takes the first empty slot by itself; a button that goes away leaves its slot empty; a drop onto a slot swaps (the action that was there
/// goes to the dropped one's old slot, or out of the row when the dropped one came from the list). DEVIATION(DV792): the slots are pages of nine, up to
/// <see cref="Pages"/>; the slot numbers name the page showing (<see cref="Page"/>). A new button takes the first empty slot of the page showing, else
/// of the lowest page with room; the PDA's light (<see cref="Reserved"/>) takes slot 1 of page 1 when that is free, and the others then start at slot 2.
/// </summary>
public sealed class ActionSlots
{
    /// <summary>How many slots a page has.</summary>
    public const int Count = 9;

    /// <summary>DV792: how many pages there are at most (one digit, as Space Station 14's action bar).</summary>
    public const int Pages = 9;

    private readonly long[] _slots = new long[Count * Pages];
    private readonly HashSet<long> _known = new();

    /// <summary>DV792: the page showing, 1 to <see cref="PageLimit"/>.</summary>
    public int Page { get; private set; } = 1;

    private int _pageLimit = 1;

    /// <summary>DV792: how many pages are in use: <see cref="Pages"/> in the docked layout, 1 (upstream's nine slots) otherwise; the page showing stays within it.</summary>
    public int PageLimit
    {
        get => _pageLimit;
        set => (_pageLimit, Page) = (Math.Clamp(value, 1, Pages), Math.Min(Page, Math.Clamp(value, 1, Pages)));
    }

    /// <summary>DV792: how many times a new action landed on a page not showing (the pager's number flashes once on each).</summary>
    public int LandedAway { get; private set; }

    /// <summary>DV792: the button that takes slot 1 of page 1 when it first comes (the PDA's light); 0: none.</summary>
    public long Reserved { get; set; }

    public static int KeyPageStep(PlayAction action, bool keyboardTaken) => (action, keyboardTaken) switch
    {
        (PlayAction.PreviousAbilityPage, false) => -1,
        (PlayAction.NextAbilityPage, false) => 1,
        _ => 0,
    };

    private int Index(int page, int slot) => (page - 1) * Count + slot - 1;

    /// <summary>The button in slot <paramref name="slot"/> (1 to 9) of the page showing, 0 for an empty slot or one out of range.</summary>
    public long ButtonIn(int slot) => ButtonOn(Page, slot);

    // DEVIATION(DV792): the nine visible positions follow the page. The existing SS14 direct shortcuts retain their saved bindings.
    public long ButtonForBinding(int position, bool allowDirect) => position <= Count ? ButtonIn(position)
        : allowDirect ? ButtonAtPosition(position) : 0;

    public long ButtonAtPosition(int position)
        => position >= 1 && position <= Count * PageLimit ? _slots[position - 1] : 0;

    /// <summary>DV792: the button in slot <paramref name="slot"/> of page <paramref name="page"/>, 0 for an empty slot or one out of range.</summary>
    public long ButtonOn(int page, int slot) => slot is >= 1 and <= Count && page is >= 1 and <= Pages ? _slots[Index(page, slot)] : 0;

    /// <summary>The slot (1 to 9) of the page showing that holds <paramref name="button"/>, 0 for none.</summary>
    public int SlotOf(long button) => button == 0 ? 0 : PageOf(button) == Page ? Array.IndexOf(_slots, button) % Count + 1 : 0;

    /// <summary>DV792: the page holding <paramref name="button"/>, 0 for none.</summary>
    public int PageOf(long button)
    {
        int i = button == 0 ? -1 : Array.IndexOf(_slots, button);
        return i < 0 ? 0 : i / Count + 1;
    }

    /// <summary>DV792: the last page that holds an action (1 when none does).</summary>
    public int LastUsedPage
    {
        get
        {
            int last = Array.FindLastIndex(_slots, b => b != 0);
            return last < 0 ? 1 : last / Count + 1;
        }
    }

    /// <summary>DV792: whether the page control shows: a page but the first holds an action or shows, or an action is being dragged.</summary>
    public bool PagerShown(bool dragging) => PageLimit > 1 && (LastUsedPage > 1 || Page > 1 || dragging);

    /// <summary>
    /// DV792: the next page (<paramref name="by"/> 1) or the previous (-1): past the last page in use one empty page shows, for arranging, and then
    /// page 1 again; back from page 1, that empty page.
    /// </summary>
    public void Step(int by)
    {
        int end = Math.Min(PageLimit, LastUsedPage + 1);
        Page = by > 0 ? (Page >= end ? 1 : Page + 1) : (Page <= 1 ? end : Page - 1);
    }

    /// <summary>
    /// The buttons the player has now (<paramref name="buttons"/>, in tg's order): a slot whose button is gone is emptied, and a button not seen before
    /// takes the first empty slot (none when every page is full; it is still in the menu's list).
    /// </summary>
    public void Sync(IEnumerable<long> buttons)
    {
        var now = new List<long>(buttons ?? Array.Empty<long>());
        var present = new HashSet<long>(now);
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] != 0 && !present.Contains(_slots[i]))
                _slots[i] = 0;
        }
        _known.IntersectWith(present);
        if (Reserved != 0 && present.Contains(Reserved) && _slots[0] == 0 && _known.Add(Reserved))
            _slots[0] = Reserved;
        foreach (long button in now)
        {
            if (button == 0 || !_known.Add(button) || PageOf(button) != 0)
                continue;
            int free = FreeSlot(Page);
            for (int page = 1; free < 0 && page <= PageLimit; page++)
                free = FreeSlot(page);
            if (free < 0)
                continue;
            _slots[free] = button;
            if (free / Count + 1 != Page)
                LandedAway++;
        }
    }

    // the first empty slot of `page`, -1 for none; with the PDA's light present, slot 1 of page 1 is kept for it
    private int FreeSlot(int page)
    {
        for (int slot = 1; slot <= Count; slot++)
        {
            int i = Index(page, slot);
            if (_slots[i] == 0 && !(i == 0 && Reserved != 0 && _known.Contains(Reserved)))
                return i;
        }
        return -1;
    }

    /// <summary>
    /// <paramref name="button"/> dropped onto slot <paramref name="slot"/> of the page showing: it goes there; the button that was there goes to its old
    /// slot (a swap, on whichever page it was), or out of the row when it came from the list. Nothing for a button the player does not have or a slot out of range.
    /// </summary>
    public void Assign(long button, int slot)
    {
        if (slot is < 1 or > Count || !_known.Contains(button))
            return;
        int from = Array.IndexOf(_slots, button), to = Index(Page, slot);
        long there = _slots[to];
        _slots[to] = button;
        if (from >= 0 && from != to)
            _slots[from] = there;
    }

    /// <summary>Empties slot <paramref name="slot"/> of the page showing (a right click on it); its action stays in the list.</summary>
    public void Clear(int slot)
    {
        if (slot is >= 1 and <= Count)
            _slots[Index(Page, slot)] = 0;
    }

    /// <summary>
    /// Whether slot <paramref name="slot"/> is drawn: a slot with an action always, an empty one only while an action is being dragged, or
    /// (DEVIATION(DV795): the HUD option <paramref name="all"/>) always.
    /// </summary>
    public bool Drawn(int slot, bool dragging, bool all = false) => ButtonIn(slot) != 0 || (dragging || all) && slot is >= 1 and <= Count;

    /// <summary>The buttons of <paramref name="message"/> the client can draw (it has their screen entries), in the message's order.</summary>
    public static List<long> Drawable(ActionsMessage message, IReadOnlyDictionary<long, ScreenEntry> screen)
    {
        var buttons = new List<long>();
        foreach (ActionButtonState b in message?.Buttons ?? Array.Empty<ActionButtonState>())
        {
            if (screen == null || screen.ContainsKey(b.Button))
                buttons.Add(b.Button);
        }
        return buttons;
    }
}

/// <summary>What a press and release in the actions menu did (<see cref="ActionsMenuInput"/>).</summary>
public enum ActionsMenuOutcome : byte
{
    None = 0,

    /// <summary>A click on an action (in the list or a slot): tg's click on its button.</summary>
    Use,

    /// <summary>An action dragged onto a slot.</summary>
    Assigned,

    /// <summary>A right click emptied a slot.</summary>
    Cleared,
}

/// <summary>
/// The mouse in the actions menu: a left press on an action (in the list or in a slot) and its release without moving is a click that uses it; moved
/// past <see cref="DragStart"/> pixels it is a drag, and released over a slot it assigns the action there (<see cref="ActionSlots.Assign"/>), anywhere
/// else nothing. A right click on a slot empties it.
/// </summary>
public sealed class ActionsMenuInput
{
    /// <summary>How far the pointer moves with the button down before the press is a drag, screen pixels.</summary>
    public const float DragStart = 6f;

    private long _pressed;
    private float _pressX, _pressY;

    /// <summary>The action being dragged (0: none).</summary>
    public long Dragged { get; private set; }

    /// <summary>Whether an action is being dragged (the empty slots are drawn then, as places to drop it).</summary>
    public bool Dragging => Dragged != 0;

    /// <summary>The pointer's last place.</summary>
    public float X { get; private set; }

    /// <inheritdoc cref="X"/>
    public float Y { get; private set; }

    /// <summary>The left button went down on <paramref name="button"/> (0: on nothing that is an action).</summary>
    public void Press(long button, float x, float y)
    {
        (_pressed, _pressX, _pressY, X, Y, Dragged) = (button, x, y, x, y, 0);
    }

    /// <summary>The pointer moved.</summary>
    public void Move(float x, float y)
    {
        (X, Y) = (x, y);
        if (_pressed != 0 && Dragged == 0 && MathF.Abs(x - _pressX) + MathF.Abs(y - _pressY) > DragStart)
            Dragged = _pressed;
    }

    /// <summary>The left button came up over slot <paramref name="slotUnder"/> (1 to 9, 0 for none): what that did, and the action it did it with.</summary>
    public (ActionsMenuOutcome Outcome, long Button) Release(int slotUnder, ActionSlots slots)
    {
        long pressed = _pressed, dragged = Dragged;
        (_pressed, Dragged) = (0, 0);
        if (dragged != 0)
        {
            if (slotUnder == 0)
                return (ActionsMenuOutcome.None, 0);
            slots.Assign(dragged, slotUnder);
            return (ActionsMenuOutcome.Assigned, dragged);
        }
        return pressed != 0 ? (ActionsMenuOutcome.Use, pressed) : (ActionsMenuOutcome.None, 0);
    }

    /// <summary>A right click over slot <paramref name="slotUnder"/>: an assigned slot is emptied.</summary>
    public static ActionsMenuOutcome RightClick(int slotUnder, ActionSlots slots)
    {
        if (slots.ButtonIn(slotUnder) == 0)
            return ActionsMenuOutcome.None;
        slots.Clear(slotUnder);
        return ActionsMenuOutcome.Cleared;
    }

    /// <summary>The menu closed or the action went away: no press, no drag.</summary>
    public void Cancel() => (_pressed, Dragged) = (0, 0);
}

/// <summary>Where the actions menu's parts are this frame, screen pixels (<see cref="ActionsMenu.Layout"/>).</summary>
/// <param name="Window">The window's backing.</param>
/// <param name="Title">Its title line.</param>
/// <param name="Slots">The nine slots under the title, slot 1 first.</param>
/// <param name="List">Where the list of actions is seen (its cells are cut at it).</param>
/// <param name="Items">The list's cells (each with its name under it), scrolled.</param>
/// <param name="NameHeight">The height of the name line under each cell.</param>
/// <param name="Scroll">How far the list is scrolled (0 to <paramref name="MaxScroll"/>).</param>
/// <param name="MaxScroll">How far it can be scrolled.</param>
public sealed record ActionsMenuLayout(HudRect Window, HudRect Title, HudRect[] Slots, HudRect List, HudRect[] Items, float NameHeight, float Scroll, float MaxScroll);

/// <summary>The actions menu's layout and the top-left row of slots (ui-overhaul.md section 15).</summary>
public static class ActionsMenu
{
    /// <summary>The list's cells in one row, as the slots.</summary>
    public const int Columns = ActionSlots.Count;

    /// <summary>The share of the screen's height the window may take at most; a longer list scrolls.</summary>
    public const float MaxHeightShare = 0.7f;

    /// <summary>
    /// The nine slots of the top-left row in first person: cells of <paramref name="cell"/> pixels, <see cref="UiTokens.ActionCellGap"/> apart, from
    /// <see cref="UiTokens.ScreenMargin"/> in from the screen's top left corner, at <paramref name="unit"/> screen pixels per reference pixel.
    /// </summary>
    public static HudRect[] Row(float cell, float unit)
    {
        float margin = MathF.Round(UiTokens.ScreenMargin * unit), gap = MathF.Round(UiTokens.ActionCellGap * unit);
        var row = new HudRect[ActionSlots.Count];
        for (int i = 0; i < row.Length; i++)
            row[i] = new HudRect(margin + i * (cell + gap), margin, cell, cell);
        return row;
    }

    /// <summary>
    /// The window in the middle of a screen of <paramref name="metrics"/>: a backing (<see cref="UiTokens.StoragePanelPad"/> round its content), a title
    /// line, the nine slots in a row (cells of <paramref name="cell"/>, <see cref="UiTokens.ActionCellGap"/> apart), and under them the list of
    /// <paramref name="actions"/> actions in rows of nine, each a cell with its name under it (one cell's room when there are none). The window is as
    /// tall as its content up to <see cref="MaxHeightShare"/> of the screen; past that the list is seen in what is left and scrolls by
    /// <paramref name="scroll"/>, kept from 0 to the overflow. Everything at whole pixels.
    /// </summary>
    public static ActionsMenuLayout Layout(in HudMetrics metrics, float cell, float unit, int actions, float scroll)
    {
        float pad = MathF.Round(UiTokens.StoragePanelPad * unit * 2f), gap = MathF.Round(UiTokens.ActionCellGap * unit);
        float title = MathF.Round(UiTokens.StorageHeaderFont * unit * 1.6f), name = MathF.Round(UiTokens.SwapCapFont * unit * 1.5f);
        float width = 2 * pad + Columns * cell + (Columns - 1) * gap;
        int rows = Math.Max(1, (actions + Columns - 1) / Columns);
        float pitch = cell + name + gap;
        float content = rows * pitch;
        float fixedPart = pad + title + cell + 3 * gap + pad;
        float height = Math.Min(fixedPart + content, Math.Max(fixedPart + pitch, MathF.Floor(metrics.Height * MaxHeightShare)));
        float left = MathF.Round((metrics.Width - width) / 2f), top = MathF.Round((metrics.Height - height) / 2f);
        var window = new HudRect(left, top, width, height);
        var titleRect = new HudRect(left + pad, top + pad, width - 2 * pad, title);
        var slots = new HudRect[ActionSlots.Count];
        float slotTop = titleRect.Bottom;
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new HudRect(left + pad + i * (cell + gap), slotTop, cell, cell);
        float listTop = slotTop + cell + 3 * gap;
        var list = new HudRect(left + pad, listTop, width - 2 * pad, Math.Max(0f, window.Bottom - pad - listTop));
        float max = Math.Max(0f, content - list.Height);
        scroll = Math.Clamp(scroll, 0f, max);
        var items = new HudRect[Math.Max(0, actions)];
        for (int i = 0; i < items.Length; i++)
            items[i] = new HudRect(list.Left + i % Columns * (cell + gap), listTop + i / Columns * pitch - scroll, cell, cell);
        return new ActionsMenuLayout(window, titleRect, slots, list, items, name, scroll, max);
    }

    /// <summary>The slot (1 to 9) of <paramref name="slots"/> under the point, 0 for none.</summary>
    public static int SlotAt(IReadOnlyList<HudRect> slots, float x, float y)
    {
        for (int i = 0; i < (slots?.Count ?? 0); i++)
        {
            if (Inside(slots[i], x, y))
                return i + 1;
        }
        return 0;
    }

    /// <summary>The list's cell (from 0) under the point, within the part of the list that is seen; -1 for none.</summary>
    public static int ItemAt(ActionsMenuLayout layout, float x, float y)
    {
        if (layout == null || !Inside(layout.List, x, y))
            return -1;
        for (int i = 0; i < layout.Items.Length; i++)
        {
            HudRect r = layout.Items[i];
            if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom + layout.NameHeight)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// tg's count on an action button: the plain text of the button's own maptext (tg writes a charge, a growth or a cooldown's seconds there,
    /// <c>button.maptext</c>), drawn in the square's bottom corner; null for none.
    /// </summary>
    public static string CountOf(ReplicaWorld replica, TableRef appearance)
    {
        if (replica == null || !replica.TryGetAppearance(appearance, out AppearanceEntry look) || look.Maptext.IsNone)
            return null;
        string text = HtmlText.ToPlain(replica.ResolveString(look.Maptext))?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    /// The key bound to an action button through tg's key-combo window: the text of the button's overlay that carries maptext (tg's
    /// <c>update_keybind_maptext</c>, <c>action_button.dm</c>: "ShiftF" right-aligned on the button); null for none.
    /// </summary>
    public static string KeyOf(ReplicaWorld replica, TableRef appearance)
    {
        if (replica == null || !replica.TryGetAppearance(appearance, out AppearanceEntry look) || look.OverlayCount == 0)
            return null;
        foreach (TableRef overlay in look.Overlays)
        {
            if (replica.TryGetAppearance(overlay, out AppearanceEntry over) && !over.Maptext.IsNone
                && HtmlText.ToPlain(replica.ResolveString(over.Maptext))?.Trim() is { Length: > 0 } key)
                return key;
        }
        return null;
    }

    /// <summary>Whether the point is in <paramref name="r"/> (its left and top edges in, its right and bottom out).</summary>
    public static bool Inside(in HudRect r, float x, float y) => x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom;
}
