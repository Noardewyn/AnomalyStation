using System.Linq;
using Godot;
using Anomaly.Client.Hud;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Client;

// ui-overhaul.md 18, "Things here": a grid instead of a second wheel. The wheel's "Things here" opens a panel of the pile beside the crosshair
// (Hud/ThingsGridView, laid out by Shared/Play/ThingsGrid) and frees the pointer over its first cell, without cursor mode: the view does not turn
// and the Tab inventory does not open. A cell under the pointer is aimed and hovered; a left click is tg's click on the item (a plain one closes the
// grid), a right click opens the item's world wheel at the cell (the inventory wheel's way, OpenItemWheel), the number keys click the numbered
// cells, the mouse wheel scrolls the rows, Esc closes. The grid follows the world and closes by itself (ThingsHereEnds).
public partial class GameScene
{
    private ThingsGridView _thingsView;
    private bool _pileOpen;
    private (int X, int Y, int Z) _pileTile;
    private readonly List<ReplicaEntity> _pileItems = new();
    private int _pileTop;
    private long _pileAimed; // the item aimed (the pointer was last over its cell), 0 for none
    private ThingsGridLayout _pileLayout;

    private void BuildThingsHere(CanvasLayer ui, ReplicaWorld replica, IAppearanceTextures textures)
    {
        _thingsView = new ThingsGridView();
        ui.AddChild(_thingsView);
        _thingsView.Bind(replica, textures);
    }

    // The tile a wheel's target lies on (a turf's own, a thing's), false for none.
    private bool TileOfTarget(in ClickTarget target, out (int X, int Y, int Z) tile)
    {
        tile = default;
        if (!target.IsSet || target.Kind == TargetKind.Screen)
            return false;
        if (target.Kind is TargetKind.Turf or TargetKind.Ceiling)
            tile = (target.X, target.Y, target.Z);
        else if (_feed.Replica.TryGet(target.Id, out ReplicaEntity e))
            tile = (e.State.X, e.State.Y, e.State.Z);
        else
            return false;
        return true;
    }

    // The things lying on a tile: entities that are not mobs, the own mob left out, in the replica's order, at most ThingsGrid.MaxItems.
    private void PileOn((int X, int Y, int Z) tile, List<ReplicaEntity> into)
    {
        into.Clear();
        foreach (ReplicaEntity other in _feed.Replica.Entities)
        {
            if (!other.IsMob() && other.State.X == tile.X && other.State.Y == tile.Y && other.State.Z == tile.Z && other.Id != _feed.OwnEntity)
                into.Add(other);
            if (into.Count >= ThingsGrid.MaxItems)
                break;
        }
    }

    private Vector2 ScreenSize => GetViewport().GetVisibleRect().Size;

