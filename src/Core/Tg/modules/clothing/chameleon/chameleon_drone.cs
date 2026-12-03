// Translated from tgstation (snapshot 1d99bd7f): code/modules/clothing/chameleon/chameleon_drone.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the drone camogear's two actions, one that randomises every chameleon look the drone has and one that swaps its
// holographic hat for the mask and back (generic_chameleon_clothing.cs). The var blocks are generated (D111).

// tg: code/modules/clothing/chameleon/chameleon_drone.dm:1
public partial class datum_action_item_action_chameleon_drone_randomise : datum_action_item_action_chameleon_drone
{
    // tg: code/modules/clothing/chameleon/chameleon_drone.dm:6
    public override async DmTask<object> do_effect(object trigger_flags = null)
    {
        foreach (object action in Dm.each(owner.actions))
        {
            if (action is datum_action_item_action_chameleon_change to_randomize)
                await to_randomize.random_look();
        }
        return TRUE;
    }
}

// Allows a drone to turn their hat into a mask
// This action's existence is very silly can be replaced with just, a hat with a chameleon action that can be both hats and masks.
// tg: code/modules/clothing/chameleon/chameleon_drone.dm:14
public partial class datum_action_item_action_chameleon_drone_togglehatmask : datum_action_item_action_chameleon_drone
{
    // tg: code/modules/clothing/chameleon/chameleon_drone.dm:18
    [DmParams("Target")]
    public override async DmTask New(params object[] __extra)
    {
        object Target = Dm.arg(__extra, 0);
        if (Target is obj_item_clothing_head_chameleon_drone)
            button_icon_state = "drone_camogear_helm";
        if (Target is obj_item_clothing_mask_chameleon_drone)
            button_icon_state = "drone_camogear_mask";
        await base.New(__extra);
    }

    // tg: code/modules/clothing/chameleon/chameleon_drone.dm:25
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        return Dm.truthy(await base.IsAvailable(feedback)) && isdrone(owner);
    }

    // tg: code/modules/clothing/chameleon/chameleon_drone.dm:28
    public override async DmTask<object> do_effect(object trigger_flags = null)
    {
        mob_living_basic_drone droney = owner as mob_living_basic_drone;

        // The drone unEquip() proc sets head to null after dropping
        // an item, so we need to keep a reference to our old headgear
        // to make sure it's deleted.
        obj old_headgear = target as obj;
        obj_item new_headgear;

        if (old_headgear is obj_item_clothing_head_chameleon_drone)
            new_headgear = Dm.@new<obj_item_clothing_mask_chameleon_drone>(droney);
        else if (old_headgear is obj_item_clothing_mask_chameleon_drone)
            new_headgear = Dm.@new<obj_item_clothing_head_chameleon_drone>(droney);
        else
        {
            to_chat(owner, span_warning(I18n.T("You shouldn't be able to toggle a camogear helmetmask if you're not wearing it.")));
            return FALSE;
        }
        await droney.dropItemToGround(target as obj_item, force: TRUE);
        await droney.equip_to_slot_or_del(new_headgear, ITEM_SLOT_HEAD);
        return TRUE;
    }
}
