// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/limper.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/limper.dm:1
public partial class datum_quirk_item_quirk_limper : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/limper.dm:16
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(Dm.@new<obj_item_cane>(get_turf(quirk_holder)), Dm.list(
            LOCATION_HANDS,
            LOCATION_BACKPACK));
    }

    // tg: code/datums/quirks/negative_quirks/limper.dm:23
    public override async DmTask add(client client_source = null)
    {
        await quirk_holder.apply_status_effect(typeof(datum_status_effect_limp_quirk));
    }

    // tg: code/datums/quirks/negative_quirks/limper.dm:26
    public override DmTask remove(params object[] __extra)
    {
        quirk_holder.remove_status_effect(typeof(datum_status_effect_limp_quirk));
        return DmTask.CompletedTask;
    }
}
