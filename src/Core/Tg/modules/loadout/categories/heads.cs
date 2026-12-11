// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/categories/heads.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the category and its items are var blocks, generated (D111); their procs are here.

// tg: code/modules/loadout/categories/heads.dm:8
public partial class datum_loadout_item_head : datum_loadout_item
{
    // tg: code/modules/loadout/categories/heads.dm:11
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        visuals_only ??= FALSE;
        if ((equipper.dna?.species as datum_species)?.outfit_important_for_life != null)
        {
            if (!Dm.truthy(visuals_only))
            {
                to_chat(equipper, "Your loadout helmet was not equipped directly due to your species outfit.");
                LAZYADD(ref outfit.backpack_contents, item_path);
            }
        }
        else
            outfit.head = item_path;
    }
}
