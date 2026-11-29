namespace Anomaly.Protocol;

// Protocol version 101 (docs/ai/specs/protocol.md section 102; the codec: Codec.V101.cs).
// - UiActPart (client to server, State channel): a window action whose params are over MaxUiParamsBytes (a song pasted into an
//   instrument, a paper's text), sent as its params' JSON in parts of at most 4 KB, in order from offset 0, as the bug report's and the
//   photo's parts are (the server takes no client message over 8 fragments). The server puts the whole action through the same checks
//   and queue as an Action's UiAct.

/// <summary>
/// Version 101: one part of a long window action: tg's <c>act(action, params)</c> from the window <see cref="Window"/>, its params' UTF-8
/// JSON of <see cref="Total"/> bytes, this part's <see cref="Offset"/> in it and its <see cref="Bytes"/>. A part at offset 0 starts an action.
/// </summary>
public sealed record UiActPart(int Window, string Action, int Total, int Offset, byte[] Bytes);
