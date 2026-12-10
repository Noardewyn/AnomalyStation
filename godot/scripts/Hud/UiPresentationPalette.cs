using Godot;
using Anomaly.Client.Shared;

namespace Anomaly.Client.Hud;

/// <summary>DV740: an interface theme's colours as Godot colours (<see cref="InterfaceColors"/>); Classic has none, and every window keeps its own.</summary>
internal sealed record UiPresentationPalette(Color Surface, Color Control, Color Text, Color Accent, Color Disabled, Color Border, Color Selected)
{
    private static readonly Dictionary<UiTheme, UiPresentationPalette> Made = new();

    public static UiPresentationPalette For(UiTheme theme)
    {
        if (InterfaceColors.Of(theme) is not InterfaceColors c)
            return null;
        if (!Made.TryGetValue(theme, out UiPresentationPalette palette))
            Made[theme] = palette = new(new(c.PanelBackground), new(c.Control), new(c.Text), new(c.Accent), new(c.DimText), new(c.PanelBorder), new(c.Selected));
        return palette;
    }

    /// <summary>The colours of the theme in use (<see cref="InterfaceThemes.Current"/>); null for Classic.</summary>
    public static UiPresentationPalette Current => For(InterfaceThemes.Current);
}
