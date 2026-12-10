using Godot;

namespace Anomaly.Client.Editor;

/// <summary>
/// The map editor's view gizmo (docs/ai/specs/map-editor.md 5.29), after Blender's: the map's axes as the camera sees them, X east, Y north,
/// Z up, a bubble at each end (the positive ones lettered) and the compass beside the level ones. A click on a bubble asks for the view from
/// that side, looking back at the middle (<see cref="Clicked"/>); the nearer bubbles are drawn over the farther ones and are clicked first.
/// </summary>
public partial class ViewGizmo : Control
{
    // the six ends, in the order Clicked gives them: +X, +Y, +Z, -X, -Y, -Z, as directions in the world (Godot's: x east, y up, -z north)
    public static readonly Vector3[] Ends =
    {
        Vector3.Right, Vector3.Forward, Vector3.Up, Vector3.Left, Vector3.Back, Vector3.Down,
    };

    private static readonly string[] Letters = { "X", "Y", "Z", "", "", "" };
    private static readonly string[] Compass = { "E", "N", "", "W", "S", "" };
    private static readonly string[] Sides = { "the east (+X)", "the north (+Y)", "above (+Z): the top view", "the west (-X)", "the south (-Y)", "below (-Z)" };

    private static readonly Color[] Colours =
    {
        new(0.93f, 0.27f, 0.33f), new(0.45f, 0.76f, 0.2f), new(0.27f, 0.53f, 0.96f),
    };

    private Basis _view = Basis.Identity;
    private int _hover = -1;
    private bool _inside;
    private readonly float _scale;

    /// <summary>The end clicked, by its index in <see cref="Ends"/>.</summary>
    public Action<int> Clicked;

    public ViewGizmo(float scale)
    {
        _scale = scale;
        CustomMinimumSize = new Vector2(110, 110) * scale;
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () =>
        {
            _inside = true;
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _inside = false;
            _hover = -1;
            QueueRedraw();
        };
    }

    /// <summary>The camera's look (its basis: x right, y up, z back toward the eye); drawn again when it changed.</summary>
    public Basis View
    {
        set
        {
            if (value.IsEqualApprox(_view))
                return;
            _view = value;
            QueueRedraw();
        }
    }

    private float Radius => Size.X / 2f - Bubble - 10 * _scale; // (room for the compass letters outside the bubbles)

    private float Bubble => 9 * _scale;

    // An end's place on the control and its depth toward the eye.
    private (Vector2 At, float Depth) Place(int end)
    {
        Vector3 d = Ends[end];
        return (Size / 2f + new Vector2(d.Dot(_view.X), -d.Dot(_view.Y)) * Radius, d.Dot(_view.Z));
    }

    // The ends from the farthest to the nearest: the drawing order (the click takes them the other way).
    private int[] ByDepth()
    {
        int[] order = { 0, 1, 2, 3, 4, 5 };
        Array.Sort(order, (a, b) => Place(a).Depth.CompareTo(Place(b).Depth));
        return order;
    }

    private int EndAt(Vector2 position)
    {
        int[] order = ByDepth();
        for (int i = order.Length - 1; i >= 0; i--)
        {
            if (Place(order[i]).At.DistanceTo(position) <= Bubble + 1)
                return order[i];
        }
        return -1;
    }

    private void SetHover(int end)
    {
        if (end == _hover)
            return;
        _hover = end;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseMotion motion)
            SetHover(EndAt(motion.Position));
        else if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button && EndAt(button.Position) is >= 0 and int end)
        {
            Clicked?.Invoke(end);
            AcceptEvent();
        }
    }

    public override string _GetTooltip(Vector2 atPosition) => EndAt(atPosition) is >= 0 and int end ? "View from " + Sides[end] : "The view's axes: X east, Y north, Z up. Click an end to look from that side.";

    public override void _Draw()
    {
        Vector2 middle = Size / 2f;
        if (_inside)
            DrawCircle(middle, Size.X / 2f, new Color(1, 1, 1, 0.08f));
        Font font = GetThemeDefaultFont();
        int fontSize = Mathf.RoundToInt(11 * _scale);
        foreach (int end in ByDepth())
        {
            (Vector2 at, float depth) = Place(end);
            Color colour = Colours[end % 3];
            bool positive = end < 3;
            // a farther end is dimmer, as the axes go away into the view
            float shade = 0.6f + 0.4f * (depth + 1f) / 2f;
            Color drawn = new(colour.R * shade, colour.G * shade, colour.B * shade);
            if (positive)
                DrawLine(middle, at, drawn, 2 * _scale, true);
            if (positive)
                DrawCircle(at, Bubble, drawn);
            else
            {
                DrawCircle(at, Bubble * 0.8f, new Color(drawn, 0.35f));
                DrawArc(at, Bubble * 0.8f, 0, Mathf.Tau, 24, drawn, 1.5f * _scale, true);
            }
            if (end == _hover)
                DrawArc(at, Bubble + 1.5f * _scale, 0, Mathf.Tau, 24, Colors.White, 1.5f * _scale, true);
            if (Letters[end].Length > 0)
                DrawLetter(font, fontSize, Letters[end], at, new Color(0.05f, 0.05f, 0.07f));
            // the compass beside a level end, a little out from its bubble
            if (Compass[end].Length > 0)
            {
                Vector2 out_ = at - middle;
                Vector2 place = out_.Length() < 1e-3f ? at : at + out_.Normalized() * (Bubble + 7 * _scale);
                DrawLetter(font, Mathf.RoundToInt(10 * _scale), Compass[end], place, new Color(0.85f, 0.87f, 0.9f, 0.4f + 0.5f * (depth + 1f) / 2f));
            }
        }
    }

    private void DrawLetter(Font font, int size, string text, Vector2 middle, Color colour)
    {
        Vector2 extent = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
        DrawString(font, middle + new Vector2(-extent.X / 2f, extent.Y / 2f - font.GetDescent(size)), text, HorizontalAlignment.Left, -1, size, colour);
    }
}
