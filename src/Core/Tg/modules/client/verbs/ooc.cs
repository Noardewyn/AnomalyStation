// Translated from tgstation (snapshot 1d99bd7f): code/modules/client/verbs/ooc.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// M9 slice A (docs/ai/specs/social.md): the OOC verb, called by the say window's OOC channel (tgui_say's delegate_speech) as the speech
// verbs are (mob_say.cs). The admin side (holder, fakekeys, admin OOC colours, mutes, bans, the admin and access logs) is the admin
// tools (M10, D73): the admin mutes are read; nobody is banned yet. The OOC word filters read config/word_filter.toml (chat_filter.cs).
// Chat emojis (emoji_parse) are pictures of the emoji set (emoji_parse.cs).
// The sender's and the receivers' preferences are their own (the heart, the ignore list, the OOC chat toggle); no player of the
// port has a BYOND membership, so the member badge and the member's OOC colour never show.

public partial class datum_controller_global_vars
{
    // tg: code/modules/client/verbs/ooc.dm:1  GLOBAL_VAR_INIT(OOC_COLOR, null)//If this is null, use the CSS for OOC. Otherwise, use a custom colour.
    public object OOC_COLOR;

    // tg: code/modules/client/verbs/ooc.dm:1
    public virtual void InitGlobalOOC_COLOR()
    {
        OOC_COLOR = null;
        Dm.append(ref gvars_datum_init_order, "OOC_COLOR");
    }

    // tg: code/modules/client/verbs/ooc.dm:2  GLOBAL_VAR_INIT(normal_ooc_colour, "#002eb8")
    public object normal_ooc_colour;

    // tg: code/modules/client/verbs/ooc.dm:2
    public virtual void InitGlobalnormal_ooc_colour()
    {
        normal_ooc_colour = "#002eb8";
        Dm.append(ref gvars_datum_init_order, "normal_ooc_colour");
    }
}

