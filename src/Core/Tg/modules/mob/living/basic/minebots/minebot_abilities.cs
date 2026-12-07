// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/minebots/minebot_abilities.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the minebot's abilities (the light, the ore dump, the meson vision, the missile launcher and the landmine), the
// rocket's visuals and the landmine. The var blocks are generated.

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:2
public partial class datum_action_cooldown_mob_cooldown_minedrone : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:12
    public override async DmTask<object> Activate(atom target = null)
    {
        await owner.set_light_on(Dm.truthy(owner.light_on) ? FALSE : TRUE);
        owner.balloon_alert(owner, I18n.T("lights []!", Dm.truthy(owner.light_on) ? "on" : "off"));
        return null;
    }

    ///Add meson green shading to darker areas
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:54
    [SignalHandler]
    public virtual void on_initial_sight(mob_living source = null)
    {
        source.lighting_color_cutoffs = blend_cutoff_colors(source.lighting_color_cutoffs, Dm.list(5, 15, 5)) as DmList;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:16
public partial class datum_action_cooldown_mob_cooldown_minedrone_dump_ore : datum_action_cooldown_mob_cooldown_minedrone
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:20
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        await DmTask.CompletedTask;
        feedback ??= TRUE;
        if (Dm.locate<obj_item_stack_ore>(owner.contents) != null)
            return TRUE;

        if (Dm.truthy(feedback))
            owner.balloon_alert(owner, I18n.T("no ore!"));
        return FALSE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:28
    public override async DmTask<object> Activate(atom target = null)
    {
        await DmTask.CompletedTask;
        mob_living_basic_mining_drone user = owner as mob_living_basic_mining_drone;
        user.drop_ore();
        return null;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:32
public partial class datum_action_cooldown_mob_cooldown_minedrone_toggle_meson_vision : datum_action_cooldown_mob_cooldown_minedrone
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:36
    public override async DmTask<object> Activate(atom target = null)
    {
        await DmTask.CompletedTask;
        bool had_trait = HAS_TRAIT_FROM(owner, TRAIT_MESON_VISION, ACTION_TRAIT);
        if (!had_trait)
        {
            owner.lighting_cutoff_red += 5;
            owner.lighting_cutoff_green += 15;
            owner.lighting_cutoff_blue += 5;
            RegisterSignal(owner, COMSIG_LIVING_RESTORE_INITIAL_SIGHT, nameof(on_initial_sight)); //order is important as update_sight() is called when the vision trait is added/removed
            ADD_TRAIT(owner, TRAIT_MESON_VISION, ACTION_TRAIT);
        }
        else
        {
            owner.lighting_cutoff_red -= 5;
            owner.lighting_cutoff_green -= 15;
            owner.lighting_cutoff_blue -= 5;
            UnregisterSignal(owner, COMSIG_LIVING_RESTORE_INITIAL_SIGHT);
            REMOVE_TRAIT(owner, TRAIT_MESON_VISION, ACTION_TRAIT);
        }

        to_chat(owner, span_notice(I18n.T("You toggle your meson vision [].", had_trait ? "off" : "on")));
        return null;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:58
public partial class datum_action_cooldown_mob_cooldown_missile_launcher : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:70
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        feedback ??= TRUE;
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return FALSE;
        if (Dm.truthy(lavaland_equipment_pressure_check(get_turf(owner))))
            return TRUE;
        if (Dm.truthy(feedback))
            owner.balloon_alert(owner, I18n.T("cant be used here!"));
        return FALSE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:80
    public override async DmTask<object> Activate(atom target = null)
    {
        await DmTask.CompletedTask;
        turf target_turf = get_turf(target) as turf;
        if (target_turf == null || !Dm.truthy(can_see(owner, target_turf, 7)))
            return FALSE;
        owner.Shake(duration: wind_up_timer);
        _addtimer(Dm.@new<datum_callback>(this, nameof(launch_missile), target_turf), wind_up_timer, file: "code/modules/mob/living/basic/minebots/minebot_abilities.dm", line: 83);
        StartCooldown();
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:89
    public virtual void launch_missile(turf target_turf = null)
    {
        Dm.@new<obj_effect_temp_visual_mook_dust>(get_turf(owner));
        obj_effect_temp_visual_rising_rocket new_rocket = Dm.@new<obj_effect_temp_visual_rising_rocket>(get_turf(owner));
        _addtimer(Dm.@new<datum_callback>(this, nameof(drop_missile), target_turf), new_rocket.duration, file: "code/modules/mob/living/basic/minebots/minebot_abilities.dm", line: 92);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:94
    public virtual void drop_missile(turf target_turf = null)
    {
        Dm.@new<obj_effect_temp_visual_falling_rocket>(target_turf);
        obj_effect_temp_visual falling_shadow = Dm.@new<obj_effect_temp_visual_shadow_telegraph>(target_turf);
        animate(falling_shadow, Dm.named("transform", new matrix().Scale(0.1f, 0.1f)), Dm.named("time", falling_shadow.duration));
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:99
public partial class datum_action_cooldown_mob_cooldown_drop_landmine : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:110
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        feedback ??= TRUE;
        object dot = await base.IsAvailable(feedback);
        if (!Dm.truthy(dot))
            return FALSE;
        if (Dm.truthy(lavaland_equipment_pressure_check(get_turf(owner))))
            return TRUE;
        if (Dm.truthy(feedback))
            owner.balloon_alert(owner, I18n.T("cant be used here!"));
        return FALSE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:120
    public override async DmTask<object> Activate(atom target = null)
    {
        await DmTask.CompletedTask;
        turf my_turf = get_turf(owner) as turf;
        if (isgroundlessturf(my_turf))
            return FALSE;
        obj_effect_mine_minebot my_mine = Dm.@new<obj_effect_mine_minebot>(my_turf);
        my_mine.ignore_list = owner.get_faction() as DmList;
        playsound(my_turf, Dm.resource("sound/items/weapons/armbomb.ogg"), 20);
        StartCooldown();
        return TRUE;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:130
public partial class obj_effect_temp_visual_rising_rocket : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:137
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        playsound(this, Dm.resource("sound/items/weapons/minebot_rocket.ogg"), 100, FALSE);
        animate(this, Dm.named("pixel_y", Dm.num(base_pixel_y) + 500), Dm.named("time", duration), Dm.named("easing", Dm.bitor(QUAD_EASING, EASE_IN)));
        return dot;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:142
public partial class obj_effect_temp_visual_falling_rocket : obj_effect_temp_visual
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:154
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        matrix new_transform = (matrix)transform;
        new_transform.Turn(180);
        transform = new_transform;
        _addtimer(Dm.@new<datum_callback>(this, nameof(create_explosion)), duration, file: "code/modules/mob/living/basic/minebots/minebot_abilities.dm", line: 157);
        animate(this, Dm.named("pixel_y", 0), Dm.named("time", duration));
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:160
    public virtual void create_explosion()
    {
        playsound(this, Dm.resource("sound/items/weapons/minebot_rocket.ogg"), 100, FALSE);
        Waiting.NoSleep(do_smoke(1, this, loc));
        foreach (mob_living living_target in Dm.each<mob_living>(oview(explosion_radius, this)))
        {
            if (Dm.truthy(living_target.incorporeal_move))
                continue;
            Waiting.NoSleep(living_target.apply_damage(explosion_damage));
        }
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:168
public partial class obj_effect_mine_minebot : obj_effect_mine
{
    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:175
    public override async DmTask mineEffect(mob victim = null)
    {
        if (!istype(victim, typeof(mob_living)))
            return;
        await do_smoke(0, this, loc);
        playsound(this, Dm.resource("sound/effects/explosion/explosion3.ogg"), 100);
        await (victim as mob_living).apply_damage(damage_to_apply);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_abilities.dm:182
    public override object can_trigger(atom_movable on_who = null)
    {
        if (Dm.truthy(Dm.@in(REF(on_who), ignore_list)))
            return FALSE;
        if (!isliving(on_who))
            return base.can_trigger(on_who);
        mob_living stepped_mob = on_who as mob_living;
        if (Dm.truthy(stepped_mob.has_faction(FACTION_NEUTRAL)))
            return FALSE;
        return base.can_trigger(on_who);
    }
}
