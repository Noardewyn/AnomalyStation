// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/categories/suits.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the category and its items are var blocks, generated (D111); their procs are here.

// tg: code/modules/loadout/categories/suits.dm:7
public partial class datum_loadout_item_suit : datum_loadout_item
{
    // tg: code/modules/loadout/categories/suits.dm:10
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        if (outfit.suit != null)
            LAZYADD(ref outfit.backpack_contents, outfit.suit);
        if (outfit.suit_store != null)
        {
            if (Dm.num(Dm.initial(outfit.suit_store, (obj_item p) => p.w_class)) <= WEIGHT_CLASS_NORMAL)
                LAZYADD(ref outfit.backpack_contents, outfit.suit_store);
            else if ((outfit.belt == null || Dm.num(Dm.initial(outfit.belt, (obj_item p) => p.w_class)) <= WEIGHT_CLASS_NORMAL)
                && Dm.truthy(Dm.bitand(Dm.initial(outfit.suit_store, (obj_item p) => p.slot_flags), ITEM_SLOT_BELT)))
            {
                if (outfit.belt != null)
                    LAZYADD(ref outfit.backpack_contents, outfit.belt);
                outfit.belt = outfit.suit_store;
            }
            else if (outfit.r_hand == null)
                outfit.r_hand = outfit.suit_store;
            else if (outfit.l_hand == null)
                outfit.l_hand = outfit.suit_store;
            // no else condition - if every check failed, we just nuke whatever was there
            // which is fine, suitstore generally contains replaceable items like pens, tanks, or weapons
            outfit.suit_store = null;
        }

        outfit.suit = item_path;
    }
}

// tg: code/modules/loadout/categories/suits.dm:52
public partial class datum_loadout_item_suit_wintercoat : datum_loadout_item_suit
{
    // tg: code/modules/loadout/categories/suits.dm:56
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        base.insert_path_into_outfit(outfit, equipper, visuals_only);
        outfit.suit = (outfit as datum_outfit_job)?.wintercoat ?? item_path;
    }
}
