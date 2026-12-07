namespace Anomaly.Client.Shared;

/// <summary>
/// DV782: one resize grip's drag, kept out of the engine so it can be tested. A drag reports how far the pointer moved since the last report, in screen
/// pixels, and ends with <see cref="Released"/>: when the button comes up, or when the grip is hidden mid-drag (the hold-to-free cursor key let go
/// ends cursor mode, which hides the grips, and no button-up reaches a hidden grip), so the width or height reached is still saved.
/// </summary>
public sealed class GripDrag
{
    private (float X, float Y) _last;

    public bool Active { get; private set; }

    /// <summary>The pointer moved by this much since the drag began or last moved.</summary>
    public event Action<(float X, float Y)> Moved;

    /// <summary>The drag ended: let go, or hidden.</summary>
    public event Action Released;

    public void Press((float X, float Y) at) => (Active, _last) = (true, at);

    public void Move((float X, float Y) at)
    {
        if (!Active)
            return;
        Moved?.Invoke((at.X - _last.X, at.Y - _last.Y));
        _last = at;
    }

    public void Release()
    {
        Active = false;
        Released?.Invoke();
    }

    /// <summary>The grip is no longer shown: a drag in progress ends as a release.</summary>
    public void Hide()
    {
        if (Active)
            Release();
    }
}
