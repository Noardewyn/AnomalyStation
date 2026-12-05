using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server;

// Protocol version 105 (chat.md section 7.3): tg's chat panel "player/set". The world records it on the client where tg sends it (a mob's
// Login, a mind's new role: client.send_player_info, which writes client.dm_player_info); after the tick, or at the join for a client that
// took its mob this tick, the host sends the last record as a PlayerInfo message, its names cut to the protocol's caps and the empty save
// slots and repeats left out, as tg's chat panel drops them.
public sealed partial class ServerHost
{
    private void SendPlayerInfo(Session s)
    {
        if (s.Client?.dm_player_info is not PlayerInfo info)
            return;
        s.Client.dm_player_info = null;
        Send(s, Channel.State, Codec.Encode(PlayerInfoMessageOf(info)));
    }

    /// <summary>The message of <paramref name="info"/>: each name cut to <see cref="Limits.MaxPlayerInfoNameBytes"/> (an empty one is none), the saved names without empty slots or repeats, at most <see cref="Limits.MaxPlayerInfoCharacters"/>.</summary>
    public static PlayerInfoMessage PlayerInfoMessageOf(PlayerInfo info)
    {
        static string Name(string name) => string.IsNullOrEmpty(name) ? null : Truncate(name, Limits.MaxPlayerInfoNameBytes) is { Length: > 0 } cut ? cut : null;
        var names = new List<string>();
        foreach (string saved in info.Characters ?? Array.Empty<string>())
        {
            if (Name(saved) is string name && !names.Contains(name))
                names.Add(name);
            if (names.Count == Limits.MaxPlayerInfoCharacters)
                break;
        }
        return new PlayerInfoMessage { Job = Name(info.Job), Character = Name(info.Character), Characters = names };
    }
}
