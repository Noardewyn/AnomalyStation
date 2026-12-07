using System.Linq;
using Godot;
using Anomaly.Client.Shared;
using Anomaly.Client.Render;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;
using I18n = Anomaly.Core.DmShim.I18n;

namespace Anomaly.Client.Hud;

// DEVIATION(DV782): the docked layout (HudOptions.Layout): one bar at a screen edge holds Info, Status and the chat (HudFrame). DV786: the 3D view
// is pushed, drawn only beside the bar (CameraRig.SetLensShift centres it in the free space; Screen middle keeps it on the screen's middle), and the crosshair, the
// prompts, the hands' row and what tg anchors to the screen stand on the view's rectangle.
public partial class HudLayer
{
    /// <summary>DV782: the HUD pick's id of the docked bar's backing (ours, below zero: never sent; a drop there is on the HUD, not the world).</summary>
    public const long DockPanelId = -6000;

    /// <summary>DV782: the docked layout this frame; null with the upstream layout, with the inventory open, off the human HUD or where it does not fit.</summary>
    public DockedLayout Dock { get; private set; }

    /// <summary>DV782: the player let go of the bar's edge after dragging it (the new width is in the options).</summary>
    public event Action DockResized;

    /// <summary>The bar's edge or a pane's divider ended its drag (let go, or hidden mid-drag): the held cursor key can come up.</summary>
    public event Action DockGripReleased;

    public event Action<bool> DockFitChanged;
    private bool _dockNeedsRoom;

    /// <summary>
    /// DV786: the middle of the 3D view, screen pixels: the docked view's, else the window's. The crosshair, the radial menus and the prompts stand
    /// there, and the camera's lens is shifted so that its forward is drawn there.
    /// </summary>
    public static Vector2? ViewMiddle { get; private set; }

    /// <summary>DV786: <see cref="ViewMiddle"/> or, without a docked view, the middle of <paramref name="viewport"/>.</summary>
    public static Vector2 ViewCentre(Viewport viewport) => ViewMiddle ?? viewport.GetVisibleRect().Size / 2f;

    private ResizeGrip _grip;
    private readonly Dictionary<HudModule, ResizeGrip> _paneGrips = new();

    /// <summary>The window lost focus mid-drag: the button-up will never arrive, so any grip being dragged ends with its release (its width or height saved).</summary>
    public void CancelDrags()
    {
        _grip?.Cancel();
        foreach (ResizeGrip grip in _paneGrips.Values)
            grip.Cancel();
    }

    public bool ResizingDock => _grip?.Dragging == true || _paneGrips.Values.Any(grip => grip.Dragging);
    private int _chipsShown; // previous frame while arranging the alert column

    // DV785: the screen tg's anchored entries are laid out on: the view's width, its left edge added after (HudFrame.Docked's world)
    private HudMetrics ViewMetrics(in HudMetrics metrics) => Dock != null ? metrics with { Width = Dock.World.Width } : metrics;

    private float ViewLeft => Dock?.World.Left ?? 0f;

    private void UpdateDock(in HudMetrics metrics)
    {
        HudOptions hud = _options.Hud;
        _dockMetrics = metrics;
        bool wantsDock = hud.Layout == HudLayoutKind.Docked && _humanHud && !InventoryOpen && _root.Visible;
        Dock = wantsDock ? DockFor(metrics, hud.Arrangement) : null;
        bool needsRoom = wantsDock && Dock == null;
        if (needsRoom != _dockNeedsRoom)
        {
            _dockNeedsRoom = needsRoom;
            DockFitChanged?.Invoke(needsRoom);
        }
        // DV783, DV789: tg's inventory button and the worn block: the docked layout's, or the upstream layout's at tg's own place when its option is on
        _worn = Dock != null ? (Dock.WornTab, Dock.Worn, Dock.WornCell, Dock.WornGap, UiTokens.Unit(metrics))
            : hud.WornTab && _humanHud && !InventoryOpen && _root.Visible ? WornBlock.Places(metrics, hud.WornOpen) : default;
        ViewMiddle = Dock == null ? null : new Vector2(Dock.ViewMiddleX, Dock.World.Top + Dock.World.Height / 2f);
        bool hadDock = _view.Dock != null;
        _view.Dock = Dock;
        if (Dock == null && !hadDock)
            return;
        _view.DockSections = HudFrame.Sections(Dock);
        _view.DockUnit = UiTokens.Unit(metrics);
        if (Dock != null)
            _view.QueueRedraw(); // the sections follow the chips and the theme
        PlaceHandles(metrics);
        PlaceTabs(metrics);
        PlaceSettings(metrics);
        _grip ??= DockGrip();
        // DV782: the edge shows in cursor mode, and says so when the panes are locked, where a hidden grip left the player no clue
        _grip.Visible = CursorMode && Dock != null;
        _grip.Inert = Locked;
        _grip.MouseDefaultCursorShape = _grip.Inert ? Control.CursorShape.Arrow : Control.CursorShape.Hsize;
        _grip.TooltipText = _grip.Inert ? I18n.T("The panes are locked. Unlock them with the lock on the map pane's header, or in Settings.") : I18n.T("Drag to resize the bar");
        PlacePaneGrips();
        if (Dock != null)
        {
            HudRect edge = HudFrame.DockGrip(Dock, hud.BarSide);
            (_grip.Position, _grip.Size) = (new Vector2(edge.Left, edge.Top), new Vector2(edge.Width, edge.Height));
        }
    }

