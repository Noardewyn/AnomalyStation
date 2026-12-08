// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/lawpanel.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. DEVIATION(DV1038): what the window sends is checked (the silicon must be one of the silicons in the world; a law's text must be
// text; a move direction other than up or down is refused where tg crashes). BLACKBOX_LOG_ADMIN_VERB: the blackbox (not translated).

// tg: code/modules/admin/verbs/lawpanel.dm:1  ADMIN_VERB(law_panel, R_ADMIN, "Law Panel", ...)
public partial class datum_admin_verb_law_panel : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!isobserver(user.mob) && Dm.truthy(SSticker.HasRoundStarted()))
            message_admins(Dm.text("[] checked AI laws via the Law Panel.", key_name_admin(user)));
        var tgui = Dm.@new<datum_law_panel>();
        await tgui.ui_interact(user.mob);
    }
}

// tg: code/modules/admin/verbs/lawpanel.dm:8
public partial class datum_law_panel : datum
{
    // tg: code/__DEFINES/robots.dm:4  #define LAW_ZEROTH, LAW_INHERENT, LAW_SUPPLIED, LAW_HACKED
    private const string LAW_ZEROTH = "zeroth";
    private const string LAW_INHERENT = "inherent";
    private const string LAW_SUPPLIED = "supplied";
    private const string LAW_HACKED = "hacked";

