using System;

namespace Anomaly.Client.Shared;

// DEVIATION(DV740): a client option recolours the interface's flat panels and windows by theme; tg's ui_style picks a HUD sprite set, and Classic, the default, changes nothing.

/// <summary>DV740: the interface theme the player chose. Classic is the port's own look: each surface keeps its own colours.</summary>
public enum UiTheme : byte
{
    Classic,

    /// <summary>A cool, neutral dark blue-grey in the manner of Space Station 14's interface.</summary>
    Ss14Neutral,

    /// <summary>An original palette: dark graphite with ember accents.</summary>
    GraphiteEmber,

    // tg's HUD styles (GLOB.available_ui_styles, code/_onclick/hud/hud.dm:8), in tg's order, by tg's names
    Midnight,
    Retro,
    Plasmafire,
    Slimecore,
    Operative,
    Clockwork,
    Glass,
    TrasenKnox,
    Detective,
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
    /// <summary>
    /// A theme's colours; null for Classic, whose surfaces keep their own colours exactly as before. A tg HUD style's theme takes tg's own palette
    /// for that style, its tooltip theme (code/modules/tooltip/tooltip.html, the "ScreenUI" themes keyed by the lowercased ui_style; the port's copy
    /// is TooltipLayout.cs): the panel background is tg's background, the panel border tg's border, the text tg's text colour. The roles tg's page
    /// does not set are mixed from those three: the control halfway between background and border (or 15 % of the way to the text where the two
    /// are the same), dim text 35 % of the way from the text to the background, the accent 30 % of the way from the text to white, selected 30 % of
    /// the way from the background to the text; danger is the same red for every theme.
    /// </summary>
    public static InterfaceColors? Of(UiTheme theme) => theme switch
    {
        UiTheme.Ss14Neutral => new("#171e27", "#2f3d4d", "#212c38", "#e6edf5", "#9aa7b5", "#8fb5e4", "#2e4a6b", "#d9534f"),
        UiTheme.GraphiteEmber => new("#1c1d20", "#3a3a3f", "#28282c", "#f0ebe5", "#aaa19b", "#d59665", "#5a3a26", "#e0533b"),
        UiTheme.Midnight => new("#36363c", "#2b2b33", "#303038", "#6087a0", "#516b7d", "#90abbc", "#434e5a", "#d9534f"),
        UiTheme.Retro => new("#00bd00", "#005e00", "#008e00", "#003366", "#006342", "#4c7094", "#00941f", "#d9534f"),
        UiTheme.Plasmafire => new("#1d1d36", "#21213d", "#1f1f3a", "#ffa800", "#b07713", "#ffc24c", "#614726", "#d9534f"),
        UiTheme.Slimecore => new("#354e35", "#18640e", "#265922", "#6ea161", "#5a8452", "#9abd90", "#466742", "#d9534f"),
        UiTheme.Operative => new("#282831", "#13121b", "#1e1d26", "#b01232", "#801a32", "#c85970", "#512131", "#d9534f"),
        UiTheme.Clockwork => new("#523c15", "#cfbc47", "#907c2e", "#b18e25", "#90711f", "#c8b066", "#6e551a", "#d9534f"),
        UiTheme.Glass => new("#1f252b", "#344b58", "#2a3842", "#75a4c4", "#57788e", "#9ebfd6", "#394b59", "#d9534f"),
        UiTheme.TrasenKnox => new("#1e1d21", "#998e81", "#5c5651", "#3ce375", "#329e58", "#76eb9e", "#27583a", "#d9534f"),
        UiTheme.Detective => new("#221c1a", "#2c0f0c", "#271613", "#c7b08b", "#8d7c63", "#d8c8ae", "#54483c", "#d9534f"),
        _ => null,
    };

    /// <summary>A theme's name as a player reads it: tg's own name for a tg HUD style ("Trasen-Knox").</summary>
    public static string TitleOf(UiTheme theme) => theme switch
    {
        UiTheme.Ss14Neutral => "SS14 Neutral",
        UiTheme.GraphiteEmber => "Graphite Ember",
        UiTheme.TrasenKnox => "Trasen-Knox",
        _ => theme.ToString(),
    };

    /// <summary>A theme's word in the options file: lower case, tg's own spelling for a tg HUD style ("trasen-knox").</summary>
    public static string IdOf(UiTheme theme) => theme switch
    {
        UiTheme.Ss14Neutral => "ss14-neutral",
        UiTheme.GraphiteEmber => "graphite-ember",
        _ => TitleOf(theme).ToLowerInvariant(),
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

    /// <summary>
    /// Whether a theme recolours a tgui window: one in tg's default theme (no <paramref name="windowTheme"/> of its own: a machine's, a console's),
    /// not one with its own (an NtOS device, an uplink) nor one drawn in the Esc menu's look (<paramref name="menuStyle"/>: the changelog), which
    /// takes the menu's own tint instead.
    /// </summary>
    public static bool RecoloursWindow(string windowTheme, bool menuStyle) => windowTheme == null && !menuStyle;
}
