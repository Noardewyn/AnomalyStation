namespace Anomaly.Client.Shared;

/// <summary>
/// D282 (the owner, 2026-10-27): the one owner of the mouse's state. The pointer is free in cursor mode or while an overlay (the Esc
/// menu, the settings, the dev console, the dev menu) covers the game, and captured for the view otherwise; nothing else frees or
/// captures it. Tab toggles cursor mode. A window opened while the view had the mouse (a machine's, the PDA, the chat being typed
/// in) turns cursor mode on, and closing the last such window turns it off again, unless the player pressed Tab meanwhile.
/// </summary>
public sealed class MouseOwner
{
    private bool _byWindow; // cursor mode was turned on by a window opening, not by the player
    private bool _windowsWere;

    /// <summary>The pointer is the player's: it hovers and clicks the HUD and the world under it, the view does not turn.</summary>
    public bool CursorMode { get; private set; }

    /// <summary>Tab, or a scripted step: cursor mode on or off by the player's choice.</summary>
    public void Set(bool on)
    {
        CursorMode = on;
        _byWindow = false;
    }

    /// <summary>Tracks open windows. An explicit reopening can free a pointer the player recaptured while a panel stayed open.</summary>
    public bool Windows(bool open, bool reopened = false)
    {
        bool was = CursorMode;
        if (open && (!_windowsWere || reopened) && !CursorMode)
        {
            CursorMode = true;
            _byWindow = true;
        }
        else if (!open && _windowsWere && _byWindow)
        {
            CursorMode = false;
            _byWindow = false;
        }
        _windowsWere = open;
        return CursorMode != was;
    }

    /// <summary>
    /// DEVIATION(DV721): whether letting go of the held cursor-mode key gives the mouse back to the view. Not while an interface still needs the
    /// pointer: the inventory (its strip column and containers), a window (a machine's, a container's, the actions menu) or a press begun on the HUD
    /// that is still held, so the next click there stays an interface click and never becomes a click on the world. Closing that interface gives
    /// the mouse back (the inventory by its own rules, a window through <see cref="KeptForWindows"/>); a tap of the key does too.
    /// </summary>
    public static bool HoldReleaseCaptures(bool cursorMode, bool interfaceOpen, bool pressHeld) => cursorMode && !interfaceOpen && !pressHeld;

    /// <summary>
    /// DV721: the held cursor-mode key was let go while a window of the player's is open, and the pointer stays free for it. Cursor mode is the
    /// windows' from now on, as if a window had turned it on, so closing the last one gives the mouse back to the view.
    /// </summary>
    public void KeptForWindows()
    {
        if (CursorMode && _windowsWere)
            _byWindow = true;
    }

    /// <summary>Whether the pointer is free now.</summary>
    public bool Free(bool overlay) => CursorMode || overlay;
}
