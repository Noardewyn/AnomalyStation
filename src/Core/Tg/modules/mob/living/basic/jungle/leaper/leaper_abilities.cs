// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:16
public partial class obj_projectile_leaper : obj_projectile
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:25
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        object dot = await base.on_hit(target, blocked, pierce_hit);
        if (target is not mob_living bubbled)
            return dot;
        if (iscarbon(target))
        {
            await ((datum_reagents)bubbled.reagents).add_reagent(typeof(datum_reagent_toxin_leaper_venom), 5);
            return dot;
        }
        await bubbled.apply_damage(30);
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:35
    public override async DmTask on_range()
    {
        Dm.@new<obj_structure_leaper_bubble>(get_turf(this));
        await base.on_range();
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:40
public partial class obj_effect_temp_visual_leaper_projectile_impact : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:46
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.@new<obj_effect_decal_cleanable_leaper_sludge>(get_turf(this));
        return dot;
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:58
public partial class datum_reagent_toxin_leaper_venom : datum_reagent_toxin
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:65
    public override async DmTask<object> on_mob_life(object affected_mob = null, object seconds_per_tick = null, object metabolization_ratio = null)
    {
        object dot = await base.on_mob_life(affected_mob, seconds_per_tick, metabolization_ratio);
        if (volume <= 5)
            return dot;
        if (Dm.truthy(await ((mob_living_carbon)affected_mob).adjust_tox_loss(1.25f * Dm.num(metabolization_ratio) * Dm.num(seconds_per_tick), updating_health: FALSE)))
            return UPDATE_MOB_HEALTH;
        return dot;
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:74
public partial class obj_structure_leaper_bubble : obj_structure
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:81
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_movetype_handler)));
        ADD_TRAIT(this, TRAIT_MOVE_FLOATING, LEAPER_BUBBLE_TRAIT);
        // QDEL_IN(src, 10 SECONDS), inline (rules 11.1 (f))
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel), 10 * SECONDS > GC_FILTER_QUEUE ? (object)WEAKREF(this) : this), 10 * SECONDS, file: "code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm", line: 85);
        DmList loc_connections = TgState.Current.obj_structure_leaper_bubble__Initialize__loc_connections ??= Dm.list(
            Dm.kv(COMSIG_ATOM_ENTERED, nameof(on_entered)));
        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), loc_connections));
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:91
    public override object Destroy(float? force = null)
    {
        Dm.@new<obj_effect_temp_visual_leaper_projectile_impact>(get_turf(this));
        playsound(this, Dm.resource("sound/effects/snap.ogg"), 50, TRUE);
        return base.Destroy(force);
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:96
    [SignalHandler]
    public virtual void on_entered(datum source = null, atom_movable bubbled = null)
    {
        if (bubbled is not mob_living bubbled_mob || bubbled is mob_living_basic_leaper)
            return;
        playsound(this, Dm.resource("sound/effects/snap.ogg"), 50, TRUE);
        Waiting.NoSleep(bubbled_mob.Paralyze(5 * SECONDS));
        if (iscarbon(bubbled_mob))
            Waiting.NoSleep(((datum_reagents)bubbled_mob.reagents).add_reagent(typeof(datum_reagent_toxin_leaper_venom), 5));
        else
            Waiting.NoSleep(bubbled_mob.apply_damage(30));
        qdel(this);
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:112
public partial class datum_action_cooldown_mob_cooldown_blood_rain : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:126
    public override async DmTask<object> Activate(atom target_atom = null)
    {
        var possible_turfs = Dm.list();
        foreach (var possible_turf in Dm.each<turf>(oview(5, owner)))
        {
            if (Dm.truthy(await possible_turf.is_blocked_turf()) || isopenspaceturf(possible_turf) || isspaceturf(possible_turf))
                continue;
            if (Dm.locate_type(typeof(obj_structure_leaper_bubble), possible_turf) != null)
                continue;
            possible_turfs.Add(possible_turf);
        }
        if (possible_turfs.len == 0)
            return FALSE;
        playsound(owner, Dm.resource("sound/effects/magic/fireball.ogg"), 70, TRUE);
        Dm.@new<obj_effect_temp_visual_blood_drop_rising>(get_turf(owner));
        _addtimer(Dm.@new<datum_callback>(this, nameof(fire_droplets), possible_turfs), 1.5f * SECONDS);
        StartCooldown();
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:144
    public virtual void fire_droplets(DmList possible_turfs)
    {
        var fire_count = Math.Min(volley_count, possible_turfs.len);
        for (var i = 1; i <= fire_count; i++)
            _addtimer(Dm.@new<datum_callback>(this, nameof(fall_effect), pick_n_take(possible_turfs)), i * fire_interval);
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:149
    public virtual void fall_effect(turf selected_turf)
    {
        Dm.@new<obj_effect_temp_visual_blood_drop_falling>(selected_turf);
        var falling_shadow = Dm.@new<obj_effect_temp_visual_shadow_telegraph>(selected_turf);
        Dm.animate(falling_shadow, Dm.named("transform", Dm.matrix().Scale(0.1f, 0.1f)), Dm.named("time", falling_shadow.duration));
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:156
public partial class obj_effect_temp_visual_blood_drop_rising : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:162
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Dm.animate(this, Dm.named("pixel_y", base_pixel_y + 150), Dm.named("time", duration));
        return dot;
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:167
public partial class obj_effect_temp_visual_blood_drop_falling : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:174
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        _addtimer(Dm.@new<datum_callback>(this, nameof(create_blood_structure)), duration);
        Dm.animate(this, Dm.named("pixel_y", 0), Dm.named("time", duration));
        return dot;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:179
    public virtual void create_blood_structure()
    {
        playsound(this, Dm.resource("sound/effects/snap.ogg"), 50, TRUE);
        Dm.@new<obj_structure_leaper_bubble>(get_turf(this));
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:192
public partial class datum_action_cooldown_mob_cooldown_belly_flop : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:199
    public override async DmTask<object> Activate(atom target_atom = null)
    {
        var target_turf = get_turf(target_atom);
        if (isclosedturf(target_turf) || isspaceturf(target_turf))
        {
            owner.balloon_alert(owner, I18n.T("base not suitable!"));
            return FALSE;
        }
        Dm.@new<obj_effect_temp_visual_leaper_crush>(target_turf);
        await ((atom_movable)owner).throw_at(target: target_turf, range: 7, speed: 1, spin: FALSE, callback: Dm.@new<datum_callback>(this, nameof(flop_on_turf), target_turf));
        StartCooldown();
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:209
    public virtual async DmTask flop_on_turf(turf target, object original_pixel_y = null)
    {
        playsound(get_turf(owner), Dm.resource("sound/effects/meteorimpact.ogg"), 200, TRUE);
        var flopper = (mob_living)owner;
        foreach (var victim in Dm.each<mob_living>(oview(1, owner)))
        {
            if (Dm.@in(victim, flopper.buckled_mobs))
                continue;
            await victim.apply_damage(35);
            if (QDELETED(victim)) // Some mobs are deleted on death
                continue;
            var throw_dir = victim.loc == owner.loc ? get_dir(owner, victim) : pick(GLOB.alldirs);
            var throwtarget = get_edge_target_turf(victim, throw_dir) as atom;
            await victim.throw_at(target: throwtarget, range: 3, speed: 1);
            victim.visible_message(span_warning(I18n.T("[] is thrown clear of []!", victim, owner)));
        }
    }
}

// tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:235
public partial class datum_action_cooldown_spell_conjure_limit_summons_create_suicide_toads : datum_action_cooldown_spell_conjure_limit_summons
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:247
    public override async DmTask post_summon(atom summoned_object = null, atom cast_on = null)
    {
        await base.post_summon(summoned_object, cast_on);
        var summoned_toad = (mob_living)summoned_object;
        // SET_FACTION_AND_ALLIES_FROM(summoned_toad, owner) (__DEFINES/mobfactions.dm:119), inline
        summoned_toad.set_faction(owner.get_faction());
        summoned_toad.set_allies(LAZYLISTDUPLICATE(owner.allies));
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/jungle/leaper/leaper_abilities.dm:86  /obj/structure/leaper_bubble/Initialize's var/static/list/loc_connections
    internal DmList obj_structure_leaper_bubble__Initialize__loc_connections;
}
