using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

/// <summary>
/// The corner a window is resized by (the owner, 2026-10-20: the game's windows can be resized): dragged with the left button, it reports how far the mouse
/// moved in screen pixels and when the drag ended; the window does the rest.
/// </summary>
public partial class ResizeGrip : Control
{
    private readonly GripDrag _drag = new();
    public bool Dragging => _drag.Active;

    /// <summary>Draws a line down the middle (a bar's edge) instead of the window corner's glyph.</summary>
    public bool EdgeLine { get; init; }

    private bool _inert;

    /// <summary>The grip takes no drag (the panes are locked); an edge line is drawn faint.</summary>
    public bool Inert
    {
        get => _inert;
        set
        {
            if (_inert == value)
                return;
            _inert = value;
            QueueRedraw();
        }
    }

    /// <summary>The mouse moved by this many screen pixels while the grip is held.</summary>
    public event Action<Vector2> Dragged;

    /// <summary>The grip was let go, or hidden while held (DV782).</summary>
    public event Action Released;

    public ResizeGrip()
    {
        CustomMinimumSize = new Vector2(16, 16);
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.Fdiagsize;
        SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        SizeFlagsVertical = SizeFlags.ShrinkEnd;
        TooltipText = "Drag to resize";
        _drag.Moved += delta => Dragged?.Invoke(new Vector2(delta.X, delta.Y));
        _drag.Released += () => Released?.Invoke();
    }

    public override void _Draw()
    {
        if (EdgeLine)
        {
            DrawLine(new Vector2(Size.X / 2f, 0f), new Vector2(Size.X / 2f, Size.Y), new Color(1, 1, 1, _inert ? 0.2f : 0.55f), 2f);
            return;
        }
        var color = new Color(1, 1, 1, 0.45f);
        Vector2 s = Size;
        for (int i = 1; i <= 3; i++)
            DrawLine(new Vector2(s.X - i * 4, s.Y - 1), new Vector2(s.X - 1, s.Y - i * 4), color, 1.5f);
    }

    /// <summary>The window lost focus: a drag in progress ends as a release, as when the grip is hidden.</summary>
    public void Cancel() => _drag.Hide();

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && !IsVisibleInTree())
            _drag.Hide();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_inert)
            return;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                Vector2 at = GetGlobalTransformWithCanvas() * button.Position;
                if (button.Pressed)
                    _drag.Press((at.X, at.Y));
                else
                    _drag.Release();
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _drag.Active:
                Vector2 now = GetGlobalTransformWithCanvas() * motion.Position;
                _drag.Move((now.X, now.Y));
                AcceptEvent();
                break;
        }
    }
}
