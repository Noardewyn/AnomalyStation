namespace Anomaly.Protocol;

// Protocol version 107 (docs/ai/specs/protocol.md section 111; the codec: Codec.V107.cs).
// - InternetSound (server to client, State channel): the track of tg's Play Internet Sound. tg gives every client's chat panel the media
//   site's URL to stream; the server fetches the track itself (yt-dlp, converted to Ogg Vorbis) and sends the file, so no client ever
//   contacts the media site. A second message stops it (tg's tgui_panel stop_music).
// - FilePrompt (server to client, State channel): tg's input() as file. The client opens its file dialog and answers with FilePart messages.
// - FilePart (client to server, State channel): a part of the picked file, sent in order from offset 0 as a photo's parts are, or the refusal
//   to pick one (a total of 0).

/// <summary>What an <see cref="InternetSoundMessage"/> asks of the client.</summary>
public enum InternetSoundKind : byte
{
    /// <summary>Play the track (any track still playing stops).</summary>
    Play = 0,

    /// <summary>Stop the track that plays.</summary>
    Stop = 1,
}

/// <summary>
/// Version 107: an Ogg Vorbis <see cref="Track"/> of up to <see cref="Limits.MaxInternetSoundBytes"/> bytes to play at <see cref="Volume"/> (0 to 100) for
/// the sound <see cref="Id"/> (the server's number of it, 1 or more), or, with <see cref="InternetSoundKind.Stop"/>, no track, no id and no volume: the order to stop.
/// </summary>
public sealed record InternetSoundMessage(InternetSoundKind Kind, uint Id, byte Volume, byte[] Track);

/// <summary>
/// Version 107: the server asks the client to pick a file for the prompt <see cref="Id"/> (tg's <c>input(user, <see cref="Title"/>) as file|null</c>):
/// <see cref="Filter"/> names the extensions the dialog offers (<c>.ogg</c>, <c>.txt,.lua</c>; empty: any) and a file over <see cref="MaxBytes"/> is
/// not taken.
/// </summary>
public sealed record FilePromptMessage(uint Id, string Title, string Filter, int MaxBytes);

/// <summary>
/// Version 107: one part of the file picked for the prompt <see cref="Id"/>: the file's <see cref="Total"/> length, this part's
/// <see cref="Offset"/> in it and its <see cref="Bytes"/>. The part at offset 0 carries the file's <see cref="Name"/> (the base name, as the client's
/// dialog gives it); the others carry none. A <see cref="Total"/> of 0 is the answer of a client that picked nothing.
/// </summary>
public sealed record FilePart(uint Id, string Name, int Total, int Offset, byte[] Bytes);
