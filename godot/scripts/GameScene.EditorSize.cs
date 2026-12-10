using System.Globalization;
using System.Linq;
using Godot;
using Anomaly.Client.Shared.Editor;
using Anomaly.Core.Tg;

namespace Anomaly.Client;

// The map's size (docs/ai/specs/map-editor.md 5.26): columns and rows added to or cropped from each side, levels added below or above or taken
// away, one step of the undo. The world that shows the map is made again for its new size, as when a map is opened.
public partial class GameScene
{
    private static readonly (string Name, string Tip)[] SizeSides =
    {
        ("West", "Columns added on the map's west side (a minus crops them away). What stands on the map moves east with its tiles."),
        ("East", "Columns added on the map's east side (a minus crops them away)."),
        ("South", "Rows added on the map's south side (a minus crops them away). What stands on the map moves north with its tiles."),
        ("North", "Rows added on the map's north side (a minus crops them away)."),
        ("Below", "Levels added under the first (a minus takes the lowest away): the levels above move up, with their settings. A new one is space."),
        ("Above", "Levels added over the top one (a minus takes the highest away). A new one is open space, with that base turf, as a new map's are."),
    };

    private ConfirmationDialog _sizeDialog;
    private readonly SpinBox[] _sizeSpins = new SpinBox[6];
    private Label _sizeResult;

    private void BuildSizeDialog(float s)
    {
        var grid = new GridContainer { Columns = 2 };
        for (int i = 0; i < SizeSides.Length; i++)
        {
            bool level = i >= 4;
            int most = level ? MapDocument.MaxLevels : MapDocument.MaxWidth;
            grid.AddChild(new Label { Text = SizeSides[i].Name, TooltipText = SizeSides[i].Tip, MouseFilter = Control.MouseFilterEnum.Stop });
            var spin = new SpinBox { MinValue = -most, MaxValue = most, Step = 1, Rounded = true, TooltipText = SizeSides[i].Tip, CustomMinimumSize = new Vector2(110 * s, 0) };
            spin.ValueChanged += _ => UpdateSizeResult();
            spin.GetLineEdit().TextChanged += _ => UpdateSizeResult();
            grid.AddChild(_sizeSpins[i] = spin);
        }
        var body = new VBoxContainer();
        body.AddChild(new Label
        {
            Text = "Tiles and levels to add on each side; a minus crops them away. What stands on a tile moves with it. Undo gives the map back as it was.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(380 * s, 0),
        });
        body.AddChild(grid);
        body.AddChild(_sizeResult = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(380 * s, 0) });
        _sizeDialog = new ConfirmationDialog { Title = "Map size", OkButtonText = "Change the size", Theme = _shell.UiTheme };
        _sizeDialog.AddChild(body);
        _sizeDialog.Confirmed += () =>
        {
            foreach (SpinBox spin in _sizeSpins)
                spin.Apply(); // (a number typed and not yet taken)
            int[] by = Array.ConvertAll(_sizeSpins, spin => (int)spin.Value);
            EditorResize(by[0], by[1], by[2], by[3], by[4], by[5]);
        };
        _shell.AddChild(_sizeDialog);
    }

    private void EditorAskSize()
    {
        foreach (SpinBox spin in _sizeSpins)
            spin.SetValueNoSignal(0);
        UpdateSizeResult();
        _sizeDialog.PopupCentered();
    }

    // The size the numbers give, and how many tiles that hold something are cropped away.
    private void UpdateSizeResult()
    {
        int[] by = Array.ConvertAll(_sizeSpins, spin => int.TryParse(spin.GetLineEdit().Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int typed) ? typed : (int)spin.Value);
        MapDocument map = _editor.Document;
        (int w, int h, int l) = (map.Width + by[0] + by[1], map.Height + by[2] + by[3], map.Levels + by[4] + by[5]);
        if (w < 1 || w > MapDocument.MaxWidth || h < 1 || h > MapDocument.MaxHeight || l < 1 || l > MapDocument.MaxLevels)
        {
            _sizeResult.Text = Inv($"{w} x {h} x {l}: a map is 1 to {MapDocument.MaxWidth} tiles wide and high, with 1 to {MapDocument.MaxLevels} levels.");
            _sizeDialog.GetOkButton().Disabled = true;
            return;
        }
        int cropped = 0;
        for (int z = 1; z <= map.Levels; z++)
        {
            for (int y = 1; y <= map.Height; y++)
            {
                for (int x = 1; x <= map.Width; x++)
                {
                    bool kept = x + by[0] >= 1 && x + by[0] <= w && y + by[2] >= 1 && y + by[2] <= h && z + by[4] >= 1 && z + by[4] <= l;
                    if (!kept && !ReferenceEquals(map[x, y, z], map.Empty(z)) && !ReferenceEquals(map[x, y, z], map.Default))
                        cropped++;
                }
            }
        }
        _sizeResult.Text = Inv($"The map becomes {w} x {h} x {l} (now {map.Width} x {map.Height} x {map.Levels}).")
            + (cropped > 0 ? Inv($" {cropped:N0} tiles that hold something are cropped away.") : string.Empty);
        _sizeDialog.GetOkButton().Disabled = by.All(n => n == 0);
    }

    private void EditorResize(int west, int east, int south, int north, int below, int above)
    {
        if (_editor.Document.InStep || (west, east, south, north, below, above) == (0, 0, 0, 0, 0, 0))
            return;
        try
        {
            _editor.Resize(west, east, south, north, below, above);
        }
        catch (ArgumentOutOfRangeException e)
        {
            EditorNotice("Not changed: " + e.Message);
            return;
        }
        (_editorSelected, _editorRegion) = (null, null);
        GD.Print(Inv($"[anomaly] editor: the map's size is {_editor.Document.Width} x {_editor.Document.Height} x {_editor.Document.Levels}"));
    }

    // A size changed (by the window, or its undo or redo): the map is shown again by a world of its new size, from the next frame.
    private void EditorReopenIfResized()
    {
        if (_editor == null || !_editor.Stale || _sceneChange != null || _leaving || _editor.Document.InStep)
            return;
        EditorSession next = _editor.Reopened();
        _sceneChange = () => App.Instance.OpenEditor(next);
    }
}
