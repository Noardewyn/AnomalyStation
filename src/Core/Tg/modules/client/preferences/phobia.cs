// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/phobia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the phobia quirk's fear); the var block is generated.

// tg: code/modules/client/preferences/phobia.dm:1
public partial class datum_preference_choiced_phobia : datum_preference_choiced
{
    // tg: code/modules/client/preferences/phobia.dm:7
    public override DmList init_possible_values()
    {
        return GLOB.phobia_types;
    }

    // tg: code/modules/client/preferences/phobia.dm:10
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        // tg names the trauma's type here; its name, "Phobia", is the quirk's too
        return Dm.@in(Dm.initial(typeof(datum_brain_trauma_mild_phobia), (datum_brain_trauma p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/phobia.dm:16
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
