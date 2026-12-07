// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/selectequipment.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION: the page draws a flat picture of a dummy wearing the outfit (get_flat_human_icon, icon2base64); the client
// draws no such picture, so ui_data sends the outfit's items (their names and icons) for the window to list instead, and no dummy is made.
// selected_outfit holds the type of a normal outfit (the generated var is typed so); a custom outfit, which tg also keeps there as an
// object, is kept in selected_custom_outfit.

public sealed partial class TgState
{
    // tg: code/modules/admin/verbs/selectequipment.dm:30  var/static/list/cached_outfits
    internal DmList select_equipment__cached_outfits;
}

// tg: code/modules/admin/verbs/selectequipment.dm:19  (see the file's own comment on how outfits are passed to the UI)
public partial class datum_select_equipment : datum
{
    /// <summary>The selected outfit when it is a custom one (an object).</summary>
    public datum_outfit selected_custom_outfit;

    // the slots of an outfit the window lists: the var, the label
    internal static readonly System.Collections.Immutable.ImmutableArray<(string Slot, string Label)> outfit_slots =
    [
        ("head", "Headgear"), ("glasses", "Glasses"), ("ears", "Ears"), ("neck", "Neck"), ("mask", "Mask"), ("uniform", "Uniform"), ("suit", "Suit"),
        ("gloves", "Gloves"), ("suit_store", "Suit Storage"), ("back", "Back"), ("id", "ID"), ("belt", "Belt"), ("l_hand", "Left Hand"),
        ("r_hand", "Right Hand"), ("shoes", "Shoes"), ("l_pocket", "Left Pocket"), ("r_pocket", "Right Pocket"),
    ];

