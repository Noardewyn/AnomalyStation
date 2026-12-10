// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/spacer_born.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the spacer's height); the var blocks and the quirk's constant data are generated.

// tg: code/modules/client/preferences/spacer_born.dm:1
public partial class datum_preference_choiced_spacer_height : datum_preference_choiced
{
    // tg: code/modules/client/preferences/spacer_born.dm:6
    public override DmList init_possible_values()
    {
        return assoc_to_keys(GLOB.spacer_height_choices) as DmList;
    }

    // tg: code/modules/client/preferences/spacer_born.dm:9
    public override object is_accessible(datum_preferences preferences = null)
    {
        return Dm.truthy(base.is_accessible(preferences)) && Dm.@in(Dm.initial(typeof(datum_quirk_spacer_born), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/spacer_born.dm:12
    public override object create_default_value()
    {
        return init_possible_values()[1];
    }

    // tg: code/modules/client/preferences/spacer_born.dm:19
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
