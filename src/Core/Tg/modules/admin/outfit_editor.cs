// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/outfit_editor.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATIONS: the window draws the admin's dummy under the slots (get_flat_human_icon) and each item's sprite as base64
// (icon2base64); neither exists in the client, so an item's entry carries its icon file and state for the window to draw, and no dummy
// is made. The slot of a click, ctrl-click and clear must be one of the outfit's item slots (tg takes any var name of the outfit).
// The outfit's lists (the backpack and belt contents, the implants) are not sent: the window shows slots only.

// tg: code/modules/admin/outfit_editor.dm:3
public partial class datum_outfit_editor : datum
{
    // tg: code/modules/admin/outfit_editor.dm:3  #define OUTFIT_EDITOR_NAME "Outfit-O-Tron 9000"
    private const string OUTFIT_EDITOR_NAME = "Outfit-O-Tron 9000";

    // tg: code/modules/admin/outfit_editor.dm:15
    [DmParams("user", "target")]
    public override async DmTask New(params object[] __extra)
    {
        object user = Dm.arg(__extra, 0);
        object target = Dm.arg(__extra, 1);
        // CLIENT_FROM_VAR(user)
        owner = ismob(user) ? ((mob)user).client : (istype(user, typeof(client)) ? (client)user : (istype(user, typeof(datum_mind)) ? ((datum_mind)user).current?.client : null));

        if (ispath(target))
        {
            drip = await Dm.new_async<datum_outfit>();
            drip.copy_from(await Dm.new_async((Type)target) as datum_outfit);
        }
        else if (target is datum_outfit target_outfit)
            drip = target_outfit;
        else
        {
            drip = await Dm.new_async<datum_outfit>();
            drip.name = "New Outfit";
        }
    }

    // tg: code/modules/admin/outfit_editor.dm:28
    public override object ui_state(mob user = null) => ADMIN_STATE(R_NONE);

