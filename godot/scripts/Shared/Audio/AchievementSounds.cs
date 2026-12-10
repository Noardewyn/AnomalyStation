using System;
using System.Collections.Generic;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Audio;

/// <summary>
/// tg's sound_achievement preference (code/modules/client/preferences/sounds.dm:108), kept in the client's Settings as tg's other game
/// preferences are (DEVIATION(DV1301)): the server plays the preference's default, the ping, and the client plays the chosen sound in its
/// place, at that sound's volume from GLOB.achievement_sounds (code/_globalvars/lists/achievements.dm:5), or none.
/// </summary>
public static class AchievementSounds
{
    public const string Ping = "Success Ping", Jingle = "Beeps Jingle", Tada = "Tada Fanfare", Off = "Disabled";

    /// <summary>The choices in tg's order (init_possible_values).</summary>
    public static readonly string[] Choices = { Ping, Jingle, Tada, Off };

    private static readonly Dictionary<string, (string File, float Volume)> Sounds = new()
    {
        [Ping] = ("sound/effects/achievement/glockenspiel_ping.ogg", 70),
        [Jingle] = ("sound/effects/achievement/beeps_jingle.ogg", 70),
        [Tada] = ("sound/effects/achievement/tada_fanfare.ogg", 30),
    };

    /// <summary>The chosen sound's file and tg volume, or null for <see cref="Off"/> (an unknown choice reads as the ping).</summary>
    public static (string File, float Volume)? Of(string choice)
        => choice == Off ? null : Sounds.TryGetValue(choice ?? Ping, out var sound) ? sound : Sounds[Ping];

    /// <summary>The events with each achievement sound swapped for <paramref name="choice"/>'s (its volume scaled alike, so the progress
    /// score's half volume stays half), or dropped when the choice is off; the same list when none is an achievement sound.</summary>
    public static IReadOnlyList<SoundEvent> Apply(IReadOnlyList<SoundEvent> events, string choice)
    {
        if (choice is null or Ping || !events.Any(IsAchievement))
            return events;
        var chosen = Of(choice);
        var result = new List<SoundEvent>(events.Count);
        foreach (SoundEvent e in events)
        {
            if (!IsAchievement(e))
                result.Add(e);
            else if (chosen is { } pick)
            {
                float sent = Sounds.Values.First(s => s.File == e.File).Volume;
                result.Add(e with { File = pick.File, Volume = (byte)Math.Clamp(MathF.Round(e.Volume * pick.Volume / sent), 0, 200) });
            }
        }
        return result;
    }

    private static bool IsAchievement(SoundEvent e) => e.Kind == SoundKind.Play && Sounds.Values.Any(s => s.File == e.File);
}
