using System.Globalization;
using Godot;
using Anomaly.Client.Shared.Editor;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;

namespace Anomaly.Client;

// The view's corner box (docs/ai/specs/map-editor.md 5.25), after StrongDMM's: the eight ways and the type's own one for the selected thing (or
// for what the place tool places), and its pixel offset stepped a pixel at a time, eight with Shift. Its keys are the numpad's (the way its
// keys lie) and the arrows.
public partial class GameScene
{
    // the ways as the box lays them out, three by three, the type's own way in the middle
    private static readonly (string Name, byte Dir, Key Key)[] NudgeWays =
    {
        ("northwest", ByondDir.NorthWest, Key.Kp7), ("north", ByondDir.North, Key.Kp8), ("northeast", ByondDir.NorthEast, Key.Kp9),
        ("west", ByondDir.West, Key.Kp4), ("own", 0, Key.Kp5), ("east", ByondDir.East, Key.Kp6),
        ("southwest", ByondDir.SouthWest, Key.Kp1), ("south", ByondDir.South, Key.Kp2), ("southeast", ByondDir.SouthEast, Key.Kp3),
    };

    // the pixel steps as the box lays them out (null: no button there; the middle one puts the offset back)
    private static readonly (string Name, int X, int Y, Key Key)?[] NudgeSteps =
    {
        null, ("up", 0, 1, Key.Up), null,
        ("left", -1, 0, Key.Left), ("reset", 0, 0, Key.None), ("right", 1, 0, Key.Right),
        null, ("down", 0, -1, Key.Down), null,
    };

    private PanelContainer _nudgeBox;
    private Button[] _nudgeWayButtons;
    private readonly List<Button> _nudgeStepButtons = new();
    private Label _nudgeLabel;

    private static void AddNudgeActions(Action<string, string, string, KeyCombo[]> add)
    {
        foreach ((string name, _, Key key) in NudgeWays)
            add("Facing and offset", "face." + name, name == "own" ? "Face the type's own way" : "Face " + name, new[] { new KeyCombo((int)key) });
        foreach (var step in NudgeSteps)
        {
            if (step is not { } s)
                continue;
            add("Facing and offset", "nudge." + s.Name, s.Name == "reset" ? "Put the pixel offset back" : "Move a pixel " + s.Name + " (8 with Shift)",
                s.Key == Key.None ? Array.Empty<KeyCombo>() : new[] { new KeyCombo((int)s.Key), new KeyCombo((int)s.Key, Shift: true) });
        }
    }

    // Runs a facing or a nudge function by its id; false: the id is none of theirs.
    private bool NudgeDo(string action)
    {
        int way = Array.FindIndex(NudgeWays, w => "face." + w.Name == action);
        if (way >= 0)
        {
            NudgeFace(NudgeWays[way].Dir);
            return true;
        }
        int step = Array.FindIndex(NudgeSteps, s => s is { } n && "nudge." + n.Name == action);
        if (step < 0)
            return false;
        int by = Input.IsKeyPressed(Key.Shift) ? 8 : 1;
        (string name, int x, int y, _) = NudgeSteps[step].Value;
        NudgeStep(x * by, y * by, reset: name == "reset");
        return true;
    }

    // The member the box changes: the one selected with the select tool (a selected rectangle has none).
    private (int X, int Y, int Z, int Member)? NudgeTarget()
        => _editorTool == EditorTool.Select && !_editorPasting && _editorRegion == null && _editorSelected is { Member: >= 0 } selected ? selected : null;

    private void NudgeFace(byte dir)
    {
        if (NudgeTarget() is { } selected)
        {
            MapMember member = _editor.Document[selected.X, selected.Y, selected.Z].Members[selected.Member];
            if (!MapEdits.IsThing(member.Path) && !MapEdits.IsTurf(member.Path))
            {
                EditorNotice("It has no way to face.", 3);
                return;
            }
            int own = XformTypeInt(member.Path, "dir");
            XformTurn(dir == 0 ? (byte)(own > 0 ? own : ByondDir.South) : dir);
            return;
        }
        if (_editorTool != EditorTool.Place)
        {
            EditorNotice("Select a thing, or take the place tool, to choose a way to face.", 3);
            return;
        }
        // the place tool: the way it places, as the palette's facing sets it
        _spawnDirIndex = dir == 0 ? 0 : Array.IndexOf(DirValues, dir);
        _editorBrush = null;
    }

