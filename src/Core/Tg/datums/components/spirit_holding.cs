// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/spirit_holding.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the possessed blade's spirit, a ghost polled into a shade inside the item. The var block is generated.

/**
 * spirit holding component; for items to have spirits inside of them for "advice"
 *
 * Used for the possessed blade and fantasy affixes
 */
// tg: code/datums/components/spirit_holding.dm:6
public partial class datum_component_spirit_holding : datum_component
{
    // tg: code/datums/components/spirit_holding.dm:18
    [DmParams("soul_to_bind", "awakener", "allow_renaming", "allow_channeling", "allow_exorcism")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        datum_mind soul_to_bind = Dm.arg(__extra, 0) as datum_mind;
        mob awakener = Dm.arg(__extra, 1) as mob;
        object allow_renaming = Dm.arg(__extra, 2) ?? TRUE;
        object allow_channeling = Dm.arg(__extra, 3) ?? TRUE;
        object allow_exorcism = Dm.arg(__extra, 4) ?? TRUE;
        object dot = await base.Initialize(Dm.forward(__extra, soul_to_bind, awakener, allow_renaming, allow_channeling, allow_exorcism));
        if (!ismovable(parent)) //you may apply this to mobs, i take no responsibility for how that works out
            return COMPONENT_INCOMPATIBLE;
        this.allow_renaming = Dm.num(allow_renaming);
        this.allow_channeling = Dm.num(allow_channeling);
        this.allow_exorcism = allow_exorcism;
        if (soul_to_bind != null)
            await bind_the_soule(soul_to_bind, awakener, soul_to_bind.name);
        return dot;
    }