    // tg: code/modules/admin/verbs/lawpanel.dm:10
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "Lawpanel");
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:16
    public override object ui_state(mob user = null)
    {
        return ADMIN_STATE(R_ADMIN);
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:19
    public override void ui_close(mob user = null)
    {
        qdel(this);
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:22
    public virtual async DmTask<object> add_law_helper(mob user = null, mob_living_silicon borgo = null)
    {
        DmList lawtypes = Dm.list(LAW_ZEROTH, LAW_HACKED, LAW_INHERENT, LAW_SUPPLIED); // in order of priority
        object lawtype = await tgui_input_list(user, "Select law type", "Law type", lawtypes);
        if (lawtype == null)
            return FALSE;
        object lawtext = await tgui_input_text(user, "Input law text", "Law text"); // admin verb so no max length and also any user-level input is config based already so ehhhh
        if (!Dm.truthy(lawtext))
            return FALSE;
        if (QDELETED(this) || QDELETED(borgo))
            return null;

        switch (Dm.str(lawtype))
        {
            case LAW_ZEROTH:
                if (Dm.truthy(borgo.laws.zeroth) || Dm.truthy(borgo.laws.zeroth_borg))
                {
                    object zero_override_alert = await tgui_alert(user, "This silicon already has a zeroth law, this will override their existing one. Are you sure?", "Zeroth law override", Dm.list("Yes", "No"));
                    if (!Dm.eq(zero_override_alert, "Yes") || QDELETED(this) || QDELETED(borgo))
                        return FALSE;
                }
                borgo.laws.set_zeroth_law(lawtext);
                borgo.laws.protected_zeroth = TRUE;
                break;
            case LAW_HACKED:
                borgo.laws.add_hacked_law(lawtext);
                break;
            case LAW_INHERENT:
                borgo.laws.add_inherent_law(lawtext);
                break;
            case LAW_SUPPLIED:
                borgo.laws.add_supplied_law(lawtext); // Just goes to the end of the list
                break;
        }

        log_law_change(user as mob, Dm.text("added law to [] (type: [], text: [])", key_name(borgo), lawtype, lawtext));
        log_admin(Dm.text("[] has UPLOADED a [] law to [] stating: []", key_name(user), lawtype, key_name(borgo), lawtext));
        message_admins(Dm.text("[] has UPLOADED a [] law to [] stating: []", key_name(user), lawtype, key_name(borgo), lawtext));
        return TRUE;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:55
    public virtual object move_law_helper(mob user = null, mob_living_silicon borgo = null, object direction = null, object law = null)
    {
        DmList relevant_laws = borgo.laws.inherent;
        float lawindex = law is string ? relevant_laws.Find(law) : 0;
        if (!Dm.truthy(lawindex))
        {
            to_chat(user, span_danger("Something went wrong, we couldn't move that law."));
            return FALSE;
        }

        switch (Dm.str(direction))
        {
            case "up":
                if (lawindex == length(relevant_laws)) // Already at the top? Sanity
                {
                    to_chat(user, span_danger("Something went wrong, we couldn't move that law."));
                    return FALSE;
                }
                relevant_laws.Swap(lawindex + 1, lawindex);
                break;
            case "down":
                if (lawindex == 1) // Already at the bottom? Sanity
                {
                    to_chat(user, span_danger("Something went wrong, we couldn't move that law."));
                    return FALSE;
                }
                relevant_laws.Swap(lawindex - 1, lawindex);
                break;
            default:
                return FALSE; // tg: CRASH("Invalid direction ([direction]) passed to move_law_helper.")
        }

        log_law_change(user as mob, Dm.text("moved law for [] (type: [], law: [], direction: [])", key_name(borgo), LAW_INHERENT, law, direction));
        log_admin(Dm.text("[] has MOVED a [] law for [] []. LAW: []", key_name(user), LAW_INHERENT, key_name(borgo), direction, law));
        message_admins(Dm.text("[] has MOVED a [] law for [] []. LAW: []", key_name(user), LAW_INHERENT, key_name(borgo), direction, law));
        return TRUE;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:83
    public virtual async DmTask<object> edit_law_text_helper(mob user = null, mob_living_silicon borgo = null, object lawtype = null, object oldlaw = null)
    {
        if (oldlaw is not string)
            return FALSE;
        object newlaw = await tgui_input_text(user, "Edit this law's text.", "Edit law", oldlaw);
        if (!Dm.truthy(newlaw) || QDELETED(this) || QDELETED(borgo))
            return FALSE;

        DmList relevant_laws = null;
        switch (lawtype as string)
        {
            case LAW_INHERENT:
                relevant_laws = borgo.laws.inherent;
                break;
            case LAW_SUPPLIED:
                relevant_laws = borgo.laws.supplied;
                break;
            case LAW_HACKED:
                relevant_laws = borgo.laws.hacked;
                break;
            case LAW_ZEROTH:
                borgo.laws.set_zeroth_law(newlaw);
                borgo.laws.protected_zeroth = TRUE;
                break;
            default:
                return FALSE;
        }

        if (!Dm.eq(lawtype, LAW_ZEROTH))
        {
            float lawindex = relevant_laws.Find(oldlaw);
            if (!Dm.truthy(lawindex))
            {
                to_chat(user, span_danger("Something went wrong, we couldn't edit that law."));
                return FALSE;
            }
            relevant_laws[lawindex] = newlaw;
        }

        log_law_change(user as mob, Dm.text("edited law for [] (type: [], old: [], new: [])", key_name(borgo), lawtype, oldlaw, newlaw));
        log_admin(Dm.text("[] has EDITED [] [] law. OLD LAW: [] NEW LAW: []", key_name(user), key_name(borgo), lawtype, oldlaw, newlaw));
        message_admins(Dm.text("[] has EDITED a [] law on []", key_name(user), lawtype, key_name(borgo)));
        return TRUE;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:117
    public virtual object remove_law_helper(mob user = null, mob_living_silicon borgo = null, object lawtype = null, object law = null)
    {
        switch (lawtype as string)
        {
            case LAW_INHERENT:
                borgo.laws.remove_inherent_law(law);
                break;
            case LAW_SUPPLIED:
                borgo.laws.remove_supplied_law(law);
                break;
            case LAW_HACKED:
                borgo.laws.remove_hacked_law(law);
                break;
            case LAW_ZEROTH:
                borgo.laws.clear_zeroth_law(force: TRUE);
                break;
            default:
                return FALSE;
        }

        log_law_change(user as mob, Dm.text("removed law from [] (type: [], text: [])", key_name(borgo), lawtype, law));
        log_admin(Dm.text("[] has REMOVED a law from []. LAW: []", key_name(user), key_name(borgo), law));
        message_admins(Dm.text("[] has REMOVED a law from []. LAW: []", key_name(user), key_name(borgo), law));
        return TRUE;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:135
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        mob user = ui.user;
        if (!Dm.truthy(check_rights_for(user.client, R_ADMIN)))
        {
            qdel(this);
            return FALSE;
        }

        mob_living_silicon borgo = null;
        if (Dm.truthy(@params["ref"]))
        {
            borgo = locate_ref_in(@params["ref"], GLOB.silicon_mobs) as mob_living_silicon;
            if (QDELETED(borgo))
            {
                to_chat(user, span_danger("That cyborg is invalid."));
                return TRUE;
            }
        }
        else if (!Dm.eq(action, "lawchange_logs"))
            return TRUE; // tg runs on with no silicon; every other act needs one

        switch (Dm.str(action))
        {
            case "lawchange_logs":
                await (user.client?.holder?.list_law_changes(user) ?? DmTask.CompletedTask);
                return FALSE;

            case "force_state_laws":
                borgo.statelaws();
                return FALSE;

            case "announce_law_changes":
                await borgo.show_laws();
                return FALSE;

            case "laws_updated_alert":
                borgo.announce_law_change();
                return FALSE;

            case "give_law_datum":
                borgo.make_laws();
                return TRUE;

            case "add_law":
                dot = await add_law_helper(user, borgo);
                break;

            case "remove_law":
                dot = remove_law_helper(user, borgo, @params["lawtype"], @params["law"]);
                break;

            case "move_law":
                dot = move_law_helper(user, borgo, @params["direction"], @params["law"]);
                break;

            case "edit_law_text":
                dot = await edit_law_text_helper(user, borgo, @params["lawtype"], @params["law"]);
                break;
        }

        if (Dm.truthy(dot) && !QDELETED(borgo))
        {
            // One of our functions successfully changed a law
            // If it was an AI with connected borgs, we should sync
            await borgo.try_sync_laws();
        }
        return dot;
    }

    // tg: code/modules/admin/verbs/lawpanel.dm:190
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        // Iterating over all silicons in existence every UI update is not exactly ideal,
        // but considering this is an admin only UI, I'm considering it okay purely for better UX.
        DmList data = Dm.list();

        DmList all_silicons = Dm.list();
        foreach (mob_living_silicon borgo in Dm.each_cast<mob_living_silicon>(GLOB.silicon_mobs))
        {
            DmList borg_information = Dm.list();

            if (borgo is mob_living_silicon_robot cyborg)
            {
                if (Dm.truthy(cyborg.shell))
                    continue;

                borg_information["master_ai"] = cyborg.connected_ai?.real_name;
                borg_information["borg_synced"] = cyborg.lawupdate;
                borg_information["borg_type"] = "Cyborg";
            }
            else if (isAI(borgo))
                borg_information["borg_type"] = "AI";
            else if (ispAI(borgo))
                borg_information["borg_type"] = "PAI";
            else
                borg_information["borg_type"] = "Unknown";

            borg_information["borg_name"] = borgo.real_name;
            borg_information["ref"] = REF(borgo);

            datum_ai_laws lawset = borgo.laws;
            if (lawset == null)
            {
                // Whoopsie something wrong wrong this isn't supposed to happen
                borg_information["laws"] = null;
            }
            else
            {
                DmList borg_laws = Dm.list();
                // zeroth law on top
                if (Dm.truthy(lawset.zeroth) || Dm.truthy(lawset.zeroth_borg))
                    UNTYPED_LIST_ADD(ref borg_laws, Dm.list(Dm.kv("lawtype", LAW_ZEROTH), Dm.kv("law", Dm.truthy(lawset.zeroth) ? lawset.zeroth : lawset.zeroth_borg), Dm.kv("num", 0)));
                // then goes hacked
                foreach (object law in Dm.each(lawset.hacked))
                    UNTYPED_LIST_ADD(ref borg_laws, Dm.list(Dm.kv("lawtype", LAW_HACKED), Dm.kv("law", law), Dm.kv("num", -1)));
                // normie laws
                float lawnum = 1;
                foreach (object law in Dm.each(lawset.inherent))
                {
                    UNTYPED_LIST_ADD(ref borg_laws, Dm.list(Dm.kv("lawtype", LAW_INHERENT), Dm.kv("law", law), Dm.kv("num", lawnum)));
                    lawnum += 1;
                }
                foreach (object law in Dm.each(lawset.supplied))
                {
                    if (Dm.truthy(law)) // Supplied is full of a bunch of empties
                        UNTYPED_LIST_ADD(ref borg_laws, Dm.list(Dm.kv("lawtype", LAW_SUPPLIED), Dm.kv("law", law), Dm.kv("num", lawnum)));
                    lawnum += 1;
                }

                borg_information["laws"] = borg_laws;
            }

            UNTYPED_LIST_ADD(ref all_silicons, borg_information);
        }

        data["all_silicons"] = all_silicons;
        return data;
    }
}