    /// <summary>
    /// DV785, DV790: where the Commands button stands at its right end: the strip (the Map pane's heading, or a docked Status pane's with the map
    /// floating) less the Settings button at its very end; null without the docked layout or a strip (both floating: the button stands beside the action buttons).
    /// </summary>
    public HudRect? InfoHeading
    {
        get
        {
            if (Dock == null)
                return null;
            HudRect strip = HudFrame.Strip(Dock);
            if (strip.Width <= 0f || _settings == null)
                return null;
            // the room left of Settings, one strip pad away, as tall as Settings (HudFrame.StripButton): Commands stands at its right end
            HudRect next = HudFrame.StripButton(strip, UiTokens.Unit(_dockMetrics), _paneLock.Position.X, 0f);
            return new HudRect(strip.Left, next.Top, Math.Max(0f, next.Right - strip.Left), next.Height);
        }
    }

    private HudMetrics _dockMetrics;
    private readonly HashSet<LiveHudRole> _dockVitals = new();
    private readonly HashSet<TgKeyButton> _dockKeys = new();
    private bool _floorSquare;

    // the docked layout on `metrics` with `arrangement`'s modules (DV787: a dock is tried on a copy first)
    private DockedLayout DockFor(in HudMetrics metrics, HudArrangement arrangement)
    {
        HudOptions hud = _options.Hud;
        return HudFrame.Docked(metrics, hud.PanelWidth, hud.DockedChatMinimumWidth,
            _options.Minimap ? MinimapPanel.Side * _options.MinimapSizePercent / 100f * metrics.Height / 1080f : 0f, hud.BarSide, hud.ViewCentre,
            _options.ShowStats, _chipsShown, hud.DockWornTab && hud.WornOpen, arrangement, CompactShown,
            _dockKeys.Any(key => key != TgKeyButton.FloorChanger), hud.VitalsSize, hud.BeltCellsShown,
            hud.MapHeightPercent, hud.StatusHeightPercent, hud.ChatHeightPercent, _dockKeys, _dockVitals, hud.HandsShown, hud.DockStorageSlots, hud.DockWornTab,
            _floorSquare);
    }

    public void SetMapHeightFromSettings(int percent)
    {
        HudOptions hud = _options.Hud;
        DockedLayout map = percent != 0 && hud.ChatHeightPercent != 0 && _dockMetrics.Height > 0f
            ? DockFor(_dockMetrics, hud.Arrangement) : null;
        float? mapAndChat = map?.PaneShowing == HudModule.Map ? map.Of(HudModule.Pane).Body.Height + map.Chat.Height : null;
        hud.ResizeMap(_dockMetrics, percent, mapAndChat);
    }

    /// <summary>DV792: where the ability slots' page control stands: half a cell wide and one tall at the end of the slots' first row.</summary>
    public HudRect ActionPager => Dock?.Pager ?? (_actionRow.Length > 0
        ? new HudRect(_actionRow[^1].Right + MathF.Round(UiTokens.ActionCellGap * ActionUnit), _actionRow[^1].Top, MathF.Round(ActionCell / 2f), ActionCell) : default);

