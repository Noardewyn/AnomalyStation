using System;
using System.Globalization;

namespace Anomaly.Client.Shared;

// tg's mouse pointer icons (client.mouse_pointer_icon, protocol version 111): BYOND draws the icon file as the mouse pointer. The
// first-person client has no pointer, so while the server names one its crosshair shows that icon in the middle of the screen, the
// icon's hotspot on the aim point. Engine-free: compiled into the tests too.

/// <summary>Which state of a mouse pointer icon shows, and where its hotspot is.</summary>
public static class PointerIcons
{
    /// <summary>
    /// BYOND's pointer states (DM reference, <c>client/var/mouse_pointer_icon</c>): <c>"all"</c> stands for every case; otherwise
    /// <c>"drag"</c> while dragging, <c>"over"</c> over a thing the mouse can click, and <c>""</c> the rest of the time, the plain state
    /// standing in for a case the file has no state for. Null when the file has none of them (the crosshair stays as it is).
    /// </summary>
    public static string StateFor(Func<string, bool> has, bool over, bool dragging)
    {
        ArgumentNullException.ThrowIfNull(has);
        if (has("all"))
            return "all";
        if (dragging && has("drag"))
            return "drag";
        if (over && has("over"))
            return "over";
        return has("") ? "" : null;
    }

    /// <summary>
    /// The hotspot of a state in its frame's pixels from the top left: the dmi's <c>"x,y,frame"</c> when it has one, else the frame's
    /// middle (the tg pointers without one are drawn round their aim, the weapon pointer's crosshair).
    /// </summary>
    public static (float X, float Y) Hotspot(string hotspot, int width, int height)
    {
        if (!string.IsNullOrEmpty(hotspot))
        {
            string[] parts = hotspot.Split(',');
            if (parts.Length >= 2
                && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
                return (Math.Clamp(x, 0, width), Math.Clamp(y, 0, height));
        }
        return (width / 2f, height / 2f);
    }

    /// <summary>
    /// Screen pixels per icon pixel: BYOND draws the pointer one to one on a screen of its day; here a whole multiple of the screen's
    /// height over 540 (2 on a 1080-pixel screen), so the icon keeps its pixels sharp and its size on any screen, times the options'
    /// crosshair size.
    /// </summary>
    public static float PixelScale(float screenHeight, float crosshairScale)
        => MathF.Max(1f, MathF.Round(screenHeight / 540f)) * crosshairScale;
}
