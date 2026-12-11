// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/statpanel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks (fast_mc_refresh: a game preference, off; statpanel: the panel's open state, on) are generated.

// tg: code/modules/client/preferences/statpanel.dm:1
public partial class datum_preference_toggle_fast_mc_refresh : datum_preference_toggle
{
    // tg: code/modules/client/preferences/statpanel.dm:7
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return is_admin(preferences.parent);
    }
}

// tg: code/modules/client/preferences/statpanel.dm:13
public partial class datum_preference_toggle_statpanel : datum_preference_toggle
{
    // DEVIATION(DV1313): the stat panel starts closed (tg: default_value = TRUE); the player opens it with its button or F7
    public override object create_default_value() => FALSE;

    // DV1313: saves made while tg's default was on hold 1 for every player; "open" is saved as 2, so only a panel the player opened since opens at join
    public override object serialize(object input = null) => Dm.truthy(input) ? 2 : 0;

    public override object deserialize(object input = null, datum_preferences preferences = null) => Dm.eq(input, 2) ? TRUE : FALSE;
}
