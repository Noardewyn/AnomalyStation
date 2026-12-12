using Anomaly.Protocol;

namespace Anomaly.Client.Shared;

/// <summary>
/// Protocol version 113 (D430 question 2): the engine-free part of the minimap window, tg's minimap display (code/modules/minimap/hud) drawn
/// from the server's <see cref="MinimapDisplayMessage"/>: the toolbar's buttons, the display's pixels (1, 1 the lower left, tg's) under a
/// point of the window, the hover text (tg's <c>get_hover_text</c>) and the drawing's picture.
/// </summary>
public static class MinimapWindowLayout
{
    /// <summary>A toolbar button of tg's (minimap_toolbar.dm): its slot (<c>button_slot</c>), its sprite in <see cref="ButtonsIcon"/>, its tint (tg's <c>color</c>, 0xRRGGBBAA) and tooltip (tg's <c>desc</c>).</summary>
    public readonly record struct Tool(int Slot, string State, uint Tint, string Tip);

    /// <summary>tg's toolbar button sprites.</summary>
    public const string ButtonsIcon = "icons/ui_icons/minimap/minimap_buttons.dmi";

    /// <summary>tg's floor indicator and its up and down buttons (minimal_z_level.dm).</summary>
    public const string FloorIcon = "icons/hud/screen_ai.dmi";

    /// <summary>tg's label sprite (map_blips.dmi's "label").</summary>
    public const string LabelIcon = "icons/ui_icons/minimap/map_blips.dmi";

    private const string DrawTip = "Left-drag on the map to draw.";

    /// <summary>tg's buttons by slot, top to bottom.</summary>
    public static readonly Tool[] Tools =
    {
        new(0, "draw", 0xFF0000FF, DrawTip),
        new(1, "draw", 0xFFFF00FF, DrawTip),
        new(2, "draw", 0xA020F0FF, DrawTip),
        new(3, "draw", 0x0000FFFF, DrawTip),
        new(4, "erase", 0xFFFFFFFF, "Left-drag on the map to erase."),
        new(5, "clear", 0xFFFFFFFF, "Clear all drawings."),
        new(6, "label", 0xFFFFFFFF, "Toggle label mode. Click the map to place a label. Right-click a nearby label on the map to remove it. Right-click this button to clear all labels."),
    };

    /// <summary>The label button's slot: its right click clears the labels.</summary>
    public const int LabelSlot = 6;

    /// <summary>The display's pixel under a point <paramref name="localX"/>, <paramref name="localY"/> of the picture drawn at <paramref name="scale"/> screen pixels a display pixel, top left 0, 0.</summary>
    public static (int X, int Y) PixelAt(float localX, float localY, float scale, int height)
        => ((int)MathF.Floor(localX / scale) + 1, height - (int)MathF.Floor(localY / scale));

    /// <summary>
    /// The top left, in the picture's own pixels from its top left, of an element tg places at the pixel offset <paramref name="pixelW"/>,
    /// <paramref name="pixelZ"/> (its lower left over the display's lower left) and <paramref name="spriteHeight"/> pixels tall.
    /// </summary>
    public static (int X, int Y) TopLeftOf(int pixelW, int pixelZ, int spriteHeight, int height) => (pixelW, height - pixelZ - spriteHeight);

    /// <summary>The largest scale (whole screen pixels a display pixel when it fits at 1 or more) at which the picture fits <paramref name="width"/> by <paramref name="height"/>.</summary>
    public static float Fit(MinimapDisplayMessage display, float width, float height)
    {
        if (display == null || display.Width < 1 || display.Height < 1 || width <= 0 || height <= 0)
            return 1f;
        float fit = MathF.Min(width / display.Width, height / display.Height);
        return fit >= 1f ? MathF.Floor(fit) : fit;
    }

