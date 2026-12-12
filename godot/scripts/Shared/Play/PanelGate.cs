namespace Anomaly.Client.Shared;

/// <summary>The client's full-screen panels and windows that are open (the escape menu, the options, the console, the guidebook, tg's minimap display).</summary>
[Flags]
public enum OpenPanels
{
    None = 0,
    EscMenu = 1,
    Options = 2,
    Console = 4,
    Guidebook = 8,
    /// <summary>tg's minimap display as a window (version 113): drawn on with the pointer.</summary>
    MinimapWindow = 16,
}

/// <summary>
/// What an open panel takes from the game. The menus and the console take the keys and the pointer; tg's minimap display only frees the
/// pointer (to draw and click on it), and the keys stay the game's: tg's player walks with the display open, and a reconnaissance platform's
/// display closes when its viewer walks out of the table's range. Engine-free, so it is tested without Godot.
/// </summary>
public static class PanelGate
{
    private const OpenPanels PointerOnly = OpenPanels.MinimapWindow;

    /// <summary>True when a panel takes the keyboard: no walking, no held keys.</summary>
    public static bool HoldsKeys(OpenPanels open) => (open & ~PointerOnly) != OpenPanels.None;

    /// <summary>True when a panel takes the pointer: the mouse is free, no crosshair, no aiming or clicks into the world.</summary>
    public static bool HoldsPointer(OpenPanels open) => open != OpenPanels.None;
}
