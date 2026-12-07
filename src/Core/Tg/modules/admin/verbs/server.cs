// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/server.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Every verb of the file but Toggle Hub (the BYOND hub listing is not ported: world.update_hub_visibility is not translated) and the TGS
// parts of Reboot World (TGS is not ported: no TGS restart options, no round end event). BYOND's alert() and input() are tgui's prompts
// (DV217, DV340); an input as num|null takes any number.

public static partial class GlobalProcs
{
    // input(...) as num|null: any number, fractions kept
    internal static async DmTask<object> admin_num_input(object user, object message, object title, object @default = null)
        => await tgui_input_number(user, message, title, @default, 1000000000, -1000000000, round_value: FALSE);
}

// tg: code/modules/admin/verbs/server.dm:5  ADMIN_VERB(toggle_random_events, R_SERVER, "Toggle Random Events", "Toggles random events on or off.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_random_events : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        float new_are = Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_random_events))) ? FALSE : TRUE;
        await config.Set(typeof(datum_config_entry_flag_allow_random_events), new_are);
        message_admins(Dm.text("[] has [] random events.", key_name_admin(user), Dm.truthy(new_are) ? "enabled" : "disabled"));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Random Events", Dm.truthy(new_are) ? "Enabled" : "Disabled")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/server.dm:23  ADMIN_VERB(restart, R_SERVER, "Reboot World", "Restarts the world immediately.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_restart : datum_admin_verb
{
    // tg: code/modules/admin/verbs/server.dm:16-21  the reboot methods
    private const string REGULAR_RESTART = "Regular Restart";
    private const string REGULAR_RESTART_DELAYED = "Regular Restart (with delay)";
    private const string HARD_RESTART = "Hard Restart (No Delay/Feedback Reason)";
    private const string HARDEST_RESTART = "Hardest Restart (No actions, just reboot)";

    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        DmList options = Dm.list(REGULAR_RESTART, REGULAR_RESTART_DELAYED, HARD_RESTART);

        // this option runs a codepath that can leak db connections because it skips subsystem (specifically SSdbcore) shutdown
        if (!Dm.truthy(SSdbcore.IsConnected()))
            Dm.append(options, HARDEST_RESTART);

        // world.TgsAvailable(): the NO_EVENT_RESTART and TGS_RESTART options (TGS is not ported)

        if (Dm.truthy(SSticker.admin_delay_notice))
        {
            if (!Dm.eq(await tgui_alert(user, Dm.text("Are you sure? An admin has already delayed the round end for the following reason: []", SSticker.admin_delay_notice), "Confirmation", Dm.list("Yes", "No")), "Yes"))
                return;
        }

        object result = await tgui_input_list(user, "Select reboot method", "World Reboot", options, options[1]);
        if (result == null)
            return;

        // BLACKBOX_LOG_ADMIN_VERB("Reboot World"): the blackbox (not translated)
        string init_by = Dm.text("Initiated by [].", Dm.truthy(user.holder.fakekey) ? "Admin" : user.key);
        switch (Dm.str(result))
        {
            case REGULAR_RESTART:
            case REGULAR_RESTART_DELAYED:
            {
                object delay = 1;
                if (Dm.eq(result, REGULAR_RESTART_DELAYED))
                    delay = await admin_num_input(user, "What delay should the restart have (in seconds)?", "Restart Delay", 5);
                if (!Dm.truthy(delay))
                    return;
                if (!Dm.truthy(user.is_localhost()))
                {
                    if (!Dm.eq(await tgui_alert(user, "Are you sure you want to restart the server?", "This server is live", Dm.list("Restart", "Cancel")), "Restart"))
                        return;
                }

                // SSticker.TriggerRoundEndTgsEvent(): TGS is not ported
                // set waitfor = FALSE: the reboot waits for the round end sound and the countdown
                Waiting.Detach(SSticker.Reboot(init_by, Dm.text("admin reboot - by [] []", user.key, Dm.truthy(user.holder.fakekey) ? "(stealth)" : ""), Dm.num(delay) * 10));
                break;
            }
            case HARD_RESTART:
                to_chat(Dm.world, Dm.text("World reboot - []", init_by));
                await Dm.world.Reboot();
                break;
            case HARDEST_RESTART:
                to_chat(Dm.world, Dm.text("Hard world reboot - []", init_by));
                await Dm.world.Reboot(fast_track: TRUE);
                break;
        }
    }
}

