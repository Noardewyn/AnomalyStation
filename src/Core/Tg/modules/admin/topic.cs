// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/topic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: CheckAdminHref and the holder's Topic with most of topic.dm's keys: the player panel's, the message system's, the tickets', the job
// slots', the antagonist tools', the SDQL2 query links, the sticky ban panel's, the polls', the Round Status page's and the chat lines' links. Not
// translated (a click on one tells the admin it is not available): the permissions panel's (editrightsbrowser*), the shuttle keys
// trigger_centcom_recall, move_shuttle and unlock_shuttle, the ban panel's other keys (intervaltype, searchunban*, unbanpagecount, editbanid,
// unbanid, rebanid, unbanlog; newbankey), makerobot, adminchecklaws, player_ticket_history, slowquery, ctf_toggle, tag_datum
// and debug_z_levels.

// tg: code/modules/admin/holder2.dm:12
public partial class datum_admins : datum
{
    // tg: code/modules/admin/topic.dm:1
    public virtual bool CheckAdminHref(object href = null, DmList href_list = null)
    {
        object auth = href_list["admin_token"];
        bool dot = Dm.truthy(auth) && (Dm.eq(auth, href_token) || Dm.eq(auth, GLOB.href_token));
        if (dot)
            return dot;
        string msg = !Dm.truthy(auth) ? "no" : "a bad";
        message_admins(Dm.text("[] clicked an href with [] authorization key!", key_name_admin(usr), msg));
        if (Dm.truthy(config.Get(typeof(datum_config_entry_flag_debug_admin_hrefs)))) // CONFIG_GET(flag/debug_admin_hrefs)
        {
            message_admins("Debug mode enabled, call not blocked. Please ask your coders to review this round's logs.");
            log_world(Dm.text("UAH: []", href));
            return true;
        }
        log_admin_private(Dm.text("[] clicked an href with [] authorization key! []", key_name(usr), msg, href));
        return false;
    }

    // tg: code/modules/admin/topic.dm:14
    public override async DmTask<object> Topic(object href = null, DmList href_list = null)
    {
        await base.Topic(href, href_list);

        if (usr.client != owner || !Dm.truthy(check_rights(0)))
        {
            message_admins(Dm.text("[] has attempted to override the admin panel!", usr.key));
            log_admin(Dm.text("[] tried to use the admin panel without authorization.", key_name(usr)));
            return null;
        }

        if (!CheckAdminHref(href, href_list))
            return null;

        if (Dm.truthy(href_list["ahelp"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN, TRUE)))
                return null;

            object ahelp_ref = href_list["ahelp"];
            var AH = Dm.locate_ref(ahelp_ref) as datum_admin_help;
            if (AH != null)
                await AH.Action(href_list["ahelp_action"]);
            else
                to_chat(usr, Dm.text("Ticket [] has been deleted!", ahelp_ref), confidential: TRUE);
        }
        else if (Dm.truthy(href_list["ahelp_tickets"]))
            GLOB.ahelp_tickets.BrowseTickets(Dm.text2num(href_list["ahelp_tickets"]));

        // tg: code/modules/admin/topic.dm:78 (syndicate package A3: the Round Status page's Dynamic Panel link)
        else if (Dm.truthy(href_list["gamemode_panel"]))
            await dynamic_panel(usr);