public partial class client : datum
{
    ///talking in OOC uses this
    // tg: code/modules/client/verbs/ooc.dm:5  GAME_VERB(/client, ooc, VERB_OOC, null): the body
    public virtual async DmTask __gvb_ooc(DmList structured_args = null)
    {
        object msg = structured_args["msg"];
        if (Dm.truthy(GLOB.say_disabled)) //This is here to try to identify lag problems
        {
            to_chat(usr, span_danger(I18n.T("Speech is currently admin-disabled.")));
            return;
        }

        object client_initalized = VALIDATE_CLIENT_INITIALIZATION(this);
        if (mob == null || !Dm.truthy(client_initalized))
        {
            if (!Dm.truthy(client_initalized))
                unvalidated_client_error(this); // we only want to throw this warning message when it's directly related to client failure.

            to_chat(usr, span_warning(I18n.T("Failed to send your OOC message. You attempted to send the following message:\n[]", span_big(Dm.str(msg)))));
            return;
        }

        if (holder == null)
        {
            if (!Dm.truthy(GLOB.ooc_allowed))
            {
                to_chat(this, span_danger(I18n.T("OOC is globally muted.")));
                return;
            }
            if (!Dm.truthy(GLOB.dooc_allowed) && Dm.eq(mob.stat, DEAD))
            {
                to_chat(usr, span_danger(I18n.T("OOC for dead mobs has been turned off.")));
                return;
            }
            // tg: :26
            if (Dm.truthy(Dm.bitand(prefs.muted, MUTE_OOC)))
            {
                to_chat(this, span_danger(I18n.T("You cannot use OOC (muted).")));
                return;
            }
        }
        if (Dm.truthy(is_banned_from(ckey, "OOC")))
        {
            to_chat(this, span_danger(I18n.T("You have been banned from OOC.")));
            return;
        }
        if (QDELETED(this))
            return;

        msg = trim(copytext_char(sanitize(msg), 1, MAX_MESSAGE_LEN));
        object raw_msg = msg;

        DmList filter_result = is_ooc_filtered(msg);
        if (!CAN_BYPASS_FILTER(usr) && filter_result != null)
        {
            REPORT_CHAT_FILTER_TO_USER(usr, filter_result);
            log_filter("OOC", msg, filter_result);
            return;
        }

        // Protect filter bypassers from themselves.
        // Demote hard filter results to soft filter results if necessary due to the danger of accidentally speaking in OOC.
        DmList soft_filter_result = filter_result ?? is_soft_ooc_filtered(msg);

        if (soft_filter_result != null)
        {
            if (!Dm.eq(await tgui_alert(usr, I18n.T("Your message contains \"[]\". \"[]\", Are you sure you want to say it?", soft_filter_result[CHAT_FILTER_INDEX_WORD], soft_filter_result[CHAT_FILTER_INDEX_REASON]), I18n.T("Soft Blocked Word"), Dm.list("Yes", "No")), "Yes"))
                return;
            message_admins(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term. Message: \"[]\"", ADMIN_LOOKUPFLW(usr), soft_filter_result[CHAT_FILTER_INDEX_WORD], html_encode(msg)));
            log_admin_private(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term. Message: \"[]\"", key_name(usr), soft_filter_result[CHAT_FILTER_INDEX_WORD], msg));
        }

        if (!Dm.truthy(msg))
            return;

        // tg: :55
        msg = emoji_parse(msg);

        if (Dm.truthy(SSticker.HasRoundStarted()) && (Dm.@in(Dm.textchar(msg, 1), Dm.list(".", ";", ":", "#")) || Dm.truthy(findtext_char(msg, "say", 1, 5))))
        {
            if (!Dm.eq(await tgui_alert(usr, I18n.T("Your message \"[]\" looks like it was meant for in game communication, say it in OOC?", raw_msg), I18n.T("Meant for OOC?"), Dm.list(I18n.T("Yes"), I18n.T("No"))), I18n.T("Yes")))
                return;
        }

        if (holder == null)
        {
            if (Dm.truthy(handle_spam_prevention(msg, MUTE_OOC)))
                return;
            if (Dm.truthy(findtext(msg, "byond://")))
            {
                to_chat(this, span_boldannounce(I18n.T("Advertising other servers is not allowed.")));
                log_admin(Dm.text("[] has attempted to advertise in OOC: []", key_name(this), msg));
                message_admins(Dm.text("[] has attempted to advertise in OOC: []", key_name_admin(this), msg));
                return;
            }
        }

        if (!Dm.truthy(Dm.bitand(get_chat_toggles(this), CHAT_OOC)))
        {
            to_chat(this, span_danger(I18n.T("You have OOC muted.")));
            return;
        }

        // tg: :76
        mob.log_talk(raw_msg, LOG_OOC);

        object keyname = key;
        // tg: :77-93  the key's tags: the heart of a commended player (prefs.hearted, client_procs.dm adjust_heart), the emoji set's
        // picture in place of the chat sheet's "emoji-heart" (DV937); the BYOND member badge (prefs.unlock_content with MEMBER_PUBLIC) and
        // the member's OOC colour need a BYOND membership, which no player of the port has
        string key_prefix = "";
        if (Dm.truthy(prefs?.hearted))
            key_prefix = Dm.text("<span style='vertical-align: text-top; padding-right: 0.2em'>[]</span>", icon2html(EMOJI_SET, world, "heart", extra_classes: "emoji"));
        keyname = Dm.text("[][]", key_prefix, keyname);

        //The linkify span classes and linkify=TRUE below make ooc text get clickable chat href links if you pass in something resembling a url
        foreach (client receiver in Dm.each<client>(GLOB.clients))
        {
            if (receiver.prefs == null) // Client being created or deleted
                continue;
            if (!Dm.truthy(Dm.bitand(get_chat_toggles(receiver), CHAT_OOC)))
                continue;
            if (holder != null && Dm.truthy(holder.fakekey) && Dm.@in(holder.fakekey, receiver.prefs.ignoring))
                continue;
            float avoid_highlight = receiver == this ? TRUE : FALSE;
            if (holder != null)
            {
                if (!Dm.truthy(holder.fakekey) || receiver.holder != null)
                {
                    if (Dm.truthy(check_rights_for(this, R_ADMIN)))
                    {
                        object ooc_color = Dm.truthy(ooc_colour) ? ooc_colour : prefs.read_preference(typeof(datum_preference_color_ooc_color));
                        to_chat(receiver, span_adminooc(Dm.text("[][] <EM>[][]:</EM> <span class='message linkify'>[]</span>", Dm.truthy(config.Get(typeof(datum_config_entry_flag_allow_admin_ooccolor))) && Dm.truthy(ooc_color) ? Dm.text("<font color=[]>", ooc_color) : "", span_prefix(I18n.T("OOC:")), keyname, Dm.truthy(holder.fakekey) ? Dm.text("/([])", holder.fakekey) : "", msg)), avoid_highlighting: avoid_highlight);
                    }
                    else
                        to_chat(receiver, span_adminobserverooc(span_prefix(I18n.T("OOC:</span> <EM>[][]:</EM> <span class='message linkify'>[]", keyname, Dm.truthy(holder.fakekey) ? Dm.text("/([])", holder.fakekey) : "", msg))), avoid_highlighting: avoid_highlight);
                }
                else
                {
                    if (Dm.truthy(GLOB.OOC_COLOR))
                        to_chat(receiver, Dm.text("<span class='oocplain'><font color='[]'><b>[] <EM>[]:</EM> <span class='message linkify'>[]</span></b></font></span>", GLOB.OOC_COLOR, span_prefix(I18n.T("OOC:")), Dm.truthy(holder.fakekey) ? holder.fakekey : key, msg), avoid_highlighting: avoid_highlight);
                    else
                        to_chat(receiver, span_ooc(span_prefix(I18n.T("OOC:</span> <EM>[]:</EM> <span class='message linkify'>[]", Dm.truthy(holder.fakekey) ? holder.fakekey : key, msg))), avoid_highlighting: avoid_highlight);
                }
            }
            else if (!Dm.@in(key, receiver.prefs.ignoring))
            {
                if (Dm.truthy(ooc_colour))
                    to_chat(receiver, Dm.text("<span class='oocplain'><font color='[]'><b>[] <EM>[]:</EM> <span class='message linkify'>[]</span></b></font></span>", ooc_colour, span_prefix(I18n.T("OOC:")), keyname, msg), avoid_highlighting: avoid_highlight);
                else if (Dm.truthy(GLOB.OOC_COLOR))
                    to_chat(receiver, Dm.text("<span class='oocplain'><font color='[]'><b>[] <EM>[]:</EM> <span class='message linkify'>[]</span></b></font></span>", GLOB.OOC_COLOR, span_prefix(I18n.T("OOC:")), keyname, msg), avoid_highlighting: avoid_highlight);
                else
                    to_chat(receiver, span_ooc(span_prefix(I18n.T("OOC:</span> <EM>[]:</EM> <span class='message linkify'>[]", keyname, msg))), avoid_highlighting: avoid_highlight);
            }
        }
    }

    // tg: code/modules/client/verbs/ooc.dm:5  the verb proc (as say_verb's, mob_say.cs): a detached call of the body; the one argument
    // (VERB_ARG_SOURCE_INPUT) is the positional message.
    public virtual void ooc(object msg = null, params object[] __extra)
    {
        Waiting.Detach(__gvb_ooc(Dm.list(Dm.kv("msg", msg))));
    }

    // tg: code/modules/client/verbs/ooc.dm:173  GAME_VERB_DESC(/client, motd, "MOTD", "Check the Message of the Day", "OOC"): the body
    public virtual async DmTask __gvb_motd(DmList structured_args = null)
    {
        object motd = config.motd;
        if (Dm.truthy(motd))
            to_chat(this, Dm.text("<span class='infoplain'><div class=\"motd\">[]</div></span>", motd), handle_whitespace: FALSE);
        else
            to_chat(this, span_notice(I18n.T("The Message of the Day has not been set.")));
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/ooc.dm:173  the verb proc
    public virtual void motd(params object[] __extra)
    {
        Waiting.Detach(__gvb_motd(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:197  GAME_VERB_DESC(/client, select_ignore, "Ignore", "Ignore a player's messages on the OOC channel", "OOC"): the body
    public virtual async DmTask __gvb_select_ignore(DmList structured_args = null)
    {
        // Make a list to choose players from
        DmList players = Dm.list();

        // Use keys and fakekeys for the same purpose
        object displayed_key = "";

        // Try to add every player who's online to the list
        foreach (client C in Dm.each<client>(GLOB.clients))
        {
            // Don't add ourself
            if (C == this)
                continue;

            // Don't add players we've already ignored if they're not using a fakekey
            if (Dm.@in(C.key, prefs.ignoring) && !Dm.truthy(C.holder?.fakekey))
                continue;

            // Don't add players using a fakekey we've already ignored
            if (C.holder != null && Dm.truthy(C.holder.fakekey) && Dm.@in(C.holder.fakekey, prefs.ignoring))
                continue;

            // Use the player's fakekey if they're using one
            if (Dm.truthy(C.holder?.fakekey))
                displayed_key = C.holder.fakekey;
            // Use the player's key if they're not using a fakekey
            else
                displayed_key = C.key;

            // Check if both we and the player are ghosts and they're not using a fakekey
            if (isobserver(mob) && isobserver(C.mob) && !Dm.truthy(C.holder?.fakekey))
                players[Dm.text("[](ghost)", displayed_key)] = displayed_key; // Show us if the player is a ghost or not after their displayed key
            // Add the player's displayed key to the list if we or the player aren't a ghost or they're using a fakekey
            else
                players[displayed_key] = displayed_key;
        }

        // Check if the list is empty
        if (Dm.length(players) == 0)
        {
            // Express that there are no players we can ignore in chat
            to_chat(this, span_infoplain(I18n.T("There are no other players you can ignore!")));
            return;
        }

        // Sort the list
        players = sort_list(players) as DmList;

        // Request the player to ignore
        object selection = await tgui_input_list(this, "Select a player", "Ignore", players);

        // Stop running if we didn't receieve a valid selection
        if (selection == null || !Dm.@in(selection, players))
            return;

        // Store the selected player
        selection = players[selection];

        // Check if the selected player is on our ignore list
        if (Dm.@in(selection, prefs.ignoring))
        {
            to_chat(this, span_infoplain(I18n.T("You are already ignoring []!", selection)));
            return;
        }

        // Add the selected player to our ignore list
        prefs.ignoring.Add(selection);

        // Save our preferences
        prefs.save_preferences();

        to_chat(this, span_infoplain(I18n.T("You are now ignoring [] on the OOC channel.", selection)));
    }

    // tg: code/modules/client/verbs/ooc.dm:197  the verb proc
    public virtual void select_ignore(params object[] __extra)
    {
        Waiting.Detach(__gvb_select_ignore(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:262  GAME_VERB_DESC(/client, select_unignore, "Unignore", "Stop ignoring a player's messages on the OOC channel", "OOC"): the body
    public virtual async DmTask __gvb_select_unignore(DmList structured_args = null)
    {
        // Check if we've ignored any players
        if (Dm.length(prefs.ignoring) == 0)
        {
            to_chat(this, span_infoplain(I18n.T("You haven't ignored any players!")));
            return;
        }

        // Request the player to unignore
        object selection = await tgui_input_list(this, "Select a player", "Unignore", prefs.ignoring);

        // Stop running if we didn't receive a selection
        if (selection == null)
            return;

        // Check if the selected player is not on our ignore list
        if (!Dm.@in(selection, prefs.ignoring))
        {
            to_chat(this, span_infoplain(I18n.T("You are not ignoring []!", selection)));
            return;
        }

        // Remove the selected player from our ignore list
        prefs.ignoring.Remove(selection);

        // Save our preferences
        prefs.save_preferences();

        to_chat(this, span_infoplain(I18n.T("You are no longer ignoring [] on the OOC channel.", selection)));
    }

    // tg: code/modules/client/verbs/ooc.dm:262  the verb proc
    public virtual void select_unignore(params object[] __extra)
    {
        Waiting.Detach(__gvb_select_unignore(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:180  GAME_VERB_PROC_DESC(/client, self_notes, "View Admin Remarks", ...): the body
    public virtual async DmTask __gvb_self_notes(DmList structured_args = null)
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_see_own_notes))))
        {
            to_chat(usr, span_notice("Sorry, that function is not enabled on this server."));
            return;
        }

        browse_messages(null, usr.ckey, null, TRUE);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/ooc.dm:180  the verb proc
    public virtual void self_notes(params object[] __extra)
    {
        Waiting.Detach(__gvb_self_notes(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:188  GAME_VERB_PROC_DESC(/client, self_playtime, "View tracked playtime", ...): the body
    public virtual async DmTask __gvb_self_playtime(DmList structured_args = null)
    {
        if (!Dm.truthy(config.Get(typeof(datum_config_entry_flag_use_exp_tracking))))
        {
            to_chat(usr, span_notice("Sorry, tracking is currently disabled."));
            return;
        }

        Dm.@new<datum_job_report_menu>(this, usr);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/ooc.dm:188  the verb proc
    public virtual void self_playtime(params object[] __extra)
    {
        Waiting.Detach(__gvb_self_playtime(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:308  GAME_VERB_PROC_DESC(/client, show_previous_roundend_report, "Your Last Round", ...): the body
    public virtual async DmTask __gvb_show_previous_roundend_report(DmList structured_args = null)
    {
        await SSticker.show_roundend_report(this, report_type: datum_controller_subsystem_ticker.PERSONAL_LAST_ROUND);
    }

    // tg: code/modules/client/verbs/ooc.dm:308  the verb proc
    public virtual void show_previous_roundend_report(params object[] __extra)
    {
        Waiting.Detach(__gvb_show_previous_roundend_report(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:312  GAME_VERB_PROC_DESC(/client, show_servers_last_roundend_report, "Server's Last Round", ...): the body
    public virtual async DmTask __gvb_show_servers_last_roundend_report(DmList structured_args = null)
    {
        await SSticker.show_roundend_report(this, report_type: datum_controller_subsystem_ticker.SERVER_LAST_ROUND);
    }

    // tg: code/modules/client/verbs/ooc.dm:312  the verb proc
    public virtual void show_servers_last_roundend_report(params object[] __extra)
    {
        Waiting.Detach(__gvb_show_servers_last_roundend_report(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:423  GAME_VERB_DESC(/client, map_vote_tally_count, "Show Map Vote Tallies", ...): the body
    public virtual async DmTask __gvb_map_vote_tally_count(DmList structured_args = null)
    {
        to_chat(mob, SSmap_vote.tally_printout);
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/ooc.dm:423  the verb
    public virtual void map_vote_tally_count(params object[] __extra)
    {
        Waiting.Detach(__gvb_map_vote_tally_count(Dm.list()));
    }

    // tg: code/modules/client/verbs/ooc.dm:414  GAME_VERB_HIDDEN(/client, fix_stat_panel, "Fix Stat Panel"): the body
    public virtual async DmTask __gvb_fix_stat_panel(DmList structured_args = null)
    {
        init_verbs();
        await DmTask.CompletedTask;
    }

    // tg: code/modules/client/verbs/ooc.dm:414  the verb proc
    public virtual void fix_stat_panel(params object[] __extra)
    {
        Waiting.Detach(__gvb_fix_stat_panel(Dm.list()));
    }
}

// tg: code/modules/client/verbs/ooc.dm:131 (interleaved types, rules 1.9; M10 slice F: the ticker turns OOC off at the round start)
public static partial class GlobalProcs
{
    // tg: code/modules/client/verbs/ooc.dm:131
    public static void toggle_ooc(object toggle = null)
    {
        if (toggle != null) //if we're specifically en/disabling ooc
        {
            if (!Dm.eq(toggle, GLOB.ooc_allowed))
                GLOB.ooc_allowed = Dm.num(toggle);
            else
                return;
        }
        else //otherwise just toggle it
            GLOB.ooc_allowed = Dm.truthy(GLOB.ooc_allowed) ? FALSE : TRUE;
        to_chat(world, Dm.text("<span class='oocplain'><B>The OOC channel has been globally [].</B></span>", Dm.truthy(GLOB.ooc_allowed) ? "enabled" : "disabled"));
    }

    // tg: code/modules/client/verbs/ooc.dm:141
    public static void toggle_dooc(object toggle = null)
    {
        if (toggle != null)
        {
            if (!Dm.eq(toggle, GLOB.dooc_allowed))
                GLOB.dooc_allowed = Dm.num(toggle);
            else
                return;
        }
        else
            GLOB.dooc_allowed = Dm.truthy(GLOB.dooc_allowed) ? FALSE : TRUE;
    }
}
