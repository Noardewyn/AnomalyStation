using System.Linq;

namespace Anomaly.Protocol;

// Protocol version 102 (docs/ai/specs/protocol.md section 105; the codec: Codec.V102.cs; chat.md section 7.3).
// - PlayerInfo (server to client, State channel, after the tick's Delta or at the join): tg's chat panel message "player/set"
//   (tgui_panel.dm:215 send_player_info): the own mob's job title, the character's name and the names of the saved characters, which the
//   client's text highlights filter on (tg's jobFilter and characterFilter) and the automatic name and job highlight is filled from. Sent where
//   tg sends it: when the client takes a mob (mob/Login, login.dm:132) and when its mind's role changes (set_assigned_role, _mind.dm:500).

/// <summary>
/// Version 102: tg's <c>player/set</c>: the own mob's <see cref="Job"/> title (null without a mind or a role), the character's name (tg's
/// <c>real_name</c> preference, null without one) and the saved characters' names (<see cref="Characters"/>, empty slots left out).
/// </summary>
public sealed class PlayerInfoMessage : IEquatable<PlayerInfoMessage>
{
    private static readonly string[] NoNames = Array.Empty<string>();

    /// <summary>The job title (tg's <c>mind.assigned_role.title</c>), or null.</summary>
    public string Job { get; init; }

    /// <summary>The character's name (tg's <c>real_name</c> preference), or null.</summary>
    public string Character { get; init; }

    /// <summary>The saved characters' names, in slot order (tg's <c>create_character_profiles</c>), never null.</summary>
    public IReadOnlyList<string> Characters { get; init; } = NoNames;

    public bool Equals(PlayerInfoMessage other) =>
        other is not null && string.Equals(Job, other.Job, StringComparison.Ordinal) && string.Equals(Character, other.Character, StringComparison.Ordinal)
        && (Characters ?? NoNames).SequenceEqual(other.Characters ?? NoNames, StringComparer.Ordinal);

    public override bool Equals(object obj) => Equals(obj as PlayerInfoMessage);

    public override int GetHashCode() => HashCode.Combine(Job, Character, Characters?.Count ?? 0);

    public override string ToString() => $"PlayerInfo(job {Job}, character {Character}, characters [{string.Join(", ", Characters ?? NoNames)}])";
}
