// Translated from tgstation (snapshot 1d99bd7f): code/modules/loadout/categories/pocket.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the category and its items are var blocks, generated (D111); their procs are here.

/// Pocket items (Moved to backpack)
// tg: code/modules/loadout/categories/pocket.dm:2
public partial class datum_loadout_category_pocket : datum_loadout_category
{
    // tg: code/modules/loadout/categories/pocket.dm:10
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        category_info = Dm.text("([] allowed)", max_allowed);
    }

    // tg: code/modules/loadout/categories/pocket.dm:14
    public override object handle_duplicate_entires(
        datum_preference_middleware_loadout manager = null,
        datum_loadout_item conflicting_item = null,
        datum_loadout_item added_item = null,
        DmList all_loadout_items = null)
    {
        DmList other_pocket_items = Dm.list();
        foreach (datum_loadout_item_pocket_items other_pocket_item in Dm.each<datum_loadout_item_pocket_items>(all_loadout_items))
            other_pocket_items.Add(other_pocket_item);

        if (Dm.length(other_pocket_items) >= max_allowed)
        {
            // We only need to deselect something if we're above the limit
            // (And if we are we prioritize the first item found, FIFO)
            manager.deselect_item((datum_loadout_item)other_pocket_items[1]);
        }
        return TRUE;
    }
}

// tg: code/modules/loadout/categories/pocket.dm:30
public partial class datum_loadout_item_pocket_items : datum_loadout_item
{
    // tg: code/modules/loadout/categories/pocket.dm:33
    public override async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        // Backpack items aren't created if it's a visual equipping, so don't do any on equip stuff. It doesn't exist.
        if (Dm.truthy(visuals_only))
            return NONE;

        return await base.on_equip_item(equipped_item, item_details, equipper, outfit, visuals_only);
    }
}

// tg: code/modules/loadout/categories/pocket.dm:169
public partial class datum_loadout_item_pocket_items_lipstick : datum_loadout_item_pocket_items
{
    // tg: code/modules/loadout/categories/pocket.dm:173
    public override DmList get_item_information()
    {
        DmList dot = base.get_item_information();
        dot[FA_ICON_PALETTE] = "Recolorable";
        return dot;
    }

    // tg: code/modules/loadout/categories/pocket.dm:177
    public override async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        object dot = await base.on_equip_item(equipped_item, item_details, equipper, outfit, visuals_only);
        if (equipped_item == null)
            return null;
        object picked_style = style_to_style(item_details?[INFO_LAYER]);
        object picked_color = Dm.truthy(item_details?[INFO_GREYSCALE]) ? item_details[INFO_GREYSCALE] : Dm.initial(typeof(obj_item_lipstick), (obj_item_lipstick p) => p.lipstick_color);
        var lipstick_item = (obj_item_lipstick)equipped_item;
        lipstick_item.style = Dm.str(picked_style);
        lipstick_item.lipstick_color = Dm.str(picked_color);
        await equipper.update_lips(picked_style, picked_color);
        return null; // tg's bare return: no slot to update
    }

    /// Converts style (readable) to style (internal)
    // tg: code/modules/loadout/categories/pocket.dm:189
    public virtual object style_to_style(object style = null)
    {
        if (Dm.eq(style, UPPER_LIP))
            return "lipstick_upper";
        if (Dm.eq(style, LOWER_LIP))
            return "lipstick_lower";
        return "lipstick";
    }

    // tg: code/modules/loadout/categories/pocket.dm:197
    public override DmList get_ui_buttons()
    {
        DmList dot = base.get_ui_buttons();
        UNTYPED_LIST_ADD(ref dot, Dm.list(
            Dm.kv("label", "Style"),
            Dm.kv("act_key", "select_lipstick_style"),
            Dm.kv("button_icon", FA_ICON_ARROWS_ROTATE),
            Dm.kv("active_key", INFO_LAYER)));
        UNTYPED_LIST_ADD(ref dot, Dm.list(
            Dm.kv("label", "Color"),
            Dm.kv("act_key", "select_lipstick_color"),
            Dm.kv("button_icon", FA_ICON_PALETTE),
            Dm.kv("active_key", INFO_GREYSCALE)));

        return dot;
    }

    // tg: code/modules/loadout/categories/pocket.dm:214
    public override async DmTask<object> handle_loadout_action(datum_preference_middleware_loadout manager = null, mob user = null, object action = null, DmList @params = null)
    {
        if (Dm.eq(action, "select_lipstick_style"))
        {
            DmList their_loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
            object saved_style = (their_loadout?[item_path] as DmList)?[INFO_LAYER];
            object old_style = Dm.truthy(saved_style) ? saved_style : MIDDLE_LIP;
            object chosen = await tgui_input_list(user, "Pick a lipstick style. (This determines where it sits on your sprite.)", "Pick a style", Dm.list(UPPER_LIP, MIDDLE_LIP, LOWER_LIP), old_style);
            their_loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList; // after sleep: sanity check
            if (Dm.truthy(their_loadout?[item_path])) // Validate they still have it equipped
            {
                ((DmList)their_loadout[item_path])[INFO_LAYER] = chosen;
                manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], their_loadout);
            }
            return TRUE; // Update UI
        }

        if (Dm.eq(action, "select_lipstick_color"))
        {
            DmList their_loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList;
            object saved_color = (their_loadout?[item_path] as DmList)?[INFO_GREYSCALE];
            object old_color = Dm.truthy(saved_color) ? saved_color : Dm.initial(typeof(obj_item_lipstick), (obj_item_lipstick p) => p.lipstick_color);
            object chosen = await tgui_color_picker(user, "Pick a lipstick color.", "Pick a color", old_color);
            their_loadout = manager.preferences.read_preference(typeof(datum_preference_loadout)) as DmList; // after sleep: sanity check
            if (Dm.truthy(their_loadout?[item_path])) // Validate they still have it equipped
            {
                ((DmList)their_loadout[item_path])[INFO_GREYSCALE] = chosen;
                manager.preferences.update_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_loadout)], their_loadout);
            }
            return TRUE; // Update UI
        }

        return await base.handle_loadout_action(manager, user, action, @params);
    }
}

