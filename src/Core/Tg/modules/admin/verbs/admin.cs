// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/admin.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only show_tip, announce, drop_everything, cmd_admin_mute and the playtime verbs (Player Playtime, cmd_show_exp_panel,
// toggle_exempt_status); the rest of the file (UnPrison, the immersion helpers and the other admin verbs) comes with its own verbs.
// BYOND's input(...) as message|null is tgui's multiline text prompt (DV217), raw as BYOND's input() returns it (encode = FALSE).
// BLACKBOX_LOG_ADMIN_VERB at the end of each verb below: the blackbox (not translated).

// tg: code/modules/admin/verbs/admin.dm:1  ADMIN_VERB(show_tip, R_ADMIN, "Show Tip", "Sends a tip to all players.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_show_tip : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object input = await tgui_input_text(user, "Please specify your tip that you want to send to the players.", "Tip", "", multiline: TRUE, encode: FALSE);
        if (!Dm.truthy(input))
            return;

        if (SSticker == null)
            return;

        // If we've already tipped, then send it straight away.
        if (Dm.truthy(SSticker.tipped))
            send_tip_of_the_round(world, input);
        else
            SSticker.selected_tip = input;

        message_admins(Dm.text("[] sent a tip of the round.", key_name_admin(user)));
        log_admin(Dm.text("[] sent \"[]\" as the Tip of the Round.", key_name(user), input));
    }
}

// tg: code/modules/admin/verbs/admin.dm:19  ADMIN_VERB(announce, R_ADMIN, "Announce", "Announce your desires to the world.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_announce : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object message = await tgui_input_text(user, "Global message to send:", "Admin Announce", multiline: TRUE, encode: FALSE);
        if (!Dm.truthy(message))
            return;

        if (!Dm.truthy(user.holder.check_for_rights(R_SERVER)))
            message = adminscrub(message, 500);
        send_ooc_announcement(message, Dm.text("From []", Dm.truthy(user.holder.fakekey) ? "Administrator" : user.key));
        log_admin(Dm.text("Announce: [] : []", key_name(user), message));
    }
}

// tg: code/modules/admin/verbs/admin.dm:153  ADMIN_VERB(drop_everything, R_ADMIN, "Drop Everything", ...)
public partial class datum_admin_verb_drop_everything : datum_admin_verb
{
    public override void __avd_register_args()
    {
        ____register_verb_arg(typeof(datum_admin_verb_drop_everything), "/datum/admin_verb/drop_everything/proc/__avd_do_verb", "dropee", VERB_ARG_TYPE_MOB, typeof(mob_living), VERB_ARG_SOURCE_WORLD);
    }

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        var dropee = structured_args["dropee"] as mob_living;
        object confirm = await tgui_alert(user, Dm.text("Make [] drop everything?", dropee), "Message", Dm.list("Yes", "No"));
        if (!Dm.eq(confirm, "Yes"))
            return;

        await dropee.drop_everything(del_on_drop: FALSE, force: TRUE, del_if_nodrop: TRUE);
        await dropee.regenerate_icons();

        log_admin(Dm.text("[] made [] drop everything!", key_name(user), key_name(dropee)));
        string msg = Dm.text("[] made [] drop everything!", key_name_admin(user), ADMIN_LOOKUPFLW(dropee));
        message_admins(msg);
        admin_ticket_log(dropee, msg);
    }
}

