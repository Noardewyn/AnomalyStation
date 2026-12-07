// Translated from tgstation (snapshot 1d99bd7f): code/modules/spells/spell_types/pointed/spell_cards.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/spells/spell_types/pointed/spell_cards.dm:2
public partial class datum_action_cooldown_spell_pointed_projectile_spell_cards : datum_action_cooldown_spell_pointed_projectile
{
    // tg: code/modules/spells/spell_types/pointed/spell_cards.dm:35
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref lockon_component);
        return base.Destroy(force);
    }

    // tg: code/modules/spells/spell_types/pointed/spell_cards.dm:39
    public override async DmTask<object> on_activation(mob on_who = null)
    {
        var result = await base.on_activation(on_who);
        if (!Dm.truthy(result))
            return result;
        QDEL_NULL(ref lockon_component);
        lockon_component = await owner.AddComponent(typeof(datum_component_lock_on_cursor),
            Dm.named("lock_cursor_range", 5), Dm.named("target_typecache", GLOB.typecache_living),
            Dm.named("lock_amount", 1), Dm.named("on_lock", Dm.@new<datum_callback>(this, nameof(on_lockon_component)))) as datum_component_lock_on_cursor;
        return result;
    }

    // tg: code/modules/spells/spell_types/pointed/spell_cards.dm:53
    public virtual void on_lockon_component(DmList locked_weakrefs = null)
    {
        current_target_weakref = Dm.truthy(length(locked_weakrefs)) ? locked_weakrefs[1] as datum_weakref : null;
        if (current_target_weakref?.resolve() is atom real_target)
            owner.face_atom(real_target);
    }

    // tg: code/modules/spells/spell_types/pointed/spell_cards.dm:63
    public override async DmTask<object> on_deactivation(mob on_who = null, float? refund_cooldown = null)
    {
        var result = await base.on_deactivation(on_who, refund_cooldown);
        QDEL_NULL(ref lockon_component);
        // DEVIATION(DV1006): The cached target belongs to the lock being disarmed.
        current_target_weakref = null;
        return result;
    }

    // tg: code/modules/spells/spell_types/pointed/spell_cards.dm:67
    public override async DmTask ready_projectile(obj_projectile to_fire = null, atom target = null, mob user = null, object iteration = null)
    {
        await base.ready_projectile(to_fire, target, user, iteration);
        if (current_target_weakref?.resolve() is atom real_target && get_dist(real_target, user) < 7)
        {
            to_fire.homing_turn_speed = projectile_turnrate;
            to_fire.homing_inaccuracy_min = projectile_pixel_homing_spread;
            to_fire.homing_inaccuracy_max = projectile_pixel_homing_spread;
            to_fire.set_homing_target(real_target);
        }
        var rand_spr = rand();
        var total_angle = projectile_initial_spread_amount * 2;
        var adjusted_angle = total_angle - (projectile_initial_spread_amount / projectiles_per_fire * 0.5f);
        var one_fire_angle = adjusted_angle / projectiles_per_fire;
        var current_angle = Dm.num(iteration) * one_fire_angle * rand_spr - (projectile_initial_spread_amount / 2);
        to_fire.pixel_x = rand(-projectile_location_spread_amount, projectile_location_spread_amount);
        to_fire.pixel_y = rand(-projectile_location_spread_amount, projectile_location_spread_amount);
        await to_fire.aim_projectile(target, user, null, current_angle);
    }
}
