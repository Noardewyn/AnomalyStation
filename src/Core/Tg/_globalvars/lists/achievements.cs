// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/lists/achievements.dm, code/__HELPERS/roundend.dm (achievements_unlocked)
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file.

public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/_globalvars/lists/achievements.dm:1  GLOBAL_LIST_EMPTY(commendations)
    public DmList commendations;

    // tg: code/_globalvars/lists/achievements.dm:1  (GLOBAL_MANAGED(commendations, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalcommendations()
    {
        commendations = Dm.list();
        Dm.append(ref gvars_datum_init_order, "commendations");
    }

    ///A list of the current achievement categories supported by the UI and checked by the achievement unit test
    // tg: code/_globalvars/lists/achievements.dm:3  GLOBAL_LIST_INIT(achievement_categories, ...)
    public DmList achievement_categories;

    // tg: code/_globalvars/lists/achievements.dm:3
    public virtual void InitGlobalachievement_categories()
    {
        achievement_categories = Dm.list("Bosses", "Jobs", "Skills", "Misc", "Mafia", "Scores");
        Dm.append(ref gvars_datum_init_order, "achievement_categories");
    }

    ///A list of sounds that can be played when unlocking an achievement, set in the preferences.
    // tg: code/_globalvars/lists/achievements.dm:5  GLOBAL_LIST_INIT(achievement_sounds, ...)
    public DmList achievement_sounds;

    // tg: code/_globalvars/lists/achievements.dm:5
    public virtual void InitGlobalachievement_sounds()
    {
        achievement_sounds = Dm.list(
            Dm.kv(CHEEVO_SOUND_PING, Dm.sound(Dm.resource("sound/effects/achievement/glockenspiel_ping.ogg"), volume: 70)),
            Dm.kv(CHEEVO_SOUND_JINGLE, Dm.sound(Dm.resource("sound/effects/achievement/beeps_jingle.ogg"), volume: 70)),
            Dm.kv(CHEEVO_SOUND_TADA, Dm.sound(Dm.resource("sound/effects/achievement/tada_fanfare.ogg"), volume: 30)));
        Dm.append(ref gvars_datum_init_order, "achievement_sounds");
    }

    // tg: code/__HELPERS/roundend.dm:7  GLOBAL_LIST_INIT(achievements_unlocked, list())
    public DmList achievements_unlocked;

    // tg: code/__HELPERS/roundend.dm:7
    public virtual void InitGlobalachievements_unlocked()
    {
        achievements_unlocked = Dm.list();
        Dm.append(ref gvars_datum_init_order, "achievements_unlocked");
    }
}
