// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/mob_say.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

//Speech verbs.

// M9 slice A (docs/ai/specs/social.md). The verbs are called by tg's say window (tgui_say's delegate_speech, protocol version 38) as
// /client/verb calls of the mob; QUEUE_OR_CALL_VERB_FOR(VERB_CALLBACK(...), SSspeech_controller) queues the speech for the next tick
// when a verb runs during BYOND's map send, else calls it: the port's verbs run in the host's command phase, so it is a detached
// call (as ClientSeam.Topic's). The IC word filters (is_ic_filtered, is_soft_ic_filtered) read config/word_filter.toml (chat_filter.cs).
// The lag switch's slowmode is
// read from SSlag_switch, here and in say_dead.

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/verbs/mapping.dm:187  GLOBAL_VAR_INIT(say_disabled, FALSE) (an admin verb toggles it, M10; the speech
    // verbs read it, so it is declared here)
    public object say_disabled;

    // tg: code/modules/admin/verbs/mapping.dm:187
    public virtual void InitGlobalsay_disabled()
    {
        say_disabled = FALSE;
        Dm.append(ref gvars_datum_init_order, "say_disabled");
    }
}

public partial class mob : atom_movable
{
    // tg: code/modules/mob/mob_say.dm:186  #define MESSAGE_MODS_LENGTH 7 (file-local, #undef at :240)
    ///The amount of items we are looking for in the message
    private const float MESSAGE_MODS_LENGTH = 7;

    ///what clients use to speak. when you type a message into the chat bar in say mode, this is the first thing that goes off serverside.
    // tg: code/modules/mob/mob_say.dm:4  GAME_VERB(/mob, say_verb, VERB_SAY, null): the body
    public virtual async DmTask __gvb_say_verb(DmList structured_args = null)
    {
        object message = structured_args["message"];
        if (Dm.truthy(GLOB.say_disabled)) //This is here to try to identify lag problems
        {
            to_chat(usr, span_danger(I18n.T("Speech is currently admin-disabled.")));
            return;
        }

        //queue this message because verbs are scheduled to process after SendMaps in the tick and speech is pretty expensive when it happens.
        //by queuing this for next tick the mc can compensate for its cost instead of having speech delay the start of the next tick
        if (Dm.truthy(message))
            Waiting.Detach(say(message));
    }

    // tg: code/modules/mob/mob_say.dm:4  the verb proc (as succumb's, living.dm:557): a detached call of the body; a caller without a
    // client does nothing; the one argument (VERB_ARG_SOURCE_INPUT) is the positional message.
    public virtual void say_verb(object message = null, params object[] __extra)
    {
        mob resolved_caller = usr ?? this;
        if (resolved_caller.client == null)
            return;
        Waiting.Detach(__gvb_say_verb(Dm.list(Dm.kv("message", message))));
    }

    ///Whisper verb
    // tg: code/modules/mob/mob_say.dm:17  GAME_VERB(/mob, whisper_verb, VERB_WHISPER, null): the body
    public virtual async DmTask __gvb_whisper_verb(DmList structured_args = null)
    {
        object message = structured_args["message"];
        if (Dm.truthy(GLOB.say_disabled)) //This is here to try to identify lag problems
        {
            to_chat(usr, span_danger(I18n.T("Speech is currently admin-disabled.")));
            return;
        }

        if (Dm.truthy(message))
            Waiting.Detach(whisper(message));
    }

    // tg: code/modules/mob/mob_say.dm:17  the verb proc
    public virtual void whisper_verb(object message = null, params object[] __extra)
    {
        mob resolved_caller = usr ?? this;
        if (resolved_caller.client == null)
            return;
        Waiting.Detach(__gvb_whisper_verb(Dm.list(Dm.kv("message", message))));
    }

    /**
     * Whisper a message.
     *
     * Basic level implementation just speaks the message, nothing else.
     */
    // tg: code/modules/mob/mob_say.dm:33
    public virtual async DmTask<object> whisper(object message = null, object bubble_type = null, DmList spans = null, float? sanitize = null, object language = null, float? ignore_spam = null, object forced = null, float? filterproof = null)
    {
        if (!Dm.truthy(message))
            return null;
        await say(message, language: language);
        return null;
    }

