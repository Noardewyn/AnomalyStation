using System;
using System.Collections.Generic;
using System.Linq;

namespace Anomaly.Client.Shared;

/// <summary>Where a window goes: its client area's top-left corner and whether it is maximised instead (it does not fit the room).</summary>
public readonly record struct WindowFrame(bool Maximized, int X, int Y);

/// <summary>
/// The window's place on a screen, from the screen's usable rectangle (what is left of it beside the taskbar, DisplayServer.ScreenGetUsableRect). The
/// window is centred in the room, its title bar (<paramref name="titleBar"/>, the height of the decorations above the client area) included; a window
/// that does not fit is maximised, and the engine fills the room with it.
/// </summary>
public static class WindowPlacement
{
    /// <summary>Whether the engine's arguments, before the <c>--</c> that starts the game's own, place the window with <c>--position</c>.</summary>
    public static bool PositionGiven(IEnumerable<string> commandLine)
        => commandLine.TakeWhile(a => a != "--").Any(a => a == "--position" || a.StartsWith("--position=", StringComparison.Ordinal));

    public static WindowFrame Place(int roomX, int roomY, int roomWidth, int roomHeight, int width, int height, int titleBar)
    {
        // the height is strict: ProjectWindow counts no title bar, so a window exactly as tall as the room would start above the usable area
        bool fits = width <= roomWidth && titleBar + height < roomHeight;
        if (!fits)
            return new WindowFrame(true, roomX, roomY);
        int frameTop = roomY + (roomHeight - (titleBar + height)) / 2;
        return new WindowFrame(false, roomX + (roomWidth - width) / 2, frameTop + titleBar);
    }
}
