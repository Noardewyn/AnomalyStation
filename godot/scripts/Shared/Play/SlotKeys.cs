using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>What a slot key's press or release does (<see cref="SlotKeys"/>).</summary>
public enum SlotKeyActKind : byte
{
    /// <summary>Nothing is sent.</summary>
    None,

    /// <summary>tg's click on the slot with the active hand (an item held goes in, an empty hand takes the slot's item).</summary>
    ClickSlot,

    /// <summary>The strip's highlighted item (<see cref="SlotKeyAct.Item"/>) into the active hand: the Tab inventory's click on a stored item.</summary>
    Draw,

    /// <summary>A quick tap: the inventory overlay opens on the slot's storage panel (<see cref="SlotKeyAct.Place"/>), nothing taken.</summary>
    OpenInventory,
}

/// <summary>One act of a slot key (<see cref="SlotKeys"/>): the slot's cell (1 to <see cref="SlotKeys.Count"/>), the item drawn, the storage's place.</summary>
public readonly record struct SlotKeyAct(SlotKeyActKind Kind, int Cell = 0, long Item = 0, StoragePlace Place = 0)
{
    /// <summary>Nothing.</summary>
    public static readonly SlotKeyAct None = default;
}

/// <summary>
/// DEVIATION(DV693): the bottom bar's slot keys (ui-overhaul.md section 10): the number keys 1 to 6 are tg's
/// bottom-bar slots left to right (__DEFINES/hud.dm:219-226: suit storage, ID, belt, back, left and right pocket). A press acts as tg's click on that
/// slot with the active hand: an item held goes into the slot (into a worn storage, by tg's click with an item on it); an empty hand takes the slot's
/// item. With an empty hand a slot holding a storage the server lists (<see cref="StorageOf"/>) is held instead: the strip shows its items, the wheel
/// moves the highlight and the release draws the highlighted one into the active hand; a quick tap opens the inventory on its panel; Esc or the right
/// button cancels. Every draw needs a hold and a release of its own: nothing repeats while a key stays down. Nothing is predicted: the server decides.
/// </summary>
public sealed class SlotKeys
{
    /// <summary>How many slot keys there are.</summary>
    public const int Count = 6;

    /// <summary>A release sooner than this after the press, with no scroll, is a tap: it opens the inventory and takes nothing.</summary>
    public const double TapSeconds = 0.25;

    // tg's slot ids (__DEFINES/inventory.dm: ITEM_SLOT_SUITSTORE, ITEM_SLOT_ID, ITEM_SLOT_BELT, ITEM_SLOT_BACK, ITEM_SLOT_LPOCKET, ITEM_SLOT_RPOCKET)
    private static readonly uint[] Slots = { 1u << 14, 1u << 8, 1u << 9, 1u << 10, 1u << 15, 1u << 16 };

    private static readonly StoragePlace[] Places =
    {
        StoragePlace.SuitStorage, StoragePlace.Id, StoragePlace.Belt, StoragePlace.Back, StoragePlace.LeftPocket, StoragePlace.RightPocket,
    };

    private static readonly StorageItem[] NoItems = Array.Empty<StorageItem>();

    /// <summary>The key action of slot cell <paramref name="cell"/> (1 to <see cref="Count"/>).</summary>
    public static PlayAction ActionOf(int cell) => PlayAction.SlotSuitStorage + (byte)(cell - 1);

    /// <summary>The slot cell (1 to <see cref="Count"/>) a key action presses, 0 for any other action.</summary>
    public static int CellOf(PlayAction action) => action is >= PlayAction.SlotSuitStorage and <= PlayAction.SlotRightPocket ? action - PlayAction.SlotSuitStorage + 1 : 0;

    /// <summary>tg's slot id of cell <paramref name="cell"/>, 0 out of range.</summary>
    public static uint SlotIdOf(int cell) => cell is >= 1 and <= Count ? Slots[cell - 1] : 0u;

    /// <summary>The cell (1 to <see cref="Count"/>) of tg's slot <paramref name="slotId"/>, 0 for any other slot.</summary>
    public static int CellOfSlot(uint slotId) => Array.IndexOf(Slots, slotId) + 1;

    /// <summary>Where the server lists a storage held in cell <paramref name="cell"/>'s slot.</summary>
    public static StoragePlace PlaceOf(int cell) => cell is >= 1 and <= Count ? Places[cell - 1] : 0;

