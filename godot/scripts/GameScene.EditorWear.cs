using Godot;
using Anomaly.Client.Shared.Editor;
using Anomaly.Core.Tg;

namespace Anomaly.Client;

// The wear tool (docs/ai/specs/map-editor.md 5.28): a shape dragged over the map (a click: one tile) wears a share of its tiles by chance, with tg's
// own worn types and mapping helpers: rusted walls, broken and burnt floors, floors torn up to their plating. One step of the undo.
public partial class GameScene
{
    private WearKind _wearKind = WearKind.Rust;
    private int _wearShare = 100; // the share of the tiles worn, in percent
    private OptionButton _wearKindOption;
    private Label _wearShareLabel;
    private SpinBox _wearShareSpin;

    // The tool's two options in the tool bar, shown while it is the tool.
    private void BuildWearOptions(float s)
    {
        _wearKindOption = new OptionButton { FocusMode = Control.FocusModeEnum.None, TooltipText = "What the wear tool does to the tiles it wears" };
        string[] tips =
        {
            "Rust: a plain or a reinforced wall becomes tg's rusted one.",
            "Broken floor: tg's broken floor helper on a floor; the floor is broken when the map loads.",
            "Burnt floor: tg's burnt floor helper on a floor; the floor is scorched when the map loads.",
            "Damaged plating: a floor is torn up to its plating, with a piece of tg's broken tiling left on it.",
            "Repair: the wear taken away: the broken and burnt helpers and the broken tiling go (its plating becomes an iron floor), a rusted wall becomes the plain one.",
            "Clean: tg's grime goes: dirt, blood, oil, vomit, glass, ash, debris (what the palette's Cleanables and Remains place).",
            "Next look: what is on the tile shows its next picture: grime from the palette (blood, vomit, glass, debris) keeps the one chosen, a broken or burnt floor its next crack or scorch, broken tiling its next piece.",
        };
        for (int i = 0; i < MapWear.Names.Length; i++)
        {
            _wearKindOption.AddItem(MapWear.Names[i]);
            _wearKindOption.SetItemTooltip(i, tips[i]);
        }
        _wearKindOption.ItemSelected += index => _wearKind = (WearKind)index;
        _shell.Tools.AddChild(_wearKindOption);
        const string shareTip = "The share of the tiles of the shape that are worn, in percent, picked by chance: 100 wears every tile the kind fits.";
        _wearShareLabel = new Label { Text = "%", TooltipText = shareTip, MouseFilter = Control.MouseFilterEnum.Stop };
        _wearShareSpin = new SpinBox { MinValue = 1, MaxValue = 100, Step = 1, Rounded = true, Value = _wearShare, TooltipText = shareTip, SelectAllOnFocus = true, CustomMinimumSize = new Vector2(70 * s, 0) };
        _wearShareSpin.GetLineEdit().FocusMode = Control.FocusModeEnum.Click;
        _wearShareSpin.ValueChanged += value => _wearShare = (int)value;
        _wearShareSpin.GetLineEdit().TextSubmitted += _ => _wearShareSpin.GetLineEdit().ReleaseFocus();
        _shell.Tools.AddChild(_wearShareSpin);
        _shell.Tools.AddChild(_wearShareLabel);
    }

    private void UpdateWearOptions()
    {
        bool shown = _editorTool == EditorTool.Wear;
        _wearKindOption.Visible = _wearShareSpin.Visible = _wearShareLabel.Visible = shown;
        if (_wearKindOption.Selected != (int)_wearKind)
            _wearKindOption.Selected = (int)_wearKind;
    }

    // The shape the tool works by: Free is a rectangle for it, a click its one tile.
    private MapShape EditorShapeNow => _editorTool == EditorTool.Wear && _editorDraw == MapShape.Free ? MapShape.FilledBox : _editorDraw;

    // The tiles of a shape worn, on the levels the height gives, as one step.
    private void EditorWearCells(IReadOnlyList<(int X, int Y)> cells, int z)
    {
        MapDocument map = _editor.Document;
        if (map.InStep)
            return;
        var all = new List<(int X, int Y, int Z)>();
        foreach (int level in EditorLevels(z))
        {
            foreach ((int x, int y) in cells)
                all.Add((x, y, level));
        }
        List<(int X, int Y, int Z, MapModel Model)> worn = MapWear.Worn(map, all, _wearKind, _wearShare / 100.0, Random.Shared);
        if (worn.Count == 0)
        {
            EditorNotice(_wearKind switch
            {
                WearKind.Rust => "Nothing rusted: rust takes plain and reinforced walls.",
                WearKind.Repair => "Nothing to repair there.",
                WearKind.Clean => "Nothing to clean there.",
                WearKind.NextLook => "Nothing there has another look.",
                _ => "Nothing worn: it takes floors.",
            }, 3);
            return;
        }
        map.Edit(Inv($"Wear: {MapWear.Names[(int)_wearKind]} on {worn.Count} tiles"), worn);
    }
}
