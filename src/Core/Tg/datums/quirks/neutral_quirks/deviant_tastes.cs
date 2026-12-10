// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/deviant_tastes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/neutral_quirks/deviant_tastes.dm:1
public partial class datum_quirk_deviant_tastes : datum_quirk
{
    // tg: code/datums/quirks/neutral_quirks/deviant_tastes.dm:11
    public override DmTask add(client client_source = null)
    {
        var tongue = quirk_holder.get_organ_slot(ORGAN_SLOT_TONGUE) as obj_item_organ_tongue;
        if (tongue == null)
            return DmTask.CompletedTask;
        float liked_foodtypes = tongue.liked_foodtypes;
        tongue.liked_foodtypes = tongue.disliked_foodtypes;
        tongue.disliked_foodtypes = liked_foodtypes;
        return DmTask.CompletedTask;
    }

    // tg: code/datums/quirks/neutral_quirks/deviant_tastes.dm:19
    public override DmTask remove(params object[] __extra)
    {
        var tongue = quirk_holder.get_organ_slot(ORGAN_SLOT_TONGUE) as obj_item_organ_tongue;
        if (tongue == null)
            return DmTask.CompletedTask;
        tongue.liked_foodtypes = Dm.num(Dm.initial(tongue, (obj_item_organ_tongue t) => t.liked_foodtypes));
        tongue.disliked_foodtypes = Dm.num(Dm.initial(tongue, (obj_item_organ_tongue t) => t.disliked_foodtypes));
        return DmTask.CompletedTask;
    }
}