    ///The me emote verb
    // tg: code/modules/mob/mob_say.dm:39  GAME_VERB(/mob, me_verb, VERB_ME, null): the body
    public virtual async DmTask __gvb_me_verb(DmList structured_args = null)
    {
        object message = structured_args["message"];
        if (Dm.truthy(GLOB.say_disabled)) //This is here to try to identify lag problems
        {
            to_chat(usr, span_danger(I18n.T("Speech is currently admin-disabled.")));
            return;
        }

        message = trim(copytext_char(sanitize(message), 1, MAX_MESSAGE_LEN));

        Waiting.Detach(emote("me", NONE, message, TRUE));
    }

    // tg: code/modules/mob/mob_say.dm:39  the verb proc
    public virtual void me_verb(object message = null, params object[] __extra)
    {
        mob resolved_caller = usr ?? this;
        if (resolved_caller.client == null)
            return;
        Waiting.Detach(__gvb_me_verb(Dm.list(Dm.kv("message", message))));
    }

    // tg: code/modules/mob/mob_say.dm:50
    public override async DmTask<object> try_speak(object message = null, float? ignore_spam = null, object forced = null, float? filterproof = null)
    {
        ignore_spam ??= FALSE;
        filterproof ??= FALSE;
        DmList filter_result = null;
        DmList soft_filter_result = null;
        if (client != null && !Dm.truthy(forced) && !Dm.truthy(filterproof))
        {
            //The filter doesn't act on the sanitized message, but the raw message.
            filter_result = CAN_BYPASS_FILTER(this) ? null : is_ic_filtered(message);
            if (filter_result == null)
                soft_filter_result = CAN_BYPASS_FILTER(this) ? null : is_soft_ic_filtered(message);
        }

        if (filter_result != null && !Dm.truthy(filterproof))
        {
            //The filter warning message shows the sanitized message though.
            to_chat(this, span_warning(I18n.T("That message contained a word prohibited in IC chat! Consider reviewing the server rules.")));
            to_chat(this, span_warning(Dm.text("\"[]\"", message)));
            REPORT_CHAT_FILTER_TO_USER(this, filter_result);
            log_filter("IC", message, filter_result);
            SSblackbox.record_feedback("tally", "ic_blocked_words", 1, LOWER_TEXT(datum_controller_configuration.ic_filter_regex.match));
            return FALSE;
        }

        if (soft_filter_result != null && !Dm.truthy(filterproof))
        {
            if (!Dm.eq(await tgui_alert(usr, I18n.T("Your message contains \"[]\". \"[]\", Are you sure you want to say it?", soft_filter_result[CHAT_FILTER_INDEX_WORD], soft_filter_result[CHAT_FILTER_INDEX_REASON]), I18n.T("Soft Blocked Word"), Dm.list("Yes", "No")), "Yes"))
            {
                SSblackbox.record_feedback("tally", "soft_ic_blocked_words", 1, LOWER_TEXT(datum_controller_configuration.soft_ic_filter_regex.match));
                log_filter("Soft IC", message, soft_filter_result); // DEVIATION(DV1326): tg passes filter_result, null here, and its log line runtimes
                return FALSE;
            }
            message_admins(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term. Message: \"[]\"", ADMIN_LOOKUPFLW(usr), soft_filter_result[CHAT_FILTER_INDEX_WORD], html_encode(message)));
            log_admin_private(Dm.text("[] has passed the soft filter for \"[]\" they may be using a disallowed term. Message: \"[]\"", key_name(usr), soft_filter_result[CHAT_FILTER_INDEX_WORD], message));
            SSblackbox.record_feedback("tally", "passed_soft_ic_blocked_words", 1, LOWER_TEXT(datum_controller_configuration.soft_ic_filter_regex.match));
            log_filter("Soft IC (Passed)", message, soft_filter_result); // as above: tg's null filter_result would cut the speech off
        }

        if (client != null && !(Dm.truthy(ignore_spam) || Dm.truthy(forced)))
        {
            // tg: :78
            if (Dm.truthy(Dm.bitand(client.prefs.muted, MUTE_IC)))
            {
                to_chat(this, span_danger(I18n.T("You cannot speak IC (muted).")));
                return FALSE;
            }
            if (Dm.truthy(client.handle_spam_prevention(message, MUTE_IC)))
                return FALSE;
        }

        object sigreturn = !Dm.truthy(_listen_lookup?[COMSIG_MOB_TRY_SPEECH]) ? NONE : _SendSignal(COMSIG_MOB_TRY_SPEECH, Dm.list(this, message, ignore_spam, forced));
        if (Dm.truthy(Dm.bitand(sigreturn, COMPONENT_IGNORE_CAN_SPEAK)))
            return TRUE;
        if (Dm.truthy(Dm.bitand(sigreturn, COMPONENT_CANNOT_SPEAK)))
            return FALSE;

