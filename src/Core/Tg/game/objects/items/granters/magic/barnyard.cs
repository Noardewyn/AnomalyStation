// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/items/granters/magic/barnyard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated (D111).

// tg: code/game/objects/items/granters/magic/barnyard.dm:1
public partial class obj_item_book_granter_action_spell_barnyard : obj_item_book_granter_action_spell
{
    // tg: code/game/objects/items/granters/magic/barnyard.dm:24
    public override async DmTask recoil(mob_living user = null)
    {
        if (ishuman(user))
        {
            to_chat(user, I18n.T("<font size='15' color='red'><b>HORSIE HAS RISEN</b></font>"));
            var magic_mask = Dm.@new<obj_item_clothing_mask_animal_horsehead_cursed>(user.drop_location());
            var human_user = (mob_living_carbon_human)user;
            if (!Dm.truthy(await user.dropItemToGround(human_user.wear_mask)))
                qdel(human_user.wear_mask);
            await user.equip_to_slot_if_possible(magic_mask, ITEM_SLOT_MASK, TRUE, TRUE);
            qdel(this);
        }
        else
        {
            to_chat(user, span_notice(I18n.T("I say thee neigh"))); //It still lives here
        }
    }
}
