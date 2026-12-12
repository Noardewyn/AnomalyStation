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
// cells, the mouse wheel scrolls the rows, Esc closes. The grid follows the world and closes by itself (ThingsHereEnds). Its state and decisions
// are engine-free (Shared/Play/ThingsHereState); this part is the pointer, the drawing and the clicks.
public partial class GameScene
{
    private ThingsGridView _thingsView;
    private readonly ThingsHereState _things = new();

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

    private Vector2 ScreenSize => GetViewport().GetVisibleRect().Size;

    // The wheel's "Things here" on `target`: the grid of its tile's pile, the pointer freed over its first cell.
    private void OpenThingsHere(in ClickTarget target)
    {
        if (!TileOfTarget(target, out (int X, int Y, int Z) tile))
            return;
        if (!_things.Open(tile, _feed.Replica, _feed.OwnEntity, ScreenSize.X, ScreenSize.Y, _options.RadialScale))
            return;
        SyncMouse(); // the pointer is freed now (MouseOwner.Free), so the warp lands on the screen
        (float x, float y) = _things.CellCentre(0);
        Input.WarpMouse(new Vector2(x, y));
        ShowThingsHere();
        if (App.Instance.Args.Automated)
            GD.Print($"[anomaly] things here: opened on tile {tile.X},{tile.Y},{tile.Z}: {string.Join(", ", _things.Items.Select(e => "#" + e.Id))}");
    }

    // Closes the grid (and the item wheel over it, when open); the pointer goes back to the view in SyncMouse. True when it was open.
    private bool CloseThingsHere(string why = null)
    {
        if (!_things.Close())
            return false;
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

    // Why the grid closes by itself now, the scene's part of ui-overhaul.md 18's list (ThingsHereState.Follow has the rest), null while it stays.
    private string ThingsHereEnds()
    {
        if (_mouse.CursorMode)
            return "cursor mode";
        if (WindowsOpen || PointerPanelsOpen || DevMenuHasMouse)
            return "a window opened";
        if (_emoteWheel.IsOpen || _radialModel.ServerMenu != 0 || _radialModel.Phase != RadialPhase.Closed && !_inventoryMenu)
            return "another wheel opened";
        if (_session == null || !_session.Predicting)
            return "no own mob";
        return null;
    }

    // Once a frame: the list follows the world, the aim follows the pointer, the panel is drawn; the grid closes when ThingsHereEnds or
    // ThingsHereState.Follow says so (out of reach, the pile empty).
    private void UpdateThingsHere()
    {
        if (!_things.IsOpen)
            return;
        Vector2 pointer = GetViewport().GetMousePosition();
        string why = ThingsHereEnds() ?? _things.Follow(_feed.Replica, _feed.OwnEntity, ScreenSize.X, ScreenSize.Y, _options.RadialScale,
            _inventoryMenu ? null : (pointer.X, pointer.Y));
        if (why != null)
        {
            CloseThingsHere(why);
            return;
        }
        ShowThingsHere();
    }

    private void ShowThingsHere()
        => _thingsView.Show(_things.Layout, _things.Items.Select(e => (e.State.Appearance, string.IsNullOrEmpty(e.State.Name) ? "thing #" + e.Id : e.State.Name)),
            _things.AimedIndex, _inventoryMenu);

    // The aimed item as a target, for the hover and the prompts: none without one, or while its wheel is open (the wheel's target is hovered then).
    private ClickTarget PileAimedTarget()
        => _things.IsOpen && _things.Aimed != 0 && !_inventoryMenu ? new ClickTarget(TargetKind.Entity, _things.Aimed, 0, 0, 0, 16, 16) : ClickTarget.None;

    // The mouse while the grid is open and no item wheel is over it (that wheel's clicks are the sticky wheel's, OnMouseButton): true when taken.
    private bool OnThingsHereMouse(InputEventMouseButton button)
    {
        if (!_things.IsOpen || _inventoryMenu && _radialModel.Phase == RadialPhase.Open)
            return false;
        if (!button.Pressed)
            return button.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle; // nothing pressed was sent: no MouseUp either
        if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            _things.Scroll(button.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
            return true;
        }
        int item = _things.Press(button.Position.X, button.Position.Y, ScreenSize.X, ScreenSize.Y, _options.RadialScale);
        if (item < 0)
            return true; // off the cells: nothing
        ReplicaEntity thing = _things.Items[item];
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
            (float x, float y) = _things.CellCentre(item);
            OpenItemWheel(thing.Id, true, false, new Vector2(x, y), string.IsNullOrEmpty(thing.State.Name) ? "thing #" + thing.Id : thing.State.Name);
            if (App.Instance.Args.Automated)
                GD.Print($"[anomaly] things here: the wheel of #{thing.Id}: {string.Join(", ", _radialModel.Entries.Select(e => "\"" + e.Label + "\""))}");
        }
        return true;
    }

    // tg's left click on a pile item with the held item; a plain one closes the grid, one with Shift, Ctrl or Alt leaves it open
    private void ClickPileItem(int item, ClickModifiers modifiers)
    {
        SendClick(_things.TargetOf(item), ClickButton.Left, modifiers);
        if (ThingsHereState.ClickCloses(modifiers))
            CloseThingsHere("clicked");
    }

    // The keys 1 to 9 click the numbered cells while the grid is open (they do not reach the slot keys, nor do they while its item wheel is open).
    private bool OnThingsHereKey(InputEventKey key)
    {
        if (!_things.IsOpen)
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
        int item = _things.KeyItem(number);
        if (item >= 0)
            ClickPileItem(item, ClickModifiers.None);
        return true;
    }
}
