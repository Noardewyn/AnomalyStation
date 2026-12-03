// Translated from tgstation (snapshot 1d99bd7f): code/modules/tgui_panel/tgui_panel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg's chat panel is a browser window in the player's BYOND client (/datum/tgui_panel); the port's client draws its own chat (D148, chat.md),
// so the panel datum is not declared. Its send_player_info is translated onto the client: the window message "player/set" becomes a record in
// client.dm_player_info, which the host sends to the player's client as the protocol 102 PlayerInfo message after the tick.

/// <summary>tg's "player/set" payload (tgui_panel.dm:215): the job title, the character's name and the saved characters' names (null for an empty slot).</summary>
public sealed record PlayerInfo(string Job, string Character, IReadOnlyList<string> Characters);

public partial class client
{
    /// <summary>
    /// The last <see cref="send_player_info"/> the host has not sent yet, or null. Presentation output, like <see cref="dm_tgui_output"/>:
    /// not world state.
    /// </summary>
    [NotHashed]
    public PlayerInfo dm_player_info;

    /// Sends the client's current job, character and saved character names,
    /// used for conditional chat highlights.
    // tg: code/modules/tgui_panel/tgui_panel.dm:215
    public virtual void send_player_info()
    {
        var characters = new List<string>();
        foreach (object name in Dm.each(prefs?.create_character_profiles()))
            characters.Add(name as string);
        dm_player_info = new PlayerInfo(
            mob?.mind?.assigned_role?.title,
            prefs?.read_preference(typeof(datum_preference_name_real_name)) as string,
            characters);
    }
}
