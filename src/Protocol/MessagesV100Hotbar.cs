namespace Anomaly.Protocol;

// Protocol version 100 also (ui-overhaul.md section 10, package 3, slice 3A, DV693; docs/ai/specs/protocol.md section 99; the codec: Codec.V100Hotbar.cs).
// - Hotbar (server to client, State channel, after the tick's Delta, when it changed or a press was refused): the own human's ten hotbar cells
//   (1 to 7 the worn belt's contents, 8 and 9 the left and right pocket, 10 the ID slot), each empty, holding its item or out (its item in a hand,
//   taken from the cell), with the item's picture as the HUD draws a slot's item; whether a belt is worn; the names of the items in the own hands.
// - HotbarPress (client to server, an Action of kind 28): a press of one cell (ActionMessage.HotbarCell, MessagesV2.cs).
// Version 106 (protocol.md section 110): the Hotbar message also says the server runs the slot keys (SlotKeys, flag bit 2) instead of the belt hotbar;
// then it carries no cell, no belt and no refusal.

/// <summary>Version 100: what a hotbar cell shows.</summary>
public enum HotbarCellState : byte
{
    /// <summary>No item in the cell and none out from it.</summary>
    Empty = 0,

    /// <summary>The cell's item is in the belt, the pocket or the ID slot.</summary>
    Holding = 1,

    /// <summary>The cell's item is in one of the player's hands, taken from this cell (it goes back here).</summary>
    Out = 2,
}

/// <summary>
/// Version 100: one hotbar cell: its state, its item's picture (the item drawn alone, as a slot's <see cref="ScreenChild"/>; none for an empty cell, or an
/// item that shows nothing) and its item (<see cref="Entity"/>: the id a move names; in the belt, the pocket or the ID slot, or out in a hand; 0 for an
/// empty cell).
/// </summary>
public readonly record struct HotbarCell(HotbarCellState State, TableRef Appearance, long Entity = 0)
{
    /// <summary>An empty cell.</summary>
    public static readonly HotbarCell Empty = new(HotbarCellState.Empty, TableRef.None);
}

/// <summary>
/// Version 100: the own hotbar (DV693). Only a human has one (<see cref="Bar"/>, tg's human HUD); every other mob's message is <see cref="None"/>.
/// <see cref="RefusedCell"/> is an event, not state: the press of that cell (1 to 10) did nothing this tick (0: none).
/// </summary>
public sealed class HotbarMessage : IEquatable<HotbarMessage>
{
    /// <summary>The cells: 1 to 7 the belt, 8 and 9 the pockets, 10 the ID slot.</summary>
    public const int CellCount = 10;

    /// <summary>The belt's cells.</summary>
    public const int BeltCells = 7;

    /// <summary>No bar (a mob without the human HUD) and nothing refused, in the belt hotbar mode: what the server sends such a mob on a belt_hotbar server.</summary>
    public static readonly HotbarMessage None = new();

    /// <summary>What a client holds before the server's first Hotbar message: no bar, and the slot keys, the default mode (protocol.md section 110).</summary>
    public static readonly HotbarMessage BeforeFirst = new() { SlotKeys = true };

    private readonly HotbarCell[] _cells = new HotbarCell[CellCount];

    /// <summary>The own mob is a human: it has the bar (else every cell is empty, no belt, no names).</summary>
    public bool Bar { get; init; }

    /// <summary>A belt with a storage is worn (else the seven belt cells are empty).</summary>
    public bool BeltWorn { get; init; }

    /// <summary>Version 106: the server runs the slot keys (ui-overhaul.md section 10), not the belt hotbar: every cell empty, no belt, no refusal.</summary>
    public bool SlotKeys { get; init; }

    /// <summary>The ten cells, cell 1 first.</summary>
    public IReadOnlyList<HotbarCell> Cells
    {
        get => _cells;
        init
        {
            if (value == null || value.Count != CellCount)
                throw new ArgumentException("a hotbar has " + CellCount + " cells", nameof(value));
            for (int i = 0; i < CellCount; i++)
                _cells[i] = value[i];
        }
    }

    /// <summary>The name of the item in the left hand (tg's held index 1), null when it is empty.</summary>
    public string LeftHand { get; init; }

    /// <summary>The name of the item in the right hand, null when it is empty.</summary>
    public string RightHand { get; init; }

    /// <summary>The cell (1 to 10) whose press was refused this tick, 0 for none.</summary>
    public byte RefusedCell { get; init; }

    /// <summary>The same state with no refusal (what the server compares to decide whether the state changed).</summary>
    public HotbarMessage WithoutRefusal() => RefusedCell == 0 ? this : new HotbarMessage
    {
        Bar = Bar, BeltWorn = BeltWorn, SlotKeys = SlotKeys, Cells = _cells, LeftHand = LeftHand, RightHand = RightHand,
    };

    public bool Equals(HotbarMessage other)
    {
        if (other is null || Bar != other.Bar || BeltWorn != other.BeltWorn || SlotKeys != other.SlotKeys || RefusedCell != other.RefusedCell
            || !string.Equals(LeftHand, other.LeftHand, StringComparison.Ordinal) || !string.Equals(RightHand, other.RightHand, StringComparison.Ordinal))
            return false;
        for (int i = 0; i < CellCount; i++)
        {
            if (_cells[i] != other._cells[i])
                return false;
        }
        return true;
    }

    public override bool Equals(object obj) => Equals(obj as HotbarMessage);

    public override int GetHashCode() => HashCode.Combine(Bar, BeltWorn, SlotKeys, RefusedCell, _cells[0], _cells[CellCount - 1], LeftHand, RightHand);

    public override string ToString()
        => $"Hotbar(bar {Bar}, belt {BeltWorn}, slot keys {SlotKeys}, [{string.Join(", ", Array.ConvertAll(_cells, c => c.State == HotbarCellState.Empty ? "-" : c.State + ":" + c.Appearance + "#" + c.Entity))}], left {LeftHand}, right {RightHand}, refused {RefusedCell})";
}
