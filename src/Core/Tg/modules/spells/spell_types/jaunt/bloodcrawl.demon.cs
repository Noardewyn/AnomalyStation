// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/jaunt/bloodcrawl.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:161
public partial class datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon : datum_action_cooldown_spell_jaunt_bloodcrawl
{
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:172
    public override async DmTask<object> try_enter_jaunt(obj_effect_decal_cleanable blood, mob_living jaunter, float forced = FALSE)
    {
        var pulled = jaunter.pulling;
        var result = await base.try_enter_jaunt(blood, jaunter, forced);
        if (!Dm.truthy(result))
            return result;
        jaunt_damage_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(damage_for_lazy_demon), jaunter), 200, TIMER_STOPPABLE);
        var tile = get_turf(jaunter);
        if (pulled is not mob_living_carbon_human victim)
            return result;
        if (!IS_UNCONSCIOUS_OR_CRIT(victim))
        {
            tile.visible_message(span_warning(I18n.T("[] kicks free of [] just before entering it!", victim, blood)),
                blind_message: span_notice(I18n.T("You hear splashing and struggling.")));
            return FALSE;
        }
        if (Dm.truthy(Dm.bitand(victim.SEND_SIGNAL(COMSIG_LIVING_BLOOD_CRAWL_PRE_CONSUMED, Dm.list(victim, this, jaunter, blood)), COMPONENT_STOP_CONSUMPTION)))
            return FALSE;
        await victim.forceMove(jaunter);
        await victim.emote("scream");
        tile.visible_message(span_boldwarning(I18n.T("[] drags [] into []!", jaunter, victim, blood)), blind_message: span_notice(I18n.T("You hear a splash.")));
        ADD_TRAIT(jaunter, TRAIT_NO_TRANSFORM, REF(this));
        await consume_victim(victim, jaunter);
        REMOVE_TRAIT(jaunter, TRAIT_NO_TRANSFORM, REF(this));
        return TRUE;
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:213
    public override void on_jaunt_exited(obj_effect_dummy_phased_mob jaunt = null, mob_living unjaunter = null)
    {
        deltimer(jaunt_damage_timer);
        resist_jaunt_damage = FALSE;
        base.on_jaunt_exited(jaunt, unjaunter);
    }

    /**
     * Apply damage to demon when he using bloodcrawl.
     * Every 20 SECONDS check if demon still crawling and update timer.
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:222
    public virtual async DmTask damage_for_lazy_demon(mob_living lazy_demon)
    {
        if (QDELETED(lazy_demon) || Dm.truthy(resist_jaunt_damage) || lazy_demon.loc is turf || jaunt_damage_timer == null)
            return;
        await lazy_demon.apply_damage(lazy_demon.maxHealth * 0.05f, BRUTE);
        jaunt_damage_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(damage_for_lazy_demon), lazy_demon), 200, TIMER_STOPPABLE);
        to_chat(lazy_demon, span_warning(I18n.T("You feel your flesh dissolving into the sea of blood. You shouldn't stay in Blood Crawl for too long!")));
    }

    /**
     * Consumes the [victim] from the [jaunter], fully healing them
     * and calling [proc/on_victim_consumed] if successful.)
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:239
    public virtual async DmTask consume_victim(mob_living victim, mob_living jaunter)
    {
        on_victim_start_consume(victim, jaunter);
        for (var i = 0; i < 3; i++)
        {
            playsound(get_turf(jaunter), consume_sound, 50, TRUE);
            if (!Dm.truthy(await do_after(jaunter, 30, victim)))
            {
                to_chat(jaunter, span_danger(I18n.T("You lose your victim!")));
                return;
            }
            if (QDELETED(this))
                return;
        }
        if (Dm.truthy(Dm.bitand(victim.SEND_SIGNAL(COMSIG_LIVING_BLOOD_CRAWL_CONSUMED, Dm.list(victim, this, jaunter)), COMPONENT_STOP_CONSUMPTION)))
            return;
        await jaunter.revive(HEAL_ALL);
        // No defib possible after laughter
        await victim.apply_damage(1000, BRUTE, wound_bonus: CANT_WOUND);
        if (!Dm.eq(victim.stat, DEAD))
            victim.investigate_log("has been killed by being consumed by a slaughter demon.", INVESTIGATE_DEATHS);
        await victim.death();
        on_victim_consumed(victim, jaunter);
        if (jaunter.mind?.has_antag_datum(typeof(datum_antagonist_slaughter)) is datum_antagonist_slaughter role)
            role.consume_count++;
    }

    /// Called when a victim starts to be consumed.
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:269
    public virtual void on_victim_start_consume(mob_living victim, mob_living jaunter)
    {
        if (jaunter is not mob_living_carbon)
        {
            resist_jaunt_damage = TRUE;
            deltimer(jaunt_damage_timer);
        }
        to_chat(jaunter, span_danger(I18n.T("You begin to feast on []... You can not move while you are doing this.", victim)));
    }

    /// Called when a victim is successfully consumed.
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:278
    public virtual void on_victim_consumed(mob_living victim, mob_living jaunter)
    {
        if (jaunter is not mob_living_carbon)
        {
            resist_jaunt_damage = FALSE;
            jaunt_damage_timer = _addtimer(Dm.@new<datum_callback>(this, nameof(damage_for_lazy_demon), jaunter), 200, TIMER_STOPPABLE);
        }
        to_chat(jaunter, span_danger(I18n.T("You devour []. Your health is fully restored.", victim)));
        qdel(victim);
    }
}

// tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:289
public partial class datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon_funny : datum_action_cooldown_spell_jaunt_bloodcrawl_slaughter_demon
{
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:298
    public override object Destroy(float? force = null)
    {
        consumed_mobs.Cut();
        return base.Destroy(force);
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:302
    public override async DmTask<object> Grant(mob granted_to = null, params object[] __extra)
    {
        var result = await base.Grant(granted_to, __extra);
        if (owner != null)
            RegisterSignal(owner, COMSIG_LIVING_DEATH, nameof(on_death));
        return result;
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:307
    public override DmTask Remove(mob removed_from = null)
    {
        UnregisterSignal(removed_from, COMSIG_LIVING_DEATH);
        return base.Remove(removed_from);
    }

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:311
    public override void on_victim_start_consume(mob_living victim, mob_living jaunter) =>
        to_chat(jaunter, span_clown(I18n.T("You invite [] to your party! You can not move while you are doing this.", victim)));

    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:314
    public override void on_victim_consumed(mob_living victim, mob_living jaunter)
    {
        to_chat(jaunter, span_clown(I18n.T("[] joins your party! Your health is fully restored.", victim)));
        consumed_mobs.Add(victim);
        RegisterSignal(victim, COMSIG_MOB_STATCHANGE, nameof(on_victim_statchange));
        RegisterSignal(victim, COMSIG_QDELETING, nameof(on_victim_deleted));
    }

    /**
     * Signal proc for COMSIG_LIVING_DEATH and COMSIG_QDELETING
     *
     * If our demon is deleted or destroyed, expel all of our consumed mobs
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:325
    [SignalHandler]
    public virtual void on_death(datum source)
    {
        var release_turf = get_turf(source);
        foreach (var friend in Dm.each<mob_living>(consumed_mobs))
        {
            // Unregister the signals first
            UnregisterSignal(friend, Dm.list(COMSIG_MOB_STATCHANGE, COMSIG_QDELETING));
            Waiting.NoSleep(friend.forceMove(release_turf));
            // Heals them back to state one
            if (!Dm.truthy(Waiting.NoSleep(friend.revive(ADMIN_HEAL_ALL, force_grab_ghost: TRUE))))
                continue;
            friend.playsound_local(release_turf, Dm.resource("sound/effects/magic/exit_blood.ogg"), 50, TRUE, -1);
            to_chat(friend, span_clown(I18n.T("You leave []'s warm embrace, and feel ready to take on the world.", source)));
        }
    }

    /**
     * Handle signal from a consumed mob changing stat.
     *
     * A signal handler for if one of the laughter demon's consumed mobs has
     * changed stat. If they're no longer dead (because they were dead when
     * swallowed), eject them so they can't rip their way out from the inside.
     */
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:349
    [SignalHandler]
    public virtual void on_victim_statchange(mob_living victim, object new_stat)
    {
        if (Dm.eq(new_stat, DEAD))
            return;
        // Someone we've eaten has spontaneously revived; maybe regen coma, maybe a changeling
        Waiting.NoSleep(victim.forceMove(get_turf(victim)));
        victim.visible_message(span_warning(I18n.T("[] falls out of the air, covered in blood, with a confused look on their face.", victim)));
        exit_blood_effect(victim);
        consumed_mobs.Remove(victim);
        UnregisterSignal(victim, COMSIG_MOB_STATCHANGE);
    }

    /// Handle signal from a consumed mob being deleted. Clears any references.
    // tg: code/modules/spells/spell_types/jaunt/bloodcrawl.dm:365
    [SignalHandler]
    public virtual void on_victim_deleted(mob_living victim) => consumed_mobs.Remove(victim);
}
