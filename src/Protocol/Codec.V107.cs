namespace Anomaly.Protocol;

// Version 107 (MessagesV107.cs, docs/ai/specs/protocol.md section 111):
//
//   InternetSound (server to client, State): [u8 id = 39] [u8 kind 0 play, 1 stop] [varuint sound id: >= 1 for a play, 0 for a stop] [u8 volume 0..100, 0 for a stop]
//     play: [varuint length 1..MaxInternetSoundBytes] [bytes: an Ogg Vorbis file, "OggS" first]   stop: nothing more
//   FilePrompt (server to client, State): [u8 id = 40] [varuint prompt id >= 1] [str(1..128) title] [str(0..64) filter] [varuint max bytes 1..MaxPickedFileBytes]
//   FilePart (client to server, State): [u8 id = 41] [varuint prompt id >= 1] [varuint total 0..MaxPickedFileBytes] [varuint offset < total, 0 when total is 0]
//     [str(0..128) name: present, 1..128 characters, only at offset 0 of a file] [varuint length 1..4096, offset + length <= total; 0 when total is 0] [bytes]
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    private static readonly byte[] OggCapturePattern = { (byte)'O', (byte)'g', (byte)'g', (byte)'S' };

    /// <summary>Encodes an <see cref="InternetSoundMessage"/> for the State channel.</summary>
    public static byte[] Encode(InternetSoundMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!Enum.IsDefined(message.Kind))
            throw Bad("an InternetSound kind that is neither play nor stop");
        bool play = message.Kind == InternetSoundKind.Play;
        if (play ? message.Id == 0 : message.Id != 0 || message.Volume != 0)
            throw Bad(play ? "an InternetSound play with no id" : "an InternetSound stop with an id or a volume");
        if (message.Volume > 100)
            throw Bad("an InternetSound volume over 100");
        if (play ? message.Track == null || message.Track.Length < OggCapturePattern.Length || message.Track.Length > Limits.MaxInternetSoundBytes
                  || !message.Track.AsSpan(0, OggCapturePattern.Length).SequenceEqual(OggCapturePattern) : message.Track is { Length: > 0 })
            throw Bad(play ? "an InternetSound track that is not an Ogg file of 4 to " + Limits.MaxInternetSoundBytes + " bytes" : "an InternetSound stop with a track");
        return EncodeToArray(16 + (play ? message.Track.Length : 0), (Span<byte> buffer) =>
        {
            var w = new WireWriter(buffer);
            w.WriteMessageId(MessageId.InternetSound);
            w.WriteByte((byte)message.Kind);
            w.WriteVarUInt(message.Id);
            w.WriteByte(message.Volume);
            if (play)
            {
                w.WriteVarUInt((ulong)message.Track.Length);
                w.WriteBytes(message.Track);
            }
            return Finish(ref w, Limits.MaxInternetSoundMessageBytes);
        });
    }

    /// <summary>Decodes an <see cref="InternetSoundMessage"/>.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out InternetSoundMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.InternetSound, Limits.MaxInternetSoundMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            byte kind = r.ReadByte();
            if (kind > (byte)InternetSoundKind.Stop)
                throw Bad("an InternetSound kind that is neither play nor stop");
            ulong id = r.ReadVarUInt();
            byte volume = r.ReadByte();
            if (id > uint.MaxValue || (kind == (byte)InternetSoundKind.Play ? id == 0 : id != 0 || volume != 0) || volume > 100)
                throw Bad("an InternetSound with an id or a volume out of range");
            byte[] track = null;
            if (kind == (byte)InternetSoundKind.Play)
            {
                ulong length = r.ReadVarUInt();
                if (length < (ulong)OggCapturePattern.Length || length > Limits.MaxInternetSoundBytes)
                    throw Bad("an InternetSound track of " + length + " bytes");
                track = r.ReadBytes((int)length).ToArray();
                if (!track.AsSpan(0, OggCapturePattern.Length).SequenceEqual(OggCapturePattern))
                    throw Bad("an InternetSound track that is not an Ogg file");
            }
            r.ExpectEnd();
            value = new InternetSoundMessage((InternetSoundKind)kind, (uint)id, volume, track);
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }

    /// <summary>Encodes a <see cref="FilePromptMessage"/> for the State channel.</summary>
    public static byte[] Encode(FilePromptMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        CheckFilePrompt(message.Id, message.Title, message.Filter, message.MaxBytes);
        Span<byte> buffer = stackalloc byte[Limits.MaxFilePromptBytes];
        var w = new WireWriter(buffer);
        w.WriteMessageId(MessageId.FilePrompt);
        w.WriteVarUInt(message.Id);
        w.WriteString(message.Title, Limits.MaxFilePromptTextBytes);
        w.WriteString(message.Filter ?? "", Limits.MaxFilePromptFilterBytes);
        w.WriteVarUInt((ulong)message.MaxBytes);
        return buffer.Slice(0, Finish(ref w, Limits.MaxFilePromptBytes)).ToArray();
    }

    /// <summary>Decodes a <see cref="FilePromptMessage"/>.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out FilePromptMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.FilePrompt, Limits.MaxFilePromptBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            ulong id = r.ReadVarUInt();
            if (id == 0 || id > uint.MaxValue)
                throw Bad("a FilePrompt id outside 1..2^32-1");
            string title = r.ReadString(Limits.MaxFilePromptTextBytes);
            string filter = r.ReadString(Limits.MaxFilePromptFilterBytes);
            ulong max = r.ReadVarUInt();
            if (max > int.MaxValue)
                throw Bad("a FilePrompt size over the cap");
            CheckFilePrompt((uint)id, title, filter, (int)max);
            r.ExpectEnd();
            value = new FilePromptMessage((uint)id, title, filter, (int)max);
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }

    // The title is text, the filter a comma list of dot extensions (letters and digits), the cap within the picked file's.
    private static void CheckFilePrompt(uint id, string title, string filter, int maxBytes)
    {
        if (id == 0)
            throw Bad("a FilePrompt id of 0");
        if (string.IsNullOrEmpty(title))
            throw Bad("a FilePrompt without a title");
        if (maxBytes < 1 || maxBytes > Limits.MaxPickedFileBytes)
            throw Bad("a FilePrompt size outside 1.." + Limits.MaxPickedFileBytes + " bytes");
        if (!ValidFileFilter(filter))
            throw Bad("a FilePrompt filter that is not a comma list of .extensions");
    }

    /// <summary>Whether a file prompt's filter is empty (any file) or a comma list of <c>.extension</c>s of letters and digits.</summary>
    public static bool ValidFileFilter(string filter)
    {
        if (string.IsNullOrEmpty(filter))
            return true;
        foreach (string extension in filter.Split(','))
        {
            if (extension.Length < 2 || extension.Length > 9 || extension[0] != '.')
                return false;
            for (int i = 1; i < extension.Length; i++)
            {
                if (!char.IsAsciiLetterOrDigit(extension[i]))
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// The <see cref="FilePart"/> messages of the file a client picked for the prompt <paramref name="id"/>, in the order they are sent: the file's
    /// name goes with the first. An empty or null file is the refusal to pick one, which one part with a total of 0 carries.
    /// </summary>
    public static List<byte[]> EncodeFileParts(uint id, string name, byte[] bytes)
    {
        var parts = new List<byte[]>();
        if (bytes == null || bytes.Length == 0)
        {
            parts.Add(Encode(new FilePart(id, null, 0, 0, Array.Empty<byte>())));
            return parts;
        }
        if (bytes.Length > Limits.MaxPickedFileBytes)
            throw new ProtocolException(ProtocolError.TooLong, "a file of " + bytes.Length + " bytes, not 0 to " + Limits.MaxPickedFileBytes);
        for (int offset = 0; offset < bytes.Length; offset += Limits.MaxFilePartBytes)
            parts.Add(Encode(new FilePart(id, offset == 0 ? name : null, bytes.Length, offset, bytes.AsSpan(offset, Math.Min(Limits.MaxFilePartBytes, bytes.Length - offset)).ToArray())));
        return parts;
    }

    private static bool ValidFilePart(string name, long total, long offset, long length)
    {
        if (total == 0)
            return offset == 0 && length == 0 && name == null;
        if (total < 1 || total > Limits.MaxPickedFileBytes || offset < 0 || offset >= total || length < 1 || length > Limits.MaxFilePartBytes || offset + length > total)
            return false;
        return offset == 0 ? !string.IsNullOrEmpty(name) : name == null;
    }

    /// <summary>Encodes a <see cref="FilePart"/> for the State channel.</summary>
    public static byte[] Encode(FilePart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        if (part.Id == 0 || part.Bytes == null || !ValidFilePart(part.Name, part.Total, part.Offset, part.Bytes.Length))
            throw Bad("a file part out of range");
        Span<byte> buffer = stackalloc byte[Limits.MaxFilePartMessageBytes];
        var w = new WireWriter(buffer);
        w.WriteMessageId(MessageId.FilePart);
        w.WriteVarUInt(part.Id);
        w.WriteVarUInt((ulong)part.Total);
        w.WriteVarUInt((ulong)part.Offset);
        w.WriteString(part.Name, Limits.MaxFilePromptTextBytes);
        w.WriteVarUInt((ulong)part.Bytes.Length);
        w.WriteBytes(part.Bytes);
        return buffer.Slice(0, Finish(ref w, Limits.MaxFilePartMessageBytes)).ToArray();
    }

    /// <summary>Decodes a <see cref="FilePart"/>: a total within the picked file's cap, the part inside it, at most 4096 bytes, the name at the first part only.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out FilePart value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.FilePart, Limits.MaxFilePartMessageBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            ulong id = r.ReadVarUInt();
            if (id == 0 || id > uint.MaxValue)
                throw Bad("a FilePart id outside 1..2^32-1");
            ulong total = r.ReadVarUInt(), offset = r.ReadVarUInt();
            string name = r.ReadString(Limits.MaxFilePromptTextBytes);
            ulong length = r.ReadVarUInt();
            if (total > int.MaxValue || offset > int.MaxValue || length > int.MaxValue || !ValidFilePart(name, (long)total, (long)offset, (long)length))
                throw Bad("a file part out of range");
            byte[] bytes = r.ReadBytes((int)length).ToArray();
            r.ExpectEnd();
            value = new FilePart((uint)id, name, (int)total, (int)offset, bytes);
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }
}
