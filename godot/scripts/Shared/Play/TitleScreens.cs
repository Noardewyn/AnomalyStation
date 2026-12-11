using System;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

// tg's title screen (SStitle, controllers/subsystem/title.dm): the round's picture, a server's config title (a runtime image) or tg's default
// title. The lobby draws it as its background and the splash screens (screen_objects.dm:1050: the fade at the round's start and at a server
// hop) show it over the whole screen. The port's own lobby picture stands in for tg's default title wherever that shows. Engine-free:
// compiled into the tests too.

/// <summary>Which picture a title screen is drawn with, and how it fills the screen.</summary>
public static class TitleScreens
{
    /// <summary>tg's default title (title.dm:33), the title when the server's config has none.</summary>
    public const string DefaultTitle = "icons/runtime/default_title.dmi";

    /// <summary>The splash screen's own icon before a title is set on it (screen_objects.dm:1051).</summary>
    public const string BlankTitle = "icons/blanks/blank_title.png";

    /// <summary>Whether the port's own lobby picture is drawn for a title of this icon: tg's default title, or none named yet.</summary>
    public static bool UsesOwnPicture(string titleIcon) => string.IsNullOrEmpty(titleIcon) || titleIcon == DefaultTitle;

    /// <summary>Whether a splash plane picture of this icon is a title screen (a splash), not a cinematic.</summary>
    public static bool IsTitle(string icon) => icon == DefaultTitle || icon == BlankTitle || (icon != null && Codec.IsRuntimeResourcePath(icon));

    /// <summary>A picture of <paramref name="width"/> x <paramref name="height"/> covering a screen, its aspect kept and its middle on the screen's.</summary>
    public static HudRect Cover(float screenWidth, float screenHeight, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return new HudRect(0, 0, screenWidth, screenHeight);
        float scale = MathF.Max(screenWidth / width, screenHeight / height);
        return new HudRect((screenWidth - width * scale) / 2f, (screenHeight - height * scale) / 2f, width * scale, height * scale);
    }
}