        // tg: code/modules/admin/topic.dm:81  the Round Status page's emergency shuttle links
        else if (Dm.truthy(href_list["call_shuttle"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            switch (Dm.str(href_list["call_shuttle"]))
            {
                case "1":
                    if (datum_controller_subsystem_shuttle.EMERGENCY_AT_LEAST_DOCKED())
                        return null;
                    SSshuttle.emergency.request();
                    log_admin(Dm.text("[] called the Emergency Shuttle.", key_name(usr)));
                    message_admins(span_adminnotice(Dm.text("[] called the Emergency Shuttle to the station.", key_name_admin(usr))));
                    break;
                case "2":
                    if (datum_controller_subsystem_shuttle.EMERGENCY_AT_LEAST_DOCKED())
                        return null;
                    if (Dm.eq(SSshuttle.emergency.mode, SHUTTLE_CALL))
                    {
                        await SSshuttle.cancel_evac(usr as mob);
                        log_admin(Dm.text("[] sent the Emergency Shuttle back.", key_name(usr)));
                        message_admins(span_adminnotice(Dm.text("[] sent the Emergency Shuttle back.", key_name_admin(usr))));
                    }
                    else
                    {
                        SSshuttle.emergency.request();
                        log_admin(Dm.text("[] called the Emergency Shuttle.", key_name(usr)));
                        message_admins(span_adminnotice(Dm.text("[] called the Emergency Shuttle to the station.", key_name_admin(usr))));
                    }
                    break;
            }
        }

        // tg: code/modules/admin/topic.dm:109
        else if (Dm.truthy(href_list["edit_shuttle_time"]))
        {
            if (!Dm.truthy(check_rights(R_SERVER)))
                return null;

            // BYOND's input(...) as num|null is tgui's number prompt (DV217)
            object timer = await tgui_input_number(usr, "Enter new shuttle duration (seconds):", "Edit Shuttle Timeleft", SSshuttle.emergency.timeLeft());
            if (!Dm.truthy(timer))
                return null;
            SSshuttle.emergency.setTimer(Dm.num(timer) * SECONDS);
            log_admin(Dm.text("[] edited the Emergency Shuttle's timeleft to [] seconds.", key_name(usr), timer));
            minor_announce(Dm.text("The emergency shuttle will reach its destination in [].", DisplayTimeText(Dm.num(timer) * SECONDS)));
            message_admins(span_adminnotice(Dm.text("[] edited the Emergency Shuttle's timeleft to [] seconds.", key_name_admin(usr), timer)));
        }

        // tg: code/modules/admin/topic.dm:145
        else if (Dm.truthy(href_list["delay_round_end"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_delay_round_end));
            return null;
        }

        // tg: code/modules/admin/topic.dm:148
        else if (Dm.truthy(href_list["undelay_round_end"]))
        {
            if (!Dm.truthy(check_rights(R_SERVER)))
                return null;

            if (Dm.eq(await tgui_alert(usr, Dm.text("Really cancel current round end delay? The reason for the current delay is: \"[]\"", SSticker.admin_delay_notice), "Undelay round end", Dm.list("Yes", "No")), "No"))
                return null;

            SSticker.admin_delay_notice = null;
            SSticker.delay_end = FALSE;

            log_admin(Dm.text("[] undelayed the round end.", key_name(usr)));
            if (Dm.truthy(SSticker.ready_for_reboot))
                message_admins(Dm.text("[] undelayed the round end. You must now manually Reboot World to start the next shift.", key_name_admin(usr)));
            else
                message_admins(Dm.text("[] undelayed the round end.", key_name_admin(usr)));
        }

        // tg: code/modules/admin/topic.dm:163
        else if (Dm.truthy(href_list["end_round"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            message_admins(span_adminnotice(Dm.text("[] is considering ending the round.", key_name_admin(usr))));
            if (Dm.eq(await tgui_alert(usr, "This will end the round, are you SURE you want to do this?", "Confirmation", Dm.list("Yes", "No")), "Yes")
                && Dm.eq(await tgui_alert(usr, "Final Confirmation: End the round NOW?", "Confirmation", Dm.list("Yes", "No")), "Yes"))
            {
                message_admins(span_adminnotice(Dm.text("[] has ended the round.", key_name_admin(usr))));
                SSticker.force_ending = ADMIN_FORCE_END_ROUND; //Yeah there we go APC destroyed mission accomplished
                return null;
            }
            message_admins(span_adminnotice(Dm.text("[] decided against ending the round.", key_name_admin(usr))));
        }

        // tg: code/modules/admin/topic.dm:1163  toggle_id_ctf(usr, CTF_GHOST_CTF_GAME_ID): capture the flag is not ported
        else if (Dm.truthy(href_list["ctf_toggle"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            to_chat(usr, span_warning("Capture the flag is not available on this server."), confidential: TRUE);
        }

        // tg: code/modules/admin/topic.dm:1168
        else if (Dm.truthy(href_list["rebootworld"]))
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_restart));

        // tg: code/modules/admin/topic.dm:740  the Manage Job Slots page's links
        else if (Dm.truthy(href_list["addjobslot"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            object Add = href_list["addjobslot"];

            foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
            {
                if (Dm.eq(job.title, Add))
                {
                    job.total_positions += 1;
                    log_job_debug(Dm.text("[] added a slot to []", key_name(usr), job.title));
                    break;
                }
            }

            await manage_free_slots(usr);
        }

        // tg: code/modules/admin/topic.dm:755
        else if (Dm.truthy(href_list["customjobslot"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            object Add = href_list["customjobslot"];

            foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
            {
                if (Dm.eq(job.title, Add))
                {
                    // input(usr, "How many job slots do you want?", "Add job slots") as num|null: any number, as BYOND's input() takes
                    object newslots = await tgui_input_number(usr, "How many job slots do you want?", "Add job slots", null, 1000000000, -1000000000, round_value: FALSE);
                    if (newslots != null)
                    {
                        to_chat(owner, Dm.text("Job slots for [] set to []", job.title, newslots), confidential: TRUE);
                        job.total_positions = Dm.num(newslots);
                        log_job_debug(Dm.text("[] set the job cap for [] to []", key_name(usr), job.title, newslots));
                        break;
                    }
                }
            }

            await manage_free_slots(usr);
        }

        // tg: code/modules/admin/topic.dm:773
        else if (Dm.truthy(href_list["removejobslot"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            object Remove = href_list["removejobslot"];

            foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
            {
                if (Dm.eq(job.title, Remove) && job.total_positions - job.current_positions > 0)
                {
                    job.total_positions -= 1;
                    log_job_debug(Dm.text("[] removed a slot from []", key_name(usr), job.title));
                    break;
                }
            }

            await manage_free_slots(usr);
        }

        // tg: code/modules/admin/topic.dm:787
        else if (Dm.truthy(href_list["unlimitjobslot"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            object Unlimit = href_list["unlimitjobslot"];

            foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
            {
                if (Dm.eq(job.title, Unlimit))
                {
                    job.total_positions = -1;
                    log_job_debug(Dm.text("[] removed the limit from []", key_name(usr), job.title));
                    break;
                }
            }

            await manage_free_slots(usr);
        }

        // tg: code/modules/admin/topic.dm:801
        else if (Dm.truthy(href_list["limitjobslot"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            object Limit = href_list["limitjobslot"];

            foreach (datum_job job in Dm.each_cast<datum_job>(SSjob.joinable_occupations))
            {
                if (Dm.eq(job.title, Limit))
                {
                    job.total_positions = job.current_positions;
                    log_job_debug(Dm.text("[] set the limit for [] to []", key_name(usr), job.title, job.total_positions));
                    break;
                }
            }

            await manage_free_slots(usr);
        }

        // tg: code/modules/admin/topic.dm:1002  the Game Panel's links
        else if (Dm.truthy(href_list["spawn_panel"]))
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_spawn_panel));

        else if (Dm.truthy(href_list["dupe_marked_datum"]))
        {
            if (!Dm.truthy(check_rights(R_SPAWN)))
                return null;
            return await duplicate_object(marked_datum as atom, get_turf(usr));
        }

        // tg: code/modules/admin/topic.dm:1060  the Lag Switches page's links
        else if (Dm.truthy(href_list["change_lag_switch"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            if (SSlag_switch == null)
                return null;

            switch (Dm.str(href_list["change_lag_switch"]))
            {
                case "ALL_ON":
                    SSlag_switch.set_all_measures(TRUE);
                    log_admin(Dm.text("[] turned all Lag Switch measures ON.", key_name(usr)));
                    message_admins(Dm.text("[] turned all Lag Switch measures ON.", key_name_admin(usr)));
                    break;
                case "ALL_OFF":
                    SSlag_switch.set_all_measures(FALSE);
                    log_admin(Dm.text("[] turned all Lag Switch measures OFF.", key_name(usr)));
                    message_admins(Dm.text("[] turned all Lag Switch measures OFF.", key_name_admin(usr)));
                    break;
                default:
                {
                    float switch_index = Dm.num(Dm.text2num(href_list["change_lag_switch"]));
                    if (!Dm.truthy(SSlag_switch.set_measure(switch_index, SSlag_switch.measure(switch_index) ? FALSE : TRUE)))
                        to_chat(this, span_danger("Something went wrong when trying to toggle that Lag Switch. Check runtimes for more info."), confidential: TRUE);
                    else
                    {
                        log_admin(Dm.text("[] turned a Lag Switch measure at index ([]) []", key_name(usr), switch_index, SSlag_switch.measure(switch_index) ? "ON" : "OFF"));
                        message_admins(Dm.text("[] turned a Lag Switch measure []", key_name_admin(usr), SSlag_switch.measure(switch_index) ? "ON" : "OFF"));
                    }
                    break;
                }
            }

            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_lag_switch_panel));
        }

        // tg: code/modules/admin/topic.dm:1083
        else if (Dm.truthy(href_list["change_lag_switch_option"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            if (SSlag_switch == null)
                return null;

            switch (Dm.str(href_list["change_lag_switch_option"]))
            {
                case "CANCEL":
                    if (Dm.truthy(SSlag_switch.cancel_auto_enable_in_progress()))
                    {
                        log_admin(Dm.text("[] canceled the automatic Lag Switch activation in progress.", key_name(usr)));
                        message_admins(Dm.text("[] canceled the automatic Lag Switch activation in progress.", key_name_admin(usr)));
                    }
                    return null; // return here to avoid (re)rendering the panel for this case
                case "TOGGLE_AUTO":
                    SSlag_switch.toggle_auto_enable();
                    log_admin(Dm.text("[] toggled automatic Lag Switch activation [].", key_name(usr), Dm.truthy(SSlag_switch.auto_switch) ? "ON" : "OFF"));
                    message_admins(Dm.text("[] toggled automatic Lag Switch activation [].", key_name_admin(usr), Dm.truthy(SSlag_switch.auto_switch) ? "ON" : "OFF"));
                    break;
                case "NUM":
                {
                    object new_num = await tgui_input_number(usr, "Enter new threshold value:", "Num", null, 1000000000, -1000000000, round_value: FALSE);
                    if (new_num != null)
                    {
                        SSlag_switch.trigger_pop = Dm.num(new_num);
                        log_admin(Dm.text("[] set the Lag Switch automatic trigger pop to [].", key_name(usr), new_num));
                        message_admins(Dm.text("[] set the Lag Switch automatic trigger pop to [].", key_name_admin(usr), new_num));
                    }
                    break;
                }
                case "SLOWCOOL":
                {
                    object new_num = await tgui_input_number(usr, "Enter new cooldown in seconds:", "Num", null, 1000000000, -1000000000, round_value: FALSE);
                    if (new_num != null)
                    {
                        SSlag_switch.change_slowmode_cooldown(new_num);
                        log_admin(Dm.text("[] set the Lag Switch slowmode cooldown to [] seconds.", key_name(usr), new_num));
                        message_admins(Dm.text("[] set the Lag Switch slowmode cooldown to [] seconds.", key_name_admin(usr), new_num));
                    }
                    break;
                }
            }

            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_lag_switch_panel));
        }

        // tg: code/modules/admin/topic.dm:940 (syndicate package A1: Check Antagonists' Show Objective link)
        else if (Dm.truthy(href_list["traitor"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            if (!Dm.truthy(SSticker.HasRoundStarted()))
            {
                await tgui_alert(usr, "The game hasn't started yet!");
                return null;
            }

            object M = Dm.locate_ref(href_list["traitor"]);
            if (!ismob(M))
            {
                datum_mind D = M as datum_mind;
                if (D == null)
                {
                    to_chat(usr, "This can only be used on instances of type /mob and /mind", confidential: TRUE);
                    return null;
                }
                else
                    await D.traitor_panel();
            }
            else
            {
                // SSadmin_verbs.dynamic_invoke_verb(usr, /datum/admin_verb/show_traitor_panel, M): the admin verb's body (admingame.dm:450),
                // as the admin console's traitor-panel runs it (D275)
                datum_mind target_mind = ((mob)M).mind;
                if (target_mind == null)
                    to_chat(usr, "This mob has no mind!", confidential: TRUE);
                else
                    await target_mind.traitor_panel();
            }
            return null;
        }

        // tg: code/modules/admin/topic.dm:1171 (syndicate package A1: the team listing)
        else if (Dm.truthy(href_list["check_teams"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await check_teams();
        }

        else if (Dm.truthy(href_list["team_command"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            datum_team T = null;
            switch (Dm.str(href_list["team_command"]))
            {
                case "create_team":
                    await admin_create_team(usr);
                    break;
                case "rename_team":
                    T = team_of(href_list["team"]);
                    if (T != null)
                        await T.admin_rename(usr);
                    break;
                case "communicate":
                    T = team_of(href_list["team"]);
                    if (T != null)
                        await T.admin_communicate(usr);
                    break;
                case "delete_team":
                    T = team_of(href_list["team"]);
                    if (T != null)
                        T.admin_delete(usr);
                    break;
                case "add_objective":
                    T = team_of(href_list["team"]);
                    if (T != null)
                        await T.admin_add_objective(usr);
                    break;
                case "remove_objective":
                {
                    T = team_of(href_list["team"]);
                    if (T == null)
                        return null;
                    object found = Dm.locate_ref(href_list["tobjective"]);
                    datum_objective O = Dm.@in(found, T.objectives) ? found as datum_objective : null;
                    if (O != null)
                        T.admin_remove_objective(usr, O);
                    break;
                }
                case "add_member":
                    T = team_of(href_list["team"]);
                    if (T != null)
                        await T.admin_add_member(usr);
                    break;
                case "remove_member":
                {
                    T = team_of(href_list["team"]);
                    if (T == null)
                        return null;
                    object found = Dm.locate_ref(href_list["tmember"]);
                    datum_mind M = Dm.@in(found, T.members) ? found as datum_mind : null;
                    if (M != null)
                        await T.admin_remove_member(usr, M);
                    break;
                }
            }
            await check_teams();
        }
        // tg: code/modules/admin/topic.dm:1346  (syndicate N1c: the nuclear team's links in the antagonists' listing)
        else if (Dm.truthy(href_list["force_war"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var button = Dm.locate_ref(href_list["force_war"]) as obj_item_nuclear_challenge;
            await button.force_war();
        }
        // tg: code/modules/admin/topic.dm:1352
        else if (Dm.truthy(href_list["give_reinforcement"]))
        {
            object found = Dm.locate_ref(href_list["give_reinforcement"]);
            var nuketeam = Dm.@in(found, GLOB.antagonist_teams) ? found as datum_team_nuclear : null;
            await nuketeam.admin_spawn_reinforcement(usr);
        }
        // tg: code/modules/admin/topic.dm:1356
        else if (Dm.truthy(href_list["interview"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var I = Dm.locate_ref(href_list["interview"]) as datum_interview;
            if (I != null)
                await I.ui_interact(usr);
        }
        // tg: code/modules/admin/topic.dm:1363
        else if (Dm.truthy(href_list["interview_man"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await GLOB.interviews.ui_interact(usr);
        }
        // tg: code/modules/admin/topic.dm:1376
        else if (Dm.truthy(href_list["del_tag"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var datum_to_remove = Dm.locate_ref(href_list["del_tag"]) as datum;
            if (datum_to_remove == null)
                return null;
            remove_tagged_datum(datum_to_remove);
            return null;
        }
        else if (Dm.truthy(href_list["show_tags"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_display_tags));
            return null;
        }
        else if (Dm.truthy(href_list["mark_datum"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var datum_to_mark = Dm.locate_ref(href_list["mark_datum"]) as datum;
            if (datum_to_mark == null)
                return null;
            if (usr.client != null)
                await usr.client.mark_datum(datum_to_mark);
            return null;
        }
        // The player panels' links (D362, DV912): the keys of tg's player panel pages and the Check Antagonists page

        // tg: code/modules/admin/topic.dm:42
        else if (Dm.truthy(href_list["getplaytimewindow"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var M = Dm.locate_ref(href_list["getplaytimewindow"]) as mob;
            if (M == null || !Dm.@in(M, GLOB.mob_list))
            {
                to_chat(usr, span_danger("ERROR: Mob not found."), confidential: TRUE);
                return null;
            }
            cmd_show_exp_panel(M.client);
        }

        // tg: code/modules/admin/topic.dm:75
        else if (Dm.truthy(href_list["editrights"]))
            admin_deferred("code/modules/admin/topic.dm:76", "editrights: edit_rights_topic, the permissions panel (permissionedit.dm:386; the rank and admin file editing)");

        // tg: code/modules/admin/topic.dm:178
        else if (Dm.truthy(href_list["simplemake"]))
        {
            if (!Dm.truthy(check_rights(R_SPAWN)))
                return null;

            var M = Dm.locate_ref(href_list["mob"]) as mob;
            if (!ismob(M))
            {
                to_chat(usr, "This can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }

            float delmob = TRUE;
            if (!isobserver(M))
            {
                switch (Dm.str(await tgui_alert(usr, "Delete old mob?", "Message", Dm.list("Yes", "No", "Cancel"))))
                {
                    case "Cancel":
                        return null;
                    case "No":
                        delmob = FALSE;
                        break;
                }
            }

            log_admin(Dm.text("[] has used rudimentary transformation on []. Transforming to [].; deletemob=[]", key_name(usr), key_name(M), href_list["simplemake"], delmob));
            message_admins(span_adminnotice(Dm.text("[] has used rudimentary transformation on []. Transforming to [].; deletemob=[]", key_name_admin(usr), key_name_admin(M), href_list["simplemake"], delmob)));
            switch (Dm.str(href_list["simplemake"]))
            {
                case "observer":
                    await M.change_mob_type(typeof(mob_dead_observer), null, null, delmob);
                    break;
                case "human":
                {
                    object posttransformoutfit = await usr.client.robust_dress_shop();
                    if (!Dm.truthy(posttransformoutfit))
                        return null;
                    var newmob = await M.change_mob_type(typeof(mob_living_carbon_human), null, null, delmob) as mob_living_carbon_human;
                    if (Dm.truthy(posttransformoutfit) && newmob != null)
                        await newmob.equipOutfit(posttransformoutfit);
                    break;
                }
                case "monkey":
                    if (ishuman(M))
                    {
                        var human = (mob_living_carbon_human)M;
                        await human.dna.add_mutation(typeof(datum_mutation_race), MUTATION_SOURCE_ACTIVATED);
                    }
                    else
                        await M.change_mob_type(typeof(mob_living_carbon_human_species_monkey), null, null, delmob);
                    break;
                case "robot":
                    await M.change_mob_type(typeof(mob_living_silicon_robot), null, null, delmob);
                    break;
            }
        }

        // tg: code/modules/admin/topic.dm:218
        else if (Dm.truthy(href_list["boot2"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var M = Dm.locate_ref(href_list["boot2"]) as mob;
            if (ismob(M))
            {
                if (!Dm.truthy(check_if_greater_rights_than(M.client)))
                {
                    to_chat(usr, span_danger("Error: They have more rights than you do."), confidential: TRUE);
                    return null;
                }
                if (!Dm.eq(await tgui_alert(usr, Dm.text("Kick []?", key_name(M)), "Confirm", Dm.list("Yes", "No")), "Yes"))
                    return null;
                if (QDELETED(M))
                {
                    to_chat(usr, span_danger(Dm.text("Error: [] no longer exists!", M)), confidential: TRUE);
                    return null;
                }
                if (M.client == null)
                {
                    to_chat(usr, span_danger(Dm.text("Error: [] no longer has a client!", M)), confidential: TRUE);
                    return null;
                }
                to_chat(M, span_danger(Dm.text("You have been kicked from the server by [].", Dm.truthy(usr.client.holder.fakekey) ? "an Administrator" : Dm.text("[]", usr.client.key))), confidential: TRUE);
                log_admin(Dm.text("[] kicked [].", key_name(usr), key_name(M)));
                message_admins(span_adminnotice(Dm.text("[] kicked [].", key_name_admin(usr), key_name_admin(M))));
                qdel(M.client);
            }
        }

        // The notes, memos, watchlist and messages (sql_message_system.dm): the keys of its pages' links. A prompt can outlive the admin's
        // rights, so each handler that asks something checks them again before it writes (DV1062).
        // tg: code/modules/admin/topic.dm:237
        else if (Dm.truthy(href_list["addmessage"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target_key = href_list["addmessage"];
            await create_message("message", target_key, secret: 0);
        }

        else if (Dm.truthy(href_list["addnote"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target_key = href_list["addnote"];
            await create_message("note", target_key);
        }

        else if (Dm.truthy(href_list["addwatch"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target_key = href_list["addwatch"];
            await create_message("watchlist entry", target_key, secret: 1);
        }

        else if (Dm.truthy(href_list["addmemo"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await create_message("memo", secret: 0, browse: 1);
        }

        else if (Dm.truthy(href_list["addmessageempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await create_message("message", secret: 0);
        }

        else if (Dm.truthy(href_list["addnoteempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await create_message("note");
        }

        else if (Dm.truthy(href_list["addwatchempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            await create_message("watchlist entry", secret: 1);
        }

        else if (Dm.truthy(href_list["deletemessage"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object safety = await tgui_alert(usr, "Delete message/note?", buttons: Dm.list("Yes", "No"));
            if (Dm.eq(safety, "Yes") && Dm.truthy(check_rights(R_ADMIN)))
            {
                object message_id = href_list["deletemessage"];
                delete_message(message_id);
            }
        }

        else if (Dm.truthy(href_list["deletemessageempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object safety = await tgui_alert(usr, "Delete message/note?", buttons: Dm.list("Yes", "No"));
            if (Dm.eq(safety, "Yes") && Dm.truthy(check_rights(R_ADMIN)))
            {
                object message_id = href_list["deletemessageempty"];
                delete_message(message_id, browse: TRUE);
            }
        }

        else if (Dm.truthy(href_list["editmessage"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["editmessage"];
            await edit_message(message_id);
        }

        else if (Dm.truthy(href_list["editmessageempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["editmessageempty"];
            await edit_message(message_id, browse: 1);
        }

        else if (Dm.truthy(href_list["editmessageexpiry"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["editmessageexpiry"];
            await edit_message_expiry(message_id);
        }

        else if (Dm.truthy(href_list["editmessageexpiryempty"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["editmessageexpiryempty"];
            await edit_message_expiry(message_id, browse: 1);
        }

        else if (Dm.truthy(href_list["editmessageseverity"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["editmessageseverity"];
            await edit_message_severity(message_id);
        }

        else if (Dm.truthy(href_list["secretmessage"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object message_id = href_list["secretmessage"];
            toggle_message_secrecy(message_id);
        }

        else if (Dm.truthy(href_list["searchmessages"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target = href_list["searchmessages"];
            browse_messages(index: target);
        }

        // DEVIATION(DV1062): the notes page's search box, an HTML form in tg, is this link, which asks for the text
        else if (Dm.truthy(href_list["searchmessagesprompt"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target = await tgui_input_text(usr, "Search the keys that start with", "Search", max_length: 32, encode: FALSE);
            if (Dm.truthy(target) && Dm.truthy(check_rights(R_ADMIN)))
                browse_messages(index: target);
        }

        else if (Dm.truthy(href_list["nonalpha"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target = href_list["nonalpha"];
            target = text2num(target);
            browse_messages(index: target);
        }

        else if (Dm.truthy(href_list["showmessages"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target = href_list["showmessages"];
            browse_messages(index: target);
        }

        else if (Dm.truthy(href_list["showmemo"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            browse_messages("memo");
        }

        else if (Dm.truthy(href_list["showwatch"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            browse_messages("watchlist entry");
        }

        else if (Dm.truthy(href_list["showwatchfilter"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            browse_messages("watchlist entry", filter: 1);
        }

        // tg: code/modules/admin/topic.dm:361
        else if (Dm.truthy(href_list["showmessageckey"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            object target = href_list["showmessageckey"];
            float agegate = TRUE;
            if (Dm.truthy(href_list["showall"]))
                agegate = FALSE;
            browse_messages(target_ckey: target, agegate: agegate);
        }

        else if (Dm.truthy(href_list["showmessageckeylinkless"]))
        {
            object target = href_list["showmessageckeylinkless"];
            browse_messages(target_ckey: target, linkless: 1);
        }

        else if (Dm.truthy(href_list["messageedits"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            string edit_log = admin_sql()?.MessageEdits((long)Dm.num(text2num(href_list["messageedits"])));
            if (edit_log != null && !QDELETED(usr))
            {
                var browser = Dm.@new<datum_browser>(usr, "Note edits", "Note edits");
                browser.set_content(edit_log);
                browser.open();
            }
        }

        // tg: code/modules/admin/topic.dm:392
        else if (Dm.truthy(href_list["mute"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            cmd_admin_mute(href_list["mute"], Dm.text2num(href_list["mute_type"]));
        }

        // tg: code/modules/admin/topic.dm:397
        else if (Dm.truthy(href_list["forcespeech"]))
        {
            if (!Dm.truthy(check_rights(R_FUN)))
                return null;

            var M = Dm.locate_ref(href_list["forcespeech"]) as mob;
            if (!ismob(M))
            {
                to_chat(usr, "this can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }
            // Don't need to sanitize, since it does that in say(), we also trust our admins.
            object speech = await tgui_input_text(usr, Dm.text("What will [] say?", key_name(M)), "Force speech", "", encode: FALSE);
            if (!Dm.truthy(speech))
                return null;
            await M.say(speech, forced: "admin speech");
            speech = sanitize(speech); // Nah, we don't trust them
            log_admin(Dm.text("[] forced [] to say: []", key_name(usr), key_name(M), speech));
            message_admins(span_adminnotice(Dm.text("[] forced [] to say: []", key_name_admin(usr), key_name_admin(M), speech)));
        }

        // tg: code/modules/admin/topic.dm:413
        else if (Dm.truthy(href_list["applyquirks"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var target = Dm.locate_ref(href_list["applyquirks"]) as mob_living_carbon_human;
            if (target == null)
            {
                to_chat(usr, "this can only be used on instances of type /mob/living/carbon/human.", confidential: TRUE);
                return null;
            }
            if (target.client == null)
            {
                to_chat(usr, Dm.text("[] has no client!", target), confidential: TRUE);
                return null;
            }
            await SSquirks.AssignQuirks(target, target.client);
            log_admin(Dm.text("[] applied client quirks to [].", key_name(usr), key_name(target)));
        }

        // tg: code/modules/admin/topic.dm:428
        else if (Dm.truthy(href_list["sendtoprison"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var M = Dm.locate_ref(href_list["sendtoprison"]) as mob;
            if (!ismob(M))
            {
                to_chat(usr, "This can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }
            if (isAI(M))
            {
                to_chat(usr, "This cannot be used on instances of type /mob/living/silicon/ai.", confidential: TRUE);
                return null;
            }

            if (!Dm.eq(await tgui_alert(usr, Dm.text("Send [] to Prison?", key_name(M)), "Message", Dm.list("Yes", "No")), "Yes"))
                return null;

            await M.forceMove(pick(GLOB.prisonwarp) as atom);
            to_chat(M, span_adminnotice("You have been sent to Prison!"), confidential: TRUE);

            log_admin(Dm.text("[] has sent [] to Prison!", key_name(usr), key_name(M)));
            message_admins(Dm.text("[] has sent [] to Prison!", key_name_admin(usr), key_name_admin(M)));
        }

        // tg: code/modules/admin/topic.dm:449
        else if (Dm.truthy(href_list["sendbacktolobby"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var M = Dm.locate_ref(href_list["sendbacktolobby"]) as mob;

            if (!isobserver(M))
            {
                to_chat(usr, span_notice("You can only send ghost players back to the Lobby."), confidential: TRUE);
                return null;
            }

            if (M.client == null)
            {
                to_chat(usr, span_warning(Dm.text("[] doesn't seem to have an active client.", M)), confidential: TRUE);
                return null;
            }

            if (!Dm.eq(await tgui_alert(usr, Dm.text("Send [] back to Lobby?", key_name(M)), "Message", Dm.list("Yes", "No")), "Yes"))
                return null;

            log_admin(Dm.text("[] has sent [] back to the Lobby.", key_name(usr), key_name(M)));
            message_admins(Dm.text("[] has sent [] back to the Lobby.", key_name(usr), key_name(M)));

            var NP = await Dm.new_async<mob_dead_new_player>();
            NP.ckey = M.ckey;
            qdel(M);
        }

        // tg: code/modules/admin/topic.dm:466 (tdome1 and tdome2), :504 (tdomeadmin), :525 (tdomeobserve)
        else if (Dm.truthy(href_list["tdome1"]) || Dm.truthy(href_list["tdome2"]) || Dm.truthy(href_list["tdomeadmin"]) || Dm.truthy(href_list["tdomeobserve"]))
        {
            string tdome_key = Dm.truthy(href_list["tdome1"]) ? "tdome1" : Dm.truthy(href_list["tdome2"]) ? "tdome2" : Dm.truthy(href_list["tdomeadmin"]) ? "tdomeadmin" : "tdomeobserve";
            if (!Dm.truthy(check_rights(R_FUN)))
                return null;

            if (!Dm.eq(await tgui_alert(usr, "Confirm?", "Message", Dm.list("Yes", "No")), "Yes"))
                return null;

            var M = Dm.locate_ref(href_list[tdome_key]) as mob;
            if (!isliving(M))
            {
                to_chat(usr, "This can only be used on instances of type /mob/living.", confidential: TRUE);
                return null;
            }
            if (isAI(M))
            {
                to_chat(usr, "This cannot be used on instances of type /mob/living/silicon/ai.", confidential: TRUE);
                return null;
            }
            var L = (mob_living)M;

            if (tdome_key != "tdomeadmin")
            {
                foreach (obj_item I in Dm.each<obj_item>(L.contents.Copy()))
                    await L.dropItemToGround(I, TRUE);
            }

            if (tdome_key == "tdomeobserve" && ishuman(L))
            {
                var observer = (mob_living_carbon_human)L;
                await observer.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_costume_buttondown_slacks_service>(observer), ITEM_SLOT_ICLOTHING);
                await observer.equip_to_slot_or_del(Dm.@new<obj_item_clothing_neck_tie_black_tied>(observer), ITEM_SLOT_NECK);
                await observer.equip_to_slot_or_del(Dm.@new<obj_item_clothing_shoes_sneakers_black>(observer), ITEM_SLOT_FEET);
            }
            await L.Unconscious(100);
            await sleep(0.5f * SECONDS);
            DmList destinations = tdome_key switch { "tdome1" => GLOB.tdome1, "tdome2" => GLOB.tdome2, "tdomeadmin" => GLOB.tdomeadmin, _ => GLOB.tdomeobserve };
            await L.forceMove(pick(destinations) as atom);
            _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.to_chat), L, span_adminnotice("You have been sent to the Thunderdome.")), 5 * SECONDS, file: "code/modules/admin/topic.dm", line: 500);
            string tdome_where = tdome_key switch { "tdome1" => "(Team 1)", "tdome2" => "(Team 2)", "tdomeadmin" => "(Admin.)", _ => "(Observer.)" };
            log_admin(Dm.text("[] has sent [] to the thunderdome. []", key_name(usr), key_name(L), tdome_where));
            message_admins(Dm.text("[] has sent [] to the thunderdome. []", key_name_admin(usr), key_name_admin(L), tdome_where));
        }

        // tg: code/modules/admin/topic.dm:579
        else if (Dm.truthy(href_list["revive"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var L = Dm.locate_ref(href_list["revive"]) as mob_living;
            if (L == null)
            {
                to_chat(usr, "This can only be used on instances of type /mob/living.", confidential: TRUE);
                return null;
            }

            await L.revive(ADMIN_HEAL_ALL);
            message_admins(span_danger(Dm.text("Admin [] healed / revived []!", key_name_admin(usr), key_name_admin(L))));
            log_admin(Dm.text("[] healed / Revived [].", key_name(usr), key_name(L)));
        }

        // tg: code/modules/admin/topic.dm:592
        else if (Dm.truthy(href_list["makeai"]))
        {
            if (!Dm.truthy(check_rights(R_SPAWN)))
                return null;

            var our_mob = Dm.locate_ref(href_list["makeai"]) as mob;
            if (our_mob == null)
                return null;
            if (isAI(our_mob))
            {
                to_chat(usr, "That's already an AI.", confidential: TRUE);
                return null;
            }

            float move = TRUE;
            object move_answer = await tgui_alert(usr, "Move new AI to AI spawn location?", "Move AI?", Dm.list("Yes", "No", "Cancel"));
            if (move_answer == null || Dm.eq(move_answer, "Cancel"))
                return null;
            if (Dm.eq(move_answer, "No"))
                move = FALSE;
            if (QDELETED(our_mob))
            {
                to_chat(usr, span_danger("Subject was deleted already. Transform canceled."));
                return null;
            }
            message_admins(span_danger(Dm.text("Admin [] AIized []!", key_name_admin(usr), key_name_admin(our_mob))));
            log_admin(Dm.text("[] AIized [].", key_name(usr), key_name(our_mob)));
            await our_mob.AIize(our_mob.client, move);
        }

        // tg: code/modules/admin/topic.dm:619
        else if (Dm.truthy(href_list["adminplayeropts"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_show_player_panel), Dm.locate_ref(href_list["adminplayeropts"]));
            return null;
        }

        // tg: code/modules/admin/topic.dm:622
        else if (Dm.truthy(href_list["ppbyckey"]))
        {
            object target_ckey = href_list["ppbyckey"];
            object original_mob = Dm.locate_ref(href_list["ppbyckeyorigmob"]);
            if (!Dm.@in(original_mob, GLOB.mob_list))
                original_mob = null;
            var target_mob = get_mob_by_ckey(target_ckey) as mob;
            if (target_mob == null)
            {
                to_chat(usr, span_warning("No mob found with that ckey."));
                return null;
            }

            if (ReferenceEquals(original_mob, target_mob))
            {
                to_chat(usr, span_warning(Dm.text("[] is still in their original mob: [].", target_ckey, original_mob)));
                return null;
            }

            to_chat(usr, span_notice(Dm.text("Jumping to []'s new mob: []!", target_ckey, target_mob)));
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_show_player_panel), target_mob);
            return null;
        }

        // tg: code/modules/admin/topic.dm:637
        else if (Dm.truthy(href_list["adminplayerobservefollow"]))
        {
            if (!isobserver(usr) && !Dm.truthy(check_rights(R_ADMIN)))
                return null;

            if (usr.client != null)
                await usr.client.admin_follow(Dm.locate_ref(href_list["adminplayerobservefollow"]) as atom_movable);
        }

        // tg: code/modules/admin/topic.dm:642
        else if (Dm.truthy(href_list["admingetmovable"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var AM = Dm.locate_ref(href_list["admingetmovable"]) as atom_movable;
            if (QDELETED(AM))
                return null;
            await AM.forceMove(get_turf(usr));
        }

        // tg: code/modules/admin/topic.dm:651 (ADMIN_JMP's link)
        else if (Dm.truthy(href_list["adminplayerobservecoodjump"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_jump_to_coord),
                Dm.text2num(href_list["X"]), Dm.text2num(href_list["Y"]), Dm.text2num(href_list["Z"]));
            return null;
        }

        // tg: code/modules/admin/topic.dm:856
        else if (Dm.truthy(href_list["adminsmite"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_admin_smite), Dm.locate_ref(href_list["adminsmite"]));
            return null;
        }

        // tg: code/modules/admin/topic.dm:858
        else if (Dm.truthy(href_list["CentComReply"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            await usr.client.admin_headset_message(Dm.locate_ref(href_list["CentComReply"]) as mob, RADIO_CHANNEL_CENTCOM); // a ref that is no mob gets the proc's own refusal, as in tg
        }

        // tg: code/modules/admin/topic.dm:865
        else if (Dm.truthy(href_list["SyndicateReply"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            await usr.client.admin_headset_message(Dm.locate_ref(href_list["SyndicateReply"]) as mob, RADIO_CHANNEL_SYNDICATE);
        }

        // tg: code/modules/admin/topic.dm:1031
        else if (Dm.truthy(href_list["set_selfdestruct_code"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            string code = random_nukecode();
            foreach (obj_machinery_nuclearbomb_selfdestruct SD in Dm.each<obj_machinery_nuclearbomb_selfdestruct>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_nuclearbomb_selfdestruct))))
                SD.r_code = code;
            message_admins(Dm.text("[] has set the self-destruct code to \"[]\".", key_name_admin(usr), code));
        }

        // tg: code/modules/admin/topic.dm:1040
        else if (Dm.truthy(href_list["add_station_goal"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            DmList type_choices = typesof(typeof(datum_station_goal));
            for (int i = (int)length(type_choices); i >= 1; i--)
                if (Attribute.IsDefined((Type)type_choices[i], typeof(DmGeneratedOnlyAttribute), inherit: false))
                    type_choices.Cut(i, i + 1); // a stand-in type has no translated goal
            object picked = await tgui_input_list(usr, "Choose goal type", "Station Goal", type_choices);
            if (!Dm.truthy(picked) || !Dm.@in(picked, type_choices) || !AdminVerbGuard.still_allowed(usr?.client, R_ADMIN))
                return null;
            var G = await Dm.new_async((Type)picked) as datum_station_goal;
            if (Dm.eq(picked, typeof(datum_station_goal)))
            {
                object newname = await tgui_input_text(usr, "Enter goal name:", "Station Goal");
                if (!Dm.truthy(newname))
                    return null;
                G.name = Dm.str(newname);
                object description = await tgui_input_text(usr, "Enter CentCom message contents:", "Station Goal", multiline: TRUE);
                if (!Dm.truthy(description))
                    return null;
                if (!AdminVerbGuard.still_allowed(usr?.client, R_ADMIN))
                    return null;
                G.report_message = Dm.str(description);
            }
            message_admins(Dm.text("[] created \"[]\" station goal.", key_name(usr), G.name));
            modify_goals();
        }

        // tg: code/modules/admin/topic.dm:1112
        else if (Dm.truthy(href_list["viewruntime"]))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return null; // the viewer shows the code's stack: the right of the verb that opens it
            var error_viewer = Dm.locate_ref(href_list["viewruntime"]) as datum_error_viewer;
            if (error_viewer == null)
            {
                to_chat(usr, span_warning("That runtime viewer no longer exists."), confidential: TRUE);
                return null;
            }

            if (Dm.truthy(href_list["viewruntime_backto"]))
                error_viewer.show_to(owner, Dm.locate_ref(href_list["viewruntime_backto"]) as datum_error_viewer, href_list["viewruntime_linear"]);
            else
                error_viewer.show_to(owner, null, href_list["viewruntime_linear"]);
        }

        // tg: code/modules/admin/topic.dm:665
        else if (Dm.truthy(href_list["adminmoreinfo"]))
        {
            var subject = Dm.locate_ref(href_list["adminmoreinfo"]) as mob;
            if (subject == null || !Dm.@in(subject, GLOB.mob_list))
            {
                to_chat(usr, "This can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }

            string location_description = "";
            string special_role_description = "";
            string health_description = "";
            string gender_description = "";
            turf position = get_turf(subject);

            //Location
            if (isturf(position))
            {
                if (isarea(position.loc))
                    location_description = Dm.text("[] [], [], [] in area <b>[]</b>", subject.loc == position ? "at coordinates" : Dm.text("in [] at coordinates", position.loc), position.x, position.y, position.z, position.loc);
                else
                    location_description = Dm.text("[] [], [], []", subject.loc == position ? "at coordinates" : Dm.text("in [] at coordinates", subject.loc), position.x, position.y, position.z);
            }

            //Job + antagonist
            if (subject.mind != null)
            {
                special_role_description = Dm.text("Role: <b>[]</b>; Antagonist: <font color='red'><b>", subject.mind.assigned_role?.title);

                if (Dm.truthy(subject.mind.antag_datums))
                {
                    int iterable = 0;
                    foreach (datum_antagonist role in Dm.each_cast<datum_antagonist>(subject.mind.antag_datums))
                    {
                        special_role_description += Dm.text("[]", role.name);
                        iterable++;
                        if (iterable != length(subject.mind.antag_datums))
                            special_role_description += ", ";
                    }
                    special_role_description += "</b></font>";
                }
                else
                    special_role_description += "None</b></font>";
            }
            else
                special_role_description = "Role: <i>Mind datum missing</i> Antagonist: <i>Mind datum missing</i>";

            //Health
            if (isliving(subject))
            {
                var lifer = (mob_living)subject;
                string status = null;
                switch ((int)Dm.num(subject.stat))
                {
                    case STABLE:
                        status = "Alive";
                        break;
                    case SOFT_CRIT:
                        status = "<font color='orange'><b>Critical</b></font>";
                        break;
                    case HARD_CRIT:
                        status = "<font color='orange'><b>Unconscious</b></font>";
                        break;
                    case DEAD:
                        status = "<font color='red'><b>Dead</b></font>";
                        break;
                }
                health_description = Dm.text("Status: []", status);
                health_description += Dm.text("<br>Brute: [] - Burn: [] - Toxin: [] - Suffocation: []", lifer.get_brute_loss(), lifer.get_fire_loss(), lifer.get_tox_loss(), lifer.get_oxy_loss());
                health_description += Dm.text("<br>Brain: [] - Stamina: []", lifer.get_organ_loss(ORGAN_SLOT_BRAIN), lifer.get_stamina_loss());
            }
            else
                health_description = "This mob type has no health to speak of.";

            //Gender
            if (Dm.eq(subject.gender, MALE) || Dm.eq(subject.gender, FEMALE) || Dm.eq(subject.gender, PLURAL))
                gender_description = Dm.text("[]", subject.gender);
            else
                gender_description = Dm.text("<font color='red'><b>[]</b></font>", subject.gender);

            //Full Output
            string exportable_text = Dm.text("[]<br>", span_bold(Dm.text("Info about []:", subject.name)));
            exportable_text += Dm.text("Key - []<br>", span_bold(Dm.str(subject.key)));
            exportable_text += Dm.text("Mob Type - []<br>", subject.GetType());
            exportable_text += Dm.text("Gender - []<br>", gender_description);
            exportable_text += Dm.text("[]<br>", health_description);
            exportable_text += Dm.text("Name: [] - Real Name: [] - Mind Name: []<br>", span_bold(Dm.str(subject.name)), subject.real_name, subject.mind != null ? Dm.text("[]", subject.mind.name) : "");
            exportable_text += Dm.text("Location is []<br>", location_description);
            exportable_text += Dm.text("[]<br>", special_role_description);
            exportable_text += ADMIN_FULLMONTY_NONAME(subject);

            to_chat(owner, boxed_message(exportable_text), confidential: TRUE);
        }

        // tg: code/modules/admin/topic.dm:816
        else if (Dm.truthy(href_list["adminspawncookie"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN | R_FUN)))
                return null;

            if (Dm.locate_ref(href_list["adminspawncookie"]) is not mob_living_carbon_human H)
            {
                to_chat(usr, "This can only be used on instances of type /mob/living/carbon/human.", confidential: TRUE);
                return null;
            }
            var new_item = Dm.@new((Type)((datum_species)H.dna.species).species_cookie, H) as obj_item;
            if (Dm.truthy(await H.put_in_hands(new_item)))
                await H.update_held_items();
            else
            {
                qdel(new_item);
                log_admin(Dm.text("[] has their hands full, so they did not receive their [], spawned by [].", key_name(H), new_item.name, key_name(owner)));
                message_admins(Dm.text("[] has their hands full, so they did not receive their [], spawned by [].", key_name(H), new_item.name, key_name(owner)));
                return null;
            }

            log_admin(Dm.text("[] got their [], spawned by [].", key_name(H), new_item, key_name(owner)));
            message_admins(Dm.text("[] got their [], spawned by [].", key_name(H), new_item, key_name(owner)));
            // SSblackbox.record_feedback("amount", "admin_cookies_spawned", 1): the blackbox (not translated)
            to_chat(H, span_adminnotice(Dm.text("Your prayers have been answered!! You received the <b>best []!</b>", new_item.name)), confidential: TRUE);
            Dm.output_to(H, sound(Dm.resource("sound/effects/pray_chaplain.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
        }

        // tg: code/modules/admin/topic.dm:872
        else if (Dm.truthy(href_list["HeadsetMessage"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var M = Dm.locate_ref(href_list["HeadsetMessage"]) as mob;
            await usr.client.admin_headset_message(M);
        }

        // tg: code/modules/admin/topic.dm:879
        else if (Dm.truthy(href_list["reject_custom_name"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            if (Dm.locate_ref(href_list["reject_custom_name"]) is obj_item_station_charter charter)
                charter.reject_proposed(usr);
        }

        // tg: code/modules/admin/topic.dm:886
        else if (Dm.truthy(href_list["jumpto"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_jump_to_mob), Dm.locate_ref(href_list["jumpto"]));
            return null;
        }

        else if (Dm.truthy(href_list["getmob"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_get_mob), Dm.locate_ref(href_list["getmob"]));
            return null;
        }

        else if (Dm.truthy(href_list["sendmob"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_send_mob), Dm.locate_ref(href_list["sendmob"]));
            return null;
        }

        else if (Dm.truthy(href_list["narrateto"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_cmd_admin_direct_narrate), Dm.locate_ref(href_list["narrateto"]));
            return null;
        }

        else if (Dm.truthy(href_list["subtlemessage"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_cmd_admin_subtle_message), Dm.locate_ref(href_list["subtlemessage"]));
            return null;
        }

        // tg: code/modules/admin/topic.dm:901
        else if (Dm.truthy(href_list["playsoundto"]))
        {
            if (!Dm.truthy(check_rights(R_SOUND)))
                return null;

            var M = Dm.locate_ref(href_list["playsoundto"]) as mob;
            // input("", "Select a sound file") as null|sound (DEVIATION(DV1039): one of the game's own sounds)
            object S = await pick_game_sound(usr, "", "Select a sound file");
            if (Dm.truthy(S))
                await SSadmin_verbs.dynamic_invoke_verb(usr.client, typeof(datum_admin_verb_play_direct_mob_sound), S, M);
        }

        // tg: code/modules/admin/topic.dm:1433  the PLAY link of an internet sound request
        else if (Dm.truthy(href_list["play_internet"]))
        {
            if (!Dm.truthy(check_rights(R_SOUND)))
                return null;

            object credit = href_list["credit"];
            object link_url = href_list["play_internet"];
            if (!Dm.truthy(link_url))
                return null;

            await web_sound(usr, link_url, credit);
        }

        // tg: code/modules/admin/topic.dm:1396  the VIEW CODE link of a Lua editor message: the editor on that state, at the chunk of the log entry
        else if (Dm.truthy(href_list["lua_state"]))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return null;
            var state_to_view = Dm.locate_ref(href_list["lua_state"]) as datum_lua_state;
            if (state_to_view == null || QDELETED(state_to_view))
                return null;
            var editor = Dm.@new<datum_lua_editor>(state_to_view);
            object log_index = href_list["log_index"];
            if (Dm.truthy(log_index))
                log_index = text2num(log_index);
            if (Dm.isnum(log_index) && Dm.num(log_index) >= 1 && Dm.num(log_index) <= state_to_view.log.len)
            {
                DmList log_entry = state_to_view.log[log_index] as DmList;
                if (Dm.truthy(log_entry["chunk"]))
                {
                    editor.force_view_chunk = log_entry["chunk"];
                    editor.force_modal = "viewChunk";
                }
            }
            await editor.ui_interact(usr);
        }

        // tg: code/modules/admin/verbs/SDQL2/SDQL_2.dm:1211  the statclick lines of a query in the stat panel (halt or run, delete, the list of all) as the links
        // of the line that starts it (the port has no stat panel), for the admins with the debug right
        else if (Dm.truthy(href_list["sdql2"]))
        {
            if (!Dm.truthy(check_rights(R_DEBUG)))
                return null;

            if (Dm.eq(href_list["sdql2"], "vv"))
            {
                await usr.client.debug_variables(GLOB.sdql2_queries);
                return null;
            }

            var query = Dm.locate_ref(href_list["sdql2_query"]) as datum_sdql2_query;
            if (query == null || QDELETED(query) || !Dm.truthy(query.allow_admin_interact))
            {
                to_chat(usr, "That SDQL query is gone.", confidential: TRUE);
                return null;
            }

            switch (Dm.str(href_list["sdql2"]))
            {
                case "halt":
                    query.admin_halt(usr);
                    break;
                case "run":
                    query.admin_run(usr);
                    break;
                case "delete":
                    query.admin_del(usr);
                    break;
            }
        }

        // tg: code/modules/admin/topic.dm:910
        else if (Dm.truthy(href_list["individuallog"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var M = Dm.locate_ref(href_list["individuallog"]) as mob;
            if (!ismob(M) || !Dm.@in(M, GLOB.mob_list))
            {
                to_chat(usr, "This can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }

            await show_individual_logging_panel(M, href_list["log_src"], href_list["log_type"], usr);
        }

        // tg: code/modules/admin/topic.dm:920
        else if (Dm.truthy(href_list["languagemenu"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            var M = Dm.locate_ref(href_list["languagemenu"]) as mob;
            if (!ismob(M) || !Dm.@in(M, GLOB.mob_list))
            {
                to_chat(usr, "This can only be used on instances of type /mob.", confidential: TRUE);
                return null;
            }
            await M.get_language_holder().open_language_menu(usr);
        }

        // tg: code/modules/admin/topic.dm:930
        else if (Dm.truthy(href_list["rpreminder"]))
        {
            var rper = Dm.locate_ref(href_list["rpreminder"]) as mob;
            if (rper == null || !Dm.@in(rper, GLOB.player_list) || QDELETED(rper))
                return null;
            // literally just gives them a sound and a message
            Dm.output_to(rper, sound("sound/misc/roleplay.ogg")); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            to_chat(rper, boxed_message(Dm.text("You hear a nagging voice in your head... []", span_hypnophrase("Please roleplay appropriately."))));
            message_admins(Dm.text("[] reminded [] to roleplay appropriately.", ADMIN_LOOKUPFLW(usr), ADMIN_LOOKUPFLW(rper)));
            log_admin(Dm.text("[] reminded [] to roleplay appropriately.", key_name(usr), key_name(rper)));
        }

        // tg: code/modules/admin/topic.dm:960
        else if (Dm.truthy(href_list["skill"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            if (!Dm.truthy(SSticker.HasRoundStarted()))
            {
                await tgui_alert(usr, "The game hasn't started yet!");
                return null;
            }

            object target = Dm.locate_ref(href_list["skill"]);
            datum_mind target_mind;
            if (ismob(target))
                target_mind = ((mob)target).mind;
            else if (target is datum_mind)
                target_mind = (datum_mind)target;
            else
            {
                to_chat(usr, "This can only be used on instances of type /mob and /mind", confidential: TRUE);
                return null;
            }
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_show_skill_panel), target_mind);
            return null;
        }

        // tg: code/modules/admin/topic.dm:981
        else if (Dm.truthy(href_list["borgpanel"]))
        {
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_borg_panel), Dm.locate_ref(href_list["borgpanel"]));
            return null;
        }

        // tg: code/modules/admin/topic.dm:1414
        else if (Dm.truthy(href_list["show_paper"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            // only a paper marked for the admins (a fax request's, the Fax Panel's) can be named: the ref is the page's text
            if (Dm.locate_ref(href_list["show_paper"]) is not obj_item_paper paper_to_show || !Dm.truthy(paper_to_show.request_state))
                return null;
            await paper_to_show.ui_interact(usr);
        }

        // tg: code/modules/admin/topic.dm:1423
        else if (Dm.truthy(href_list["print_fax"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;

            foreach (obj_machinery_fax_admin FAX in Dm.each<obj_machinery_fax_admin>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_fax_admin))))
            {
                if (!Dm.eq(FAX.fax_id, href_list["destination"]))
                    continue;
                if (Dm.locate_ref(href_list["print_fax"]) is obj_item_paper paper_to_print && Dm.truthy(paper_to_print.request_state))
                    await FAX.receive(paper_to_print, href_list["sender_name"]);
                return null;
            }
        }

        // tg: code/modules/admin/topic.dm:984
        else if (Dm.truthy(href_list["initmind"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var M = Dm.locate_ref(href_list["initmind"]) as mob;
            if (!ismob(M) || M.mind != null)
            {
                to_chat(usr, "This can only be used on instances on mindless mobs", confidential: TRUE);
                return null;
            }
            await M.mind_initialize();
        }

        // tg: code/modules/admin/topic.dm:1010
        else if (Dm.truthy(href_list["check_antagonist"]))
            await SSadmin_verbs.dynamic_invoke_verb(usr, typeof(datum_admin_verb_check_antagonists));

        // tg: code/modules/admin/topic.dm:1013
        else if (Dm.truthy(href_list["kick_all_from_lobby"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            if (Dm.truthy(SSticker.IsRoundInProgress()))
            {
                float afkonly = Dm.num(Dm.text2num(href_list["afkonly"]));
                if (!Dm.eq(await tgui_alert(usr, Dm.text("Are you sure you want to kick all [] clients from the lobby??", Dm.truthy(afkonly) ? "AFK" : ""), "Message", Dm.list("Yes", "Cancel")), "Yes"))
                {
                    to_chat(usr, "Kick clients from lobby aborted", confidential: TRUE);
                    return null;
                }
                DmList listkicked = kick_clients_in_lobby(span_danger(Dm.text("You were kicked from the lobby by [].", Dm.truthy(usr.client.holder.fakekey) ? "an Administrator" : Dm.text("[]", usr.client.key))), afkonly);

                string strkicked = "";
                foreach (object name in Dm.each(listkicked))
                    strkicked += Dm.text("[], ", name);
                message_admins(Dm.text("[] has kicked [] clients from the lobby. [] clients kicked: []", key_name_admin(usr), Dm.truthy(afkonly) ? "all AFK" : "all", length(listkicked), strkicked.Length > 0 ? strkicked : "--"));
                log_admin(Dm.text("[] has kicked [] clients from the lobby. [] clients kicked: []", key_name(usr), Dm.truthy(afkonly) ? "all AFK" : "all", length(listkicked), strkicked.Length > 0 ? strkicked : "--"));
            }
            else
                to_chat(usr, "You may only use this when the game is running.", confidential: TRUE);
        }

        // tg: code/modules/admin/topic.dm:1123
        else if (Dm.truthy(href_list["showrelatedacc"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            var C = Dm.locate_ref(href_list["client"]) as client;
            if (C == null || !Dm.@in(C, GLOB.clients))
                return null;
            object thing_to_check;
            if (Dm.eq(href_list["showrelatedacc"], "cid"))
                thing_to_check = C.related_accounts_cid;
            else
                thing_to_check = C.related_accounts_ip;
            thing_to_check = splittext(Dm.str(thing_to_check), ", ");

            DmList dat = Dm.list(Dm.text("Related accounts by []:", uppertext(Dm.str(href_list["showrelatedacc"]))));
            dat.Add(thing_to_check as DmList);

            var browser = Dm.@new<datum_browser>(usr, Dm.text("related_[]", C), Dm.text("[] Related Accounts", C.ckey), 420, 300);
            browser.set_content(dat.Join("<br>"));
            browser.open();
        }

        // tg: code/modules/admin/topic.dm:1142
        else if (Dm.truthy(href_list["centcomlookup"]))
        {
            if (!Dm.truthy(check_rights(R_ADMIN)))
                return null;
            // open_centcom_bans(href_list["centcomlookup"]): an HTTP request to the CentCom Galactic Ban DB (centcom.dm:2)
            admin_deferred("code/modules/admin/topic.dm:1146", "centcomlookup: open_centcom_bans, the CentCom ban database request (no outside HTTP)");
        }

        // tg: code/modules/admin/topic.dm:1218
        else if (Dm.truthy(href_list["newbankey"]))
            // ban_panel(player_key, player_ip, player_cid): the ban panel (sql_ban_system.dm; only is_banned_from is ported, and the bans database)
            admin_deferred("code/modules/admin/topic.dm:1222", "The ban panel: ban_panel of newbankey (sql_ban_system.dm; the bans database), the console's ban command bans a key");

        // tg: code/modules/admin/topic.dm:1332
        else if (Dm.truthy(href_list["admincommend"]))
        {
            var heart_recepient = Dm.locate_ref(href_list["admincommend"]) as mob;
            if (heart_recepient == null || !Dm.truthy(heart_recepient.ckey))
            {
                to_chat(usr, span_warning("This mob either no longer exists or no longer is being controlled by someone!"));
                return null;
            }

            switch (Dm.str(await tgui_alert(usr, "Would you like the effects to apply immediately or at the end of the round? Applying them now will make it clear it was an admin commendation.", "<3?", Dm.list("Apply now", "Apply at round end", "Cancel"))))
            {
                case "Apply now":
                    heart_recepient.receive_heart(usr, instant: TRUE);
                    break;
                case "Apply at round end":
                    heart_recepient.receive_heart(usr);
                    break;
                default:
                    return null;
            }
        }

        // tg: code/modules/admin/topic.dm:39  the Sticky Ban Panel's links
        else if (Dm.truthy(href_list["stickyban"]))
            await stickyban(href_list["stickyban"], href_list);

        // tg: code/modules/admin/topic.dm:1283  the poll panels' links
        else if (is_poll_href(href_list))
            await poll_topic(href_list);

        // the rest of the keys (not translated)
        else
            admin_deferred("code/modules/admin/topic.dm", "This link: its key is not translated (the list at the top of this file)");
        return null;
    }

    // locate(href_list["team"]) in GLOB.antagonist_teams (topic.dm:1182 and the other team commands)
    private static datum_team team_of(object team_ref)
    {
        object found = Dm.locate_ref(team_ref);
        return Dm.@in(found, GLOB.antagonist_teams) ? found as datum_team : null;
    }
}
