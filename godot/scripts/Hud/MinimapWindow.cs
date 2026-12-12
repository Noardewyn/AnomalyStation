using System.Linq;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Protocol;

namespace Anomaly.Client.Hud;

/// <summary>
/// Protocol version 113 (D430 question 2, DV1356): tg's minimap display (code/modules/minimap/hud) as a window, while the own mob has one
/// open (its minimap action, the tactical map implant's): the level's minimap at tg's two pixels a tile with tg's blips, labels and drawing,
/// tg's toolbar (the four colours, the eraser, the clear and label buttons, in minimap_buttons.dmi, outlined yellow when active and lime under
/// the pointer, with tg's tooltips) left of it, and tg's floor indicator with its up and down buttons (screen_ai.dmi) right of it; the world
/// behind is dimmed as tg's dimmer dims it (alpha 180), the HUD is not. The window's mouse goes to the server as BYOND's mouse on tg's screen
/// objects (MinimapInput), so the drawing, the labels and the floors change there; the hover text is tg's get_hover_text, worked out here.
/// The pointer over the map is tg's tool cursor (the server's mouse_pointer_icon). The close button runs the minimap action again, tg's toggle.
/// </summary>
public partial class MinimapWindow : PanelContainer
{
    private const float DimmerAlpha = 180f / 255f; // minimap_dimmer.dm
    private const float ToolCell = 34f;
    private const int HoverFontSize = 12;
    private const int LabelFontSize = 11;

    private IWorldFeed _feed;
    private ColorRect _dimmer;
    private Control _canvas, _toolbar, _floorBox;
    private TextureButton _up, _down;
    private MinimapDisplayMessage _shown;
    private int _levelZ;
    private (MinimapLayout Layout, ImageTexture Texture) _level;
    private ImageTexture _drawing;
    private readonly Dictionary<(string Icon, string State), ImageTexture> _sprites = new();
    private Vector2? _hover;
    private readonly MinimapWindowLayout.Pointer _pointer = new();
    private int _hoverTool = -1;
    private string _cursorIcon = string.Empty;

    /// <summary>The icons tg's sprites are drawn from; without them the window draws the map alone.</summary>
    public IconLibrary Icons { get; set; }

    public void Bind(CanvasLayer layer, PlayOptions options, Action saved)
    {
        Name = "MinimapWindow";
        Visible = false;
        _dimmer = new ColorRect { Name = "MinimapDimmer", Color = new Color(0, 0, 0, DimmerAlpha), MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _dimmer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layer.AddChild(_dimmer);
        layer.MoveChild(_dimmer, 0); // under the HUD: tg's dimmer is below the HUD planes, so only the world darkens
        AddThemeStyleboxOverride("panel", Tgui.TguiRender.Flat(Tgui.TguiTheme.WindowBg, 1));
        var chrome = new WindowChrome(this, "tg_minimap", options, saved) { MinSize = new Vector2(240, 200) };
        var column = new VBoxContainer();
        AddChild(column);
        column.AddChild(chrome.TitleBar("Minimap", () => Send(MinimapInputKind.Close, 0, 0, false)));
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(body);

        _toolbar = new Control { CustomMinimumSize = new Vector2(ToolCell + 4, MinimapWindowLayout.Tools.Length * ToolCell + 4), MouseFilter = MouseFilterEnum.Stop };
        _toolbar.Draw += DrawToolbar;
        _toolbar.GuiInput += OnToolbarInput;
        _toolbar.MouseExited += () => { _hoverTool = -1; _toolbar.TooltipText = ""; _toolbar.QueueRedraw(); };
        body.AddChild(_toolbar);

        _canvas = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Stop,
            TextureFilter = TextureFilterEnum.Nearest };
        _canvas.Draw += DrawCanvas;
        _canvas.GuiInput += OnCanvasInput;
        _canvas.MouseExited += OnCanvasExited;
        body.AddChild(_canvas);

        var floors = new VBoxContainer { CustomMinimumSize = new Vector2(40, 0) };
        _floorBox = new Control { CustomMinimumSize = new Vector2(40, 40), MouseFilter = MouseFilterEnum.Ignore };
        _floorBox.Draw += DrawFloor;
        floors.AddChild(_floorBox);
        _up = new TextureButton { TooltipText = "go up", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(32, 32), MouseDefaultCursorShape = CursorShape.PointingHand,
            IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered };
        _up.Pressed += () => Send(MinimapInputKind.Floor, 1, 0, false);
        floors.AddChild(_up);
        _down = new TextureButton { TooltipText = "go down", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(32, 32), MouseDefaultCursorShape = CursorShape.PointingHand,
            IgnoreTextureSize = true, StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered };
        _down.Pressed += () => Send(MinimapInputKind.Floor, -1, 0, false);
        floors.AddChild(_down);
        body.AddChild(floors);
        column.AddChild(chrome.Grip());
        layer.AddChild(this);
        Vector2 screen = GetViewportRect().Size;
        var size = new Vector2(Mathf.Min(screen.X * 0.8f, screen.Y * 0.8f + 120f), screen.Y * 0.8f).Floor();
        chrome.Place(((screen - size) / 2f).Floor(), size);
    }