// tg: code/modules/admin/verbs/server.dm:76  ADMIN_VERB(cancel_reboot, R_SERVER, "Cancel Reboot", "Cancels a pending world reboot.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_cancel_reboot : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!Dm.truthy(SSticker.cancel_reboot(user.mob)))
            return;
        log_admin(Dm.text("[] cancelled the pending world reboot.", key_name(user)));
        message_admins(Dm.text("[] cancelled the pending world reboot.", key_name_admin(user)));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/server.dm:83  ADMIN_VERB(end_round, R_SERVER, "End Round", "Forcibly ends the round and allows the server to restart normally.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_end_round : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object confirm = await tgui_alert(user, "End the round and  restart the game world?", "End Round", Dm.list("Yes", "Cancel"));
        if (!Dm.eq(confirm, "Yes"))
            return;
        SSticker.force_ending = FORCE_END_ROUND;
        // BLACKBOX_LOG_ADMIN_VERB("End Round"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/server.dm:90  ADMIN_VERB(toggle_ooc, R_ADMIN, "Toggle OOC", "Toggle the OOC channel on or off.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_ooc : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        toggle_ooc();
        log_admin(Dm.text("[] toggled OOC.", key_name(user)));
        message_admins(Dm.text("[] toggled OOC.", key_name_admin(user)));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle OOC", Dm.truthy(GLOB.ooc_allowed) ? "Enabled" : "Disabled"));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/server.dm:97  ADMIN_VERB(toggle_ooc_dead, R_ADMIN, "Toggle Dead OOC", "Toggle the OOC channel for dead players on or off.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_ooc_dead : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        toggle_dooc();
        log_admin(Dm.text("[] toggled OOC.", key_name(user)));
        message_admins(Dm.text("[] toggled Dead OOC.", key_name_admin(user)));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Dead OOC", Dm.truthy(GLOB.dooc_allowed) ? "Enabled" : "Disabled"));
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/server.dm:104  ADMIN_VERB(toggle_vote_dead, R_ADMIN, "Toggle Dead Vote", "Toggle the vote for dead players on or off.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_vote_dead : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        await SSvote.toggle_dead_voting(user.mob);
    }
}

