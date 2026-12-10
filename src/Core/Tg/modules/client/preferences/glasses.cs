// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/preferences/glasses.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the nearsighted quirk's glasses); the var block is generated.

// tg: code/modules/client/preferences/glasses.dm:1
public partial class datum_preference_choiced_glasses : datum_preference_choiced
{
    // tg: code/modules/client/preferences/glasses.dm:7
    public override object create_default_value()
    {
        return "Random";
    }

    // tg: code/modules/client/preferences/glasses.dm:10
    public override DmList init_possible_values()
    {
        return (DmList)Dm.add(assoc_to_keys(GLOB.nearsighted_glasses), "Random");
    }

    // tg: code/modules/client/preferences/glasses.dm:13
    public override object icon_for(object value = null)
    {
        if (Equals(value, "Random"))
            return Dm.icon(Dm.resource("icons/effects/random_spawners.dmi"), "questionmark");
        else
            return Dm.icon(Dm.resource("icons/obj/clothing/glasses.dmi"), Dm.text("glasses_[]", LOWER_TEXT(value)));
    }

    // tg: code/modules/client/preferences/glasses.dm:19
    public override object is_accessible(datum_preferences preferences = null)
    {
        if (!Dm.truthy(base.is_accessible(preferences)))
            return FALSE;

        return Dm.@in(Dm.initial(typeof(datum_quirk_item_quirk_nearsighted), (datum_quirk p) => p.name), preferences.all_quirks) ? TRUE : FALSE;
    }

    // tg: code/modules/client/preferences/glasses.dm:25
    public override void apply_to_human(mob_living_carbon_human target = null, object value = null, datum_preferences preferences = null)
    {
        return;
    }
}