    /// <summary>Shows the own mob's open display, hides the window when it has none.</summary>
    public void Follow(IWorldFeed feed)
    {
        _feed = feed;
        MinimapDisplayMessage display = feed?.MinimapDisplay;
        bool open = display != null;
        if (Visible != open)
        {
            Visible = open;
            _dimmer.Visible = open;
            if (open)
                MoveToFront(); // tg's display is drawn over every HUD element and window (the dimmer stays under them)
            if (!open)
            {
                _hover = null;
                if (_pointer.Pressed)
                    _ = _pointer.Exit().ToList();
                SetCursor(string.Empty);
            }
        }
        if (!open)
            return;
        bool changed = !ReferenceEquals(display, _shown);
        if (_levelZ != display.Z || _level.Layout == null)
        {
            MinimapMessage map = feed.MinimapOf(display.Z);
            if (map != null)
            {
                var layout = new MinimapLayout(map);
                _level = (layout, ImageTexture.CreateFromImage(Image.CreateFromData(map.Width, map.Height, false, Image.Format.Rgba8, layout.Rgba())));
                _levelZ = display.Z;
                changed = true;
            }
        }
        if (changed)
        {
            _shown = display;
            byte[] rgba = MinimapWindowLayout.DrawingRgba(display);
            _drawing = rgba == null ? null : ImageTexture.CreateFromImage(Image.CreateFromData(display.Width, display.Height, false, Image.Format.Rgba8, rgba));
            _toolbar.Visible = display.CanDraw;
            if (_up.TextureNormal == null && Icons != null)
            {
                (_up.TextureNormal, _up.TexturePressed) = (Sprite(MinimapWindowLayout.FloorIcon, "up"), Sprite(MinimapWindowLayout.FloorIcon, "uppressed"));
                (_down.TextureNormal, _down.TexturePressed) = (Sprite(MinimapWindowLayout.FloorIcon, "down"), Sprite(MinimapWindowLayout.FloorIcon, "downpressed"));
            }
            _canvas.QueueRedraw();
            _toolbar.QueueRedraw();
            _floorBox.QueueRedraw();
        }
        SetCursor(_hover != null ? feed.PointerIcon ?? string.Empty : string.Empty);
    }

    private void Send(MinimapInputKind kind, int x, int y, bool right)
    {
        int side = Limits.MaxMinimapDisplaySide;
        _feed?.SendMinimapInput(new MinimapInputMessage(kind, Math.Clamp(x, -side, side), Math.Clamp(y, -side, side), right));
    }

    private void SendAll(IEnumerable<MinimapInputMessage> inputs)
    {
        foreach (MinimapInputMessage input in inputs)
            Send(input.Kind, input.X, input.Y, input.Right);
    }

    // the picture's scale and its top left in the canvas: tg's display at whole pixels where it fits, centred
    private (float Scale, Vector2 Origin) Frame()
    {
        float scale = MinimapWindowLayout.Fit(_shown, _canvas.Size.X, _canvas.Size.Y);
        Vector2 size = new Vector2(_shown.Width, _shown.Height) * scale;
        return (scale, ((_canvas.Size - size) / 2f).Floor());
    }

