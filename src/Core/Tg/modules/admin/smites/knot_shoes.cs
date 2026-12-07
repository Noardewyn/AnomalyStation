// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/smites/knot_shoes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Ties the target's shoes
// tg: code/modules/admin/smites/knot_shoes.dm:2
public partial class datum_smite_knot_shoes : datum_smite
{
    // tg: code/modules/admin/smites/knot_shoes.dm:5
    public override async DmTask effect(client user = null, mob_living target = null)
    {
        await base.effect(user, target);
        if (!ishuman(target))
        {
            to_chat(user, span_warning("This must be used on a human mob."), confidential: TRUE);
            return;
        }
        mob_living_carbon_human dude = target as mob_living_carbon_human;
        obj_item_clothing_shoes sick_kicks = dude.shoes as obj_item_clothing_shoes;
        if (sick_kicks == null || Dm.eq(sick_kicks.fastening_type, SHOES_SLIPON))
        {
            to_chat(user, span_warning(Dm.text("[] does not have knottable shoes!", dude)), confidential: TRUE);
            return;
        }
        sick_kicks.adjust_laces(SHOES_KNOTTED);
    }
}