        if (!Dm.truthy(await base.try_speak(message, ignore_spam, forced, filterproof))) // the can_speak check
        {
            if (HAS_MIND_TRAIT(this, TRAIT_MIMING))
                to_chat(this, span_green(I18n.T("Your vow of silence prevents you from speaking!")));
            else
                to_chat(this, span_warning(I18n.T("You find yourself unable to speak!")));
            return FALSE;
        }

        return TRUE;
    }

    // tg: code/modules/mob/mob_say.dm:100
    public override object can_speak__proc(float? allow_mimes = null)
    {
        allow_mimes ??= FALSE;
        if (!Dm.truthy(allow_mimes) && HAS_MIND_TRAIT(this, TRAIT_MIMING))
            return FALSE;

        return base.can_speak__proc(allow_mimes);
    }

    /**
     * say_dead
     * allows you to speak as a dead person
     * Args:
     * - message: The message you're sending to chat.
     * - mannequin_controller: If someone else is forcing you to speak, this is the mob doing it.
     */
    // tg: code/modules/mob/mob_say.dm:112
    public virtual object say_dead(object message = null, mob mannequin_controller = null)
    {
        object name = real_name;
        object alt_name = "";

        if (Dm.truthy(GLOB.say_disabled)) //This is here to try to identify lag problems
        {
            to_chat(usr, span_danger(I18n.T("Speech is currently admin-disabled.")));
            return null;
        }

        object jb = is_banned_from(mannequin_controller?.ckey ?? ckey, "Deadchat");
        if (QDELETED(this))
            return null;

        if (Dm.truthy(jb))
        {
            to_chat(this, span_danger(I18n.T("You have been banned from deadchat.")));
            return null;
        }

        if (client != null)
        {
            if (Dm.truthy(Dm.bitand(client.prefs.muted, MUTE_DEADCHAT)))
            {
                to_chat(this, span_danger(I18n.T("You cannot talk in deadchat (muted).")));
                return null;
            }

            if (lag_switch_measure(SLOWMODE_SAY) && !HAS_TRAIT(this, TRAIT_BYPASS_MEASURES) && this == usr)
            {
                if (!(client.say_slowmode <= Dm.world.time)) // COOLDOWN_FINISHED(client, say_slowmode)
                {
                    to_chat(this, span_warning(I18n.T("Message not sent due to slowmode. Please wait [] seconds between messages.\n\"[]\"", SSlag_switch.slowmode_cooldown / 10, message)));
                    return null;
                }
                client.say_slowmode = Dm.num(Dm.world.time) + SSlag_switch.slowmode_cooldown; // COOLDOWN_START(client, say_slowmode, SSlag_switch.slowmode_cooldown)
            }

            if (Dm.truthy(client.handle_spam_prevention(message, MUTE_DEADCHAT)))
                return null;
        }

        mob_dead_observer O = this as mob_dead_observer;
        if (Dm.truthy(isobserver(this)) && Dm.truthy(O.deadchat_name))
            name = Dm.text("[]", O.deadchat_name);
        else
        {
            if (Dm.truthy(mind?.name))
                name = Dm.text("[]", mind.name);
            else
                name = real_name;
            if (!Dm.eq(name, real_name))
                alt_name = Dm.text(" (died as [])", real_name);
        }

        object spanned = generate_messagepart(message);
        object source = Dm.text("<span class='game'><span class='prefix'>DEAD:</span> <span class='name'>[]</span>[]", name, alt_name);
        // tg: :155
        object rendered = Dm.text(" <span class='message'>[]</span></span>", emoji_parse(spanned));
        // tg: :156
        log_talk(message, LOG_SAY, tag: "DEAD");
        if (Dm.truthy(Dm.bitand(!Dm.truthy(_listen_lookup?[COMSIG_MOB_DEADSAY]) ? NONE : _SendSignal(COMSIG_MOB_DEADSAY, Dm.list(this, message)), MOB_DEADSAY_SIGNAL_INTERCEPT)))
            return null;
        object displayed_key = key;
        if (Dm.truthy(client?.holder?.fakekey))
            displayed_key = null;
        deadchat_broadcast(rendered, source, follow_target: this, speaker_key: displayed_key, original_message: message);
        return null;
    }

    ///Check if this message is an emote
    // tg: code/modules/mob/mob_say.dm:163
    public virtual object check_emote(object message = null, object forced = null)
    {
        if (Dm.textchar(message, 1) == "*")
        {
            Waiting.Detach(emote(Dm.copytext(message, Dm.length(Dm.textchar(message, 1)) + 1), intentional: Dm.truthy(forced) ? FALSE : TRUE));
            return TRUE;
        }
        return null;
    }

    ///Check if the mob has a hivemind channel
    // tg: code/modules/mob/mob_say.dm:169
    public virtual object hivecheck()
    {
        return FALSE;
    }

    // tg: code/modules/mob/mob_say.dm:175
    public virtual object check_for_custom_say_emote(object message = null, DmList mods = null)
    {
        float customsaypos = Dm.findtext(message, "*");
        if (customsaypos == 0)
            return message;
        if (ckey != null && Dm.truthy(is_banned_from(ckey, "Emote")))
            return Dm.copytext(message, customsaypos + 1);
        mods[MODE_CUSTOM_SAY_EMOTE] = Dm.copytext(message, 1, customsaypos);
        message = Dm.copytext(message, customsaypos + 1);
        if (!Dm.truthy(message))
        {
            mods[MODE_CUSTOM_SAY_ERASE_INPUT] = TRUE;
            message = "an interesting thing to say";
        }
        return message;
    }

    /**
     * Extracts and cleans message of any extenstions at the begining of the message
     * Inserts the info into the passed list, returns the cleaned message
     *
     * Result can be
     * * SAY_MODE (Things like aliens, channels that aren't channels)
     * * MODE_WHISPER (Quiet speech)
     * * MODE_SING (Singing)
     * * MODE_HEADSET (Common radio channel)
     * * RADIO_EXTENSION the extension we're using (lots of values here)
     * * RADIO_KEY the radio key we're using, to make some things easier later (lots of values here)
     * * LANGUAGE_EXTENSION the language we're trying to use (lots of values here)
     */
    // tg: code/modules/mob/mob_say.dm:201
    public virtual object get_message_mods(object message = null, DmList mods = null)
    {
        for (float I = 1; I <= MESSAGE_MODS_LENGTH; I++)
        {
            // Prevents "...text" from being read as a radio message
            if (Dm.length(message) > 1 && Dm.textchar(message, 2) == Dm.textchar(message, 1))
                continue;

            string key = Dm.textchar(message, 1);
            float chop_to = 2; //By default we just take off the first char
            if (key == "#" && !Dm.truthy(mods[WHISPER_MODE]))
                mods[WHISPER_MODE] = MODE_WHISPER;
            else if (key == "%" && !Dm.truthy(mods[MODE_SING]))
                mods[MODE_SING] = TRUE;
            else if (key == ";" && !Dm.truthy(mods[MODE_HEADSET]))
            {
                if (!IS_UNCONSCIOUS_OR_CRIT(this)) //necessary indentation so it gets stripped of the semicolon anyway.
                    mods[MODE_HEADSET] = TRUE;
            }
            else if (Dm.@in(key, GLOB.department_radio_prefixes) && Dm.length(message) > Dm.length(key) + 1 && !Dm.truthy(mods[RADIO_EXTENSION]))
            {
                mods[RADIO_KEY] = LOWER_TEXT(Dm.textchar(message, 1 + Dm.length(key)));
                mods[RADIO_EXTENSION] = GLOB.department_radio_keys[mods[RADIO_KEY]];
                chop_to = Dm.length(key) + 2;
            }
            else if (key == "," && !Dm.truthy(mods[LANGUAGE_EXTENSION]))
            {
                foreach (object LD in Dm.each(GLOB.all_languages))
                {
                    object lang_key = Dm.initial(LD, (datum_language p) => p.key);
                    if (Dm.truthy(lang_key) && Dm.eq(lang_key, Dm.textchar(message, 1 + Dm.length(Dm.textchar(message, 1)))))
                    {
                        // No, you cannot speak in xenocommon just because you know the key
                        if (!Dm.truthy(can_speak_language(LD)))
                            return message;
                        mods[LANGUAGE_EXTENSION] = LD;
                        chop_to = Dm.length(key) + Dm.length(lang_key) + 1;
                    }
                }
                if (!Dm.truthy(mods[LANGUAGE_EXTENSION]))
                    return message;
            }
            else
                return message;
            message = trim_left(copytext_char(message, chop_to));
            if (!Dm.truthy(message))
                return null;
        }
        return message;
    }
}