    // tg: code/modules/admin/outfit_editor.dm:31
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        if (QDELETED(drip))
            return UI_CLOSE;
        return await base.ui_status(user, state);
    }

    // tg: code/modules/admin/outfit_editor.dm:36
    public override void ui_close(mob user = null)
    {
        // clear_human_dummy(dummy_key): no dummy is made (the file's note)
        qdel(this);
    }

    // tg: code/modules/admin/outfit_editor.dm:44
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "OutfitEditor", OUTFIT_EDITOR_NAME);
            await ui.open();
            ui.set_autoupdate(FALSE);
        }
        return null;
    }

    // tg: code/modules/admin/outfit_editor.dm:50
    public virtual object entry(object data = null)
    {
        if (ispath(data, typeof(obj_item)))
        {
            var item = (Type)data;
            return Dm.list(
                Dm.kv("path", Dm.text("[]", item)),
                Dm.kv("name", Dm.initial(item, (obj_item p) => p.name)),
                Dm.kv("desc", Dm.initial(item, (obj_item p) => p.desc)),
                // the picture: the item's icon file and state (the file's note)
                Dm.kv("icon", Dm.initial(item, (obj_item p) => p.icon) is DmResource resource ? resource.Path : ""),
                Dm.kv("icon_state", Dm.str(Dm.initial(item, (obj_item p) => p.icon_state)) ?? ""));
        }

        return data;
    }

    // tg: code/modules/admin/outfit_editor.dm:62
    public virtual DmList serialize_outfit()
    {
        var outfit_slots = drip.get_json_data() as DmList;
        DmList dot = Dm.list();
        foreach (object key in Dm.each(outfit_slots))
        {
            object val = outfit_slots[key];
            if (val is DmList)
                continue; // the lists are not shown (the file's note)
            object shown = entry(val);
            dot[Dm.text("[]", key)] = shown is Type type ? Dm.text("[]", type) : shown;
        }
        return dot;
    }

    // tg: code/modules/admin/outfit_editor.dm:68
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();

        data["outfit"] = serialize_outfit();
        data["saveable"] = !Dm.truthy(Dm.@in(drip, GLOB.custom_outfits)) ? TRUE : FALSE;

        // the dummy's picture (dummy64) is not made (the file's note)
        return data;
    }

    // tg: code/modules/admin/outfit_editor.dm:85
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        dot = TRUE;

        string slot_text = @params["slot"] as string;
        string slot = slot_text != null && datum_select_equipment.outfit_slots.Any(s => s.Slot == slot_text) ? slot_text : null;
        switch (Dm.str(action))
        {
            case "click":
                await choose_item(slot);
                break;
            case "ctrlClick":
                await choose_any_item(slot);
                break;
            case "clear":
                if (slot != null)
                    Dm.set_var(drip, slot, null);
                break;

            case "rename":
            {
                object newname = await tgui_input_text(owner, "What do you want to name this outfit?", OUTFIT_EDITOR_NAME, max_length: MAX_NAME_LEN);
                if (Dm.truthy(newname))
                    drip.name = Dm.str(newname);
                break;
            }
            case "save":
                Dm.combine(ref GLOB.custom_outfits, drip);
                SStgui.update_user_uis(owner.mob);
                break;
            case "delete":
                Dm.remove(GLOB.custom_outfits, drip);
                SStgui.update_user_uis(owner.mob);
                break;
            case "vv":
                await owner.debug_variables(drip);
                break;
        }
        return dot;
    }

    // tg: code/modules/admin/outfit_editor.dm:112
    public virtual async DmTask set_item(string slot = null, Type choice = null)
    {
        if (choice == null)
            return;
        if (!ispath(choice, typeof(obj_item)))
        {
            await tgui_alert(owner, "Invalid item", OUTFIT_EDITOR_NAME, Dm.list("oh no"));
            return;
        }
        if (Dm.initial(choice, (obj_item p) => p.icon_state) == null) //hacky check copied from experimentor code
        {
            string msg = "Warning: This item's icon_state is null, indicating it is very probably not actually a usable item.";
            if (!Dm.eq(await tgui_alert(owner, msg, OUTFIT_EDITOR_NAME, Dm.list("Use it anyway", "Cancel")), "Use it anyway"))
                return;
        }

        if (slot != null)
            Dm.set_var(drip, slot, choice);
    }

    // tg: code/modules/admin/outfit_editor.dm:126
    public virtual async DmTask choose_any_item(string slot = null)
    {
        Type choice = await pick_closest_path(FALSE) as Type;

        if (choice == null)
            return;

        await set_item(slot, choice);
    }

    //this proc will try to give a good selection of items that the user can choose from
    //it does *not* give a selection of all items that can fit in a slot because lag;
    //most notably the hand and pocket slots because they accept pretty much anything
    //also stuff that fits in the belt and back slots are scattered pretty much all over the place
    // tg: code/modules/admin/outfit_editor.dm:140
    public virtual async DmTask choose_item(string slot = null)
    {
        DmList options = Dm.list();

        switch (slot)
        {
            case "head":
                options = typesof(typeof(obj_item_clothing_head)) as DmList;
                break;
            case "glasses":
                options = typesof(typeof(obj_item_clothing_glasses)) as DmList;
                break;
            case "ears":
                options = typesof(typeof(obj_item_radio_headset)) as DmList;
                break;

            case "neck":
                options = typesof(typeof(obj_item_clothing_neck)) as DmList;
                break;
            case "mask":
                options = typesof(typeof(obj_item_clothing_mask)) as DmList;
                break;

            case "uniform":
                options = typesof(typeof(obj_item_clothing_under)) as DmList;
                break;
            case "suit":
                options = typesof(typeof(obj_item_clothing_suit)) as DmList;
                break;
            case "gloves":
                options = typesof(typeof(obj_item_clothing_gloves)) as DmList;
                break;

            case "suit_store":
            {
                Type suit_type = drip.suit;
                if (suit_type != null)
                {
                    var suit = await Dm.new_async(suit_type) as obj_item_clothing_suit; //initial() doesn't like lists
                    options = suit?.allowed;
                }
                if (!Dm.truthy(length(options))) //nothing will happen, but don't let the user think it's broken
                    to_chat(owner, span_warning("No options available for the current suit."));
                break;
            }

            case "belt":
                options = typesof(typeof(obj_item_storage_belt)) as DmList;
                break;
            case "id":
                options = typesof(typeof(obj_item_card_id)) as DmList;
                break;

            case "l_hand":
                await choose_any_item(slot);
                break;
            case "back":
                options = typesof(typeof(obj_item_storage_backpack)) as DmList;
                foreach (Type potential_mod in Dm.each_cast<Type>(subtypesof(typeof(obj_item_mod_control_pre_equipped))))
                {
                    if (!Dm.eq(Dm.initial(potential_mod, (obj_item p) => p.slot_flags), ITEM_SLOT_BACK))
                        continue;
                    Dm.combine(ref options, potential_mod);
                }
                break;
            case "r_hand":
                await choose_any_item(slot);
                break;

            case "l_pocket":
                await choose_any_item(slot);
                break;
            case "shoes":
                options = typesof(typeof(obj_item_clothing_shoes)) as DmList;
                break;
            case "r_pocket":
                await choose_any_item(slot);
                break;
        }

        if (!Dm.truthy(length(options)))
            return;
        object option = await tgui_input_list(owner, "Choose an item", OUTFIT_EDITOR_NAME, options);
        if (option == null)
            return;
        await set_item(slot, option as Type);
    }
}
