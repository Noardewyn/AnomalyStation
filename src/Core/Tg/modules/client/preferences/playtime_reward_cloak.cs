// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/playtime_reward_cloak.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// This can be set to TRUE from the prefs menu only once the user has
/// gained over 5K playtime hours.
/// If true, it allows the user to get a cool looking roundstart cloak.
// tg: code/modules/client/preferences/playtime_reward_cloak.dm:4
public partial class datum_preference_toggle_playtime_reward_cloak : datum_preference_toggle
{
    // tg: code/modules/client/preferences/playtime_reward_cloak.dm:9
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return preferences.parent?.is_veteran();
    }

    // tg: code/modules/client/preferences/playtime_reward_cloak.dm:15
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}

// tg: code/modules/client/preferences/playtime_reward_cloak.dm:19
public partial class client : datum
{
    /// Returns whether the client should receive the gamer cloak
    // tg: code/modules/client/preferences/playtime_reward_cloak.dm:19
    public virtual object is_veteran()
    {
        return Dm.num(Dm.num(get_exp_living(pure_numeric: TRUE)) >= PLAYTIME_VETERAN);
    }
}