// tg: code/modules/admin/verbs/server.dm:107  ADMIN_VERB(start_now, R_SERVER, "Start Now", "Start the round RIGHT NOW.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_start_now : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (!(Dm.eq(SSticker.current_state, GAME_STATE_PREGAME) || Dm.eq(SSticker.current_state, GAME_STATE_STARTUP)))
        {
            to_chat(user, span_warning(span_red("The game has already started!")));
            return;
        }

        if (Dm.truthy(SSticker.start_immediately))
        {
            SSticker.start_immediately = FALSE;
            SSticker.SetTimeLeft(3 * MINUTES);
            to_chat(Dm.world, span_big(span_notice("The game will start in 3 minutes.")));
            Dm.output_to(Dm.world, Dm.sound(Dm.resource("sound/announcer/default/attention.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            message_admins(span_adminnotice(Dm.text("[] has cancelled immediate game start. Game will start in 3 minutes.", key_name_admin(user))));
            log_admin(Dm.text("[] has cancelled immediate game start.", key_name(user)));
            return;
        }

        if (!Dm.truthy(user.is_localhost()))
        {
            object response = await tgui_alert(user, "Are you sure you want to start the round?", "Start Now", Dm.list("Start Now", "Cancel"));
            if (!Dm.eq(response, "Start Now"))
                return;
        }
        SSticker.start_immediately = TRUE;

        log_admin(Dm.text("[] has started the game.", key_name(user)));
        message_admins(Dm.text("[] has started the game.", key_name_admin(user)));
        if (Dm.eq(SSticker.current_state, GAME_STATE_STARTUP))
            message_admins("The server is still setting up, but the round will be started as soon as possible.");
        // BLACKBOX_LOG_ADMIN_VERB("Start Now"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/server.dm:132  ADMIN_VERB(delay_round_end, R_SERVER, "Delay Round End", "Prevent the server from restarting.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_delay_round_end : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (Dm.truthy(SSticker.delay_end))
        {
            await tgui_alert(user, Dm.text("The round end is already delayed. The reason for the current delay is: \"[]\"", SSticker.admin_delay_notice), "Alert", Dm.list("Ok"));
            return;
        }

        // input(...) as null|text: the raw text, as BYOND's input() keeps it
        object delay_reason = await tgui_input_text(user, "Enter a reason for delaying the round end", "Round Delay Reason", encode: FALSE);

        if (delay_reason == null)
            return;

        if (Dm.truthy(SSticker.delay_end))
        {
            await tgui_alert(user, Dm.text("The round end is already delayed. The reason for the current delay is: \"[]\"", SSticker.admin_delay_notice), "Alert", Dm.list("Ok"));
            return;
        }

        SSticker.delay_end = TRUE;
        SSticker.admin_delay_notice = Dm.str(delay_reason);
        if (SSticker.reboot_timer != null)
            SSticker.cancel_reboot(user.mob);

        log_admin(Dm.text("[] delayed the round end for reason: []", key_name(user), SSticker.admin_delay_notice));
        message_admins(Dm.text("[] delayed the round end for reason: []", key_name_admin(user), SSticker.admin_delay_notice));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Delay Round End", Dm.text("Reason: []", delay_reason))); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/server.dm:156  ADMIN_VERB(toggle_enter, R_SERVER, "Toggle Entering", "Toggle the ability to enter the game.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_enter : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        if (SSlag_switch == null || !Dm.truthy(SSlag_switch.initialized))
            return;
        SSlag_switch.set_measure(DISABLE_NON_OBSJOBS, SSlag_switch.measure(DISABLE_NON_OBSJOBS) ? FALSE : TRUE);
        log_admin(Dm.text("[] toggled new player game entering. Lag Switch at index ([])", key_name(user), DISABLE_NON_OBSJOBS));
        message_admins(Dm.text("[] toggled new player game entering [].", key_name_admin(user), SSlag_switch.measure(DISABLE_NON_OBSJOBS) ? "OFF" : "ON"));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Entering", !SSlag_switch.measure(DISABLE_NON_OBSJOBS) ? "Enabled" : "Disabled")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/admin/verbs/server.dm:165  ADMIN_VERB(toggle_ai, R_SERVER, "Toggle AI", "Toggle the ability to choose AI jobs.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_ai : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        bool alai = Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_ai)));
        await config.Set(typeof(datum_config_entry_flag_allow_ai), alai ? FALSE : TRUE);
        if (alai)
            to_chat(Dm.world, span_bold("The AI job is no longer chooseable."), confidential: TRUE);
        else
            to_chat(Dm.world, "<B>The AI job is chooseable now.</B>", confidential: TRUE);
        log_admin(Dm.text("[] toggled AI allowed.", key_name(user)));
        Dm.world.update_status();
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle AI", !alai ? "Disabled" : "Enabled")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/server.dm:178  ADMIN_VERB(toggle_respawn, R_SERVER, "Toggle Respawn", "Toggle the ability to respawn.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_respawn : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object respawn_state = config.Get(typeof(datum_config_entry_flag_allow_respawn));
        float new_state = -1;
        string new_state_text = "";
        if (Dm.eq(respawn_state, RESPAWN_FLAG_DISABLED)) // respawn currently disabled
        {
            new_state = RESPAWN_FLAG_FREE;
            new_state_text = "Enabled";
            to_chat(Dm.world, span_bold("You may now respawn."), confidential: TRUE);
        }
        else if (Dm.eq(respawn_state, RESPAWN_FLAG_FREE)) // respawn currently enabled
        {
            new_state = RESPAWN_FLAG_NEW_CHARACTER;
            new_state_text = "Enabled, Different Slot";
            to_chat(Dm.world, span_bold("You may now respawn as a different character."), confidential: TRUE);
        }
        else if (Dm.eq(respawn_state, RESPAWN_FLAG_NEW_CHARACTER)) // respawn currently enabled for different slot characters only
        {
            new_state = RESPAWN_FLAG_DISABLED;
            new_state_text = "Disabled";
            to_chat(Dm.world, span_bold("You may no longer respawn."), confidential: TRUE);
        }
        else
            // WARNING(MSG) (__DEFINES/logging.dm), expanded inline
            warning(Dm.text("[] in [] at line [] src: [] usr: [].", Dm.text("Invalid respawn state in config: []", respawn_state), "code/modules/admin/verbs/server.dm", 200, this, usr));

        if (new_state == -1)
        {
            to_chat(user, span_warning("The config for respawn is set incorrectly, please complain to your nearest server host (or fix it yourself). In the meanwhile respawn has been set to \"Off\"."));
            new_state = RESPAWN_FLAG_DISABLED;
            new_state_text = "Disabled";
        }

        await config.Set(typeof(datum_config_entry_flag_allow_respawn), new_state);

        message_admins(span_adminnotice(Dm.text("[] toggled respawn to \"[]\".", key_name_admin(user), new_state_text)));
        log_admin(Dm.text("[] toggled respawn to \"[]\".", key_name(user), new_state_text));

        Dm.world.update_status();
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Respawn", new_state_text)); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}

