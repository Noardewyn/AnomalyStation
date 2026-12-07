// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:2
public partial class mob_living_basic_demon_slaughter : mob_living_basic_demon
{
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:38
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        Waiting.NoSleep(((datum_action)Dm.@new(crawl_type, this)).Grant(this));
        RegisterSignal(this, COMSIG_LIVING_UNARMED_ATTACK, nameof(on_attack));
        RegisterSignals(this, Dm.list(COMSIG_MOB_ENTER_JAUNT, COMSIG_MOB_AFTER_EXIT_JAUNT), nameof(on_crawl));
        return result;
    }

    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:44
    public override DmList grant_loot() => Dm.list(typeof(obj_effect_decal_cleanable_blood),
        typeof(obj_effect_decal_cleanable_blood_innards), typeof(obj_item_organ_heart_demon));

    /// Whenever we enter or exit blood crawl, reset our bonus and hitstreaks.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:54
    [SignalHandler]
    public virtual void on_crawl(datum source)
    {
        if (loc is turf)
        {
            Waiting.NoSleep(add_movespeed_modifier(typeof(datum_movespeed_modifier_slaughter)));
            _addtimer(Dm.@new<datum_callback>(this, nameof(remove_movespeed_modifier), typeof(datum_movespeed_modifier_slaughter)), 60, TIMER_UNIQUE | TIMER_OVERRIDE);
        }
        current_hitstreak = 0;
        wound_bonus = Dm.initial(this, (mob_living_basic_demon_slaughter demon) => demon.wound_bonus);
        exposed_wound_bonus = Dm.initial(this, (mob_living_basic_demon_slaughter demon) => demon.exposed_wound_bonus);
    }

    /// Performs the classic slaughter demon bodyslam on the attack_target. Yeets them a screen away.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:68
    public virtual async DmTask bodyslam(atom target)
    {
        if (target is not mob_living victim || target == this)
            return;
        if (!Dm.truthy(await Adjacent(victim)))
        {
            to_chat(this, span_warning(I18n.T("You are too far away to use your slam attack on []!", victim)));
            return;
        }
        if (slam_cooldown > Dm.world.time)
        {
            to_chat(this, span_warning(I18n.T("Your slam ability is still on cooldown!")));
            return;
        }
        face_atom(victim);
        await victim.take_bodypart_damage(brute: 20, wound_bonus: wound_bonus);
        visible_message(span_danger(I18n.T("[] slams into [] with monstrous strength!", this, victim)),
            span_danger(I18n.T("You slam into [] with monstrous strength!", victim)),
            ignored_mobs: victim);
        to_chat(victim, span_userdanger(I18n.T("[] slams into you with monstrous strength, sending you flying like a ragdoll!", this)));
        await victim.throw_at(get_edge_target_turf(victim, dir) as atom, 10, 5, this);
        slam_cooldown = Dm.world.time + slam_cooldown_time;
        log_combat(this, victim, "slaughter slammed");
    }

    /// Proc that we execute on attacking someone to keep track of our hitstreaks and wound bonuses. Also handles triggering the bodyslam on attacks.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:98
    [SignalHandler]
    public virtual object on_attack(datum source, atom attack_target, object proximity_flag, DmList modifiers)
    {
        if (!Dm.truthy(proximity_flag))
            return NONE;
        if (Dm.truthy(modifiers?[RIGHT_CLICK]))
        {
            Waiting.Detach(bodyslam(attack_target));
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        if (attack_target is mob_living_carbon victim && !Dm.eq(victim.stat, DEAD) && victim.mind != null && current_hitstreak <= wound_bonus_hitstreak_max)
        {
            current_hitstreak++;
            wound_bonus += wound_bonus_per_hit;
            exposed_wound_bonus += wound_bonus_per_hit;
        }
        return NONE;
    }
}

// tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:120
public partial class mob_living_basic_demon_slaughter_laughter : mob_living_basic_demon_slaughter
{
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:140
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        RegisterSignal(this, COMSIG_LIVING_DEATH, nameof(on_death));
        if (Dm.truthy(check_holidays(APRIL_FOOLS)))
            icon_state = "honk_demon";
        return result;
    }

    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:146
    public override DmList grant_loot() => Dm.list(); // we do our thing... with the kittens...

    /// We do our own special thing on death, which is to spawn a kitten.
    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:150
    [SignalHandler]
    public virtual void on_death() => Dm.@new<mob_living_basic_pet_cat_kitten>(drop_location()).name = I18n.T("Laughter");

    // tg: code/modules/mob/living/basic/space_fauna/demon/demon_subtypes.dm:155
    public override object ex_act(object severity = null, object target = null, params object[] __extra)
    {
        if (Dm.eq(severity, EXPLODE_DEVASTATE))
        {
            investigate_log("has died from a devastating explosion.", INVESTIGATE_DEATHS);
            Waiting.NoSleep(death());
        }
        else if (Dm.eq(severity, EXPLODE_HEAVY))
            Waiting.NoSleep(adjust_brute_loss(60));
        else if (Dm.eq(severity, EXPLODE_LIGHT))
            Waiting.NoSleep(adjust_brute_loss(30));
        return TRUE;
    }
}