    private void NudgeStep(int dx, int dy, bool reset)
    {
        if (NudgeTarget() is not { } selected || !MapEdits.IsThing(_editor.Document[selected.X, selected.Y, selected.Z].Members[selected.Member].Path))
        {
            EditorNotice("Select a thing to move it by pixels.", 3);
            return;
        }
        MapMember member = _editor.Document[selected.X, selected.Y, selected.Z].Members[selected.Member];
        int x = reset ? XformTypeInt(member.Path, "pixel_x") : XformInt(member, "pixel_x") + dx;
        int y = reset ? XformTypeInt(member.Path, "pixel_y") : XformInt(member, "pixel_y") + dy;
        // one step of the undo for both offsets
        EditorEdit(reset ? "Put the pixel offset back" : "Move by pixels", selected.X, selected.Y, selected.Z, (map, tile) =>
        {
            tile = MapEdits.SetVar(map, tile, selected.Member, "pixel_x", x == XformTypeInt(member.Path, "pixel_x") ? null : x.ToString(CultureInfo.InvariantCulture));
            return MapEdits.SetVar(map, tile, selected.Member, "pixel_y", y == XformTypeInt(member.Path, "pixel_y") ? null : y.ToString(CultureInfo.InvariantCulture));
        });
        _propsShown = default;
    }

    // The box over the view's bottom right corner.
    private void BuildNudgeBox(float s)
    {
        _nudgeBox = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        var look = new StyleBoxFlat { BgColor = new Color(0.1f, 0.11f, 0.13f, 0.85f), BorderColor = new Color(1, 1, 1, 0.12f) };
        look.SetBorderWidthAll(1);
        look.SetCornerRadiusAll(Mathf.RoundToInt(4 * s));
        look.SetContentMarginAll(6 * s);
        _nudgeBox.AddThemeStyleboxOverride("panel", look);
        _nudgeBox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight, Control.LayoutPresetMode.KeepSize);
        _nudgeBox.GrowHorizontal = Control.GrowDirection.Begin;
        _nudgeBox.GrowVertical = Control.GrowDirection.Begin;
        (_nudgeBox.OffsetRight, _nudgeBox.OffsetBottom) = (-6 * s, -6 * s);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", Mathf.RoundToInt(4 * s));
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", Mathf.RoundToInt(10 * s));
        float size = 26 * s;
        Button Small(Texture2D icon) => new()
        {
            Icon = icon, IconAlignment = HorizontalAlignment.Center, ExpandIcon = false, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(size, size),
        };

