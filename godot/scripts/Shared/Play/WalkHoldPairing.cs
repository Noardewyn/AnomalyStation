namespace Anomaly.Client.Shared;

/// <summary>
/// DEVIATION(DV871): tg's "Hold to toggle move intent" (<c>keybinding/living.dm</c>): the key going down sends the walk/run toggle and the key going up sends it
/// again, from either state. The release sends a toggle if and only if the press sent one, and exactly once however the hold ends (the key, a lost focus, a
/// text field, a panel, the free camera). A press while the mob has no walk/run button sends nothing, and neither does its release. Engine-free: the scene
/// sends what <see cref="Press"/> and <see cref="Release"/> return.
/// </summary>
public sealed class WalkHoldPairing
{
    private int _key;
    private bool _held;

    /// <summary>The key (an engine key code) held for the walk toggle, valid while <see cref="Held"/>.</summary>
    public int Key => _key;

    /// <summary>Whether a press sent its toggle and the release is still owed.</summary>
    public bool Held => _held;

    /// <summary>The key went down; true: send the toggle now. A second press while one is held, or a mob with no walk/run button, sends none.</summary>
    public bool Press(int key, bool hasWalkButton)
    {
        if (_held || !hasWalkButton)
            return false;
        (_key, _held) = (key, true);
        return true;
    }

    /// <summary>The hold ended, by whatever cause; true: send the paired toggle (once: a second call returns false).</summary>
    public bool Release()
    {
        bool owed = _held;
        _held = false;
        return owed;
    }
}
