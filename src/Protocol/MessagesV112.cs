namespace Anomaly.Protocol;

// Protocol version 112 (D430 question 2, docs/ai/specs/protocol.md section 116; the codec: Codec.V112.cs).
// - MinimapBlipsMessage (server to client, State, after the tick's Delta): tg's minimap blips (code/modules/minimap/_minimap.dm) of
//   the session's level that its mob's minimap displays show (their blip tags), drawn on the client's minimap; sent when they change.

/// <summary>
/// Version 112: one of tg's minimap blips: the tile of the atom it tracks, its sprite (an icon file and state of tg's
/// <c>icons/ui_icons/minimap</c>), whether it is a large blip (tg's <c>large</c>: a wider hover range) and its name (tg's hover text).
/// </summary>
public readonly record struct MinimapBlip(int X, int Y, string Icon, string State, bool Large, string Name);

/// <summary>Version 112: the blips of level <see cref="Z"/> the session's mob is shown, in tg's order (the newest of a tag last); empty clears them.</summary>
public sealed class MinimapBlipsMessage
{
    /// <summary>The level, 1 to <see cref="Limits.MaxMapLevels"/>.</summary>
    public int Z { get; set; }

    /// <summary>At most <see cref="Limits.MaxMinimapBlips"/>.</summary>
    public List<MinimapBlip> Blips { get; } = new();
}
