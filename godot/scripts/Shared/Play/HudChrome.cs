using System.Globalization;

namespace Anomaly.Client.Shared;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// DV740: the HUD's chrome colours (0xRRGGBBAA) under the interface theme (<see cref="InterfaceThemes"/>): with Classic each is its own token,
/// exactly; with another theme the theme's role for what is drawn, at the token's own alpha (a see-through backing stays see-through). tg's slot
/// pictures, the doll's zone colours and the hint strip are not chrome and keep their own.
/// </summary>
public static class HudChrome
{
    /// <summary>The alert chips' backing.</summary>
    public static uint ChipBack => Themed(UiTokens.DollPanelBack, c => c.PanelBackground);

    /// <summary>A see-through panel's backing (the inventory's column, the pinned and Nearby panels, the character panel).</summary>
    public static uint StorageBack => Themed(UiTokens.StoragePanelBack, c => c.PanelBackground);

    /// <summary>A panel's header text (a storage panel's name and room, the strip view's title and its close mark).</summary>
    public static uint StorageText => Themed(UiTokens.LocalText, c => c.Text);

    /// <summary>The line over the pinned panel.</summary>
    public static uint StorageLine => Themed(UiTokens.StorageLine, c => c.PanelBorder);

    /// <summary>The opaque backing behind the strip view's target.</summary>
    public static uint CharacterBack => Themed(UiTokens.CharacterBack, c => c.PanelBackground);

    /// <summary>DV784: the docked bar's backing and edge in the interface theme.</summary>
    public static uint DockBack => Themed(HudFrame.PanelBack, c => c.PanelBackground);
    public static uint DockEdge => Themed(HudFrame.PanelEdge, c => c.Accent);

    // the theme's colour for the role (#rrggbb) at the token's alpha; the token itself with Classic
    private static uint Themed(uint classic, Func<InterfaceColors, string> role)
        => InterfaceThemes.Colors is InterfaceColors c
            ? uint.Parse(role(c).AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture) << 8 | classic & 0xFFu
            : classic;
}
