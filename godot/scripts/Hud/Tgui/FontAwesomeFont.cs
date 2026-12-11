using System;
using System.IO;
using Godot;
using Anomaly.Client.Render;
using Anomaly.Client.Shared.Tgui;

namespace Anomaly.Client.Hud.Tgui;

/// <summary>
/// M9 slice C (the owner's playtest, 2026-10-23): tgui's icon font, tg's Font Awesome Free (html/font-awesome), read as plain files from
/// <c>fonts/font-awesome/</c> in the converted-asset folder (tools/Anomaly.Tools.Icons copies them). Its solid face becomes a fallback of the
/// engine's default font, so an icon's character (<see cref="Glyph"/>, a private-use code point) draws in any label or button beside its text.
/// </summary>
public static class FontAwesomeFont
{
    private static Dictionary<string, string> _names;

    /// <summary>Font Awesome's regular face (tgui's outline "-o" icons), or null when it is not there; its glyphs share the solid face's code points.</summary>
    public static Font Regular { get; private set; }

    /// <summary>A tg icon font drawing ("tg-air-tank": fonts/tgfont/air-tank.svg) as a texture <paramref name="pixels"/> high, or null.</summary>
    public static Texture2D TgIcon(string name, int pixels)
    {
        string path = Path.Combine(IconPaths.Root, "fonts", "tgfont", name["tg-".Length..] + ".svg");
        if (!File.Exists(path))
            return null;
        var image = new Image();
        string svg = File.ReadAllText(path);
        if (image.LoadSvgFromString(svg, 1f) != Error.Ok || image.GetHeight() <= 0)
            return null;
        if (image.LoadSvgFromString(svg, pixels / (float)image.GetHeight()) != Error.Ok)
            return null;
        return ImageTexture.CreateFromImage(image);
    }
    private static bool _tried;

    /// <summary>The character of a Font Awesome icon name, or null (unknown, or the font is not there).</summary>
    public static string Glyph(string name)
    {
        Install();
        // tgui-core's Icon prepends "fa-" only to a name without it (tg's FA_ICON_* defines carry it: the species' perks, gaps SP1)
        if (name != null && name.StartsWith("fa-", StringComparison.Ordinal))
            name = name[3..];
        return _names != null && _names.TryGetValue(name, out string glyph) ? glyph : null;
    }

    /// <summary>Loads the face and its names once and adds the face to the default font's fallbacks.</summary>
    public static void Install()
    {
        if (_tried)
            return;
        _tried = true;
        string root = Path.Combine(IconPaths.Root, "fonts", "font-awesome");
        string css = Path.Combine(root, "all.min.css"), ttf = Path.Combine(root, "fa-solid-900.ttf");
        try
        {
            if (!File.Exists(css) || !File.Exists(ttf))
            {
                GD.PushWarning("[anomaly] tgui icons: no Font Awesome in " + root + " (run tools/Anomaly.Tools.Icons): symbols stand in");
                return;
            }
            var face = new FontFile { Data = File.ReadAllBytes(ttf), Antialiasing = TextServer.FontAntialiasing.Gray };
            Font main = ThemeDB.FallbackFont;
            Godot.Collections.Array<Font> fallbacks = main.Fallbacks;
            fallbacks.Add(face);
            main.Fallbacks = fallbacks;
            _names = FontAwesomeNames.Parse(File.ReadAllText(css));
            string regular = Path.Combine(root, "fa-regular-400.ttf");
            if (File.Exists(regular)) // the outline icons' face: its own font, the default font behind it for the text beside the icon
                Regular = new FontFile { Data = File.ReadAllBytes(regular), Antialiasing = TextServer.FontAntialiasing.Gray, Fallbacks = new Godot.Collections.Array<Font> { main } };
        }
        catch (Exception e)
        {
            GD.PushWarning("[anomaly] tgui icons: " + e.Message);
        }
    }
}
