using System;

namespace Anomaly.Client.Shared;

// DEVIATION(DV740): a client option recolours the interface's flat panels by theme; tg's ui_style picks a HUD sprite set, and Classic, the default, changes nothing.

/// <summary>DV740: the interface theme the player chose. Classic is the port's own look: each surface keeps its own colours.</summary>
public enum UiTheme : byte
{
    Classic,

    /// <summary>A cool, neutral dark blue-grey in the manner of Space Station 14's interface.</summary>
    Ss14Neutral,

    /// <summary>An original palette: dark graphite with ember accents.</summary>
    GraphiteEmber,
}

/// <summary>
/// DV740: an interface theme's colours by role, engine-free (#rrggbb), for every surface that takes the theme (windows, menus, chat, the HUD) to
/// read the same way. A surface uses the role that matches what it draws: <see cref="PanelBackground"/> behind a panel, <see cref="PanelBorder"/>
/// round it, <see cref="Control"/> under a button, an input or a title bar, <see cref="Text"/> and <see cref="DimText"/> for its words,
/// <see cref="Accent"/> for what is hovered or highlighted, <see cref="Selected"/> for what is chosen or active, <see cref="Danger"/> for a warning.
/// Message colours that carry meaning (say, radio, OOC, a health readout) are not chrome and keep their own.
/// </summary>
public readonly record struct InterfaceColors(string PanelBackground, string PanelBorder, string Control, string Text, string DimText, string Accent,
    string Selected, string Danger)
{
    /// <summary>A theme's colours; null for Classic, whose surfaces keep their own colours exactly as before.</summary>
    public static InterfaceColors? Of(UiTheme theme) => theme switch
    {
        UiTheme.Ss14Neutral => new("#171e27", "#2f3d4d", "#212c38", "#e6edf5", "#9aa7b5", "#8fb5e4", "#2e4a6b", "#d9534f"),
        UiTheme.GraphiteEmber => new("#1c1d20", "#3a3a3f", "#28282c", "#f0ebe5", "#aaa19b", "#d59665", "#5a3a26", "#e0533b"),
        _ => null,
    };
}

/// <summary>
/// DV740: the theme in use, for every surface to read (<see cref="Colors"/>) and to follow when it changes (<see cref="Changed"/>), so a change
/// applies at once with no restart. The client sets <see cref="Current"/> from the player's options.
/// </summary>
public static class InterfaceThemes
{
    private static UiTheme _current;

    public static UiTheme Current
    {
        get => _current;
        set
        {
            if (_current == value)
                return;
            _current = value;
            Changed?.Invoke();
        }
    }

    /// <summary>The colours of <see cref="Current"/>; null for Classic.</summary>
    public static InterfaceColors? Colors => InterfaceColors.Of(_current);

    /// <summary>Raised after <see cref="Current"/> changes.</summary>
    public static event Action Changed;
}
