using Godot;
using Anomaly.Client.Editor;

namespace Anomaly.Client;

// The view gizmo in the view's top right corner (docs/ai/specs/map-editor.md 5.29): the map's axes and the compass as the camera sees them; a
// click on an end looks from that side at the point the view looked at, as far from it.
public partial class GameScene
{
    private ViewGizmo _viewGizmo;

    private void BuildViewGizmo(float s)
    {
        _viewGizmo = new ViewGizmo(s) { Clicked = EditorViewFrom };
        _viewGizmo.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.KeepSize);
        _viewGizmo.GrowHorizontal = Control.GrowDirection.Begin;
        (_viewGizmo.OffsetRight, _viewGizmo.OffsetTop) = (-6 * s, 6 * s);
        _shell.Centre.AddChild(_viewGizmo);
    }

    private void UpdateViewGizmo()
    {
        if (_viewGizmo != null)
            _viewGizmo.View = _rig.LookBasis;
    }

    // From above is the top view; from a side the view looks across the map toward the other side, down at it as steeply as it looked (at least
    // 20 degrees, so the floor stays in the view); from below it looks up at the levels' undersides.
    private void EditorViewFrom(int end)
    {
        if (end == 2)
        {
            EditorSetTop(true);
            return;
        }
        Vector3 at = EditorFloorPoint(_shell.Centre.GetGlobalRect().GetCenter()) ?? new Vector3(_rig.FreePosition.X, EditorFloorY, _rig.FreePosition.Z);
        float distance = Mathf.Clamp(_rig.FreePosition.DistanceTo(at), 6f, EditorHighest);
        EditorSetTop(false);
        Vector3 look = -ViewGizmo.Ends[end];
        if (end == 5)
            _rig.Pitch = 1.5f;
        else
            (_rig.Yaw, _rig.Pitch) = (Mathf.Atan2(-look.X, -look.Z), Mathf.Min(_rig.Pitch, Mathf.DegToRad(-20f)));
        EditorLookAt(at, distance);
        UpdateEditorCamera();
    }
}
