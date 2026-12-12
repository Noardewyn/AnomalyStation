namespace Anomaly.Protocol;

// Protocol version 113 (D430 question 2, docs/ai/specs/protocol.md section 117; the codec: Codec.V113.cs).
// - MinimapDisplayMessage (server to client, State, after the tick's Delta): tg's minimap display (code/modules/minimap/hud) the session's
//   mob has open, drawn as a window: its level, the floor indicator, the toolbar's active tool, the blips, labels and drawing; sent when it
//   changes, and once closed.
// - MinimapInputMessage (client to server, State): what the window's mouse did, which the server runs as BYOND's mouse procs on tg's
//   screen objects.

/// <summary>Version 113: an element tg's display shows: its pixel offset on the display's picture, its atom's tile (0, 0 for none), sprite, size, name and layer.</summary>
public readonly record struct MinimapDisplayBlip(int PixelW, int PixelZ, int X, int Y, string Icon, string State, bool Large, string Name, int Layer);

/// <summary>Version 113: a label on tg's display: its pixel offset and text.</summary>
public readonly record struct MinimapDisplayLabel(int PixelW, int PixelZ, string Text);

/// <summary>
/// Version 113: the session's mob's open minimap display, or its close (<see cref="Open"/> false, nothing else). The picture is the level's
/// minimap (the client has it from the Minimap message) at <see cref="Limits.MinimapDisplayScale"/> pixels a tile; the pixels count from 1, 1
/// at its lower left, as tg's.
/// </summary>
public sealed class MinimapDisplayMessage
{
    public bool Open { get; set; }

    /// <summary>The level shown, 1 to <see cref="Limits.MaxMapLevels"/>.</summary>
    public int Z { get; set; }

    /// <summary>The floor tg's indicator shows (0 for none).</summary>
    public int Floor { get; set; }

    /// <summary>Whether the display has tg's drawing toolbar.</summary>
    public bool CanDraw { get; set; }

    /// <summary>The active tool: tg's button slot + 1 (red, yellow, purple, blue, erase, clear, label), 0 for none.</summary>
    public int ActiveTool { get; set; }

    /// <summary>The picture's width and height in display pixels (each at most <see cref="Limits.MaxMinimapDisplaySide"/>).</summary>
    public int Width { get; set; }

    public int Height { get; set; }

    /// <summary>At most <see cref="Limits.MaxMinimapBlips"/>, in drawing order.</summary>
    public List<MinimapDisplayBlip> Blips { get; } = new();

    /// <summary>At most <see cref="Limits.MaxMinimapBlips"/>.</summary>
    public List<MinimapDisplayLabel> Labels { get; } = new();

    /// <summary>The drawing's colours (<c>0xRRGGBBAA</c>), at most <see cref="Limits.MaxMinimapDrawingColours"/>.</summary>
    public List<uint> Colours { get; } = new();

    /// <summary>The drawing's pixels as runs over Width by Height (the bottom row first, x fastest), each 1 + a colour index or 0 for none; empty for no drawing.</summary>
    public List<TurfRun> DrawingRuns { get; } = new();

    public int PixelCount => Width * Height;
}

/// <summary>Version 113: what the minimap window's mouse did (Anomaly.Core.Tg.MinimapInputKind's numbers).</summary>
public enum MinimapInputKind : byte
{
    Press = 1,
    Drag = 2,
    Release = 3,
    Click = 4,
    Exit = 5,
    Tool = 6,
    Floor = 7,
    Close = 8,
}

/// <summary>
/// Version 113: the minimap window's mouse: <see cref="X"/>, <see cref="Y"/> the display pixel (for <see cref="MinimapInputKind.Tool"/> X is
/// the button's slot, for <see cref="MinimapInputKind.Floor"/> 1 up or -1 down), <see cref="Right"/> a right click.
/// </summary>
public readonly record struct MinimapInputMessage(MinimapInputKind Kind, int X, int Y, bool Right);