public static partial class GlobalProcs
{
    // tg: code/modules/admin/verbs/admin.dm:168
    public static void cmd_admin_mute(object whom = null, float? mute_type = null, float? automute = null)
    {
        automute ??= 0;
        if (!Dm.truthy(whom))
            return;

        string muteunmute;
        string mute_string;
        string feedback_string;
        switch ((int?)mute_type)
        {
            case MUTE_IC:
                mute_string = "IC (say and emote)";
                feedback_string = "IC";
                break;
            case MUTE_OOC:
                mute_string = "OOC";
                feedback_string = "OOC";
                break;
            case MUTE_PRAY:
                mute_string = "pray";
                feedback_string = "Pray";
                break;
            case MUTE_ADMINHELP:
                mute_string = "adminhelp, admin PM and ASAY";
                feedback_string = "Adminhelp";
                break;
            case MUTE_DEADCHAT:
                mute_string = "deadchat and DSAY";
                feedback_string = "Deadchat";
                break;
            case MUTE_INTERNET_REQUEST:
                mute_string = "internet sound requests";
                feedback_string = "Internet Sound Requests";
                break;
            case MUTE_ALL:
                mute_string = "everything";
                feedback_string = "Everything";
                break;
            default:
                return;
        }

        client C;
        if (istype(whom, typeof(client)))
            C = (client)whom;
        else if (istext(whom))
            C = GLOB.directory[whom] as client;
        else
            return;

        datum_preferences P;
        if (C != null)
            P = C.prefs;
        else
            P = GLOB.preferences_datums[whom] as datum_preferences;
        if (P == null)
            return;

        if (Dm.truthy(automute))
        {
            if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_automute_on))))
                return;
        }
        else
        {
            if (!Dm.truthy(check_rights()))
                return;
        }

        if (Dm.truthy(automute))
        {
            muteunmute = "auto-muted";
            Dm.combine(ref P.muted, mute_type.Value);
            log_admin(Dm.text("SPAM AUTOMUTE: [] [] from []", muteunmute, key_name(whom), mute_string));
            message_admins(Dm.text("SPAM AUTOMUTE: [] [] from [].", muteunmute, key_name_admin(whom), mute_string));
            if (C != null)
                to_chat(C, Dm.text("You have been [] from [] by the SPAM AUTOMUTE system. Contact an admin.", muteunmute, mute_string), confidential: TRUE);
            SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list(Dm.text("Auto Mute []", feedback_string), "1")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
            return;
        }

        if (Dm.truthy(Dm.bitand(P.muted, mute_type.Value)))
        {
            muteunmute = "unmuted";
            Dm.mask(ref P.muted, ~(int)mute_type.Value & MUTE_ALL);
        }
        else
        {
            muteunmute = "muted";
            Dm.combine(ref P.muted, mute_type.Value);
        }

        log_admin(Dm.text("[] has [] [] from []", key_name(usr), muteunmute, key_name(whom), mute_string));
        message_admins(Dm.text("[] has [] [] from [].", key_name_admin(usr), muteunmute, key_name_admin(whom), mute_string));
        if (C != null)
            to_chat(C, Dm.text("You have been [] from [] by [].", muteunmute, mute_string, key_name(usr, include_name: FALSE)), confidential: TRUE);
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list(Dm.text("Mute []", feedback_string), Dm.text("[]", Dm.bitand(P.muted, mute_type.Value)))); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/admin.dm:41  ADMIN_VERB(cmd_admin_check_player_exp, R_ADMIN, "Player Playtime", "View player playtime.", ADMIN_CATEGORY_MAIN)
public partial class datum_admin_verb_cmd_admin_check_player_exp : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
        {
            to_chat(user, span_warning("Tracking is disabled in the server configuration file."), confidential: TRUE);
            return;
        }

        DmList msg = Dm.list();
        msg.Add("<html><head><meta http-equiv='Content-Type' content='text/html; charset=UTF-8'><title>Playtime Report</title></head><body>Playtime:<BR><UL>");
        foreach (client client in Dm.each<client>(sort_list(GLOB.clients, "/proc/" + nameof(GlobalProcs.cmp_playtime_asc))))
            msg.Add(Dm.text("<LI> [] []: <A href='byond://?_src_=holder;[];getplaytimewindow=[]'>", ADMIN_PP(client.mob), key_name_admin(client), HrefToken(), REF(client.mob)) + client.get_exp_living() + "</a></LI>");
        msg.Add("</UL></BODY></HTML>");
        ClientSeam.Browse(user, msg.Join(""), "window=Player_playtime_check"); // user << browse(msg.Join(), ...)
        await DmTask.CompletedTask;
    }
}

public partial class datum_admins : datum
{
    // tg: code/modules/admin/verbs/admin.dm:69
    public virtual void cmd_show_exp_panel(client client_to_check = null)
    {
        if (!Dm.truthy(check_rights(R_ADMIN)))
            return;
        if (client_to_check == null)
        {
            to_chat(usr, span_danger("ERROR: Client not found."), confidential: TRUE);
            return;
        }
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
        {
            to_chat(usr, span_warning("Tracking is disabled in the server configuration file."), confidential: TRUE);
            return;
        }

        Dm.@new<datum_job_report_menu>(client_to_check, usr);
    }

    // tg: code/modules/admin/verbs/admin.dm:82
    public virtual void toggle_exempt_status(client C = null)
    {
        if (!Dm.truthy(check_rights(R_ADMIN)))
            return;
        if (C == null)
        {
            to_chat(usr, span_danger("ERROR: Client not found."), confidential: TRUE);
            return;
        }

        if (!Dm.truthy(C.set_db_player_flags()))
            to_chat(usr, span_danger("ERROR: Unable read player flags from database. Please check logs."), confidential: TRUE);
        float dbflags = Dm.num(C.prefs.db_flags);
        bool newstate;
        if (Dm.truthy(Dm.bitand(dbflags, DB_FLAG_EXEMPT)))
            newstate = false;
        else
            newstate = true;

        if (Dm.truthy(C.update_flag_db(DB_FLAG_EXEMPT, newstate ? TRUE : FALSE)))
            to_chat(usr, span_danger("ERROR: Unable to update player flags. Please check logs."), confidential: TRUE);
        else
        {
            message_admins(Dm.text("[] has [] job exp exempt status on []", key_name_admin(usr), newstate ? "activated" : "deactivated", key_name_admin(C)));
            log_admin(Dm.text("[] has [] job exp exempt status on []", key_name(usr), newstate ? "activated" : "deactivated", key_name(C)));
        }
    }
}