    /// <summary>The empty action slot and pager arrows from the current HUD sheet, when available.</summary>
    public (Texture2D Empty, Texture2D Up, Texture2D Down) ActionRowArt => LiveHud.BlankSlotArt(_replica, _styled) is (string icon, _)
        ? (StatePicture((icon, "template")), StatePicture((icon, "scroll_up")), StatePicture((icon, "scroll_down"))) : default;

    // DV788: each shown key button's drawn part's place in the docked row and its art bounds, by its entry
    // (Split: the floor changer drawn as the theme's wide piece for the server's vertical one, its halves translated at the pick)
    private readonly Dictionary<long, (HudRect Place, HudRect Art, Texture2D Picture, bool Split)> _keyPlaces = new();
    private readonly Dictionary<(string Icon, string State), (Texture2D Picture, HudRect Bounds)> _repairedKeyPictures = new();

    private TgKeyButton? DockKeyOf(Item item)
    {
        if (item.Hidden || !item.HasSpec
            || item.Role is not (LiveHudRole.KeyButton or LiveHudRole.Resist or LiveHudRole.Rest or LiveHudRole.Pull or LiveHudRole.MoveIntent)
            || !_replica.TryGetAppearance(item.Entry.Appearance, out AppearanceEntry look)
            || HudFrame.KeyButtonOf(_replica.ResolveString(look.IconState)) is not TgKeyButton kind
            // the floor changer stands over the view, on its own check: the key row's toggle leaves it alone
            || !_options.Hud.KeyButtons && kind != TgKeyButton.FloorChanger
            || _options.Hud.KeyButtonsHidden.Contains(kind) || !LiveHud.IndicatorShown(_replica, item.Entry, StateExists))
            return null;
        return kind;
    }

    // DV788: tg's key buttons the server sends (hidden on the human HUD) placed in the docked bar's row, those the player left ticked; drawn as tg's
    // own entries, their own themed art untinted, and a click anywhere on an opaque pixel is tg's click on it.
    private void PlaceKeyButtons()
    {
        _keyPlaces.Clear();
        if (Dock == null)
            return;
        var arts = new Dictionary<TgKeyButton, (float Width, float Height)>();
        var entries = new Dictionary<TgKeyButton, (long Id, HudRect Art, Texture2D Picture, bool Split)>();
        foreach (Item item in _order)
        {
            if (DockKeyOf(item) is not TgKeyButton kind)
                continue;
            HudRect art = ChipArt(item) ?? new HudRect(0f, 0f, HudMetrics.IconPixels, HudMetrics.IconPixels);
            Texture2D repaired = null;
            bool split = false;
            if (kind == TgKeyButton.FloorChanger && WideFloorPicture(item) is { } wide)
                (repaired, art, split) = (wide.Picture, wide.Bounds, true);
            else if (kind is TgKeyButton.Drop or TgKeyButton.Swap && LiveHud.SlotArt(_replica, item.Entry) is (string icon, string state))
            {
                if (CompleteKeyPicture(icon, state, kind == TgKeyButton.Drop ? "act_rest" : "act_resist") is { } plaque)
                    (repaired, art) = plaque;
            }
            arts[kind] = (art.Width, art.Height);
            entries[kind] = (item.Entry.Id, art, repaired, split);
        }
        foreach ((TgKeyButton kind, HudRect place) in HudFrame.KeyRowPlaces(Dock, arts))
            _keyPlaces[entries[kind].Id] = (place, entries[kind].Art, entries[kind].Picture, entries[kind].Split);
    }

    /// <summary>
    /// DEVIATION(DV793): the server's floor changer on the human HUD is tg's vertical one (<c>floor_change_v</c>); Docked draws the theme's own wide
    /// <c>floor_change</c> in its place, same icon file, same entry. Null (the vertical art stays) when the theme has no such state or it is not a
    /// whole 32 x 32 picture with something drawn; <see cref="HudDrawn.SplitX"/> turns a click on a half into the vertical object's point.
    /// </summary>
    private (Texture2D Picture, HudRect Bounds)? WideFloorPicture(Item item)
    {
        if (LiveHud.SlotArt(_replica, item.Entry) is not (string icon, "floor_change_v") || !StateExists(icon, "floor_change"))
            return null;
        if (_repairedKeyPictures.TryGetValue((icon, "floor_change"), out var cached))
            return cached;
        if (StatePicture((icon, "floor_change")) is not { } picture || HudPictures.RasterOf(picture) is not { Width: 32, Height: 32 } raster
            || HudArt.OpaqueBounds(raster) is not { Width: > 0f } bounds)
            return null;
        return _repairedKeyPictures[(icon, "floor_change")] = (picture, bounds);
    }

