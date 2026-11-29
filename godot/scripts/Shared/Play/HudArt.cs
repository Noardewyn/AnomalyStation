using System;
using System.Linq;

namespace Anomaly.Client.Shared;

/// <summary>
/// DEVIATION(DV741): the HUD's art follows the interface theme. tg draws every HUD screen object from the player's UI style's sheet (the server's
/// ui_style preference, GLOB.available_ui_styles). With one of tg's nine styles as the interface theme, the client draws any of those nine sheets
/// the server names from the theme's own sheet instead. Classic, and a theme with no tg sheet (SS14 Neutral, Graphite Ember), leave the server's
/// sheet as it is. The tooltip theme, tg's lowercased ui_style, follows the same way.
/// </summary>
public static class HudArt
{
    // tg's GLOB.available_ui_styles (code/_onclick/hud/hud.dm:8), by the theme of the same style
    private static readonly (UiTheme Theme, string Sheet)[] Styles =
    {
        (UiTheme.Midnight, "icons/hud/screen_midnight.dmi"),
        (UiTheme.Retro, "icons/hud/screen_retro.dmi"),
        (UiTheme.Plasmafire, "icons/hud/screen_plasmafire.dmi"),
        (UiTheme.Slimecore, "icons/hud/screen_slimecore.dmi"),
        (UiTheme.Operative, "icons/hud/screen_operative.dmi"),
        (UiTheme.Clockwork, "icons/hud/screen_clockwork.dmi"),
        (UiTheme.Glass, "icons/hud/screen_glass.dmi"),
        (UiTheme.TrasenKnox, "icons/hud/screen_trasenknox.dmi"),
        (UiTheme.Detective, "icons/hud/screen_detective.dmi"),
    };

    /// <summary><see cref="SheetFor(string, UiTheme)"/> under the current theme.</summary>
    public static string Sheet(string resource) => SheetFor(resource, InterfaceThemes.Current);

    /// <summary><see cref="TooltipThemeFor(string, UiTheme)"/> under the current theme.</summary>
    public static string TooltipTheme(string name) => TooltipThemeFor(name, InterfaceThemes.Current);

    /// <summary>
    /// The sheet to draw for <paramref name="resource"/>: the theme's own for one of tg's nine style sheets while the theme is a tg style, else
    /// the resource itself.
    /// </summary>
    public static string SheetFor(string resource, UiTheme theme)
        => Styles.FirstOrDefault(s => s.Theme == theme).Sheet is string own && Styles.Any(s => s.Sheet == resource) ? own : resource;

    /// <summary>
    /// The tooltip theme to draw for the server's <paramref name="name"/> (tg's lowercased ui_style, "midnight"): the theme's style while the theme
    /// is a tg style, else the name itself. A name that is not a tg style's (a machine's own theme) is kept.
    /// </summary>
    public static string TooltipThemeFor(string name, UiTheme theme)
        => Styles.Any(s => s.Theme == theme) && Styles.Any(s => InterfaceColors.IdOf(s.Theme) == name) ? InterfaceColors.IdOf(theme) : name;
}