    // The wheel's "Things here" on `target`: the grid of its tile's pile, the pointer freed over its first cell.
    private void OpenThingsHere(in ClickTarget target)
    {
        if (!TileOfTarget(target, out (int X, int Y, int Z) tile))
            return;
        _pileTile = tile;
        PileOn(tile, _pileItems);
        if (_pileItems.Count == 0)
            return;
        (_pileOpen, _pileTop, _pileAimed) = (true, 0, _pileItems[0].Id);
        _pileLayout = ThingsGrid.Layout(_pileItems.Count, 0, ScreenSize.X, ScreenSize.Y, _options.RadialScale);
        SyncMouse(); // the pointer is freed now (MouseOwner.Free), so the warp lands on the screen
        HudRect first = _pileLayout.CellAt(0);
        Input.WarpMouse(new Vector2(first.Left + first.Width / 2f, first.Top + first.Height / 2f));
        ShowThingsHere();
        if (App.Instance.Args.Automated)
            GD.Print($"[anomaly] things here: opened on tile {tile.X},{tile.Y},{tile.Z}: {string.Join(", ", _pileItems.Select(e => "#" + e.Id))}");
    }

    // Closes the grid (and the item wheel over it, when open); the pointer goes back to the view in SyncMouse. True when it was open.
    private bool CloseThingsHere(string why = null)
    {
        if (!_pileOpen)
            return false;
        _pileOpen = false;
        if (_inventoryMenu && _radialModel.Phase == RadialPhase.Open)
        {
            _radialModel.Reset();
            _radialSticky = false;
            EndInventoryMenu();
        }
        _thingsView.Show(null, null, -1);
        if (App.Instance.Args.Automated)
            GD.Print($"[anomaly] things here: closed{(why != null ? " (" + why + ")" : string.Empty)}");
        return true;
    }

    // Why the grid closes by itself now, null while it stays: ui-overhaul.md 18's list.
    private string ThingsHereEnds()
    {
        if (_mouse.CursorMode)
            return "cursor mode";
        if (WindowsOpen || PanelsOpen || DevMenuHasMouse)
            return "a window opened";
        if (_emoteWheel.IsOpen || _radialModel.ServerMenu != 0 || _radialModel.Phase != RadialPhase.Closed && !_inventoryMenu)
            return "another wheel opened";
        if (_session == null || !_session.Predicting || !_feed.Replica.TryGet(_feed.OwnEntity, out ReplicaEntity me))
            return "no own mob";
        if (!ThingsGrid.InReach(me.State.X, me.State.Y, me.State.Z, _pileTile.X, _pileTile.Y, _pileTile.Z))
            return "out of reach";
        return null;
    }

    // Once a frame: the list follows the world, the aim follows the pointer, the panel is drawn; the grid closes when ThingsHereEnds says so or
    // the pile is empty.
    private void UpdateThingsHere()
    {
        if (!_pileOpen)
            return;
        if (ThingsHereEnds() is string why)
        {
            CloseThingsHere(why);
            return;
        }
        PileOn(_pileTile, _pileItems);
        if (_pileItems.Count == 0)
        {
            CloseThingsHere("the pile is empty");
            return;
        }
        _pileTop = ThingsGrid.ClampTop(_pileTop, _pileItems.Count);
        _pileLayout = ThingsGrid.Layout(_pileItems.Count, _pileTop, ScreenSize.X, ScreenSize.Y, _options.RadialScale);
        if (!_inventoryMenu)
        {
            Vector2 pointer = GetViewport().GetMousePosition();
            int under = ThingsGrid.HitTest(_pileLayout, pointer.X, pointer.Y);
            if (under >= 0)
                _pileAimed = _pileItems[under].Id;
        }
        if (_pileItems.FindIndex(e => e.Id == _pileAimed) < 0)
            _pileAimed = 0; // the aimed item left the tile
        ShowThingsHere();
    }

    private void ShowThingsHere()
        => _thingsView.Show(_pileLayout, _pileItems.Select(e => (e.State.Appearance, string.IsNullOrEmpty(e.State.Name) ? "thing #" + e.Id : e.State.Name)),
            _pileItems.FindIndex(e => e.Id == _pileAimed), _inventoryMenu);

    // The aimed item as a target, for the hover and the prompts: none without one, or while its wheel is open (the wheel's target is hovered then).
    private ClickTarget PileAimedTarget()
        => _pileOpen && _pileAimed != 0 && !_inventoryMenu ? new ClickTarget(TargetKind.Entity, _pileAimed, 0, 0, 0, 16, 16) : ClickTarget.None;

    // The mouse while the grid is open and no item wheel is over it (that wheel's clicks are the sticky wheel's, OnMouseButton): true when taken.
    private bool OnThingsHereMouse(InputEventMouseButton button)
    {
        if (!_pileOpen || _inventoryMenu && _radialModel.Phase == RadialPhase.Open)
            return false;
        if (!button.Pressed)
            return button.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle; // nothing pressed was sent: no MouseUp either
        if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            _pileTop = ThingsGrid.Scrolled(_pileTop, button.ButtonIndex == MouseButton.WheelUp ? -1 : 1, _pileItems.Count);
            return true;
        }
        _pileLayout = ThingsGrid.Layout(_pileItems.Count, _pileTop, ScreenSize.X, ScreenSize.Y, _options.RadialScale);
        int item = ThingsGrid.HitTest(_pileLayout, button.Position.X, button.Position.Y);
        if (item < 0)
            return true; // off the cells: nothing
        ReplicaEntity thing = _pileItems[item];
        _pileAimed = thing.Id;
        if (button.ButtonIndex == MouseButton.Left)
        {
            var modifiers = ClickModifiers.None;
            if (button.ShiftPressed) modifiers |= ClickModifiers.Shift;
            if (button.CtrlPressed) modifiers |= ClickModifiers.Ctrl;
            if (button.AltPressed) modifiers |= ClickModifiers.Alt;
            ClickPileItem(item, modifiers);
        }
        else if (button.ButtonIndex == MouseButton.Right)
        {
            HudRect cell = _pileLayout.CellAt(item - _pileLayout.Top * ThingsGrid.Columns);
            OpenItemWheel(thing.Id, true, false, new Vector2(cell.Left + cell.Width / 2f, cell.Top + cell.Height / 2f),
                string.IsNullOrEmpty(thing.State.Name) ? "thing #" + thing.Id : thing.State.Name);
            if (App.Instance.Args.Automated)
                GD.Print($"[anomaly] things here: the wheel of #{thing.Id}: {string.Join(", ", _radialModel.Entries.Select(e => "\"" + e.Label + "\""))}");
        }
        return true;
    }

    // tg's left click on a pile item with the held item; a plain one closes the grid, one with Shift, Ctrl or Alt leaves it open
    private void ClickPileItem(int item, ClickModifiers modifiers)
    {
        SendClick(new ClickTarget(TargetKind.Entity, _pileItems[item].Id, 0, 0, 0, 16, 16), ClickButton.Left, modifiers);
        if (modifiers == ClickModifiers.None)
            CloseThingsHere("clicked");
    }

    // The keys 1 to 9 click the numbered cells while the grid is open (they do not reach the hotbar, nor do they while its item wheel is open).
    private bool OnThingsHereKey(InputEventKey key)
    {
        if (!_pileOpen)
            return false;
        int number = key.PhysicalKeycode switch
        {
            Key.Key1 or Key.Kp1 => 1, Key.Key2 or Key.Kp2 => 2, Key.Key3 or Key.Kp3 => 3, Key.Key4 or Key.Kp4 => 4, Key.Key5 or Key.Kp5 => 5,
            Key.Key6 or Key.Kp6 => 6, Key.Key7 or Key.Kp7 => 7, Key.Key8 or Key.Kp8 => 8, Key.Key9 or Key.Kp9 => 9,
            _ => 0,
        };
        if (number == 0)
            return false;
        if (_inventoryMenu)
            return true;
        int item = ThingsGrid.KeyItem(_pileLayout, number);
        if (item >= 0)
            ClickPileItem(item, ClickModifiers.None);
        return true;
    }
}
