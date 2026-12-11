// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/categories/accessories.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the category and its items are var blocks, generated (D111); their procs are here.

// tg: code/modules/loadout/categories/accessories.dm:8
public partial class datum_loadout_item_accessory : datum_loadout_item
{
    // tg: code/modules/loadout/categories/accessories.dm:13
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (ispath(item_path, typeof(obj_item_clothing_accessory)))
            can_be_layer_adjusted = TRUE;
    }

    // tg: code/modules/loadout/categories/accessories.dm:18
    public override DmList get_ui_buttons()
    {
        if (!Dm.truthy(can_be_layer_adjusted))
            return base.get_ui_buttons();
        DmList dot = base.get_ui_buttons();
        UNTYPED_LIST_ADD(ref dot, Dm.list(
            Dm.kv("label", "Layer"),
            Dm.kv("act_key", "set_layer"),
            Dm.kv("active_key", INFO_LAYER),
            Dm.kv("active_text", "Above Suit"),
            Dm.kv("inactive_text", "Below Suit")));

        return dot;
    }

    // tg: code/modules/loadout/categories/accessories.dm:32
    public override async DmTask<object> handle_loadout_action(datum_preference_middleware_loadout manager = null, mob user = null, object action = null, DmList @params = null)
    {
        if (Dm.eq(action, "set_layer"))
            return set_accessory_layer(manager, user);

        return await base.handle_loadout_action(manager, user, action, @params);
    }

    // tg: code/modules/loadout/categories/accessories.dm:38
    public virtual object set_accessory_layer(datum_preference_middleware_loadout manager = null, mob user = null)
    {
        if (!Dm.truthy(can_be_layer_adjusted))
            return FALSE;

        DmList loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
        if (!Dm.truthy(loadout?[item_path]))
            return FALSE;

        var item_data = (DmList)loadout[item_path];
        if (item_data[INFO_LAYER] == null)
            item_data[INFO_LAYER] = FALSE;

        item_data[INFO_LAYER] = Dm.truthy(item_data[INFO_LAYER]) ? FALSE : TRUE;
        manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], loadout);
        return TRUE; // Update UI
    }

    // tg: code/modules/loadout/categories/accessories.dm:53
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        if (outfit.accessory != null)
            LAZYADD(ref outfit.backpack_contents, outfit.accessory);
        outfit.accessory = item_path;
    }

    // tg: code/modules/loadout/categories/accessories.dm:58
    public override async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        object dot = await base.on_equip_item(equipped_item, item_details, equipper, outfit, visuals_only);
        if (equipped_item == null)
            return dot;
        var accessory_item = (obj_item_clothing_accessory)equipped_item;
        accessory_item.above_suit = Dm.truthy(item_details?[INFO_LAYER]) ? TRUE : FALSE;
        return Dm.bitor(Dm.bitor(dot, ITEM_SLOT_OCLOTHING), ITEM_SLOT_ICLOTHING);
    }
}
