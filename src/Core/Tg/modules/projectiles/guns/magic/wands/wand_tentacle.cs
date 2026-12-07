// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/guns/magic/wands/wand_tentacle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:31
public partial class obj_projectile_magic_tentacle_staff : obj_projectile_magic
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:35
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        if (!Dm.eq(result, BULLET_ACT_BLOCK) && target is mob_living victim && !(blocked >= 100))
        {
            var tile = get_turf(victim);
            if (Dm.locate_type(typeof(obj_effect_wizard_tentacle), tile.contents) == null)
                Dm.@new<obj_effect_wizard_tentacle>(tile, victim);
        }
        return result;
    }
}

// tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:44
public partial class obj_effect_wizard_tentacle : obj_effect
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:56
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        var result = base.Initialize(mapload, __extra);
        if (isgroundlessturf(loc) || Dm.arg(__extra, 0) is not mob_living victim)
            return INITIALIZE_HINT_QDEL;
        Dm.flick("goliath_tentacle_spawn", this);
        if (!Dm.eq(victim.stat, DEAD) && !HAS_TRAIT(victim, TRAIT_TENTACLE_IMMUNE))
        {
            balloon_alert(victim, I18n.T("grabbed"));
            visible_message(span_danger(I18n.T("[] grabs hold of []!", this, victim)));
            Waiting.NoSleep(victim.apply_damage(15, BRUTE));
            if (Dm.truthy(Waiting.NoSleep(victim.apply_status_effect(status_applied, grab_time, this))))
                Waiting.NoSleep(buckle_mob(victim, TRUE));
        }
        if (Dm.truthy(has_buckled_mobs()))
            _addtimer(Dm.@new<datum_callback>(this, nameof(retract)), grab_time, TIMER_DELETE_ME);
        else
            retract();
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:74
    public override DmTask<object> user_unbuckle_mob(mob_living buckled_mob = null, mob user = null)
    {
        if (buckled_mob != user)
            return base.user_unbuckle_mob(buckled_mob, user);
        balloon_alert(user, I18n.T("can't reach!"));
        return DmTask<object>.FromResult(null);
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:81
    public virtual void retract()
    {
        if (Dm.eq(icon_state, "goliath_tentacle_retract"))
            return;
        icon_state = "goliath_tentacle_retract";
        unbuckle_all_mobs(force: TRUE);
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), this), 7);
    }
}

// tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:94
public partial class datum_status_effect_incapacitating_immobilized_wizard_tentacle : datum_status_effect_incapacitating_immobilized
{
    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:101
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        var result = await base.on_creation(new_owner, __extra);
        if (Dm.truthy(result))
            tentacle = Dm.arg(__extra, 1) as obj_effect_wizard_tentacle;
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:107
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        var result = await base.on_apply(__extra);
        if (Dm.truthy(removable))
            RegisterSignal(owner, COMSIG_CARBON_PRE_MISC_HELP, nameof(on_helped));
        RegisterSignal(owner, SIGNAL_ADDTRAIT(TRAIT_TENTACLE_IMMUNE), nameof(release));
        if (tentacle != null)
            RegisterSignal(tentacle, COMSIG_QDELETING, nameof(on_tentacle_left));
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:114
    public override async DmTask<object> on_remove()
    {
        var result = await base.on_remove();
        UnregisterSignal(owner, Dm.list(COMSIG_CARBON_PRE_MISC_HELP, SIGNAL_ADDTRAIT(TRAIT_TENTACLE_IMMUNE)));
        if (tentacle != null)
        {
            UnregisterSignal(tentacle, COMSIG_QDELETING);
            tentacle.retract();
            tentacle = null;
        }
        return result;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:124
    [SignalHandler]
    public virtual object on_helped(mob_living_carbon source, mob_living helping)
    {
        if (helping == owner)
        {
            owner.balloon_alert(owner, I18n.T("can't reach!"));
            return NONE;
        }
        source.visible_message(span_notice(I18n.T("[] rips [] from the tentacle's grasp!", helping, source)));
        release();
        return COMPONENT_BLOCK_MISC_HELP;
    }

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:134
    [SignalHandler]
    public virtual void release() => qdel(this);

    // tg: code/modules/projectiles/guns/magic/wands/wand_tentacle.dm:139
    [SignalHandler]
    public virtual void on_tentacle_left()
    {
        UnregisterSignal(tentacle, COMSIG_QDELETING);
        tentacle = null;
        release();
    }
}
