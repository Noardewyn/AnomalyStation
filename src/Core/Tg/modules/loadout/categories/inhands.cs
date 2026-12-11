// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/categories/inhands.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the category and its items are var blocks, generated (D111); their procs are here.

// tg: code/modules/loadout/categories/inhands.dm:8
public partial class datum_loadout_item_inhand : datum_loadout_item
{
    // tg: code/modules/loadout/categories/inhands.dm:11
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        if (outfit.l_hand != null && outfit.r_hand == null)
            outfit.r_hand = item_path;
        else
        {
            if (outfit.l_hand != null)
                LAZYADD(ref outfit.backpack_contents, outfit.l_hand);
            outfit.l_hand = item_path;
        }
    }
}