    // tg: code/modules/admin/verbs/selectequipment.dm:38
    [DmParams("_user", "target")]
    public override async DmTask New(params object[] __extra)
    {
        object _user = Dm.arg(__extra, 0);
        mob target = Dm.arg<mob>(__extra, 1);
        // CLIENT_FROM_VAR(_user)
        user = ismob(_user) ? ((mob)_user).client : (istype(_user, typeof(client)) ? (client)_user : (istype(_user, typeof(datum_mind)) ? ((datum_mind)_user).current?.client : null));

        if (!ishuman(target) && !isobserver(target))
        {
            await tgui_alert(usr, "Invalid mob");
            return;
        }
        target_mob = target;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:45
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "SelectEquipment", "Select Equipment");
            await ui.open();
            ui.set_autoupdate(FALSE);
        }
        return null;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:52
    public override object ui_state(mob user = null) => ADMIN_STATE(R_FUN);

    // tg: code/modules/admin/verbs/selectequipment.dm:55
    public override async DmTask<object> ui_status(mob user = null, datum_ui_state state = null)
    {
        if (QDELETED(target_mob))
            return UI_CLOSE;
        return await base.ui_status(user, state);
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:60
    public override void ui_close(mob user = null)
    {
        // clear_human_dummy(dummy_key): no dummy is made (the file's note)
        qdel(this);
    }

    /**
     * Packs up data about an outfit as an assoc list to send to the UI as an outfit entry.
     */
    // tg: code/modules/admin/verbs/selectequipment.dm:87
    public virtual DmList outfit_entry(object category = null, object identifier = null, object name = null, float? priority = null, float? custom_entry = null)
    {
        priority ??= FALSE;
        custom_entry ??= FALSE;
        if (Dm.truthy(custom_entry))
            return Dm.list(Dm.kv("category", category), Dm.kv("ref", identifier), Dm.kv("name", name), Dm.kv("priority", priority));
        // the path as text: the window sends it back to ui_act
        return Dm.list(Dm.kv("category", category), Dm.kv("path", Dm.text("[]", identifier)), Dm.kv("name", name), Dm.kv("priority", priority));
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:93
    public virtual DmList make_outfit_entries(object category = null, DmList outfit_list = null)
    {
        category ??= "General";
        DmList entries = Dm.list();
        foreach (Type path in Dm.each_cast<Type>(outfit_list))
            entries.Add(Dm.list(outfit_entry(category, path, Dm.initial(path, (datum_outfit p) => p.name))));
        return entries;
    }

    //GLOB.custom_outfits lists outfit *objects* so we'll need to do some custom handling for it
    // tg: code/modules/admin/verbs/selectequipment.dm:101
    public virtual DmList make_custom_outfit_entries(DmList outfit_list = null)
    {
        DmList entries = Dm.list();
        foreach (datum_outfit outfit in Dm.each_cast<datum_outfit>(outfit_list))
            entries.Add(Dm.list(outfit_entry("Custom", REF(outfit), outfit.name, custom_entry: TRUE))); //it's either this or special handling on the UI side
        return entries;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:107
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList data = Dm.list();
        data["name"] = Dm.text("[]", target_mob);

        datum_preferences prefs = user?.client?.prefs;
        DmList favorites = Dm.list();
        if (prefs != null)
        {
            foreach (object favorite in Dm.each(prefs.favorite_outfits))
                favorites.Add(Dm.text("[]", favorite));
        }
        data["favorites"] = favorites;

        DmList custom = Dm.list();
        Dm.append(custom, make_custom_outfit_entries(GLOB.custom_outfits));
        data["custom_outfits"] = custom;
        data["current_outfit"] = selected_identifier;

        // the selected outfit's items, in place of the dummy's picture
        datum_outfit shown = selected_custom_outfit;
        bool made = false;
        if (shown == null && selected_outfit != null)
        {
            shown = Dm.@new(selected_outfit) as datum_outfit;
            made = true;
        }
        DmList items = Dm.list();
        if (shown != null)
        {
            foreach ((string slot, string label) in outfit_slots)
            {
                Type item = Dm.get_var(shown, slot) as Type;
                if (item == null)
                    continue;
                string icon = Dm.initial(item, (atom p) => p.icon) is DmResource resource ? resource.Path : "";
                items.Add(Dm.list(Dm.list(Dm.kv("slot", label), Dm.kv("name", Dm.str(Dm.initial(item, (atom p) => p.name)) ?? ""), Dm.kv("path", Dm.text("[]", item)),
                    Dm.kv("icon", icon), Dm.kv("icon_state", Dm.str(Dm.initial(item, (atom p) => p.icon_state)) ?? ""))));
            }
        }
        if (made)
            qdel(shown);
        data["items"] = items;
        return data;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:136
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        DmList data = Dm.list();
        ref DmList cached_outfits = ref TgState.Current.select_equipment__cached_outfits;
        if (!Dm.truthy(cached_outfits))
        {
            cached_outfits = Dm.list();
            Dm.append(cached_outfits, Dm.list(outfit_entry("General", typeof(datum_outfit), "Naked", priority: TRUE)));
            Dm.append(cached_outfits, make_outfit_entries("General", Dm.sub(Dm.sub(subtypesof(typeof(datum_outfit)), typesof(typeof(datum_outfit_job))), typesof(typeof(datum_outfit_plasmaman))) as DmList));
            Dm.append(cached_outfits, make_outfit_entries("Jobs", typesof(typeof(datum_outfit_job)) as DmList));
            Dm.append(cached_outfits, make_outfit_entries("Plasmamen Outfits", typesof(typeof(datum_outfit_plasmaman)) as DmList));
        }

        data["outfits"] = cached_outfits;
        return data;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:149  a Type for a normal outfit, an object for a custom one, null for neither
    public virtual object resolve_outfit(object text = null)
    {
        Type path = text is string s ? text2path(s) : null;
        if (ispath(path, typeof(datum_outfit)))
            return path;

        //don't bail yet - could be a custom outfit
        var custom_outfit = text is string ref_text ? Dm.locate_ref(ref_text) as datum_outfit : null;
        if (custom_outfit != null)
            return custom_outfit;
        return null;
    }

    // tg: code/modules/admin/verbs/selectequipment.dm:160
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return null;
        dot = TRUE;
        switch (Dm.str(action))
        {
            case "preview":
            {
                object new_outfit = resolve_outfit(@params["path"]);

                if (new_outfit is Type new_type) //got a typepath - that means we're dealing with a normal outfit
                {
                    selected_identifier = Dm.text("[]", new_type); //these are keyed by type
                    //by the way, no, they can't be keyed by name because many of them have duplicate names
                    selected_outfit = new_type;
                    selected_custom_outfit = null;
                }
                else if (new_outfit is datum_outfit custom) //got an initialized object - means it's a custom outfit
                {
                    selected_identifier = Dm.str(REF(custom)); //and the outfit will be keyed by its ref (cause its type will always be /datum/outfit)
                    selected_custom_outfit = custom;
                }
                else //we got nothing and should bail
                    return null;
                break;
            }

            case "applyoutfit":
            {
                object new_outfit = resolve_outfit(@params["path"]);
                if (new_outfit is Type apply_type) //initialize it
                    new_outfit = await Dm.new_async(apply_type);
                if (new_outfit is not datum_outfit)
                    return null;
                await user.admin_apply_outfit(target_mob, new_outfit);
                break;
            }

            case "customoutfit":
                await SSadmin_verbs.dynamic_invoke_verb(ui.user, typeof(datum_admin_verb_outfit_manager));
                return dot;

            case "togglefavorite":
            {
                Type outfit_path = resolve_outfit(@params["path"]) as Type;
                if (outfit_path == null) //we do *not* want custom outfits (i.e objects) here, they're not even persistent
                    return null;

                if (Dm.truthy(Dm.@in(outfit_path, user.prefs.favorite_outfits))) //already there, remove it
                    Dm.remove(user.prefs.favorite_outfits, outfit_path);
                else //not there, add it
                    Dm.append(user.prefs.favorite_outfits, outfit_path);
                user.prefs.save_preferences();
                break;
            }
        }
        return dot;
    }
}

public partial class client
{
    // tg: code/modules/admin/verbs/selectequipment.dm:208
    public virtual async DmTask<object> admin_apply_outfit(mob target = null, object dresscode = null)
    {
        if (!ishuman(target) && !isobserver(target))
        {
            await tgui_alert(usr, "Invalid mob");
            return null;
        }

        if (!Dm.truthy(dresscode))
            return null;

        bool delete_pocket = false;
        mob_living_carbon_human human_target;
        if (isobserver(target))
            human_target = await target.change_mob_type(typeof(mob_living_carbon_human), delete_old_mob: TRUE) as mob_living_carbon_human;
        else
        {
            human_target = (mob_living_carbon_human)target;
            if (human_target.l_store != null || human_target.r_store != null || human_target.s_store != null) //saves a lot of time for admins and coders alike
            {
                if (Dm.eq(await tgui_alert(usr, "Do you need the items in your pockets?", "Pocket Items", Dm.list("Delete Them", "Drop Them")), "Delete Them"))
                    delete_pocket = true;
            }
        }

        // BLACKBOX_LOG_ADMIN_VERB("Select Equipment"): the blackbox (not translated)
        float includes_flags = delete_pocket ? INCLUDE_POCKETS : NONE;
        foreach (obj_item item in Dm.each_cast<obj_item>(human_target.get_equipped_items(includes_flags)).ToList())
            qdel(item);

        var human_brain = human_target.get_organ_slot(BRAIN) as obj_item_organ_brain;
        await human_brain.destroy_all_skillchips(); // get rid of skillchips to prevent runtimes

        if (!Dm.eq(dresscode, "Naked"))
            await human_target.equipOutfit(dresscode);

        await human_target.regenerate_icons();

        log_admin(Dm.text("[] changed the equipment of [] to [].", key_name(usr), key_name(human_target), dresscode));
        message_admins(span_adminnotice(Dm.text("[] changed the equipment of [] to [].", key_name_admin(usr), ADMIN_LOOKUPFLW(human_target), dresscode)));

        return dresscode;
    }
}

// tg: code/modules/admin/verbs/selectequipment.dm:1  ADMIN_VERB_ONLY_CONTEXT_MENU(select_equipment, R_FUN, "Select Equipment", /mob)
public partial class datum_admin_verb_select_equipment : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_select_equipment), "/datum/admin_verb/select_equipment/proc/__avd_do_verb", "target", VERB_ARG_TYPE_MOB, typeof(mob), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var tgui = await Dm.new_async<datum_select_equipment>(user, structured_args["target"] as mob);
        await tgui.ui_interact(user.mob);
    }
}
