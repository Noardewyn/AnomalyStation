// Translated from tgstation (snapshot 1d99bd7f): code/modules/projectiles/projectile/magic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/projectiles/projectile/magic.dm:457
public partial class obj_projectile_magic_aoe_lightning : obj_projectile_magic_aoe
{
    // tg: code/modules/projectiles/projectile/magic.dm:473
    public override async DmTask fire(object fire_angle = null, atom direct_target = null)
    {
        if (firer != null)
            chain = firer.Beam(this, icon_state: Dm.text("lightning[]", rand(1, 12))) as datum_beam;
        await base.fire(fire_angle, direct_target);
    }

    // tg: code/modules/projectiles/projectile/magic.dm:478
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        var result = await base.on_hit(target, blocked, pierce_hit);
        await tesla_zap(source: this, zap_range: zap_range, power: zap_power, cutoff: 1e3f, zap_flags: zap_flags);
        return result;
    }

    // tg: code/modules/projectiles/projectile/magic.dm:482
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref chain);
        return base.Destroy(force);
    }
}

// PARTIAL (gaps RD4, D333: the experimentor's fireball malfunction): the magic bolt's base, which fizzles on anyone (or any plant)
// that blocks magic, and the exploding fireball; the root of animate_atom_living (gaps ST5: a structure or a petrified statue made a
// living mimic or statue). The other magic bolts are the wizard's (antagonists, D333) and stay inert
// (not-translated.md 202). The var blocks are generated (D111).

// tg: code/modules/projectiles/projectile/magic.dm:1
public partial class obj_projectile_magic : obj_projectile
{
    // tg: code/modules/projectiles/projectile/magic.dm:13
    public override async DmTask<object> prehit_pierce(atom target = null)
    {
        object dot = await base.prehit_pierce(target);

        if (isliving(target))
        {
            var victim = (mob_living)target;
            if (Dm.truthy(victim.can_block_magic(antimagic_flags, antimagic_charge_cost)))
            {
                visible_message(span_warning(I18n.T("[] fizzles on contact with []!", this, victim)));
                return PROJECTILE_DELETE_WITHOUT_HITTING;
            }
        }

        if (target is obj_machinery_hydroponics) // even plants can block antimagic
        {
            var plant_tray = (obj_machinery_hydroponics)target;
            if (plant_tray.myseed == null)
                return dot;
            if (Dm.truthy(plant_tray.myseed.get_gene(typeof(datum_plant_gene_trait_anti_magic))))
            {
                visible_message(span_warning(I18n.T("[] fizzles on contact with []!", this, plant_tray)));
                return PROJECTILE_DELETE_WITHOUT_HITTING;
            }
        }
        return dot;
    }
}

/// Classic exploding fireball
// tg: code/modules/projectiles/projectile/magic.dm:492
public partial class obj_projectile_magic_fireball : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:507
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        blocked ??= 0;
        object dot = await base.on_hit(target, blocked, pierce_hit);
        if (isliving(target))
        {
            var mob_target = (mob_living)target;
            // between this 10 burn, the 10 brute, the explosion brute, and the onfire burn,
            // you are at about 65 damage if you stop drop and roll immediately
            await mob_target.take_overall_damage(burn: 10);
        }

        turf target_turf = get_turf(target);

        await explosion(
            target_turf,
            devastation_range: -1,
            heavy_impact_range: exp_heavy,
            light_impact_range: exp_light,
            flame_range: exp_fire,
            flash_range: exp_flash,
            adminlog: FALSE,
            explosion_cause: this
        );
        return dot;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:186
public partial class atom : datum
{
    ///proc to animate the target into a living creature, should return the mob if possible
    // tg: code/modules/projectiles/projectile/magic.dm:187  (gaps ST5)
    public virtual async DmTask<object> animate_atom_living(mob_living owner = null)
    {
        await DmTask.CompletedTask;
        return null;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:406
public partial class obj_projectile_magic_aoe : obj_projectile_magic
{
    // tg: code/modules/projectiles/projectile/magic.dm:425
    public override async DmTask<object> reduce_range()
    {
        if (trigger_range >= 1)
        {
            foreach (var nearby_guy in Dm.each<mob_living>(Builtins.range(trigger_range, get_turf(this))))
            {
                if (Dm.eq(nearby_guy.stat, DEAD) || nearby_guy == firer)
                    continue;
                return await Bump(nearby_guy);
            }
        }
        return await base.reduce_range();
    }

    // tg: code/modules/projectiles/projectile/magic.dm:437
    public override async DmTask<object> prehit_pierce(atom target = null)
    {
        if (Dm.truthy(can_only_hit_target) && target != original)
            return PROJECTILE_PIERCE_PHASE;
        return await base.prehit_pierce(target);
    }

    // tg: code/modules/projectiles/projectile/magic.dm:442
    public override object move_animate(object animate_x = null, object animate_y = null, object animate_time = null, float? deleting = null)
    {
        if (!Dm.truthy(trail) || movement_vector == null || Dm.truthy(deleting) || trail_cooldown > world.time)
            return null;

        var trail_effect = Dm.@new<obj_effect_overlay>(loc);
        trail_effect.pixel_x = pixel_x;
        trail_effect.pixel_y = pixel_y;
        trail_effect.icon = trail_icon;
        trail_effect.icon_state = trail_icon_state;
        trail_effect.set_density(FALSE);
        trail_effect.mouse_opacity = MOUSE_OPACITY_TRANSPARENT;
        _addtimer(Dm.@new<datum_callback>(GLOBAL_PROC, "/proc/" + nameof(GlobalProcs.qdel),
            trail_lifespan > GC_FILTER_QUEUE ? (object)WEAKREF(trail_effect) : trail_effect),
            trail_lifespan, file: "code/modules/projectiles/projectile/magic.dm", line: 454);
        trail_cooldown = world.time + trail_lifespan;
        return null;
    }
}

// tg: code/modules/projectiles/projectile/magic.dm:549
public partial class obj_projectile_magic_aoe_juggernaut : obj_projectile_magic_aoe
{
    // tg: code/modules/projectiles/projectile/magic.dm:561
    public override async DmTask<object> on_hit(atom target = null, float? blocked = null, object pierce_hit = null)
    {
        object dot = await base.on_hit(target, blocked, pierce_hit);
        turf target_turf = get_turf(this);
        playsound(target_turf, "sound/items/weapons/resonator_blast.ogg", 100, FALSE);
        Dm.@new<obj_effect_temp_visual_cult_sac>(target_turf);
        foreach (var adjacent_object in Dm.each<obj>(Builtins.range(1, this)))
        {
            if (!Dm.truthy(adjacent_object.density) || adjacent_object is obj_structure_destructible_cult)
                continue;
            await adjacent_object.take_damage(90, BRUTE, MELEE, 0);
            Dm.@new<obj_effect_temp_visual_cult_turf_floor>(get_turf(adjacent_object));
        }
        return dot;
    }
}
