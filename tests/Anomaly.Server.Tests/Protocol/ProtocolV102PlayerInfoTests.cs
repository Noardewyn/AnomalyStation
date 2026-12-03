using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>Protocol version 102 (chat.md 7.3): tg's chat panel "player/set", the job, the character and the saved characters.</summary>
public class ProtocolV102PlayerInfoTests
{
    [Fact]
    public void APlayerInfoRoundTripsWithItsNamesAndWithoutThem()
    {
        var info = new PlayerInfoMessage { Job = "Captain", Character = "Alice Smith", Characters = new[] { "Alice Smith", "Bob, Testdev Pack", "Звёздный" } };
        byte[] bytes = Codec.Encode(info);
        Assert.Equal((byte)MessageId.PlayerInfo, bytes[0]);
        Assert.True(Codec.TryDecode(bytes, out PlayerInfoMessage decoded, out ProtocolError error), error.ToString());
        Assert.Equal("Captain", decoded.Job);
        Assert.Equal("Alice Smith", decoded.Character);
        Assert.Equal(new[] { "Alice Smith", "Bob, Testdev Pack", "Звёздный" }, decoded.Characters);
        Assert.Equal(info, decoded);
        Assert.Equal(bytes, Codec.Encode(decoded));

        // a new player in the lobby: no job and no character yet
        Assert.True(Codec.TryDecode(Codec.Encode(new PlayerInfoMessage()), out PlayerInfoMessage empty, out _));
        Assert.Null(empty.Job);
        Assert.Null(empty.Character);
        Assert.Empty(empty.Characters);
    }

    [Fact]
    public void ANameOverItsCapAnEmptyNameOrTooManyCharactersIsRefused()
    {
        string longest = new('é', Limits.MaxPlayerInfoNameBytes / 2); // two UTF-8 bytes each: exactly the cap
        Assert.True(Codec.TryDecode(Codec.Encode(new PlayerInfoMessage { Job = longest }), out PlayerInfoMessage atCap, out _));
        Assert.Equal(longest, atCap.Job);
        Assert.Throws<ProtocolException>(() => Codec.Encode(new PlayerInfoMessage { Job = longest + "e" }));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new PlayerInfoMessage { Character = "" }));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new PlayerInfoMessage { Characters = new[] { "A", null } }));
        Assert.Throws<ProtocolException>(() => Codec.Encode(new PlayerInfoMessage { Characters = Enumerable.Repeat("Name", Limits.MaxPlayerInfoCharacters + 1).ToArray() }));
        byte[] full = Codec.Encode(new PlayerInfoMessage
        {
            Job = longest, Character = longest, Characters = Enumerable.Range(0, Limits.MaxPlayerInfoCharacters).Select(i => longest).ToArray(),
        });
        Assert.True(full.Length <= Limits.MaxPlayerInfoBytes);

        // a forged message: a count over the cap, an empty saved name, a cut or trailing byte
        byte[] bytes = Codec.Encode(new PlayerInfoMessage { Job = "Clown", Characters = new[] { "Honk" } });
        Assert.False(Codec.TryDecode(bytes.AsSpan(0, bytes.Length - 1), out PlayerInfoMessage _, out _));
        byte[] trailing = [.. bytes, 0];
        Assert.False(Codec.TryDecode(trailing, out PlayerInfoMessage _, out _));
        byte[] tooMany = [(byte)MessageId.PlayerInfo, 0, 0, Limits.MaxPlayerInfoCharacters + 1, .. Enumerable.Repeat(new byte[] { 2, (byte)'x' }, Limits.MaxPlayerInfoCharacters + 1).SelectMany(b => b)];
        Assert.False(Codec.TryDecode(tooMany, out PlayerInfoMessage _, out ProtocolError countError));
        Assert.Equal(ProtocolError.CountTooLarge, countError);
        byte[] emptyName = [(byte)MessageId.PlayerInfo, 0, 0, 1, 1];
        Assert.False(Codec.TryDecode(emptyName, out PlayerInfoMessage _, out _));
        byte[] missingName = [(byte)MessageId.PlayerInfo, 0, 0, 1, 0];
        Assert.False(Codec.TryDecode(missingName, out PlayerInfoMessage _, out _));
    }

    [Fact]
    public void TheServerCutsItsNamesToTheCapsAndDropsEmptySlotsAndRepeats()
    {
        string tooLong = new('n', Limits.MaxPlayerInfoNameBytes + 20);
        var saved = new List<string> { "Alice", null, "", "Alice", tooLong };
        saved.AddRange(Enumerable.Range(0, 30).Select(i => "Slot " + i));
        PlayerInfoMessage message = ServerHost.PlayerInfoMessageOf(new PlayerInfo(tooLong, "", saved));
        Assert.Equal(Limits.MaxPlayerInfoNameBytes, message.Job.Length);
        Assert.Null(message.Character);
        Assert.Equal(Limits.MaxPlayerInfoCharacters, message.Characters.Count);
        Assert.Equal("Alice", message.Characters[0]);
        Assert.Equal(new string('n', Limits.MaxPlayerInfoNameBytes), message.Characters[1]);
        Assert.Equal("Slot 0", message.Characters[2]);
        Assert.Equal(message.Characters.Count, message.Characters.Distinct().Count());
        Assert.True(Codec.TryDecode(Codec.Encode(message), out PlayerInfoMessage decoded, out _)); // what the server makes always encodes
        Assert.Equal(message, decoded);
    }
}