        var ways = new GridContainer { Columns = 3 };
        _nudgeWayButtons = new Button[NudgeWays.Length];
        for (int i = 0; i < NudgeWays.Length; i++)
        {
            (string name, byte dir, _) = NudgeWays[i];
            Button way = Keyed(Small(dir == 0 ? NudgeDot(size * 0.3f) : NudgeArrow(size * 0.55f, dir)), "face." + name,
                () => name == "own" ? "Face the type's own way" : "Face " + name + ": the selected thing, or what the place tool places");
            way.ToggleMode = true;
            way.Pressed += () => NudgeFace(dir);
            ways.AddChild(_nudgeWayButtons[i] = way);
        }
        var steps = new GridContainer { Columns = 3 };
        foreach (var step in NudgeSteps)
        {
            if (step is not { } n)
            {
                steps.AddChild(new Control { CustomMinimumSize = new Vector2(size, size) });
                continue;
            }
            bool reset = n.Name == "reset";
            byte dir = n.Y > 0 ? ByondDir.North : n.Y < 0 ? ByondDir.South : n.X > 0 ? ByondDir.East : ByondDir.West;
            Button button = Keyed(Small(reset ? _shell.CrossIcon() : NudgeArrow(size * 0.5f, dir)), "nudge." + n.Name,
                () => reset ? "Put the selected thing's pixel offset back to its type's" : "Move the selected thing a pixel " + n.Name + "; with Shift, eight");
            button.Pressed += () => NudgeStep(n.X * (Input.IsKeyPressed(Key.Shift) ? 8 : 1), n.Y * (Input.IsKeyPressed(Key.Shift) ? 8 : 1), reset);
            _nudgeStepButtons.Add(button);
            steps.AddChild(button);
        }
        var facing = new VBoxContainer();
        facing.AddChild(new Label { Text = "Facing", HorizontalAlignment = HorizontalAlignment.Center });
        facing.AddChild(ways);
        var offset = new VBoxContainer();
        offset.AddChild(_nudgeLabel = new Label { Text = "Offset", HorizontalAlignment = HorizontalAlignment.Center });
        offset.AddChild(steps);
        row.AddChild(facing);
        row.AddChild(offset);
        column.AddChild(row);
        _nudgeBox.AddChild(column);
        _shell.Centre.AddChild(_nudgeBox);
    }

    // Each frame: the way pressed is the target's, the steps only for a thing, and the offset said.
    private void UpdateNudgeBox()
    {
        if (_nudgeBox == null)
            return;
        MapMember? member = NudgeTarget() is { } at ? _editor.Document[at.X, at.Y, at.Z].Members[at.Member] : null;
        bool thing = member is { } m && MapEdits.IsThing(m.Path), faces = thing || member is { } t && MapEdits.IsTurf(t.Path);
        bool brush = member == null && _editorTool == EditorTool.Place;
        int dir = -1;
        if (faces)
        {
            int set = XformInt(member.Value, "dir"), own = XformTypeInt(member.Value.Path, "dir");
            dir = set == own ? 0 : set;
        }
        else if (brush)
            dir = _spawnDirIndex == 0 ? 0 : DirValues[_spawnDirIndex];
        for (int i = 0; i < NudgeWays.Length; i++)
        {
            _nudgeWayButtons[i].Disabled = !faces && !brush;
            if (_nudgeWayButtons[i].ButtonPressed != (NudgeWays[i].Dir == dir))
                _nudgeWayButtons[i].SetPressedNoSignal(NudgeWays[i].Dir == dir);
        }
        foreach (Button step in _nudgeStepButtons)
            step.Disabled = !thing;
        string said = thing ? Inv($"Offset {XformInt(member.Value, "pixel_x")}, {XformInt(member.Value, "pixel_y")}") : "Offset";
        if (_nudgeLabel.Text != said)
            _nudgeLabel.Text = said;
    }

    // A small arrow pointing the way of a BYOND dir, in the theme's text colour.
    private static ImageTexture NudgeArrow(float size, byte dir)
    {
        int px = Math.Max(6, Mathf.RoundToInt(size));
        int dx = ((dir & ByondDir.East) != 0 ? 1 : 0) - ((dir & ByondDir.West) != 0 ? 1 : 0), dy = ((dir & ByondDir.North) != 0 ? 1 : 0) - ((dir & ByondDir.South) != 0 ? 1 : 0);
        float angle = Mathf.Atan2(-dy, dx); // (the image's y runs down)
        Vector2 forward = new(Mathf.Cos(angle), Mathf.Sin(angle)), across = new(-forward.Y, forward.X);
        Image image = Image.CreateEmpty(px, px, false, Image.Format.Rgba8);
        var ink = new Color(0.87f, 0.88f, 0.9f);
        float half = px / 2f;
        for (int y = 0; y < px; y++)
        {
            for (int x = 0; x < px; x++)
            {
                var p = new Vector2(x + 0.5f - half, y + 0.5f - half);
                float along = p.Dot(forward), side = Mathf.Abs(p.Dot(across));
                // a head and a shaft (a bare triangle turned to a diagonal reads three ways), all inside the circle the image holds
                bool head = along >= 0 && along <= 0.43f * px && side <= (0.43f * px - along) * 0.8f;
                bool shaft = along < 0 && along >= -0.43f * px && side <= 0.1f * px;
                if (head || shaft)
                    image.SetPixel(x, y, ink);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static ImageTexture NudgeDot(float size)
    {
        int px = Math.Max(4, Mathf.RoundToInt(size));
        Image image = Image.CreateEmpty(px, px, false, Image.Format.Rgba8);
        var ink = new Color(0.87f, 0.88f, 0.9f);
        for (int y = 0; y < px; y++)
        {
            for (int x = 0; x < px; x++)
            {
                if (new Vector2(x + 0.5f - px / 2f, y + 0.5f - px / 2f).Length() <= px / 2f)
                    image.SetPixel(x, y, ink);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
