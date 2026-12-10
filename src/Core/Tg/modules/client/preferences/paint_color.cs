// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/paint_color.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

/// Preference for the roundstart color of the spraycan given by the Tagger quirk.
// tg: code/modules/client/preferences/paint_color.dm:2
public partial class datum_preference_color_paint_color : datum_preference_color
{
    // tg: code/modules/client/preferences/paint_color.dm:8
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_item_quirk_tagger), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/paint_color.dm:14
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
