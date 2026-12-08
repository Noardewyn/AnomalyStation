// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/borgpanel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1038): what the window sends is checked (the model and the upgrade must be a real model or upgrade type that the
// window lists, the radio channel one of the default channels, the AI one in the AI list), each act checks the admin's rights
// again, the upgrade list hides the upgrades of other models, and a borg with no cell is refused the charge prompt where tg throws. The type lists the window shows are made once, when it opens.

// tg: code/modules/admin/verbs/borgpanel.dm:1  ADMIN_VERB(borg_panel, R_ADMIN, "Show Borg Panel", ...)
public partial class datum_admin_verb_borg_panel : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_borg_panel), "/datum/admin_verb/borg_panel/proc/__avd_do_verb", "borgo", VERB_ARG_TYPE_MOB, typeof(mob_living_silicon_robot), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var borgo = structured_args["borgo"] as mob_living_silicon_robot;
        if (borgo == null)
            return;
        var borgpanel = Dm.@new<datum_borgpanel>(user.mob, borgo);
        await borgpanel.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/borgpanel.dm:6
public partial class datum_borgpanel : datum
{
    // the types the window lists, made when it opens
    private DmList upgrade_types, model_types;

    // tg: code/modules/admin/verbs/borgpanel.dm:10
    public override async DmTask New(params object[] __extra)
    {
        object to_user = Dm.arg(__extra, 0);
        var to_borg = Dm.arg(__extra, 1) as mob_living_silicon_robot;
        if (to_borg == null)
        {
            qdel(this);
            throw Dm.CRASH("Borg panel is only available for borgs", "code/modules/admin/verbs/borgpanel.dm", 13);
        }
        user = to_user is mob m ? m.client : to_user is client ? to_user : null; // CLIENT_FROM_VAR
        if (user == null)
            throw Dm.CRASH("Borg panel attempted to open to a mob without a client", "code/modules/admin/verbs/borgpanel.dm", 15);
        borg = to_borg;

        // tg: :48  var/static/list/not_shown_upgrades = list(/obj/item/borg/upgrade/hypospray) (a dummy parent for the hypospray upgrades)
        upgrade_types = Dm.list();
        foreach (Type upgradetype in Dm.each<Type>(subtypesof(typeof(obj_item_borg_upgrade))))
        {
            if (upgradetype != typeof(obj_item_borg_upgrade_hypospray) && !Attribute.IsDefined(upgradetype, typeof(DmGeneratedOnlyAttribute), inherit: false))
                upgrade_types.Add(Dm.list(upgradetype));
        }
        model_types = Dm.list();
        foreach (Type model_type in Dm.each<Type>(typesof(typeof(obj_item_robot_model))))
        {
            if (!Attribute.IsDefined(model_type, typeof(DmGeneratedOnlyAttribute), inherit: false))
                model_types.Add(Dm.list(model_type));
        }
        await DmTask.CompletedTask;
    }