    private void DrawCanvas()
    {
        if (_shown == null)
            return;
        (float scale, Vector2 origin) = Frame();
        var picture = new Rect2(origin, new Vector2(_shown.Width, _shown.Height) * scale);
        _canvas.DrawRect(picture, new Color(0, 0, 0, 0.6f));
        if (_level.Layout != null && _levelZ == _shown.Z)
            _canvas.DrawTextureRect(_level.Texture, picture, false);
        if (_drawing != null)
            _canvas.DrawTextureRect(_drawing, picture, false);
        Font font = ThemeDB.FallbackFont;
        foreach (MinimapDisplayLabel label in _shown.Labels)
        {
            if (Sprite(MinimapWindowLayout.LabelIcon, "label") is ImageTexture sprite)
                DrawElement(sprite, label.PixelW, label.PixelZ, scale, origin);
            // the label's maptext sits 5 pixels right of and above its sprite's corner (maptext_x, maptext_y)
            Vector2 at = origin + new Vector2(label.PixelW + 5, _shown.Height - label.PixelZ - 5) * scale;
            _canvas.DrawStringOutline(font, at, label.Text, HorizontalAlignment.Left, -1, LabelFontSize, 3, Colors.Black);
            _canvas.DrawString(font, at, label.Text, HorizontalAlignment.Left, -1, LabelFontSize, Colors.White);
        }
        foreach (MinimapDisplayBlip blip in _shown.Blips)
        {
            if (Sprite(blip.Icon, blip.State) is ImageTexture sprite)
                DrawElement(sprite, blip.PixelW, blip.PixelZ, scale, origin);
        }
        if (_hover is Vector2 pointer && picture.HasPoint(pointer))
        {
            (int px, int py) = MinimapWindowLayout.PixelAt(pointer.X - origin.X, pointer.Y - origin.Y, scale, _shown.Height);
            string text = MinimapWindowLayout.HoverText(_shown, _levelZ == _shown.Z ? _level.Layout : null, px, py);
            if (!string.IsNullOrEmpty(text))
            {
                Vector2 size = font.GetStringSize(text, HorizontalAlignment.Left, -1, HoverFontSize);
                var box = new Rect2(pointer + new Vector2(12, -size.Y - 4), size + new Vector2(8, 4));
                box.Position = new Vector2(Mathf.Clamp(box.Position.X, 0, Mathf.Max(0, _canvas.Size.X - box.Size.X)), Mathf.Clamp(box.Position.Y, 0, Mathf.Max(0, _canvas.Size.Y - box.Size.Y)));
                _canvas.DrawRect(box, new Color(0, 0, 0, 0.75f));
                _canvas.DrawString(font, box.Position + new Vector2(4, 2 + font.GetAscent(HoverFontSize)), text, HorizontalAlignment.Left, -1, HoverFontSize, Colors.White);
            }
        }
    }

    // an element of tg's display: its sprite at its pixel offset (its lower left over the picture's lower left)
    private void DrawElement(ImageTexture sprite, int pixelW, int pixelZ, float scale, Vector2 origin)
    {
        Vector2 size = sprite.GetSize();
        (int x, int y) = MinimapWindowLayout.TopLeftOf(pixelW, pixelZ, (int)size.Y, _shown.Height);
        _canvas.DrawTextureRect(sprite, new Rect2(origin + new Vector2(x, y) * scale, size * scale), false);
    }