    /// <summary>
    /// tg's hover text at the display's pixel (minimap_display.dm get_hover_text): the nearest named blip within a tile (two for a large one) of
    /// the tile under it, else the name of the area there (<paramref name="level"/>'s minimap; empty off it).
    /// </summary>
    public static string HoverText(MinimapDisplayMessage display, MinimapLayout level, int pixelX, int pixelY)
    {
        if (display == null || level == null)
            return string.Empty;
        int x = Math.Clamp(level.Map.MinX + (int)MathF.Floor((pixelX - 1) / (float)Limits.MinimapDisplayScale), 1, Limits.MaxMapSize);
        int y = Math.Clamp(level.Map.MinY + (int)MathF.Floor((pixelY - 1) / (float)Limits.MinimapDisplayScale), 1, Limits.MaxMapSize);
        string closest = null;
        int best = int.MaxValue;
        foreach (MinimapDisplayBlip blip in display.Blips)
        {
            if (blip.X == 0 || string.IsNullOrEmpty(blip.Name))
                continue;
            int range = blip.Large ? 2 : 1, dx = Math.Abs(blip.X - x), dy = Math.Abs(blip.Y - y);
            if (dx > range || dy > range)
                continue;
            if (dx + dy < best)
                (best, closest) = (dx + dy, blip.Name);
        }
        return closest ?? level.AreaNameAt(x, y) ?? string.Empty;
    }

    /// <summary>The drawing as RGBA8 bytes, the top row first, for an image; null without one.</summary>
    public static byte[] DrawingRgba(MinimapDisplayMessage display)
    {
        if (display == null || display.DrawingRuns.Count == 0)
            return null;
        int width = display.Width, height = display.Height;
        var rgba = new byte[width * height * 4];
        int cell = 0;
        foreach (TurfRun run in display.DrawingRuns)
        {
            uint colour = run.TypeIndex == 0 ? 0u : display.Colours[run.TypeIndex - 1];
            for (int i = 0; i < run.Count; i++, cell++)
            {
                if (colour == 0)
                    continue;
                int x = cell % width, row = height - 1 - cell / width; // the runs start at the bottom row
                int at = (row * width + x) * 4;
                rgba[at] = (byte)(colour >> 24);
                rgba[at + 1] = (byte)(colour >> 16);
                rgba[at + 2] = (byte)(colour >> 8);
                rgba[at + 3] = (byte)colour;
            }
        }
        return rgba;
    }

    /// <summary>
    /// The window's left button over the map as BYOND's mouse on tg's display: the press, a drag at each new pixel and the release, and a
    /// click when the pointer did not move between them. tg draws a line from each drag's pixel to the next (minimap_toolbar.dm:76), and the
    /// first drag only marks where the line starts, so the press's pixel is sent as a drag too, and a release on a pixel the last drag did
    /// not reach is one: the line runs from the press to the release however few motions the engine reports in between (BYOND reports
    /// one at every pixel the pointer crosses).
    /// </summary>
    public sealed class Pointer
    {
        private bool _pressed, _dragged;
        private (int X, int Y) _last;

        /// <summary>True between the press and the release.</summary>
        public bool Pressed => _pressed;

        public IEnumerable<MinimapInputMessage> Press(int x, int y)
        {
            (_pressed, _dragged, _last) = (true, false, (x, y));
            yield return new MinimapInputMessage(MinimapInputKind.Press, x, y, false);
            yield return new MinimapInputMessage(MinimapInputKind.Drag, x, y, false);
        }

        public IEnumerable<MinimapInputMessage> Move(int x, int y)
        {
            if (!_pressed || (x, y) == _last)
                yield break;
            (_dragged, _last) = (true, (x, y));
            yield return new MinimapInputMessage(MinimapInputKind.Drag, x, y, false);
        }

        public IEnumerable<MinimapInputMessage> Release(int x, int y)
        {
            if (!_pressed)
                yield break;
            foreach (MinimapInputMessage drag in Move(x, y))
                yield return drag;
            _pressed = false;
            yield return new MinimapInputMessage(MinimapInputKind.Release, x, y, false);
            if (!_dragged)
                yield return new MinimapInputMessage(MinimapInputKind.Click, x, y, false); // a press and a release with no move between
        }

        /// <summary>The pointer left the map: tg's MouseExited, which ends a stroke.</summary>
        public IEnumerable<MinimapInputMessage> Exit()
        {
            _pressed = false;
            yield return new MinimapInputMessage(MinimapInputKind.Exit, 0, 0, false);
        }
    }

    /// <summary>The floor indicator's text (tg's "Floor" and the number on two lines), empty for none.</summary>
    public static string FloorText(MinimapDisplayMessage display) => display == null || display.Floor < 1 ? string.Empty : "Floor\n" + display.Floor;
}
