// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/trans_prosthetic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the transhumanist's part); the var block is generated.

// tg: code/modules/client/preferences/trans_prosthetic.dm:1
public partial class datum_preference_choiced_trans_prosthetic : datum_preference_choiced
{
    // tg: code/modules/client/preferences/trans_prosthetic.dm:6
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/trans_prosthetic.dm:9
    public override DmList init_possible_values()
    {
        // list("Random") + an assoc list adds its keys
        return (DmList)Dm.add(Dm.list("Random"), GLOB.part_choice_transhuman);
    }

    // tg: code/modules/client/preferences/trans_prosthetic.dm:12
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_transhumanist), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/trans_prosthetic.dm:19
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
