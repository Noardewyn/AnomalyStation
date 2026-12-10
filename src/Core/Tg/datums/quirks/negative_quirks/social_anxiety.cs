// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/social_anxiety.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the mood event are generated.

// tg: code/datums/quirks/negative_quirks/social_anxiety.dm:1
public partial class datum_quirk_social_anxiety : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:17
    public override async DmTask add(client client_source = null)
    {
        RegisterSignal(quirk_holder, COMSIG_MOB_EYECONTACT, nameof(eye_contact));
        RegisterSignal(quirk_holder, COMSIG_MOB_EXAMINATE, nameof(looks_at_floor));
        RegisterSignal(quirk_holder, COMSIG_MOB_SAY, nameof(handle_speech));
        await quirk_holder.apply_status_effect(typeof(datum_status_effect_speech_stutter_anxiety), INFINITY);
    }

    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:23
    public override async DmTask remove(params object[] __extra)
    {
        UnregisterSignal(quirk_holder, Dm.list(COMSIG_MOB_EYECONTACT, COMSIG_MOB_EXAMINATE, COMSIG_MOB_SAY));
        quirk_holder.remove_status_effect(typeof(datum_status_effect_speech_stutter_anxiety));
        await DmTask.CompletedTask;
    }

    /// Calculates how much to modifiy our effects based on our mood level
    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:28
    public virtual float calculate_mood_mod()
    {
        float nearby_people = 0;
        foreach (mob_living_carbon_human listener in Dm.each<mob_living_carbon_human>(oview(3, quirk_holder)))
        {
            if (listener.client != null || listener.mind != null)
                nearby_people++;
        }

        float mod = 1;
        if (quirk_holder.mob_mood != null)
            mod = 1 + 0.02f * (50 - (max(50, quirk_holder.mob_mood.mood_level * (SANITY_LEVEL_MAX + 1 - quirk_holder.mob_mood.sanity_level)))); //low sanity levels are better, they max at 6
        else
            mod = 1 + 0.02f * (50 - (max(50, 0.1f * quirk_holder.nutrition)));

        return mod * nearby_people * 12.5f;
    }

    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:42
    public virtual void handle_speech(datum source = null, DmList speech_args = null)
    {
        if (HAS_TRAIT(quirk_holder, TRAIT_FEARLESS))
            return;
        if (HAS_TRAIT(source, TRAIT_SIGN_LANG)) // No modifiers for signers, so you're less anxious when you go non-verbal
            return;

        float moodmod = calculate_mood_mod();
        object message = speech_args[SPEECH_MESSAGE];
        if (Dm.truthy(message))
        {
            DmList message_split = splittext(message, " ");
            DmList new_message = Dm.list();
            foreach (object word in Dm.each(message_split))
            {
                if (prob(max(5, moodmod)) && !Dm.eq(word, message_split[1])) //Minimum 1/20 chance of filler
                {
                    Dm.append(ref new_message, pick(I18n.T("uh,"), I18n.T("erm,"), I18n.T("um,")));
                    if (prob(min(5, moodmod))) //Max 1 in 20 chance of cutoff after a successful filler roll, for 50% odds in a 15 word sentence
                    {
                        Waiting.NoSleep(quirk_holder.set_silence_if_lower(6 * SECONDS));
                        to_chat(quirk_holder, span_danger(I18n.T("You feel self-conscious and stop talking. You need a moment to recover!")));
                        break;
                    }
                }
                Dm.append(ref new_message, word);
            }

            message = jointext(new_message, " ");
        }

        if (prob(min(50, (0.50f * moodmod)))) //Max 50% chance of not talking
        {
            if (Dm.truthy(dumb_thing))
            {
                to_chat(quirk_holder, span_userdanger(I18n.T("You think of a dumb thing you said a long time ago and scream internally.")));
                dumb_thing = FALSE; //only once per life
                if (prob(1))
                    Dm.@new<obj_item_food_spaghetti_pastatomato>(get_turf(quirk_holder)); //now that's what I call spaghetti code
            }
            else
            {
                to_chat(quirk_holder, span_warning(I18n.T("You think that wouldn't add much to the conversation and decide not to say it.")));
                if (prob(min(25, (0.25f * moodmod)))) //Max 25% chance of silence stacks after successful not talking roll
                {
                    to_chat(quirk_holder, span_danger(I18n.T("You retreat into yourself. You <i>really</i> don't feel up to talking.")));
                    Waiting.NoSleep(quirk_holder.set_silence_if_lower(10 * SECONDS));
                }
            }

            speech_args[SPEECH_MESSAGE] = pick(I18n.T("Uh."), I18n.T("Erm."), I18n.T("Um."));
        }
        else
            speech_args[SPEECH_MESSAGE] = message;
    }

    // small chance to make eye contact with inanimate objects/mindless mobs because of nerves
    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:83
    public virtual void looks_at_floor(datum source = null, atom A = null)
    {
        var mind_check = A as mob_living;
        if (prob(85) || (mind_check != null && mind_check.mind != null))
            return;

        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, nameof(to_chat), quirk_holder, span_smallnotice(I18n.T("You make eye contact with [].", A))), 0.3f * SECONDS, file: "code/datums/quirks/negative_quirks/social_anxiety.dm", line: 90);
    }

    // tg: code/datums/quirks/negative_quirks/social_anxiety.dm:92
    public virtual object eye_contact(datum source = null, mob_living other_mob = null, object triggering_examiner = null)
    {
        if (prob(75))
            return null;
        string msg;
        if (Dm.truthy(triggering_examiner))
            msg = I18n.T("You make eye contact with [], ", other_mob);
        else
            msg = I18n.T("[] makes eye contact with you, ", other_mob);

        switch ((int)rand(1, 3))
        {
            case 1:
                Waiting.NoSleep(quirk_holder.set_jitter_if_lower(20 * SECONDS));
                msg += I18n.T("causing you to start fidgeting!");
                break;
            case 2:
                Waiting.NoSleep(quirk_holder.set_stutter_if_lower(6 * SECONDS));
                msg += I18n.T("causing you to start stuttering!");
                break;
            case 3:
                Waiting.NoSleep(quirk_holder.Stun(2 * SECONDS));
                msg += I18n.T("causing you to freeze up!");
                break;
        }

        Waiting.NoSleep(quirk_holder.add_mood_event("anxiety_eyecontact", typeof(datum_mood_event_anxiety_eyecontact)));
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, nameof(to_chat), quirk_holder, span_userdanger(msg)), 3, file: "code/datums/quirks/negative_quirks/social_anxiety.dm", line: 115); // so the examine signal has time to fire and this will print after
        return COMSIG_BLOCK_EYECONTACT;
    }
}