    private void OnCanvasInput(InputEvent e)
    {
        if (_shown == null)
            return;
        (float scale, Vector2 origin) = Frame();
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
            {
                (int x, int y) = MinimapWindowLayout.PixelAt(button.Position.X - origin.X, button.Position.Y - origin.Y, scale, _shown.Height);
                SendAll(button.Pressed ? _pointer.Press(x, y) : _pointer.Release(x, y));
                _canvas.AcceptEvent();
                break;
            }
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } button:
            {
                (int x, int y) = MinimapWindowLayout.PixelAt(button.Position.X - origin.X, button.Position.Y - origin.Y, scale, _shown.Height);
                Send(MinimapInputKind.Click, x, y, true);
                _canvas.AcceptEvent();
                break;
            }
            case InputEventMouseMotion motion:
            {
                _hover = motion.Position;
                if (_pointer.Pressed)
                {
                    (int x, int y) = MinimapWindowLayout.PixelAt(motion.Position.X - origin.X, motion.Position.Y - origin.Y, scale, _shown.Height);
                    SendAll(_pointer.Move(x, y));
                }
                _canvas.QueueRedraw();
                break;
            }
        }
    }

    private void OnCanvasExited()
    {
        _hover = null;
        List<MinimapInputMessage> exit = _pointer.Exit().ToList(); // tg's MouseExited: the hover text goes and a stroke ends
        if (_shown != null)
            SendAll(exit);
        SetCursor(string.Empty);
        _canvas.QueueRedraw();
    }

    private int ToolAt(Vector2 at)
    {
        int slot = (int)((at.Y - 2) / ToolCell);
        return at.X is >= 2 and < 2 + ToolCell && slot >= 0 && slot < MinimapWindowLayout.Tools.Length ? slot : -1;
    }

    private void DrawToolbar()
    {
        if (_shown == null)
            return;
        foreach (MinimapWindowLayout.Tool tool in MinimapWindowLayout.Tools)
        {
            var cell = new Rect2(4, 4 + tool.Slot * ToolCell, ToolCell - 4, ToolCell - 4);
            uint t = tool.Tint;
            var tint = new Color((t >> 24) / 255f, ((t >> 16) & 0xFF) / 255f, ((t >> 8) & 0xFF) / 255f, (t & 0xFF) / 255f);
            if (Sprite(MinimapWindowLayout.ButtonsIcon, tool.State) is ImageTexture sprite)
                _toolbar.DrawTextureRect(sprite, cell, false, tint);
            else
                _toolbar.DrawRect(cell, tint);
            if (_shown.ActiveTool == tool.Slot + 1)
                _toolbar.DrawRect(cell.Grow(2), Colors.Yellow, false, 2f); // update_active_state's outline
            else if (_hoverTool == tool.Slot)
                _toolbar.DrawRect(cell.Grow(1), new Color("#32CD32"), false, 1f); // MouseEntered's lime outline
        }
    }

    private void OnToolbarInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseMotion motion:
                int over = ToolAt(motion.Position);
                if (over != _hoverTool)
                {
                    _hoverTool = over;
                    _toolbar.TooltipText = over >= 0 ? MinimapWindowLayout.Tools[over].Tip : "";
                    _toolbar.QueueRedraw();
                }
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button:
                int slot = ToolAt(button.Position);
                if (slot >= 0)
                    Send(MinimapInputKind.Tool, slot, 0, button.ButtonIndex == MouseButton.Right);
                _toolbar.AcceptEvent();
                break;
        }
    }

    // tg's floor indicator: the zindicator sprite and its "Floor" text over it
    private void DrawFloor()
    {
        if (_shown == null)
            return;
        var cell = new Rect2(4, 4, 32, 32);
        if (Sprite(MinimapWindowLayout.FloorIcon, "zindicator") is ImageTexture sprite)
            _floorBox.DrawTextureRect(sprite, cell, false);
        string text = MinimapWindowLayout.FloorText(_shown);
        if (text.Length == 0)
            return;
        Font font = ThemeDB.FallbackFont;
        string[] lines = text.Split('\n');
        float lineHeight = font.GetHeight(10);
        float top = cell.GetCenter().Y - lineHeight * lines.Length / 2f;
        for (int i = 0; i < lines.Length; i++)
        {
            var at = new Vector2(cell.Position.X, top + i * lineHeight + font.GetAscent(10));
            _floorBox.DrawStringOutline(font, at, lines[i], HorizontalAlignment.Center, cell.Size.X, 10, 2, Colors.Black);
            _floorBox.DrawString(font, at, lines[i], HorizontalAlignment.Center, cell.Size.X, 10, Colors.White);
        }
    }

    private ImageTexture Sprite(string icon, string state)
    {
        if (_sprites.TryGetValue((icon, state), out ImageTexture sprite))
            return sprite;
        if (Icons == null || string.IsNullOrEmpty(icon))
            return null;
        sprite = Icons.TryGetIcon(icon, out IIcon loaded) && loaded is IconSheet sheet && sheet.TryGetState(state ?? "", out IIconState frames)
            ? ImageTexture.CreateFromImage(AppearanceTextures.ToImage(frames.Get(0, 0)))
            : null;
        _sprites[(icon, state)] = sprite;
        return sprite;
    }

    // tg's tool cursor (minimap_mouse/*.dmi, the server's mouse_pointer_icon) as the pointer over the map; the default elsewhere
    private void SetCursor(string icon)
    {
        if (icon == _cursorIcon)
            return;
        _cursorIcon = icon;
        if (icon.Length == 0 || Icons == null || !Icons.TryGetIcon(icon, out IIcon sheet)
            || PointerIcons.StateFor(name => sheet.TryGetState(name, out _), over: true, dragging: false) is not string state
            || !sheet.TryGetState(state, out IIconState shown) || shown.Width <= 0)
        {
            Input.SetCustomMouseCursor(null);
            return;
        }
        (float x, float y) = PointerIcons.Hotspot((sheet as IconSheet)?.Find(state)?.Hotspot, shown.Width, shown.Height);
        Input.SetCustomMouseCursor(ImageTexture.CreateFromImage(AppearanceTextures.ToImage(shown.Get(0, 0))), Input.CursorShape.Arrow, new Vector2(x, y));
    }
}
