// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/view_variables/topic.dm, topic_basic.dm and topic_list.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The href_list comes from the client's View Variables window (datum_vv_panel.ui_act, DV912). Deferred: the component and
// element links and Call Proc need the proc call's argument prompt (callproc, AD13).

public partial class client
{
    //DO NOT ADD MORE TO THIS FILE.
    //Use vv_do_topic() for datums!
    // tg: code/modules/admin/view_variables/topic.dm:3
    public virtual async DmTask view_var_Topic(object href, DmList href_list, object hsrc)
    {
        if (!Dm.truthy(check_rights_for(this, R_VAREDIT)) || !holder.CheckAdminHref(href, href_list))
            return;
        object target = Dm.locate_ref(href_list[VV_HK_TARGET]); // GET_VV_TARGET
        await vv_do_basic(target, href_list, href);
        if (target is datum D)
            await D.vv_do_topic(href_list);
        else if (Dm.islist(target))
            await vv_do_list((DmList)target, href_list);
        if (Dm.truthy(href_list["Vars"]))
        {
            object vars_target = Dm.locate_ref(href_list["Vars"]);
            if (Dm.truthy(href_list["special_varname"])) // Some special vars can't be located even if you have their ref, you have to use this instead
                vars_target = Dm.get_var(vars_target, Dm.str(href_list["special_varname"]));
            await debug_variables(vars_target);
        }

        // topic.dm:20 (href_list["rename"]) is not translated: no page in tg sends it any more (the atom header's name link is
        // VV_HK_AUTO_RENAME, atom_vv.dm:178).
        if (Dm.truthy(href_list["rotatedatum"]))
        {
            var A = Dm.locate_ref(href_list["rotatedatum"]) as atom;
            if (A == null)
            {
                to_chat(usr, "This can only be done to instances of type /atom", confidential: TRUE);
                return;
            }
            switch (href_list["rotatedir"])
            {
                case "right":
                    await A.setDir(Dm.turn(A.dir, -45));
                    break;
                case "left":
                    await A.setDir(Dm.turn(A.dir, 45));
                    break;
            }
            await vv_update_display(A, "dir", dir2text(A.dir));
        }
        else if (Dm.truthy(href_list["adjustDamage"]) && Dm.truthy(href_list["mobToDamage"]))
        {
            var L = Dm.locate_ref(href_list["mobToDamage"]) as mob_living;
            if (L == null || !Dm.@in(L, GLOB.mob_list))
                return;

            object Text = href_list["adjustDamage"];

            // DEVIATION(DV340): input(...) as num|null is tgui's number prompt, any number as BYOND's
            object amount = await tgui_input_number(usr, "Deal how much damage to mob? (Negative values here heal)", Dm.text("Adjust []loss", Text), 0, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);

            if (amount == null)
                return;

            if (!Dm.truthy(L))
            {
                to_chat(usr, "Mob doesn't exist anymore", confidential: TRUE);
                return;
            }

            object newamt;
            switch (Text)
            {
                case "brute":
                    await L.adjust_brute_loss(amount, forced: TRUE);
                    newamt = L.get_brute_loss();
                    break;
                case "fire":
                    await L.adjust_fire_loss(amount, forced: TRUE);
                    newamt = L.get_fire_loss();
                    break;
                case "toxin":
                    await L.adjust_tox_loss(amount, forced: TRUE);
                    newamt = L.get_tox_loss();
                    break;
                case "oxygen":
                    await L.adjust_oxy_loss(amount, forced: TRUE);
                    newamt = L.get_oxy_loss();
                    break;
                case "brain":
                    await L.adjust_organ_loss(ORGAN_SLOT_BRAIN, amount);
                    newamt = L.get_organ_loss(ORGAN_SLOT_BRAIN);
                    break;
                case "stamina":
                    await L.adjust_stamina_loss(amount, forced: TRUE);
                    newamt = L.get_stamina_loss();
                    break;
                default:
                    to_chat(usr, Dm.text("You caused an error. DEBUG: Text:[] Mob:[]", Text, L), confidential: TRUE);
                    return;
            }

            if (!Dm.eq(amount, 0))
            {
                string log_msg = Dm.text("[] dealt [] amount of [] damage to []", key_name(usr), amount, Text, key_name(L));
                message_admins(Dm.text("[] dealt [] amount of [] damage to []", key_name(usr), amount, Text, ADMIN_LOOKUPFLW(L)));
                log_admin(log_msg);
                admin_ticket_log(L, Dm.text("<font color='blue'>[]</font>", log_msg));
                await vv_update_display(L, Text, Dm.text("[]", newamt));
            }
        }
        else if (Dm.truthy(href_list["item_to_tweak"]) && Dm.truthy(href_list["var_tweak"]))
        {
            var editing = Dm.locate_ref(href_list["item_to_tweak"]) as obj_item;
            if (editing == null || QDELING(editing))
                return;

            object existing_val = -1;
            switch (href_list["var_tweak"])
            {
                case "damtype":
                    existing_val = editing.damtype;
                    break;
                case "force":
                    existing_val = editing.force;
                    break;
                case "wound":
                    existing_val = editing.wound_bonus;
                    break;
                case "bare wound":
                    existing_val = editing.exposed_wound_bonus;
                    break;
                default:
                    CRASH(Dm.text("Invalid var_tweak passed to item vv set var: []", href_list["var_tweak"]));
                    return;
            }

            object new_val;
            // DEVIATION(DV340): BYOND's input() prompts are tgui's list and number prompts
            if (Dm.eq(href_list["var_tweak"], "damtype"))
                new_val = await tgui_input_list(usr, Dm.text("Enter the new damage type for []", editing), "Set Damtype", Dm.list(BRUTE, BURN, TOX, OXY, STAMINA, BRAIN), existing_val);
            else
                new_val = await tgui_input_number(usr, Dm.text("Enter the new value for []'s []", editing, href_list["var_tweak"]), Dm.text("Set []", href_list["var_tweak"]), existing_val, SHORT_REAL_LIMIT, -SHORT_REAL_LIMIT, round_value: FALSE);
            if (new_val == null || Dm.eq(new_val, existing_val) || QDELETED(editing) || !Dm.truthy(check_rights(R_VAREDIT)))
                return;

            switch (href_list["var_tweak"])
            {
                case "damtype":
                    editing.damtype = Dm.str(new_val);
                    break;
                case "force":
                    editing.force = Dm.num(new_val);
                    break;
                case "wound":
                    editing.wound_bonus = Dm.num(new_val);
                    break;
                case "bare wound":
                    editing.exposed_wound_bonus = Dm.num(new_val);
                    break;
            }

            message_admins(Dm.text("[] set []'s [] to [] (was [])", key_name(usr), editing, href_list["var_tweak"], new_val, existing_val));
            log_admin(Dm.text("[] set []'s [] to [] (was [])", key_name(usr), editing, href_list["var_tweak"], new_val, existing_val));
            await vv_update_display(editing, href_list["var_tweak"], Dm.istext(new_val) ? Dm.uppertext(new_val) : new_val);
        }

        //Finally, refresh if something modified the list.
        if (Dm.truthy(href_list["datumrefresh"]))
        {
            object DAT = Dm.locate_ref(href_list["datumrefresh"]);
            if (DAT is datum || DAT is client || Dm.islist(DAT))
                await debug_variables(DAT);
        }
    }

