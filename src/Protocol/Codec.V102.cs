namespace Anomaly.Protocol;

// Version 102 (MessagesV102.cs, docs/ai/specs/protocol.md section 105; chat.md section 7.3):
//
//   PlayerInfo (server to client, State): [u8 id = 38] [str(1..128) job, or none] [str(1..128) character, or none]
//     [varuint count 0..MaxPlayerInfoCharacters] count x [str(1..128) a saved character's name]
//   tg's chat panel "player/set": the job and the character the text highlights filter on, and the saved characters' names. A present
//   string is never empty, and a saved name is never missing.
//
// Every rule of the earlier codecs holds: TryDecode never throws, and a message that decodes encodes back to the same bytes.

public static partial class Codec
{
    /// <summary>Encodes a <see cref="PlayerInfoMessage"/> for the State channel (at most <see cref="Limits.MaxPlayerInfoBytes"/>).</summary>
    public static byte[] Encode(PlayerInfoMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        IReadOnlyList<string> names = message.Characters ?? Array.Empty<string>();
        var bytes = new byte[Limits.MaxPlayerInfoBytes];
        var w = new WireWriter(bytes);
        w.WriteMessageId(MessageId.PlayerInfo);
        WritePlayerInfoName(ref w, message.Job, true, "a player info's job");
        WritePlayerInfoName(ref w, message.Character, true, "a player info's character");
        w.WriteCount(names.Count, Limits.MaxPlayerInfoCharacters);
        foreach (string name in names)
            WritePlayerInfoName(ref w, name, false, "a player info's saved character");
        return bytes.AsSpan(0, Finish(ref w, Limits.MaxPlayerInfoBytes)).ToArray();
    }

    /// <summary>Decodes a <see cref="PlayerInfoMessage"/>: names within their cap, none empty, the saved ones present and at most <see cref="Limits.MaxPlayerInfoCharacters"/>.</summary>
    public static bool TryDecode(ReadOnlySpan<byte> message, out PlayerInfoMessage value, out ProtocolError error)
    {
        value = null;
        if (!Begin(message, MessageId.PlayerInfo, Limits.MaxPlayerInfoBytes, out error))
            return false;
        try
        {
            var r = new WireReader(message);
            r.ReadMessageId();
            string job = ReadPlayerInfoName(ref r, true, "a player info's job");
            string character = ReadPlayerInfoName(ref r, true, "a player info's character");
            int count = r.ReadCount(Limits.MaxPlayerInfoCharacters, 2);
            var names = new string[count];
            for (int i = 0; i < count; i++)
                names[i] = ReadPlayerInfoName(ref r, false, "a player info's saved character");
            r.ExpectEnd();
            value = new PlayerInfoMessage { Job = job, Character = character, Characters = names };
            return true;
        }
        catch (ProtocolException e)
        {
            value = null;
            error = e.Error;
            return false;
        }
    }

    private static void WritePlayerInfoName(ref WireWriter w, string name, bool optional, string what)
    {
        if (name == null ? !optional : name.Length == 0)
            throw Bad(what + " that is " + (name == null ? "missing" : "empty"));
        w.WriteString(name, Limits.MaxPlayerInfoNameBytes);
    }

    private static string ReadPlayerInfoName(ref WireReader r, bool optional, string what)
    {
        string name = r.ReadString(Limits.MaxPlayerInfoNameBytes);
        if (name == null ? !optional : name.Length == 0)
            throw Bad(what + " that is " + (name == null ? "missing" : "empty"));
        return name;
    }
}