    /// <summary>The storage the strip of cell <paramref name="cell"/> lists: the carried storage in its slot, unless tg hides its contents; null for none.</summary>
    public static CarriedStorage StorageOf(IReadOnlyList<CarriedStorage> storages, int cell)
    {
        StoragePlace place = PlaceOf(cell);
        if (storages == null || place == 0)
            return null;
        foreach (CarriedStorage s in storages)
        {
            if (s.Place == place && !s.Hidden)
                return s;
        }
        return null;
    }

    /// <summary>The items the strip shows for <paramref name="storage"/>, in tg's order: none for no storage or a locked one.</summary>
    public static IReadOnlyList<StorageItem> ItemsOf(CarriedStorage storage) => storage == null || storage.Locked ? NoItems : storage.Items;

    /// <summary>The own screen entry of tg's slot for cell <paramref name="cell"/> (the lowest id with that slot id), 0 when the HUD has none.</summary>
    public static long SlotEntry(ReplicaWorld replica, int cell)
    {
        uint slot = SlotIdOf(cell);
        long found = 0;
        if (replica == null || slot == 0)
            return 0;
        foreach (ScreenEntry entry in replica.Screen.Values)
        {
            if (entry.SlotId == slot && entry.HandIndex == 0 && entry.Group != HudGroup.Storage && (found == 0 || entry.Id < found))
                found = entry.Id;
        }
        return found;
    }

    /// <summary>The active hand (tg's held index, 0 for none) and the item in it (0 for none), from the own hand boxes.</summary>
    public static (int Hand, long Item) ActiveHand(ReplicaWorld replica)
    {
        if (replica == null)
            return (0, 0);
        foreach (ScreenEntry entry in replica.Screen.Values)
        {
            if (entry.HandIndex > 0 && LiveHud.IsActiveHand(replica, entry))
                return (entry.HandIndex, InventoryRules.ItemIn(entry));
        }
        return (0, 0);
    }

    /// <summary>The cell whose key is held for the strip, 0 for none.</summary>
    public int HeldCell { get; private set; }

    /// <summary>The physical key whose press started the hold (its release ends it, whatever modifiers are held then), null for none.</summary>
    public string HeldKey { get; private set; }

    /// <summary>When the held key went down.</summary>
    public double PressedAt { get; private set; }

    /// <summary>The highlighted item's place in the strip, from 0.</summary>
    public int Highlight { get; private set; }

    /// <summary>The wheel moved the highlight during this hold.</summary>
    public bool Scrolled { get; private set; }

    /// <summary>A slot key is held for the strip.</summary>
    public bool Holding => HeldCell != 0;

    /// <summary>Whether the strip is drawn at <paramref name="now"/>: once the hold is longer than a tap, or the wheel moved it.</summary>
    public bool StripShown(double now) => Holding && (Scrolled || now - PressedAt >= TapSeconds);

    /// <summary>
    /// A press of cell <paramref name="cell"/>'s key at <paramref name="now"/>, with <paramref name="held"/> in the active hand (0: empty) and
    /// <paramref name="storage"/> in the slot (<see cref="StorageOf"/>; null: none): with an item held, or no storage there, tg's click on the slot;
    /// with an empty hand on a storage, the hold starts (nothing sent; the first item highlighted), to end on the release of the physical key
    /// <paramref name="key"/> (<see cref="ReleaseKey"/>). While a key is held another press does nothing.
    /// </summary>
    public SlotKeyAct Press(int cell, long held, CarriedStorage storage, double now, string key = null)
    {
        if (cell is < 1 or > Count || Holding)
            return SlotKeyAct.None;
        if (held != 0 || storage == null)
            return new SlotKeyAct(SlotKeyActKind.ClickSlot, cell);
        (HeldCell, HeldKey, PressedAt, Highlight, Scrolled) = (cell, key, now, 0, false);
        return SlotKeyAct.None;
    }

    /// <summary>
    /// The wheel during a hold: <paramref name="step"/> 1 to the next item, -1 to the one before, wrapping round <paramref name="storage"/>'s items;
    /// false (not taken) when no key is held.
    /// </summary>
    public bool Scroll(int step, CarriedStorage storage)
    {
        if (!Holding || step == 0)
            return false;
        Scrolled = true;
        int n = ItemsOf(storage).Count;
        Highlight = n == 0 ? 0 : ((Math.Clamp(Highlight, 0, n - 1) + Math.Sign(step)) % n + n) % n;
        return true;
    }

