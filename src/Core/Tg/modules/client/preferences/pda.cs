// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/pda.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated (D111). The PDA reads both preferences when a job's PDA is handed out
// (update_pda_prefs, modular_computers/computers/item/pda.cs).

/**
 * This is the preference for the player's SpaceMessenger ringtone.
 * Currently only applies to humans spawned in with a job, as it's hooked
 * into `/datum/job/proc/after_spawn()`.
 */
// tg: code/modules/client/preferences/pda.dm:6
public partial class datum_preference_text_pda_ringtone : datum_preference_text
{
    // tg: code/modules/client/preferences/pda.dm:14
    public override object create_default_value()
    {
        return MESSENGER_RINGTONE_DEFAULT;
    }

    // Returning false here because this pref is handled a little differently, due to its dependency on the existence of a PDA.
    // tg: code/modules/client/preferences/pda.dm:18
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

/**
 * PDA theme
 */
// tg: code/modules/client/preferences/pda.dm:24
public partial class datum_preference_choiced_pda_theme : datum_preference_choiced
{
    // tg: code/modules/client/preferences/pda.dm:30
    public override DmList init_possible_values()
    {
        DmList values = Dm.list();
        foreach (object name in Dm.each(GLOB.default_pda_themes))
            values[name] = GLOB.default_pda_themes[name];
        return values;
    }

    // tg: code/modules/client/preferences/pda.dm:36
    public override object create_default_value()
    {
        return PDA_THEME_NTOS_NAME;
    }

    // Returning false here because this pref is handled a little differently, due to its dependency on the existence of a PDA.
    // tg: code/modules/client/preferences/pda.dm:40
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
