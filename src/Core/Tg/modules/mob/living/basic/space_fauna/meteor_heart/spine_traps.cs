// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meteor heart's thrusting spines ability, which marks several areas around it with traps, and the traps, which
// stab whoever walks on them once they are ready. The var blocks are generated.

/// Marks several areas with thrusting spines which damage and slow people
// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:2
public partial class datum_action_cooldown_mob_cooldown_spine_traps : datum_action_cooldown_mob_cooldown
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:17
    public override async DmTask<object> Activate(atom target = null)
    {
        object dot = await base.Activate(target);

        playsound(owner, Dm.resource("sound/effects/magic/demon_consume.ogg"), vol: 100, falloff_exponent: 2, vary: TRUE, pressure_affected: FALSE);
        DmList valid_turfs = Dm.list();
        turf our_turf = get_turf(owner);
        foreach (turf zone_turf in Dm.each<turf>(orange(range, our_turf)))
        {
            if (!Dm.truthy(await is_valid_turf(zone_turf)) || Dm.num(get_dist(zone_turf, our_turf)) < min_range)
                continue;
            Dm.append(ref valid_turfs, zone_turf);
        }

        float created = 0;
        while (Dm.num(length(valid_turfs)) != 0 && created < zones_to_create)
        {
            turf place_turf = pick_n_take(valid_turfs) as turf;
            DmList covered_turfs = await place_zone(place_turf) as DmList;
            Dm.remove(ref valid_turfs, covered_turfs);
            created++;
        }
        return dot;
    }

    /// Returns true if we can place a trap at the specified location
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:36
    public virtual async DmTask<object> is_valid_turf(turf target_turf = null)
    {
        return !Dm.truthy(await target_turf.is_blocked_turf(exclude_mobs: TRUE)) && !isspaceturf(target_turf) && !isopenspaceturf(target_turf) ? TRUE : FALSE;
    }

    /// Places a 3x3 area of spike traps around a central provided point, returns the list of now occupied turfs
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:40
    public virtual async DmTask<object> place_zone(turf target_turf = null)
    {
        DmList used_turfs = Dm.list();
        foreach (turf zone_turf in Dm.each<turf>(range(1, target_turf)))
        {
            if (!Dm.truthy(await is_valid_turf(zone_turf)))
                continue;
            Dm.@new<obj_effect_temp_visual_thrusting_spines>(zone_turf);
            Dm.append(ref used_turfs, zone_turf);
        }
        return used_turfs;
    }
}

// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:49
public partial class obj_effect_temp_visual_thrusting_spines : obj_effect_temp_visual
{
    /// Weighted list of body zones to target while standing
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:61 (var/static/list/standing_damage_zones)
    public static DmList standing_damage_zones => TgState.Current.obj_effect_temp_visual_thrusting_spines__standing_damage_zones ??= Dm.list(
        Dm.kv(BODY_ZONE_CHEST, 1),
        Dm.kv(BODY_ZONE_R_LEG, 3),
        Dm.kv(BODY_ZONE_L_LEG, 3));

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:67
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        flick("spikes_emerge", this);
        _addtimer(Dm.@new<datum_callback>(this, nameof(ready)), 1 * SECONDS, TIMER_DELETE_ME, file: "code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm", line: 69);
        _addtimer(Dm.@new<datum_callback>(this, nameof(retract)), Dm.num(duration) - (0.5f * SECONDS), TIMER_DELETE_ME, file: "code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm", line: 70);

        Waiting.NoSleep(AddElement(typeof(datum_element_connect_loc), Initialize__loc_connections));
        return dot;
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:73  var/static/list/loc_connections (a proc-level static, rules 10.6)
    private static ref DmList Initialize__loc_connections => ref TgState.Current.obj_effect_temp_visual_thrusting_spines__Initialize__loc_connections;

    /// Called when we're ready to start impaling people
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:79
    public virtual void ready()
    {
        active = TRUE;
    }

    /// Called when it is time to stop impaling people
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:83
    public virtual void retract()
    {
        active = FALSE;
        icon_state = "spikes_submerge";
    }

    /// Called when something enters our turf, if it is a non-flying mob then give it a stab
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:88
    public virtual async DmTask on_entered(datum source = null, atom_movable arrived = null)
    {
        if (!Dm.truthy(active) || !isliving(arrived) || Dm.truthy(Dm.bitand(arrived.movement_type, MOVETYPES_NOT_TOUCHING_GROUND)))
            return;
        if (!(thrust_delay <= world.time)) // COOLDOWN_FINISHED(src, thrust_delay)
            return;

        thrust_delay = world.time + 0.7f * SECONDS; // COOLDOWN_START(src, thrust_delay, 0.7 SECONDS)
        playsound(this, Dm.resource("sound/items/weapons/pierce.ogg"), vol: 50, vary: TRUE, pressure_affected: FALSE);
        mob_living victim = arrived as mob_living;
        flick("spikes_stabbing", this);
        object target_zone = Dm.truthy(victim.resting) ? BODY_ZONE_CHEST : pick_weight(standing_damage_zones);
        await victim.apply_damage(impale_damage, damagetype: BRUTE, def_zone: target_zone, sharpness: SHARP_POINTY);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:61 (var/static/list/standing_damage_zones)
    internal DmList obj_effect_temp_visual_thrusting_spines__standing_damage_zones;

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/spine_traps.dm:73 (var/static/list/loc_connections)
    internal DmList obj_effect_temp_visual_thrusting_spines__Initialize__loc_connections = Dm.list(
        Dm.kv(COMSIG_ATOM_ENTERED, nameof(obj_effect_temp_visual_thrusting_spines.on_entered)));
}
