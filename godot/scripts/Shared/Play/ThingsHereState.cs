using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).
// docs/ai/specs/ui-overhaul.md 18, "Things here": the grid's own state and its decisions. GameScene.ThingsHere runs it: the freed pointer, the
// drawing, the clicks it sends and the item's wheel over the grid are the scene's; ThingsGrid is the panel's geometry.

/// <summary>What Esc closes first (<see cref="ThingsHereState.Escape"/>).</summary>
public enum ThingsEsc : byte
{
    /// <summary>Neither an item wheel nor the grid is open.</summary>
    None,

    /// <summary>The open item wheel (the grid, when it is under it, stays).</summary>
    ItemWheel,

    /// <summary>The grid.</summary>
    Grid,
}

/// <summary>
/// The "Things here" grid: whether it is open, the tile of its pile, the things listed (<see cref="PileOn"/>), the first visible row, the aimed thing
/// and this frame's layout. It follows the world once a frame (<see cref="Follow"/>) and says what a press on it means (<see cref="Press"/>).
/// </summary>
public sealed class ThingsHereState
{
    /// <summary>Whether the grid is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>The tile whose pile is listed.</summary>
    public (int X, int Y, int Z) Tile { get; private set; }

    /// <summary>The things listed, in the replica's order (<see cref="PileOn"/>).</summary>
    public List<ReplicaEntity> Items { get; } = new();

    /// <summary>The first visible row.</summary>
    public int Top { get; private set; }

    /// <summary>The thing aimed (the pointer was last over its cell), 0 for none.</summary>
    public long Aimed { get; private set; }

    /// <summary>Where the panel's parts are (the last <see cref="Open"/>, <see cref="Follow"/> or <see cref="Press"/>).</summary>
    public ThingsGridLayout Layout { get; private set; }

    /// <summary>The index of <see cref="Aimed"/> in <see cref="Items"/>, -1 when it is not listed.</summary>
    public int AimedIndex
    {
        get
        {
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Id == Aimed)
                    return i;
            return -1;
        }
    }

    /// <summary>The things lying on a tile: entities that are not mobs, the own mob (<paramref name="own"/>) left out, in the replica's order, at most <see cref="ThingsGrid.MaxItems"/>.</summary>
    public static void PileOn(ReplicaWorld replica, long own, (int X, int Y, int Z) tile, List<ReplicaEntity> into)
    {
        into.Clear();
        foreach (ReplicaEntity other in replica.Entities)
        {
            if (!other.IsMob() && other.State.X == tile.X && other.State.Y == tile.Y && other.State.Z == tile.Z && other.Id != own)
                into.Add(other);
            if (into.Count >= ThingsGrid.MaxItems)
                break;
        }
    }

    /// <summary>Opens the grid on <paramref name="tile"/>'s pile, the first thing aimed; false (left as it was) when the pile is empty.</summary>
    public bool Open((int X, int Y, int Z) tile, ReplicaWorld replica, long own, float screenWidth, float screenHeight, float size)
    {
        Tile = tile;
        PileOn(replica, own, tile, Items);
        if (Items.Count == 0)
            return false;
        (IsOpen, Top, Aimed) = (true, 0, Items[0].Id);
        Layout = ThingsGrid.Layout(Items.Count, 0, screenWidth, screenHeight, size);
        return true;
    }

    /// <summary>Closes the grid; true when it was open.</summary>
    public bool Close()
    {
        if (!IsOpen)
            return false;
        IsOpen = false;
        return true;
    }

    /// <summary>
    /// Once a frame while open, after the scene's own reasons to close (cursor mode, a window, another wheel, no session): why the grid closes now
    /// (no own mob, the player out of reach of the tile, the pile empty), or null while it stays, the list, the scroll and the layout following the
    /// world and the aim following <paramref name="pointer"/> (none while the item's wheel is over the grid). It does not close the grid itself.
    /// </summary>
    public string Follow(ReplicaWorld replica, long own, float screenWidth, float screenHeight, float size, (float X, float Y)? pointer)
    {
        if (!replica.TryGet(own, out ReplicaEntity me))
            return "no own mob";
        if (!ThingsGrid.InReach(me.State.X, me.State.Y, me.State.Z, Tile.X, Tile.Y, Tile.Z))
            return "out of reach";
        PileOn(replica, own, Tile, Items);
        if (Items.Count == 0)
            return "the pile is empty";
        Top = ThingsGrid.ClampTop(Top, Items.Count);
        Layout = ThingsGrid.Layout(Items.Count, Top, screenWidth, screenHeight, size);
        if (pointer is (float x, float y))
        {
            int under = ThingsGrid.HitTest(Layout, x, y);
            if (under >= 0)
                Aimed = Items[under].Id;
        }
        if (AimedIndex < 0)
            Aimed = 0; // the aimed thing left the tile
        return null;
    }

    /// <summary>The mouse wheel over the grid: <paramref name="steps"/> rows down (negative: up), kept in range.</summary>
    public void Scroll(int steps) => Top = ThingsGrid.Scrolled(Top, steps, Items.Count);

    /// <summary>
    /// A button pressed at (<paramref name="x"/>, <paramref name="y"/>) over the open grid: the index of the thing whose cell is under it, now aimed,
    /// or -1 off the cells. A left click on it is tg's click on <see cref="TargetOf"/> (<see cref="ClickCloses"/>), a right click opens its wheel at
    /// <see cref="CellCentre"/>.
    /// </summary>
    public int Press(float x, float y, float screenWidth, float screenHeight, float size)
    {
        Layout = ThingsGrid.Layout(Items.Count, Top, screenWidth, screenHeight, size);
        int item = ThingsGrid.HitTest(Layout, x, y);
        if (item >= 0)
            Aimed = Items[item].Id;
        return item;
    }

    /// <summary>The thing at <paramref name="item"/> as the target of a click, a hover or its wheel.</summary>
    public ClickTarget TargetOf(int item) => new(TargetKind.Entity, Items[item].Id, 0, 0, 0, 16, 16);

    /// <summary>The middle of <paramref name="item"/>'s cell (it is visible: it was pressed or numbered).</summary>
    public (float X, float Y) CellCentre(int item)
    {
        HudRect cell = Layout.CellAt(item - Layout.Top * ThingsGrid.Columns);
        return (cell.Left + cell.Width / 2f, cell.Top + cell.Height / 2f);
    }

    /// <summary>The thing the number key <paramref name="number"/> (1 to 9) left-clicks, -1 for none.</summary>
    public int KeyItem(int number) => ThingsGrid.KeyItem(Layout, number);

    /// <summary>Whether a left click on a thing closes the grid: a plain one does; one with Shift, Ctrl or Alt leaves it open.</summary>
    public static bool ClickCloses(ClickModifiers modifiers) => modifiers == ClickModifiers.None;

    /// <summary>
    /// What Esc closes before anything else: an open item wheel first (<paramref name="itemWheelOpen"/>: the grid's thing's, or the inventory's),
    /// which goes back to the grid when it was over it; else the grid; else nothing of these (the windows behind them are next).
    /// </summary>
    public ThingsEsc Escape(bool itemWheelOpen) => itemWheelOpen ? ThingsEsc.ItemWheel : IsOpen ? ThingsEsc.Grid : ThingsEsc.None;

    /// <summary>Whether the end of a thing's wheel over the grid closes the grid: a pick does; Cancel, the centre or another button go back to it.</summary>
    public static bool WheelEndCloses(RadialOutcome outcome, in RadialEntry picked) => outcome == RadialOutcome.Choice && picked.Kind != RadialKind.Cancel;
}