// The wallet loadout item is special, and puts the player's ID and other small items into it on initialize (fancy!)
// tg: code/modules/loadout/categories/pocket.dm:275
public partial class datum_loadout_item_pocket_items_wallet : datum_loadout_item_pocket_items
{
    // tg: code/modules/loadout/categories/pocket.dm:279
    public override void insert_path_into_outfit(datum_outfit outfit = null, mob_living_carbon_human equipper = null, float? visuals_only = null)
    {
        return;
    }

    // tg: code/modules/loadout/categories/pocket.dm:282
    public override async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        // Do this at the very end of the setup process so we can insert quirk items and such
        if (!Dm.truthy(visuals_only) && !isdummy(equipper))
            RegisterSignal(equipper, COMSIG_HUMAN_CHARACTER_SETUP_FINISHED, nameof(apply_after_setup), @override: TRUE);
        await DmTask.CompletedTask;
        return NONE;
    }

    // tg: code/modules/loadout/categories/pocket.dm:288
    public virtual void apply_after_setup(mob_living_carbon_human source = null, params object[] __extra)
    {
        Waiting.NoSleep(equip_wallet(source));
        UnregisterSignal(source, COMSIG_HUMAN_CHARACTER_SETUP_FINISHED);
    }

    // tg: code/modules/loadout/categories/pocket.dm:293
    public virtual async DmTask equip_wallet(mob_living_carbon_human equipper = null)
    {
        var id_card = equipper.get_item_by_slot(ITEM_SLOT_ID) as obj_item;
        if (id_card is obj_item_storage_wallet) // Wallets station trait guard
            return;

        var wallet = Dm.@new<obj_item_storage_wallet>(equipper);
        if (id_card is not obj_item_card_id_advanced)
        {
            // They must have a PDA or some other thing in their ID slot, abort
            if (!Dm.truthy(equipper.equip_to_storage(wallet, ITEM_SLOT_BACK, indirect_action: TRUE)))
                await wallet.forceMove(equipper.drop_location() as atom);
            return;
        }

        await equipper.temporarilyRemoveItemFromInventory(id_card, force: TRUE);
        await equipper.equip_to_slot_if_possible(wallet, ITEM_SLOT_ID, initial: TRUE);
        await id_card.forceMove(wallet);

        foreach (obj_item thing in Dm.each<obj_item>((equipper?.back as atom)?.contents))
        {
            // leaves a slot free for whatever they may want
            if (Dm.length(wallet.contents) >= wallet.atom_storage.max_slots - 1)
                break;
            if (thing.w_class > wallet.atom_storage.max_specific_storage)
                continue;
            wallet.atom_storage.attempt_insert(thing, @override: TRUE, force: STORAGE_FULLY_LOCKED, messages: FALSE);
        }
    }
}

// tg: code/modules/loadout/categories/pocket.dm:318
public partial class datum_loadout_item_pocket_items_borg_me_dogtag : datum_loadout_item_pocket_items
{
    // tg: code/modules/loadout/categories/pocket.dm:321
    public override async DmTask<object> on_equip_item(obj_item equipped_item = null, DmList item_details = null, mob_living_carbon_human equipper = null, datum_outfit outfit = null, float? visuals_only = null)
    {
        // We're hooking this datum to add an extra bit of flavor to the dogtag - a pregenerated medical record
        if (!Dm.truthy(visuals_only) && !isdummy(equipper))
            RegisterSignal(equipper, COMSIG_HUMAN_CHARACTER_SETUP_FINISHED, nameof(apply_after_setup), @override: TRUE);
        await DmTask.CompletedTask;
        return NONE;
    }

    // tg: code/modules/loadout/categories/pocket.dm:327
    public virtual void apply_after_setup(mob_living_carbon_human source = null, params object[] __extra)
    {
        UnregisterSignal(source, COMSIG_HUMAN_CHARACTER_SETUP_FINISHED);
        var record = find_record(source.real_name) as datum_record_crew;
        record?.medical_notes.Add(Dm.@new<datum_medical_note>("Central Command", "Patient is a registered brain donor for Robotics research.", null));
    }
}