    // tg: code/datums/components/spirit_holding.dm:27
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        if (bound_spirit != null)
            release_spirit();
        return dot;
    }

    // tg: code/datums/components/spirit_holding.dm:32
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        RegisterSignal(parent, COMSIG_ITEM_ATTACK_SELF, nameof(on_attack_self));
        RegisterSignal(parent, COMSIG_QDELETING, nameof(on_destroy));
    }

    // tg: code/datums/components/spirit_holding.dm:37
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_ATOM_EXAMINE, COMSIG_ITEM_ATTACK_SELF, COMSIG_QDELETING));
    }

    ///signal fired on examining the parent
    // tg: code/datums/components/spirit_holding.dm:41
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        if (bound_spirit == null)
        {
            Dm.append(ref examine_list, span_notice(I18n.T("[] sleeps.[]", parent, Dm.truthy(allow_channeling) ? I18n.T(" Use [] in your hands to attempt to awaken it.", parent) : "")));
            return;
        }
        Dm.append(ref examine_list, span_notice(I18n.T("[] is alive.", parent)));
    }

    ///signal fired on self attacking parent
    // tg: code/datums/components/spirit_holding.dm:49
    [SignalHandler]
    public virtual void on_attack_self(datum source = null, mob user = null)
    {
        Waiting.Detach(get_ghost(user)); // INVOKE_ASYNC
    }

    // tg: code/datums/components/spirit_holding.dm:53
    public virtual async DmTask get_ghost(mob user = null)
    {
        atom thing = parent as atom;
        if (Dm.truthy(attempting_awakening))
        {
            thing.balloon_alert(user, I18n.T("already channeling!"));
            return;
        }
        if (!Dm.truthy(Dm.bitand(GLOB.ghost_role_flags, GHOSTROLE_STATION_SENTIENCE)))
        {
            thing.balloon_alert(user, I18n.T("spirits are unwilling!"));
            to_chat(user, span_warning(I18n.T("Anomalous otherworldly energies block you from awakening []!", parent)));
            return;
        }
        if (!Dm.truthy(allow_channeling) && bound_spirit != null)
        {
            to_chat(user, span_warning(I18n.T("Try as you might, the spirit within slumbers.")));
            return;
        }
        attempting_awakening = TRUE;
        thing.balloon_alert(user, I18n.T("channeling..."));
        mob chosen_one = await SSpolling.poll_ghosts_for_target(
            question: I18n.T("Do you want to play as []?", span_notice(I18n.T("Spirit of []'s blade", span_danger(Dm.str(user.real_name))))),
            check_jobban: ROLE_PAI,
            poll_time: 20 * SECONDS,
            checked_target: thing as atom_movable,
            ignore_category: POLL_IGNORE_POSSESSED_BLADE,
            alert_pic: thing,
            role_name_text: "possessed blade",
            chat_text_border_icon: thing) as mob;
        await affix_spirit(user, chosen_one as mob_dead_observer);
    }

    /// On conclusion of the ghost poll
    // tg: code/datums/components/spirit_holding.dm:80
    public virtual async DmTask affix_spirit(mob awakener = null, mob_dead_observer ghost = null)
    {
        atom thing = parent as atom;

        if (ghost == null)
        {
            thing.balloon_alert(awakener, I18n.T("silence..."));
            attempting_awakening = FALSE;
            return;
        }

        // Immediately unregister to prevent making a new spirit
        UnregisterSignal(parent, COMSIG_ITEM_ATTACK_SELF);
        if (QDELETED(parent)) //if the thing that we're conjuring a spirit in has been destroyed, don't create a spirit
        {
            to_chat(ghost, span_userdanger(I18n.T("The new vessel for your spirit has been destroyed! You remain an unbound ghost.")));
            return;
        }

        // DEVIATION(DV841): an observer from the lobby has no mind of its own; it gets one to bind
        if (ghost.mind == null)
            await ghost.mind_initialize();
        await bind_the_soule(ghost.mind, awakener);

        attempting_awakening = FALSE;

        if (!Dm.truthy(allow_renaming))
            return;
        // Now that all of the important things are in place for our spirit, it's time for them to choose their name.
        object valid_input_name = await custom_name(awakener);
        if (Dm.truthy(valid_input_name))
            await bound_spirit.fully_replace_character_name(null, I18n.T("The spirit of []", valid_input_name), log_new_name: TRUE);
    }

    // tg: code/datums/components/spirit_holding.dm:106
    public virtual async DmTask bind_the_soule(datum_mind chosen_spirit = null, mob awakener = null, object name_override = null)
    {
        bound_spirit = Dm.@new<mob_living_basic_shade>(parent);
        // DEVIATION(DV841): the key moves with the mind (force_key_move); a ghost's mind is inactive since its body's Logout, so tg's
        // transfer_to would leave the player who answered the poll a ghost beside an empty shade
        await chosen_spirit.transfer_to(bound_spirit, force_key_move: TRUE);
        await bound_spirit.fully_replace_character_name(null, I18n.T("The spirit of []", Dm.truthy(name_override) ? name_override : parent));
        bound_spirit.get_language_holder().omnitongue = TRUE; //Grants omnitongue

        RegisterSignal(parent, COMSIG_ATOM_RELAYMOVE, nameof(block_buckle_message));
        if (Dm.truthy(allow_exorcism))
            RegisterSignal(parent, COMSIG_BIBLE_SMACKED, nameof(on_bible_smacked));
    }

    /**
     * custom_name : Simply sends a tgui input text box to the blade asking what name they want to be called, and retries it if the input is invalid.
     *
     * Arguments:
     * * awakener: user who interacted with the blade
     */
    // tg: code/datums/components/spirit_holding.dm:122
    public virtual async DmTask<object> custom_name(mob awakener = null, float? iteration = null)
    {
        iteration ??= 1;
        if (iteration > 5)
            return "indecision"; // The spirit of indecision
        object chosen_name = await sanitize_name(await tgui_input_text(bound_spirit, I18n.T("What are you named?"), I18n.T("Spectral Nomenclature"), max_length: MAX_NAME_LEN));
        if (!Dm.truthy(chosen_name)) // with the way that sanitize_name works, it'll actually send the error message to the awakener as well.
        {
            to_chat(awakener, span_warning(I18n.T("Your blade did not select a valid name! Please wait as they try again."))); // more verbose than what sanitize_name might pass in it's error message
            // DEVIATION(DV839): the retry counts up; tg passes iteration++ (the old value), so a spirit that never answers is asked forever
            return await custom_name(awakener, iteration + 1);
        }
        return chosen_name;
    }

    ///signal fired from a mob moving inside the parent
    // tg: code/datums/components/spirit_holding.dm:132
    [SignalHandler]
    public virtual object block_buckle_message(datum source = null, mob_living user = null, object direction = null)
    {
        return COMSIG_BLOCK_RELAYMOVE;
    }

    // tg: code/datums/components/spirit_holding.dm:136
    [SignalHandler]
    public virtual void on_bible_smacked(datum source = null, mob_living user = null, params object[] __extra)
    {
        Waiting.Detach(attempt_exorcism(user)); // INVOKE_ASYNC
    }

    /**
     * attempt_exorcism: called from on_bible_smacked, takes time and if successful
     * resets the item to a pre-possessed state
     *
     * Arguments:
     * * exorcist: user who is attempting to remove the spirit
     */
    // tg: code/datums/components/spirit_holding.dm:147
    public virtual async DmTask<object> attempt_exorcism(mob exorcist = null)
    {
        if (!Dm.truthy(allow_exorcism))
            return null; // just in case
        atom_movable exorcised_movable = parent as atom_movable;
        to_chat(exorcist, span_notice(I18n.T("You begin to exorcise []...", parent)));
        playsound(parent as atom, Dm.resource("sound/effects/hallucinations/veryfar_noise.ogg"), 40, TRUE);
        if (!Dm.truthy(await do_after(exorcist, 4 * SECONDS, target: exorcised_movable)))
            return null;
        playsound(parent as atom, Dm.resource("sound/effects/pray_chaplain.ogg"), 60, TRUE);
        UnregisterSignal(exorcised_movable, Dm.list(COMSIG_ATOM_RELAYMOVE, COMSIG_BIBLE_SMACKED));
        RegisterSignal(exorcised_movable, COMSIG_ITEM_ATTACK_SELF, nameof(on_attack_self));
        to_chat(bound_spirit, span_userdanger(I18n.T("You were exorcised!")));
        release_spirit();
        exorcised_movable.name = Dm.initial(exorcised_movable, "name") as string;
        exorcist.visible_message(span_notice(I18n.T("[] exorcises []!", exorcist, exorcised_movable)),
            span_notice(I18n.T("You successfully exorcise []!", exorcised_movable)));
        return COMSIG_END_BIBLE_CHAIN;
    }

    // DEVIATION(DV841): the spirit's player leaves as a ghost before the shade goes; tg deletes the shade with its client in it
    // (mob.dm:28's "Mob with client has been deleted." runtime, then the same ghostize)
    private void release_spirit()
    {
        bound_spirit?.ghostize(FALSE);
        QDEL_NULL(ref bound_spirit);
    }

    ///signal fired from parent being destroyed
    // tg: code/datums/components/spirit_holding.dm:166
    [SignalHandler]
    public virtual void on_destroy(datum source = null)
    {
        to_chat(bound_spirit, span_userdanger(I18n.T("You were destroyed!")));
        release_spirit();
    }
}
