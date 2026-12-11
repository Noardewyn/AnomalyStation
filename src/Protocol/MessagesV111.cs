namespace Anomaly.Protocol;

// Protocol version 111 (docs/ai/specs/protocol.md section 115; the codec: Codec.V111.cs).
// - PointerIcon (server to client, State channel, after the tick's Delta, when it changes): tg's client.mouse_pointer_icon, the icon file
//   BYOND draws as the mouse pointer (a full-auto gun's weapon pointer, a spell's or an admin tool's target, the examine pointer, a press
//   or release icon of drag_drop.dm:128/:141). The first-person client has no pointer: while one is set its crosshair shows that icon.

/// <summary>Version 111: the own client's mouse pointer icon.</summary>
/// <param name="Icon">The icon file's resource path (a tg <c>.dmi</c> or a runtime image), empty when the client has none.</param>
public sealed record PointerIconMessage(string Icon)
{
    /// <summary>No pointer icon: what a client starts from.</summary>
    public static readonly PointerIconMessage None = new(string.Empty);
}
