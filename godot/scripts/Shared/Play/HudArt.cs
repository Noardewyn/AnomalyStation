using System;
using System.Linq;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Client.Shared;

/// <summary>
/// DEVIATION(DV741): the HUD's art follows the interface theme. tg draws every HUD screen object from the player's UI style's sheet (the server's
/// ui_style preference, GLOB.available_ui_styles). With one of tg's nine styles as the interface theme, the client draws any of those nine sheets
/// the server names from the theme's own sheet instead. Graphite Ember uses its contributed atlas for those same resources. Classic and SS14
/// Neutral keep the server's sheet. The tooltip theme, tg's lowercased ui_style, follows the chosen tg style when applicable.
/// </summary>
public static class HudArt
{
    internal const string GraphiteEmberSheet = "icons/hud/screen_graphite_ember.dmi";

    /// <summary>DV788: the detached hand plaque uses the sibling's silhouette and the original lettering at one sprite pixel per pixel.</summary>
    public static (Raster Picture, HudRect Bounds)? ShortPlaque(Raster source, Raster sibling)
    {
        if (source is not { Width: 32, Height: 32 } || sibling is not { Width: 32, Height: 32 })
            return null;
        HudRect original = OpaqueBounds(source), frame = OpaqueBounds(sibling);
        if (original.Height is < 10 or > 11 || frame.Height is < 11 or > 15)
            return null;

        // Operative's two labels have complete narrow frames. The other sheets' hand labels run to the bottom edge.
        bool narrow = original.Width == 24;
        int inset = narrow ? 2 : 4;
        int sourceLeft = (int)original.Left + inset, sourceRight = (int)original.Right - inset;
        int sourceTop = (int)original.Top + 3, sourceBottom = (int)original.Bottom - (narrow ? 3 : 0);
        var glyph = new List<(int X, int Y, uint Rgba)>();
        for (int y = sourceTop; y < sourceBottom; y++)
        {
            uint background = source.Get(sourceLeft, y);
            for (int x = sourceLeft + 1; x < sourceRight; x++)
            {
                uint pixel = source.Get(x, y);
                if (pixel != background)
                    glyph.Add((x, y, pixel));
            }
        }
        if (glyph.Count == 0)
            return null;
        int left = glyph.Min(p => p.X), top = glyph.Min(p => p.Y);
        int width = glyph.Max(p => p.X) - left + 1, height = glyph.Max(p => p.Y) - top + 1;
        if (width > frame.Width - 2 * inset || height > frame.Height - 4)
            return null;

        var picture = new Raster(sibling.Width, sibling.Height, (byte[])sibling.Pixels.Clone());
        int bodyTop = (int)frame.Top + (frame.Height == 11 ? 2 : 3);
        int bodyBottom = (int)frame.Bottom - (narrow || frame.Height == 11 ? 2 : 3);
        int bodyLeft = (int)frame.Left + inset, bodyRight = (int)frame.Right - inset;
        for (int y = bodyTop; y < bodyBottom; y++)
        {
            uint background = sibling.Get(bodyLeft, y);
            for (int x = bodyLeft + 1; x < bodyRight; x++)
                if ((sibling.Get(x, y) & 0xff) != 0)
                    picture.Set(x, y, background);
        }
        int offsetX = (int)frame.Left + (int)(frame.Width - width) / 2 - left;
        int offsetY = (int)frame.Top + (int)(frame.Height - height) / 2 - top;
        foreach ((int x, int y, uint rgba) in glyph)
            picture.Set(x + offsetX, y + offsetY, rgba);
        return (picture, frame);
    }

    public static HudRect OpaqueBounds(Raster image)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
            if ((image.Get(x, y) & 0xff) != 0)
            {
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        return right >= left ? new HudRect(left, top, right - left + 1, bottom - top + 1) : default;
    }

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
    /// The theme's sheet for one of tg's nine style resources, when the selected theme has its own art.
    /// </summary>
    public static string SheetFor(string resource, UiTheme theme)
    {
        if (!Styles.Any(s => s.Sheet == resource))
            return resource;
        return theme == UiTheme.GraphiteEmber ? GraphiteEmberSheet : Styles.FirstOrDefault(s => s.Theme == theme).Sheet ?? resource;
    }

    /// <summary>
    /// The tooltip theme to draw for the server's <paramref name="name"/> (tg's lowercased ui_style, "midnight"): the theme's style while the theme
    /// is a tg style, else the name itself. A name that is not a tg style's (a machine's own theme) is kept.
    /// </summary>
    public static string TooltipThemeFor(string name, UiTheme theme)
        => Styles.Any(s => s.Theme == theme) && Styles.Any(s => InterfaceColors.IdOf(s.Theme) == name) ? InterfaceColors.IdOf(theme) : name;
}