    /// <summary>The highlighted place in <paramref name="storage"/>'s items (kept inside them when they changed during the hold), -1 when there are none.</summary>
    public int HighlightIn(CarriedStorage storage)
    {
        int n = ItemsOf(storage).Count;
        return n == 0 ? -1 : Math.Clamp(Highlight, 0, n - 1);
    }

    /// <summary>
    /// The release of cell <paramref name="cell"/>'s key at <paramref name="now"/>: a tap (sooner than <see cref="TapSeconds"/>, no scroll) opens the
    /// inventory on the slot's panel; otherwise the highlighted item of <paramref name="storage"/> is drawn, nothing for an empty or locked one. The hold
    /// ends either way. Another key's release, or one with no hold, does nothing.
    /// </summary>
    public SlotKeyAct Release(int cell, CarriedStorage storage, double now)
    {
        if (!Holding || cell != HeldCell)
            return SlotKeyAct.None;
        bool tap = !Scrolled && now - PressedAt < TapSeconds;
        int at = HighlightIn(storage);
        Cancel();
        if (tap)
            return new SlotKeyAct(SlotKeyActKind.OpenInventory, cell, Place: PlaceOf(cell));
        return at < 0 ? SlotKeyAct.None : new SlotKeyAct(SlotKeyActKind.Draw, cell, ItemsOf(storage)[at].Entity);
    }

    /// <summary>
    /// The release of the physical key <paramref name="key"/> (its bare name, the modifiers left out): when it is the key that started the hold
    /// (<see cref="HeldKey"/>), the hold's <see cref="Release"/>; any other key's release does nothing. A key bound with a modifier (Shift+3) ends its
    /// hold on its own release, whatever is held then. A slot on a lone modifier (Shift) is pressed only on that key's release (ModifierTap), so its
    /// hold ends at once: a tap, never the strip.
    /// </summary>
    public SlotKeyAct ReleaseKey(string key, CarriedStorage storage, double now)
        => Holding && key != null && key == HeldKey ? Release(HeldCell, storage, now) : SlotKeyAct.None;

    /// <summary>Ends the hold with nothing sent (Esc, the right button, the window losing the focus); false when none was held.</summary>
    public bool Cancel()
    {
        if (!Holding)
            return false;
        (HeldCell, HeldKey, PressedAt, Highlight, Scrolled) = (0, null, 0, 0, false);
        return true;
    }

    /// <summary>
    /// Sends <paramref name="act"/> through <paramref name="session"/>: the click on the slot's screen entry <paramref name="slotEntry"/>, or the move
    /// of the drawn item into the active hand <paramref name="activeHand"/> (the Tab inventory's click on a stored item). False when nothing was sent.
    /// </summary>
    public static bool Send(PlaySession session, in SlotKeyAct act, long slotEntry, int activeHand) => act.Kind switch
    {
        SlotKeyActKind.ClickSlot => slotEntry > 0 && session.Click(new ClickTarget(TargetKind.Screen, slotEntry, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None),
        SlotKeyActKind.Draw => activeHand > 0 && session.InventoryMove(act.Item, InventoryTarget.Hand, 0, activeHand),
        _ => false,
    };

    /// <summary>
    /// The strip's cells under the crosshair on a screen <paramref name="width"/> x <paramref name="height"/> at <paramref name="unit"/> screen pixels
    /// per reference pixel: at most <see cref="UiTokens.SlotStripMax"/> cells of <see cref="UiTokens.SlotStripCell"/> in a row, centred under the
    /// crosshair <see cref="UiTokens.SlotStripDrop"/> below it, a window over <paramref name="count"/> items that keeps <paramref name="highlight"/> in view
    /// (<paramref name="first"/>: the first item shown); whole pixels. One empty cell's width for no items (the "empty" or "Locked" text's place).
    /// </summary>
    public static HudRect[] StripCells(float width, float height, float unit, int count, int highlight, out int first)
    {
        int shown = Math.Clamp(count, 1, UiTokens.SlotStripMax);
        first = count <= shown ? 0 : Math.Clamp(highlight - shown / 2, 0, count - shown);
        float side = MathF.Round(UiTokens.SlotStripCell * unit), gap = MathF.Round(UiTokens.SlotStripGap * unit);
        float total = shown * side + (shown - 1) * gap;
        float left = MathF.Round((width - total) / 2f), top = MathF.Round(height / 2f + UiTokens.SlotStripDrop * unit);
        var cells = new HudRect[count == 0 ? 0 : shown];
        for (int i = 0; i < cells.Length; i++)
            cells[i] = new HudRect(left + i * (side + gap), top, side, side);
        return cells;
    }
}