    // tg: code/modules/admin/verbs/borgpanel.dm:19
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/verbs/borgpanel.dm:22
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "BorgPanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/borgpanel.dm:28
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList dot = Dm.list();
        if (QDELETED(borg) || borg.model == null)
            return dot;
        dot["borg"] = Dm.list(
            Dm.kv("ref", REF(borg)),
            Dm.kv("name", Dm.text("[]", borg)),
            Dm.kv("emagged", borg.emagged),
            Dm.kv("active_module", Dm.text("[]", borg.model.GetType())),
            Dm.kv("lawupdate", borg.lawupdate),
            Dm.kv("lockdown", borg.lockcharge),
            Dm.kv("scrambledcodes", borg.scrambledcodes));
        DmList upgrades = Dm.list();
        dot["upgrades"] = upgrades;
        foreach (Type upgradetype in Dm.each<Type>(upgrade_types))
        {
            object model_type = Dm.initial(upgradetype, "model_type");
            if (Dm.truthy(model_type) && !Dm.truthy(is_type_in_list(borg.model, model_type as DmList))) // Upgrade requires a different model
                continue;
            bool installed = Dm.locate_type(upgradetype, borg.contents) != null;
            UNTYPED_LIST_ADD(ref upgrades, Dm.list(Dm.kv("name", Dm.initial(upgradetype, "name")), Dm.kv("installed", installed ? TRUE : FALSE), Dm.kv("type", Dm.text("[]", upgradetype))));
        }
        dot["laws"] = borg.laws != null ? borg.laws.get_law_list(include_zeroth: TRUE, render_html: FALSE) : Dm.list();
        DmList channels = Dm.list();
        dot["channels"] = channels;
        var radio = borg.radio as obj_item_radio;
        foreach (object k in Dm.each(GLOB.default_radio_channels))
        {
            if (Dm.eq(k, RADIO_CHANNEL_COMMON))
                continue;
            UNTYPED_LIST_ADD(ref channels, Dm.list(Dm.kv("name", k), Dm.kv("installed", Dm.@in(k, radio?.channels) ? TRUE : FALSE)));
        }
        var cell = borg.cell__obj;
        dot["cell"] = cell != null
            ? Dm.list(Dm.kv("missing", FALSE), Dm.kv("maxcharge", cell.maxcharge), Dm.kv("charge", cell.charge))
            : Dm.list(Dm.kv("missing", TRUE), Dm.kv("maxcharge", 1), Dm.kv("charge", 0));
        DmList modules = Dm.list();
        dot["modules"] = modules;
        foreach (Type model_type in Dm.each<Type>(model_types))
            UNTYPED_LIST_ADD(ref modules, Dm.list(Dm.kv("name", Dm.initial(model_type, "name")), Dm.kv("type", Dm.text("[]", model_type))));
        DmList ais = Dm.list(Dm.list(Dm.kv("name", "None"), Dm.kv("ref", "null"), Dm.kv("connected", borg.connected_ai == null ? TRUE : FALSE)));
        dot["ais"] = ais;
        foreach (mob_living_silicon_ai ai in Dm.each_cast<mob_living_silicon_ai>(GLOB.ai_list))
            UNTYPED_LIST_ADD(ref ais, Dm.list(Dm.kv("name", ai.name), Dm.kv("ref", REF(ai)), Dm.kv("connected", borg.connected_ai == ai ? TRUE : FALSE)));
        return dot;
    }

    // a type the window sent: one of the types it lists
    private static Type listed_type(object text, DmList listed)
    {
        if (text is not string path)
            return null;
        Type type = text2path(path) as Type;
        return type != null && Dm.@in(type, listed) ? type : null;
    }

    // tg: code/modules/admin/verbs/borgpanel.dm:68
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;
        if (!Dm.truthy(check_rights_for(ui.user.client, R_ADMIN)) || QDELETED(borg) || borg.model == null)
            return null;

        switch (Dm.str(action))
        {
            case "set_charge":
            {
                var cell = borg.cell__obj;
                if (cell == null)
                    return null;
                object newcharge = await tgui_input_number(ui.user, "Set new charge", borg.name, cell.charge, cell.maxcharge);
                if (newcharge == null)
                    return null;
                cell = borg.cell__obj; // tg reads borg.cell again after the prompt: the cell may have changed meanwhile
                if (QDELETED(borg) || cell == null)
                    return null;
                cell.charge = Dm.num(newcharge);
                message_admins(Dm.text("[] set the charge of [] to [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg), cell.charge));
                log_silicon(Dm.text("[] set the charge of [] to [].", key_name(user), key_name(borg), cell.charge));
                break;
            }
            case "remove_cell":
                QDEL_NULL(ref borg.cell);
                message_admins(Dm.text("[] deleted the cell of [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                log_silicon(Dm.text("[] deleted the cell of [].", key_name(user), key_name(borg)));
                break;
            case "change_cell":
            {
                DmList cell_types = Dm.list();
                foreach (Type cell_type in Dm.each<Type>(typesof(typeof(obj_item_stock_parts_power_store_cell))))
                {
                    if (!Attribute.IsDefined(cell_type, typeof(DmGeneratedOnlyAttribute), inherit: false))
                        cell_types.Add(Dm.list(cell_type));
                }
                object chosen = await pick_closest_path(null, make_types_fancy(cell_types) as DmList);
                if (!ispath(chosen))
                    chosen = chosen is string chosen_text ? text2path(chosen_text) : chosen;
                if (chosen is Type chosen_type && Dm.@in(chosen_type, cell_types))
                {
                    if (borg.cell != null)
                        QDEL_NULL(ref borg.cell);
                    var new_cell = Dm.@new(chosen_type, borg) as obj_item_stock_parts_power_store_cell;
                    borg.cell = new_cell;
                    new_cell.charge = new_cell.maxcharge;
                    borg.diag_hud_set_borgcell();
                    message_admins(Dm.text("[] changed the cell of [] to [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg), new_cell));
                    log_silicon(Dm.text("[] changed the cell of [] to [].", key_name(user), key_name(borg), new_cell));
                }
                break;
            }
            case "toggle_emagged":
                await borg.SetEmagged(Dm.truthy(borg.emagged) ? FALSE : TRUE);
                if (Dm.truthy(borg.emagged))
                {
                    message_admins(Dm.text("[] emagged [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] emagged [].", key_name(user), key_name(borg)));
                }
                else
                {
                    message_admins(Dm.text("[] un-emagged [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] un-emagged [].", key_name(user), key_name(borg)));
                }
                break;
            case "toggle_lawupdate":
                borg.lawupdate = Dm.truthy(borg.lawupdate) ? FALSE : TRUE;
                if (Dm.truthy(borg.lawupdate))
                {
                    message_admins(Dm.text("[] enabled lawsync on [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] enabled lawsync on [].", key_name(user), key_name(borg)));
                }
                else
                {
                    message_admins(Dm.text("[] disabled lawsync on [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] disabled lawsync on [].", key_name(user), key_name(borg)));
                }
                break;
            case "toggle_lockdown":
                await borg.SetLockdown(Dm.truthy(borg.lockcharge) ? FALSE : TRUE);
                if (Dm.truthy(borg.lockcharge))
                {
                    message_admins(Dm.text("[] locked down [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] locked down [].", key_name(user), key_name(borg)));
                }
                else
                {
                    message_admins(Dm.text("[] released [] from lockdown.", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] released [] from lockdown.", key_name(user), key_name(borg)));
                }
                break;
            case "toggle_scrambledcodes":
                borg.scrambledcodes = Dm.truthy(borg.scrambledcodes) ? FALSE : TRUE;
                if (Dm.truthy(borg.scrambledcodes))
                {
                    message_admins(Dm.text("[] enabled scrambled codes on [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] enabled scrambled codes on [].", key_name(user), key_name(borg)));
                }
                else
                {
                    message_admins(Dm.text("[] disabled scrambled codes on [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] disabled scrambled codes on [].", key_name(user), key_name(borg)));
                }
                break;
            case "rename":
            {
                object new_name = await sanitize_name(await tgui_input_text(user, "What would you like to name this cyborg?", "Cyborg Reclassification", borg.real_name, MAX_NAME_LEN), allow_numbers: TRUE);
                if (!Dm.truthy(new_name))
                    return null;
                message_admins(Dm.text("[] renamed [] to [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg), new_name));
                log_silicon(Dm.text("[] renamed [] to [].", key_name(user), key_name(borg), new_name));
                await borg.fully_replace_character_name(borg.real_name, new_name);
                break;
            }
            case "toggle_upgrade":
            {
                Type upgradepath = listed_type(@params["upgrade"], upgrade_types);
                if (upgradepath == null)
                    break;
                var installedupgrade = Dm.locate_type(upgradepath, borg.upgrades) as obj_item_borg_upgrade;
                if (installedupgrade != null)
                {
                    message_admins(Dm.text("[] removed the [] upgrade from [].", key_name_admin(user), installedupgrade, ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] removed the [] upgrade from [].", key_name(user), installedupgrade, key_name(borg)));
                    qdel(installedupgrade); // see [mob/living/silicon/robot/on_upgrade_deleted()].
                }
                else
                {
                    var upgrade = (obj_item_borg_upgrade)await Dm.new_async(upgradepath, borg);
                    message_admins(Dm.text("[] added the [] borg upgrade to [].", key_name_admin(user), upgrade, ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] added the [] borg upgrade to [].", key_name(user), upgrade, key_name(borg)));
                    if (Dm.truthy(await upgrade.action(borg, ui.user as mob_living)))
                        await borg.add_to_upgrades(upgrade);
                    else
                        qdel(upgrade);
                }
                break;
            }
            case "toggle_radio":
            {
                object channel = @params["channel"];
                var radio = borg.radio as obj_item_radio;
                // tg takes any text: only the radio's own channels, other than the common one, can be toggled
                if (radio == null || channel is not string || Dm.eq(channel, RADIO_CHANNEL_COMMON) || !Dm.truthy(Dm.@in(channel, GLOB.default_radio_channels)))
                    break;
                var keyslot = radio.keyslot as obj_item_encryptionkey;
                if (Dm.truthy(Dm.@in(channel, radio.channels))) // We're removing a channel
                {
                    if (keyslot == null) // There's no encryption key. This shouldn't happen but we can cope
                    {
                        Dm.remove(radio.channels, channel);
                        if (Dm.eq(channel, RADIO_CHANNEL_SYNDICATE))
                            radio.special_channels = Dm.bitand(radio.special_channels, ~RADIO_SPECIAL_SYNDIE);
                        else if (Dm.eq(channel, "CentCom"))
                            radio.special_channels = Dm.bitand(radio.special_channels, ~RADIO_SPECIAL_CENTCOM);
                    }
                    else
                    {
                        Dm.remove(keyslot.channels, channel);
                        if (Dm.eq(channel, RADIO_CHANNEL_SYNDICATE))
                            keyslot.special_channels = Dm.bitand(keyslot.special_channels, ~RADIO_SPECIAL_SYNDIE);
                        else if (Dm.eq(channel, "CentCom"))
                            keyslot.special_channels = Dm.bitand(keyslot.special_channels, ~RADIO_SPECIAL_CENTCOM);
                    }
                    message_admins(Dm.text("[] removed the [] radio channel from [].", key_name_admin(user), channel, ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] removed the [] radio channel from [].", key_name(user), channel, key_name(borg)));
                }
                else // We're adding a channel
                {
                    if (keyslot == null) // Assert that an encryption key exists
                    {
                        keyslot = Dm.@new<obj_item_encryptionkey>();
                        radio.keyslot = keyslot;
                    }
                    keyslot.channels[channel] = 1;
                    if (Dm.eq(channel, RADIO_CHANNEL_SYNDICATE))
                        keyslot.special_channels = Dm.bitor(keyslot.special_channels, RADIO_SPECIAL_SYNDIE);
                    else if (Dm.eq(channel, "CentCom"))
                        keyslot.special_channels = Dm.bitor(keyslot.special_channels, RADIO_SPECIAL_CENTCOM);
                    message_admins(Dm.text("[] added the [] radio channel to [].", key_name_admin(user), channel, ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] added the [] radio channel to [].", key_name(user), channel, key_name(borg)));
                }
                radio.recalculateChannels();
                break;
            }
            case "setmodule":
            {
                Type new_model_path = listed_type(@params["module"], model_types);
                if (new_model_path != null)
                {
                    await borg.model.transform_to(new_model_path);
                    message_admins(Dm.text("[] changed the model of [] to [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg), new_model_path));
                    log_silicon(Dm.text("[] changed the model of [] to [].", key_name(user), key_name(borg), new_model_path));
                }
                break;
            }
            case "slavetoai":
            {
                var newai = locate_ref_in(@params["slavetoai"], GLOB.ai_list) as mob_living_silicon_ai;
                if (newai != null && newai != borg.connected_ai)
                {
                    borg.notify_ai(AI_NOTIFICATION_CYBORG_DISCONNECTED);
                    if (Dm.truthy(borg.shell))
                        await borg.undeploy();
                    await borg.set_connected_ai(newai);
                    borg.notify_ai(TRUE);
                    message_admins(Dm.text("[] slaved [] to the AI [].", key_name_admin(user), ADMIN_LOOKUPFLW(borg), ADMIN_LOOKUPFLW(newai)));
                    log_silicon(Dm.text("[] slaved [] to the AI [].", key_name(user), key_name(borg), key_name(newai)));
                }
                else if (Dm.eq(@params["slavetoai"], "null"))
                {
                    borg.notify_ai(AI_NOTIFICATION_CYBORG_DISCONNECTED);
                    if (Dm.truthy(borg.shell))
                        await borg.undeploy();
                    await borg.set_connected_ai(null);
                    message_admins(Dm.text("[] freed [] from being slaved to an AI.", key_name_admin(user), ADMIN_LOOKUPFLW(borg)));
                    log_silicon(Dm.text("[] freed [] from being slaved to an AI.", key_name(user), key_name(borg)));
                }
                if (Dm.truthy(borg.lawupdate))
                    await borg.lawsync();
                break;
            }
        }

        return TRUE;
    }
}