    //Not using datum.vv_do_topic for very basic/low level debug things, incase the datum's vv_do_topic is runtiming/whatnot.
    // tg: code/modules/admin/view_variables/topic_basic.dm:2
    public virtual async DmTask vv_do_basic(object target, DmList href_list, object href = null)
    {
        object target_var = href_list[VV_HK_VARNAME]; // GET_VV_VAR_TARGET
        if (Dm.truthy(check_rights(R_VAREDIT)))
        {
            if (Dm.truthy(target_var))
            {
                if (Dm.truthy(href_list[VV_HK_BASIC_EDIT]))
                {
                    if (!Dm.truthy(await modify_variables(target as datum, target_var, 1)))
                        return;
                    switch (target_var)
                    {
                        case "name":
                            await vv_update_display(target, "name", Dm.text("[]", target));
                            break;
                        case "dir":
                            if (target is atom A)
                                await vv_update_display(target, "dir", dir2text(A.dir) ?? (object)A.dir);
                            break;
                        case "ckey":
                            if (target is mob_living L)
                                await vv_update_display(target, "ckey", L.ckey ?? "No ckey");
                            break;
                        case "real_name":
                            if (target is mob_living L2)
                                await vv_update_display(target, "real_name", L2.real_name ?? "No real name");
                            break;
                    }
                }

                if (Dm.truthy(href_list[VV_HK_BASIC_CHANGE]))
                    await modify_variables(target as datum, target_var, 0);
                if (Dm.truthy(href_list[VV_HK_BASIC_MASSEDIT]))
                    await cmd_mass_modify_object_variables(target as datum, target_var);
            }
        }
        if (Dm.truthy(check_rights(R_ADMIN, FALSE)))
        {
            if (Dm.truthy(href_list[VV_HK_EXPOSE]))
            {
                DmList value = await vv_get_value(VV_CLIENT);
                if (!Dm.eq(value["class"], VV_CLIENT))
                    return;
                var C = value["value"] as client;
                if (C == null)
                    return;
                if (!Dm.truthy(target))
                {
                    to_chat(usr, span_warning(Dm.text("The object you tried to expose to [] no longer exists (nulled or hard-deled)", C)), confidential: TRUE);
                    return;
                }
                message_admins(Dm.text("[] Showed [] a VV window", key_name_admin(usr), key_name_admin(C)));
                log_admin(Dm.text("Admin [] Showed [] a VV window of a []", key_name(usr), key_name(C), target));
                to_chat(C, Dm.text("[] has granted you access to view a View Variables window", Dm.truthy(holder.fakekey) ? "an Administrator" : Dm.text("[]", usr.client.key)), confidential: TRUE);
                await C.debug_variables(target);
            }
        }
        if (Dm.truthy(check_rights(R_DEBUG)))
        {
            if (Dm.truthy(href_list[VV_HK_DELETE]))
            {
                await usr.client.admin_delete(target as datum);
                if (isturf(target)) // show the turf that took its place
                {
                    await usr.client.debug_variables(turf.dm_identity(target as datum)); // a changed turf is a new object in the port (TURF-IDENTITY)
                    return;
                }
            }
        }

        if (Dm.truthy(href_list[VV_HK_MARK]))
            await usr.client.mark_datum(target as datum);
        if (Dm.truthy(href_list[VV_HK_TAG]))
            usr.client.tag_datum(target as datum);
        if (Dm.truthy(href_list[VV_HK_ADDCOMPONENT]) || Dm.truthy(href_list[VV_HK_REMOVECOMPONENT]) || Dm.truthy(href_list[VV_HK_MASS_REMOVECOMPONENT]))
            Dm.Deferred("code/modules/admin/view_variables/topic_basic.dm:55", "adding and removing components and elements: their argument prompt is the proc call's (get_callproc_args, AD13)");
        if (Dm.truthy(href_list[VV_HK_MODIFY_GREYSCALE]))
        {
            if (!Dm.truthy(check_rights(NONE)))
                return;
            var menu = await Dm.new_async<datum_greyscale_modify_menu>(target, usr, SSgreyscale.configurations, null, null, TRUE);
            await menu.ui_interact(usr);
        }

        if (Dm.truthy(href_list[VV_HK_CALLPROC]))
            Dm.Deferred("code/modules/admin/view_variables/topic_basic.dm:144", "Call Proc (the call_proc_datum verb, callproc.dm) comes with the proc call consoles (AD13)");
    }

