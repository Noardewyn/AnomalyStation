// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/rds_limit.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the insanity quirk's hallucination cap); the var block is generated.

// tg: code/modules/client/preferences/rds_limit.dm:1
public partial class datum_preference_toggle_rds_limit : datum_preference_toggle
{
    // tg: code/modules/client/preferences/rds_limit.dm:8
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }

    // tg: code/modules/client/preferences/rds_limit.dm:11
    public override object is_accessible(datum_preferences preferences = null)
    {
        return Dm.truthy(base.is_accessible(preferences)) && Dm.@in(Dm.initial(typeof(datum_quirk_insanity), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }
}