// tg: code/modules/admin/verbs/server.dm:212  ADMIN_VERB(delay, R_SERVER, "Delay Pre-Game", "Delay the game start.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_delay : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        object newtime = await admin_num_input(user, "Set a new time in seconds. Set -1 for indefinite delay.", "Set Delay", Dm.round(Dm.num(SSticker.GetTimeLeft()) / 10));
        if (!Dm.truthy(newtime))
            return;
        if (Dm.num(SSticker.current_state) > GAME_STATE_PREGAME)
        {
            await tgui_alert(user, "Too late... The game has already started!");
            return;
        }
        float new_time = Dm.num(newtime) * 10;
        SSticker.SetTimeLeft(new_time);
        SSticker.start_immediately = FALSE;
        if (new_time < 0)
        {
            to_chat(Dm.world, span_infoplain("<b>The game start has been delayed.</b>"), confidential: TRUE);
            log_admin(Dm.text("[] delayed the round start.", key_name(user)));
        }
        else
        {
            to_chat(Dm.world, span_infoplain(span_bold(Dm.text("The game will start in [].", DisplayTimeText(new_time)))), confidential: TRUE);
            Dm.output_to(Dm.world, Dm.sound(Dm.resource("sound/announcer/default/attention.ogg"))); // SEND_SOUND (DIRECT_OUTPUT, rules 12)
            log_admin(Dm.text("[] set the pre-game delay to [].", key_name(user), DisplayTimeText(new_time)));
        }
        // BLACKBOX_LOG_ADMIN_VERB("Delay Game Start"): the blackbox (not translated)
    }
}

// tg: code/modules/admin/verbs/server.dm:230  ADMIN_VERB(set_admin_notice, R_SERVER, "Set Admin Notice", "Set an announcement that appears to everyone who joins the server. Only lasts this round.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_set_admin_notice : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // DEVIATION(DV340): input(...) as message|null is tgui's multiline text prompt
        object new_admin_notice = await tgui_input_text(
            user,
            "Set a public notice for this round. Everyone who joins the server will see it.\n(Leaving it blank will delete the current notice):",
            "Set Notice",
            GLOB.admin_notice,
            multiline: TRUE,
            encode: FALSE); // as message is raw text: admins may put HTML in the notice
        if (new_admin_notice == null)
            return;
        if (Dm.eq(new_admin_notice, GLOB.admin_notice))
            return;
        if (Dm.eq(new_admin_notice, ""))
        {
            message_admins(Dm.text("[] removed the admin notice.", key_name(user)));
            log_admin(Dm.text("[] removed the admin notice:\n[]", key_name(user), GLOB.admin_notice));
        }
        else
        {
            message_admins(Dm.text("[] set the admin notice.", key_name(user)));
            log_admin(Dm.text("[] set the admin notice:\n[]", key_name(user), new_admin_notice));
            to_chat(world, span_adminnotice(Dm.text("<b>Admin Notice:</b>\n \t []", new_admin_notice)), confidential: TRUE);
        }
        // BLACKBOX_LOG_ADMIN_VERB("Set Admin Notice"): the blackbox (not translated)
        GLOB.admin_notice = new_admin_notice;
    }
}

// tg: code/modules/admin/verbs/server.dm:251  ADMIN_VERB(toggle_guests, R_SERVER, "Toggle Guests", "Toggle the ability for guests to enter the game.", ADMIN_CATEGORY_SERVER)
public partial class datum_admin_verb_toggle_guests : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        float new_guest_ban = Dm.truthy(config.Get(typeof(datum_config_entry_flag_guest_ban))) ? FALSE : TRUE;
        await config.Set(typeof(datum_config_entry_flag_guest_ban), new_guest_ban);
        if (Dm.truthy(new_guest_ban))
            to_chat(Dm.world, span_bold("Guests may no longer enter the game."), confidential: TRUE);
        else
            to_chat(Dm.world, "<B>Guests may now enter the game.</B>", confidential: TRUE);
        log_admin(Dm.text("[] toggled guests game entering []allowed.", key_name(user), !Dm.truthy(new_guest_ban) ? "" : "dis"));
        message_admins(span_adminnotice(Dm.text("[] toggled guests game entering []allowed.", key_name_admin(user), !Dm.truthy(new_guest_ban) ? "" : "dis")));
        SSblackbox.record_feedback("nested tally", "admin_toggle", 1, Dm.list("Toggle Guests", !Dm.truthy(new_guest_ban) ? "Enabled" : "Disabled")); // If you are copy-pasting this, ensure the 4th parameter is unique to the new proc!
    }
}