    //LISTS - CAN NOT DO VV_DO_TOPIC BECAUSE LISTS AREN'T DATUMS :(
    // tg: code/modules/admin/view_variables/topic_list.dm:2
    public virtual async DmTask vv_do_list(DmList target, DmList href_list)
    {
        object target_index = Dm.text2num(href_list[VV_HK_VARNAME]); // text2num(GET_VV_VAR_TARGET)
        if (Dm.truthy(check_rights(R_VAREDIT)))
        {
            if (Dm.truthy(target_index))
            {
                if (Dm.truthy(href_list[VV_HK_LIST_EDIT]))
                    await mod_list(target, null, "list", "contents", target_index, autodetect_class: TRUE);
                if (Dm.truthy(href_list[VV_HK_LIST_CHANGE]))
                    await mod_list(target, null, "list", "contents", target_index, autodetect_class: FALSE);
                if (Dm.truthy(href_list[VV_HK_LIST_REMOVE]))
                {
                    object variable = target[target_index];
                    object prompt = await tgui_alert(usr, Dm.text("Do you want to remove item number [] from list?", target_index), "Confirm", Dm.list("Yes", "No"));
                    if (!Dm.eq(prompt, "Yes"))
                        return;
                    target.Cut(Dm.num(target_index), Dm.num(target_index) + 1);
                    log_world(Dm.text("### ListVarEdit by []: /list's contents: REMOVED=[]", this, html_encode(Dm.text("[]", variable))));
                    log_admin(Dm.text("[] modified list's contents: REMOVED=[]", key_name(this), variable));
                    message_admins(Dm.text("[] modified list's contents: REMOVED=[]", key_name_admin(this), variable));
                }
            }
            if (Dm.truthy(href_list[VV_HK_LIST_ADD]))
                await mod_list_add(target, null, "list", "contents");
            if (Dm.truthy(href_list[VV_HK_LIST_ERASE_DUPES]))
            {
                unique_list_in_place(target);
                log_world(Dm.text("### ListVarEdit by []: /list contents: CLEAR DUPES", this));
                log_admin(Dm.text("[] modified list's contents: CLEAR DUPES", key_name(this)));
                message_admins(Dm.text("[] modified list's contents: CLEAR DUPES", key_name_admin(this)));
            }
            if (Dm.truthy(href_list[VV_HK_LIST_ERASE_NULLS]))
            {
                list_clear_nulls(target);
                log_world(Dm.text("### ListVarEdit by []: /list contents: CLEAR NULLS", this));
                log_admin(Dm.text("[] modified list's contents: CLEAR NULLS", key_name(this)));
                message_admins(Dm.text("[] modified list's contents: CLEAR NULLS", key_name_admin(this)));
            }
            if (Dm.truthy(href_list[VV_HK_LIST_SET_LENGTH]))
            {
                DmList value = await vv_get_value(VV_NUM);
                if (!Dm.eq(value["class"], VV_NUM) || Dm.num(value["value"]) > Dm.max(50000, Dm.length(target))) //safety - would rather someone not put an extra 0 and erase the server's memory lmao.
                    return;
                target.len = Dm.num(value["value"]);
                log_world(Dm.text("### ListVarEdit by []: /list len: []", this, Dm.length(target)));
                log_admin(Dm.text("[] modified list's len: []", key_name(this), Dm.length(target)));
                message_admins(Dm.text("[] modified list's len: []", key_name_admin(this), Dm.length(target)));
            }
            if (Dm.truthy(href_list[VV_HK_LIST_SHUFFLE]))
            {
                shuffle_inplace(target);
                log_world(Dm.text("### ListVarEdit by []: /list contents: SHUFFLE", this));
                log_admin(Dm.text("[] modified list's contents: SHUFFLE", key_name(this)));
                message_admins(Dm.text("[] modified list's contents: SHUFFLE", key_name_admin(this)));
            }
        }
    }
}