    private (Texture2D Picture, HudRect Bounds)? CompleteKeyPicture(string icon, string state, string sibling)
    {
        if (_repairedKeyPictures.TryGetValue((icon, state), out var cached))
            return cached;
        Raster source = HudPictures.RasterOf(StatePicture((icon, state)));
        Raster frame = HudPictures.RasterOf(StatePicture((icon, sibling)));
        if (HudArt.ShortPlaque(source, frame) is not { } plaque)
            return null;
        return _repairedKeyPictures[(icon, state)] = (ImageTexture.CreateFromImage(AppearanceTextures.ToImage(plaque.Picture)), plaque.Bounds);
    }

    private ResizeGrip DockGrip()
    {
        // the bar's edge is a line, not the window corner's glyph
        var grip = new ResizeGrip { Name = "DockEdge", EdgeLine = true, Visible = false };
        grip.Dragged += delta =>
        {
            if (Dock != null && !Locked)
                _options.Hud.PanelWidth = (int)MathF.Round(Dock.Bar.Width + (_options.Hud.BarSide == DockSide.Right ? -delta.X : delta.X));
        };
        grip.Released += () =>
        {
            DockResized?.Invoke();
            DockGripReleased?.Invoke();
        };
        _root.AddChild(grip);
        return grip;
    }

    // DEVIATION(DV790): cursor-mode grips resize the map, status and chat in the optional Docked layout.
    private void PlacePaneGrips()
    {
        foreach (HudModule module in new[] { HudModule.Pane, HudModule.Status, HudModule.Chat })
        {
            if (!_paneGrips.TryGetValue(module, out ResizeGrip grip))
            {
                float? dragHeight = null;
                float? mapAndChat = null;
                grip = new ResizeGrip { Name = "Resize" + module, CustomMinimumSize = Vector2.Zero, MouseDefaultCursorShape = Control.CursorShape.Vsize,
                    TooltipText = I18n.T("Drag to resize vertically"), Visible = false };
                grip.Dragged += delta =>
                {
                    if (Dock == null || Locked)
                        return;
                    HudOptions hud = _options.Hud;
                    if (dragHeight == null && module == HudModule.Pane && hud.ChatHeightPercent != 0)
                        mapAndChat = Dock.Of(HudModule.Pane).Body.Height + Dock.Chat.Height;
                    dragHeight = Math.Clamp((dragHeight ?? Dock.Of(module).Body.Height) + delta.Y * (module == HudModule.Chat ? -1 : 1), 0f, Dock.Bar.Height);
                    int percent = Math.Clamp((int)MathF.Round(dragHeight.Value * 100f / Dock.Bar.Height), 1, 100);
                    switch (module)
                    {
                        case HudModule.Pane: hud.ResizeMap(_dockMetrics, percent, mapAndChat); break;
                        case HudModule.Status: hud.StatusHeightPercent = percent; break;
                        case HudModule.Chat: hud.ChatHeightPercent = percent; break;
                    }
                };
                grip.Released += () =>
                {
                    dragHeight = null;
                    mapAndChat = null;
                    Changed();
                    DockGripReleased?.Invoke();
                };
                _root.AddChild(grip);
                _paneGrips.Add(module, grip);
            }
            DockModule place = Dock?.Of(module) ?? default;
            grip.Visible = CursorMode && !Locked && place.Docked && place.Body.Height > 0f
                && (module != HudModule.Pane || Dock.PaneShowing == HudModule.Map);
            if (!grip.Visible)
                continue;
            HudRect body = place.Body;
            float y = module == HudModule.Chat ? body.Top - 10f : body.Bottom;
            float x = module == HudModule.Chat ? body.Left + body.Width * 0.25f : body.Left + body.Width * 0.75f;
            (grip.Position, grip.Size) = (new Vector2(x - 24f, y), new Vector2(48f, 10f));
        }
    }
}
