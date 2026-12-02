// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/riding/riding_vehicle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL (gaps H4, the janitor): the ridden vehicle's riding base (the key check, the rider's condition, the move and its cooldown)
// and the janicart's, the ATV's, the secway's (gaps SE1), the lava boat's, the dragon boat's, the scooters' and skateboards' (the
// walk-speed brake, the hoverboards' flight over solid ground, the wheelys' and ski shoes'), the wheelchairs' (hand-driven and
// motorized), the bicycle's, the speedbike's and the golf cart's (its battery or engine, its slower reverse). The clown car's and
// the speedwagon's come with those vehicles.
// The var blocks are generated (D111).

// For any /obj/vehicle's that can be ridden
// tg: code/datums/components/riding/riding_vehicle.dm:1
public partial class datum_component_riding_vehicle : datum_component_riding
{
    // tg: code/datums/components/riding/riding_vehicle.dm:3
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        if (!isvehicle(parent))
            return COMPONENT_INCOMPATIBLE;
        return await base.Initialize(__extra);
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:8
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_RIDDEN_DRIVER_MOVE, nameof(driver_move));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:12
    public override object riding_can_z_move(atom_movable movable_parent = null, object direction = null, turf start = null, turf destination = null, object z_move_flags = null, mob_living rider = null)
    {
        if (!Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_CAN_FLY_CHECKS)))
            return COMPONENT_RIDDEN_ALLOW_Z_MOVE;

        if (!Dm.truthy(keycheck(rider)))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(I18n.T("[] has no key inserted!", movable_parent)));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }
        if (HAS_TRAIT(rider, TRAIT_INCAPACITATED))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(I18n.T("You cannot operate [] right now!", movable_parent)));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }
        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_LEGS)) && HAS_TRAIT(rider, TRAIT_FLOORED))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(I18n.T("You can't seem to manage that while unable to stand up enough to move []...", movable_parent)));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }
        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_ARMS)) && HAS_TRAIT(rider, TRAIT_HANDS_BLOCKED))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(I18n.T("You can't seem to hold onto [] to move it...", movable_parent)));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }

        return COMPONENT_RIDDEN_ALLOW_Z_MOVE;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:35
    [SignalHandler]
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        if (!(vehicle_move_cooldown <= world.time)) // COOLDOWN_FINISHED(src, vehicle_move_cooldown), inline (rules 11.1 (a))
            return COMPONENT_DRIVER_BLOCK_MOVE;
        var vehicle_parent = parent as obj_vehicle;

        if (!Dm.truthy(keycheck(user)))
        {
            if (message_cooldown <= world.time)
            {
                to_chat(user, span_warning(I18n.T("[] has no key inserted!", vehicle_parent)));
                message_cooldown = world.time + 5 * SECONDS; // COOLDOWN_START(src, message_cooldown, 5 SECONDS)
            }
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }

        if (HAS_TRAIT(user, TRAIT_INCAPACITATED))
        {
            if (Dm.truthy(Dm.bitand(ride_check_flags, UNBUCKLE_DISABLED_RIDER)))
            {
                Waiting.NoSleep(vehicle_parent.unbuckle_mob(user, TRUE));
                user.visible_message(span_danger(I18n.T("[] falls off \\the [].", user, vehicle_parent)),
                    span_danger(I18n.T("You slip off \\the [] as your body slumps!", vehicle_parent)));
                Waiting.NoSleep(user.Stun(3 * SECONDS));
            }

            if (message_cooldown <= world.time)
            {
                to_chat(user, span_warning(I18n.T("You cannot operate \\the [] right now!", vehicle_parent)));
                message_cooldown = world.time + 5 * SECONDS;
            }
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }

        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_LEGS)) && HAS_TRAIT(user, TRAIT_FLOORED))
        {
            if (Dm.truthy(Dm.bitand(ride_check_flags, UNBUCKLE_DISABLED_RIDER)))
            {
                Waiting.NoSleep(vehicle_parent.unbuckle_mob(user, TRUE));
                user.visible_message(span_danger(I18n.T("[] falls off \\the [].", user, vehicle_parent)),
                    span_danger(I18n.T("You fall off \\the [] while trying to operate it while unable to stand!", vehicle_parent)));
                Waiting.NoSleep(user.Stun(3 * SECONDS));
            }

            if (message_cooldown <= world.time)
            {
                to_chat(user, span_warning(I18n.T("You can't seem to manage that while unable to stand up enough to move \\the []...", vehicle_parent)));
                message_cooldown = world.time + 5 * SECONDS;
            }
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }

        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_ARMS)) && HAS_TRAIT(user, TRAIT_HANDS_BLOCKED))
        {
            if (Dm.truthy(Dm.bitand(ride_check_flags, UNBUCKLE_DISABLED_RIDER)))
            {
                Waiting.NoSleep(vehicle_parent.unbuckle_mob(user, TRUE));
                user.visible_message(span_danger(I18n.T("[] falls off \\the [].", user, vehicle_parent)),
                    span_danger(I18n.T("You fall off \\the [] while trying to operate it without being able to hold on!", vehicle_parent)));
                Waiting.NoSleep(user.Stun(3 * SECONDS));
            }

            if (message_cooldown <= world.time)
            {
                to_chat(user, span_warning(I18n.T("You can't seem to hold onto \\the [] to move it...", vehicle_parent)));
                message_cooldown = world.time + 5 * SECONDS;
            }
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }

        Waiting.NoSleep(handle_ride(user, direction));
        return base.driver_move(movable_parent, user, direction);
    }

    /// This handles the actual movement for vehicles once [/datum/component/riding/vehicle/proc/driver_move] has given us the green light
    // tg: code/datums/components/riding/riding_vehicle.dm:86
    public virtual async DmTask<object> handle_ride(mob user = null, object direction = null)
    {
        var movable_parent = parent as atom_movable;

        var next = get_step(movable_parent, Dm.num(direction)) as turf;
        var current = get_turf(movable_parent);
        if (next == null || current == null)
            return null; //not happening.
        if (!Dm.truthy(turf_check(next, current)))
        {
            to_chat(user, span_warning(I18n.T("\\The [] can not go onto []!", movable_parent, next)));
            return null;
        }
        if (!Dm.truthy(Process_Spacemove(direction)) || !isturf(movable_parent.loc))
            return null;

        await step(movable_parent, Dm.num(direction));
        float move_delay = vehicle_move_delay;
        if (Dm.truthy(NSCOMPONENT(Dm.num(direction))) && Dm.truthy(EWCOMPONENT(Dm.num(direction))))
            move_delay = FLOOR(move_delay * Dm.sqrt(2), world.tick_lag);
        vehicle_move_cooldown = world.time + move_delay; // COOLDOWN_START(src, vehicle_move_cooldown, move_delay)

        if (QDELETED(this))
            return null;
        update_parent_layer_and_offsets(movable_parent.dir);
        return TRUE;
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:143
public partial class datum_component_riding_vehicle_lavaboat : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:149
    [DmParams("riding_mob", "force", "ride_check_flags", "potion_boost")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        allowed_turf_typecache = typecacheof(allowed_turfs) as DmList;
        return dot;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:153
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, ABOVE_MOB_LAYER)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:161
public partial class datum_component_riding_vehicle_lavaboat_dragonboat : datum_component_riding_vehicle_lavaboat
{
    // tg: code/datums/components/riding/riding_vehicle.dm:165
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(1f, 2f)),
            Dm.kv(TEXT_SOUTH, Dm.list(1f, 2f)),
            Dm.kv(TEXT_EAST, Dm.list(1f, 2f)),
            Dm.kv(TEXT_WEST, Dm.list(1f, 2f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:173
public partial class datum_component_riding_vehicle_janicart : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:176
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 7f)),
            Dm.kv(TEXT_EAST, Dm.list(-12f, 7f)),
            Dm.kv(TEXT_WEST, Dm.list(12f, 7f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:184
public partial class datum_component_riding_vehicle_scooter : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:187
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        if (iscyborg(offsetter))
            return Dm.list(
                Dm.kv(TEXT_NORTH, Dm.list(0f, 2f)),
                Dm.kv(TEXT_SOUTH, Dm.list(0f, 2f)),
                Dm.kv(TEXT_EAST, Dm.list(0f, 2f)),
                Dm.kv(TEXT_WEST, Dm.list(2f, 2f)));
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(2f, 2f)),
            Dm.kv(TEXT_SOUTH, Dm.list(-2f, 2f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 2f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 2f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:202
public partial class datum_component_riding_vehicle_scooter_skateboard : datum_component_riding_vehicle_scooter
{
    // tg: code/datums/components/riding/riding_vehicle.dm:208
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 5f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 5f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 5f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 5f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:216
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, OBJ_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, OBJ_LAYER)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:224
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        if (Dm.truthy(can_slow_down))
            RegisterSignal(parent, COMSIG_ATOM_EXAMINE, nameof(on_examine));
        if (parent is obj_vehicle_ridden_scooter_skateboard board)
            board.can_slow_down = can_slow_down;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:232
    [SignalHandler]
    public virtual void on_examine(datum source = null, mob user = null, DmList examine_list = null)
    {
        Dm.append(examine_list, span_notice(I18n.T("Going slow and nice at [] speed will prevent crashing into things.", EXAMINE_HINT("walk"))));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:236
    [SignalHandler]
    public override void vehicle_mob_buckle(datum source = null, mob_living rider = null, object force = null)
    {
        base.vehicle_mob_buckle(source, rider, force);
        if (!Dm.truthy(can_slow_down))
            return;
        RegisterSignal(rider, COMSIG_MOVE_INTENT_TOGGLED, nameof(toggle_move_delay));
        if (rider.move_intent == MOVE_INTENT_WALK)
            vehicle_move_delay += 0.6f;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:244
    public override void handle_unbuckle(mob_living rider = null)
    {
        base.handle_unbuckle(rider);
        if (!Dm.truthy(can_slow_down))
            return;
        UnregisterSignal(rider, COMSIG_MOVE_INTENT_TOGGLED);
        if (rider.move_intent == MOVE_INTENT_WALK)
            vehicle_move_delay -= 0.6f;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:252
    [SignalHandler]
    public virtual void toggle_move_delay(mob_living rider = null)
    {
        if (rider.move_intent == MOVE_INTENT_WALK)
            vehicle_move_delay += 0.6f;
        else
            vehicle_move_delay -= 0.6f;
    }
}

///This one lets the rider ignore gravity, move in zero g and son on, but only on ground turfs or at most one z-level above them.
// tg: code/datums/components/riding/riding_vehicle.dm:263
public partial class datum_component_riding_vehicle_scooter_skateboard_hover : datum_component_riding_vehicle_scooter_skateboard
{
    // tg: code/datums/components/riding/riding_vehicle.dm:267
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_ATOM_HAS_GRAVITY, nameof(check_grav));
        RegisterSignal(parent, COMSIG_MOVABLE_SPACEMOVE, nameof(check_drifting));
        await hover_check();
    }

    ///Makes sure that the vehicle is grav-less if capable of zero-g movement. Forced gravity will honestly screw this.
    // tg: code/datums/components/riding/riding_vehicle.dm:274
    [SignalHandler]
    public virtual void check_grav(datum source = null, turf gravity_turf = null, DmList gravs = null)
    {
        if (Dm.truthy(override_allow_spacemove))
            Dm.append(gravs, 0);
    }

    ///Makes sure the vehicle isn't drifting while it can be maneuvered.
    // tg: code/datums/components/riding/riding_vehicle.dm:280
    [SignalHandler]
    public virtual object check_drifting(datum source = null, object movement_dir = null, object continuous_move = null)
    {
        if (Dm.truthy(override_allow_spacemove))
            return COMSIG_MOVABLE_STOP_SPACEMOVE;
        return null;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:285
    [SignalHandler]
    public override void vehicle_moved(datum source = null, object oldloc = null, object dir = null, object forced = null)
    {
        base.vehicle_moved(source, oldloc, dir, forced);
        Waiting.NoSleep(hover_check(TRUE));
    }

    ///Makes sure that the hoverboard can move in zero-g in (open) space but only there's a ground turf on the z-level below.
    // tg: code/datums/components/riding/riding_vehicle.dm:290
    public virtual async DmTask hover_check(float? is_moving = null)
    {
        var movable = parent as atom_movable;
        if (!is_space_or_openspace(movable.loc))
        {
            on_hover_enabled();
            return;
        }
        var our_turf = movable.loc as turf_open;
        var below = GET_TURF_BELOW(our_turf) as turf;

        if (!check_space_turf(our_turf))
        {
            await on_hover_fail();
            return;
        }
        //it's open space without support and the turf below is null or space without lattice, or if it'd fall several z-levels.
        if (isopenspaceturf(our_turf) && Dm.truthy(our_turf.zPassOut(DOWN)) && (below == null || !check_space_turf(below) || (Dm.truthy(below.zPassOut(DOWN)) && Dm.truthy(below.zPassIn(DOWN)))))
        {
            await on_hover_fail(our_turf, below, is_moving ?? FALSE);
            return;
        }
        on_hover_enabled();
    }

    ///Part of the hover_check proc that returns false if it's a space turf without lattice or such.
    // tg: code/datums/components/riding/riding_vehicle.dm:308
    public virtual bool check_space_turf(turf turf = null)
    {
        if (!isspaceturf(turf))
            return true;
        foreach (obj @object in Dm.each<obj>(turf.contents))
        {
            if (Dm.truthy(Dm.bitand(@object.obj_flags, BLOCK_Z_OUT_DOWN)))
                return true;
        }
        return false;
    }

    ///Called by hover_check() when the hoverboard is on a valid turf.
    // tg: code/datums/components/riding/riding_vehicle.dm:317
    public virtual void on_hover_enabled()
    {
        override_allow_spacemove = TRUE;
    }

    ///Called by hover_check() when the hoverboard is on space or open space turf without a support underneath it.
    // tg: code/datums/components/riding/riding_vehicle.dm:321
    public virtual async DmTask on_hover_fail(turf_open our_turf = null, turf turf_below = null, float? is_moving = null)
    {
        override_allow_spacemove = FALSE;
        if (turf_below != null)
            await our_turf.zFall(parent as atom_movable, falling_from_move: is_moving);
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:326
public partial class datum_component_riding_vehicle_scooter_skateboard_hover_holy : datum_component_riding_vehicle_scooter_skateboard_hover
{
    // tg: code/datums/components/riding/riding_vehicle.dm:329
    public override void on_hover_enabled()
    {
        if (!Dm.truthy(is_slown_down))
            return;
        is_slown_down = FALSE;
        vehicle_move_delay -= 1;
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:335
    public override async DmTask on_hover_fail(turf_open our_turf = null, turf turf_below = null, float? is_moving = null)
    {
        if (Dm.truthy(is_slown_down))
            return;
        is_slown_down = TRUE;
        vehicle_move_delay += 1;
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:348
public partial class datum_component_riding_vehicle_scooter_skateboard_wheelys_skishoes : datum_component_riding_vehicle_scooter_skateboard_wheelys
{
    // tg: code/datums/components/riding/riding_vehicle.dm:351
    [DmParams("riding_mob", "force", "ride_check_flags", "potion_boost")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        allowed_turf_typecache = typecacheof(Dm.list(typeof(turf_open_misc_asteroid_snow), typeof(turf_open_misc_snow), typeof(turf_open_floor_holofloor_snow), typeof(turf_open_misc_ice), typeof(turf_open_floor_fake_snow))) as DmList;
        return dot;
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:355  (gaps SE1)
public partial class datum_component_riding_vehicle_secway : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:360
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 4f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 4f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:368
    [SignalHandler]
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        var the_secway = parent as obj_vehicle_ridden_secway;

        if (Dm.truthy(keycheck(user)) && the_secway.eddie_murphy != null)
        {
            if (message_cooldown <= world.time) // COOLDOWN_FINISHED(src, message_cooldown)
            {
                the_secway.visible_message(span_warning(I18n.T("[] sputters and refuses to move!", the_secway)));
                playsound(get_turf(the_secway), Dm.resource("sound/effects/stall.ogg"), 70);
                message_cooldown = world.time + 0.75f * SECONDS; // COOLDOWN_START(src, message_cooldown, 0.75 SECONDS)
            }
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }
        return base.driver_move(movable_parent, user, direction);
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:110
public partial class datum_component_riding_vehicle_atv : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:115
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 4f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 4f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:123
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, OBJ_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, OBJ_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, OBJ_LAYER)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:443
public partial class datum_component_riding_vehicle_wheelchair : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:447
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 2f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 2f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 2f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 2f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:455
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:463
public partial class datum_component_riding_vehicle_wheelchair_hand : datum_component_riding_vehicle_wheelchair
{
    // tg: code/datums/components/riding/riding_vehicle.dm:467
    [SignalHandler]
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        // CONFIG_GET(number/movedelay/run_delay): the hands push the wheels, one hand at half the speed of two
        vehicle_move_delay = Dm.round(Dm.num(config.Get(typeof(datum_config_entry_number_movedelay_run_delay))) * delay_multiplier) / Dm.clamp(Dm.num(user.usable_hands), 1, 2);
        return base.driver_move(movable_parent, user, direction);
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:471
public partial class datum_component_riding_vehicle_wheelchair_motorized : datum_component_riding_vehicle_wheelchair
{
    // tg: code/datums/components/riding/riding_vehicle.dm:473
    [SignalHandler]
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        var our_chair = parent as obj_vehicle_ridden_wheelchair_motorized;
        float speed = our_chair.speed;
        float delay_multiplier = our_chair.delay_multiplier;
        vehicle_move_delay = Dm.round(Dm.num(config.Get(typeof(datum_config_entry_number_movedelay_run_delay))) * delay_multiplier) / speed;
        return base.driver_move(movable_parent, user, direction);
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:480
    public override async DmTask<object> handle_ride(mob user = null, object direction = null)
    {
        object dot = await base.handle_ride(user, direction);
        if (parent is obj_vehicle_ridden_wheelchair_motorized our_chair && our_chair.power_cell != null)
            await our_chair.power_cell.use(our_chair.energy_usage / Dm.max(our_chair.power_efficiency, 1) * 0.05f);
        return dot;
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:131
public partial class datum_component_riding_vehicle_bicycle : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:135
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 4f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 4f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:379
public partial class datum_component_riding_vehicle_speedbike : datum_component_riding_vehicle
{
    // tg: code/datums/components/riding/riding_vehicle.dm:384
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, -8f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(-10f, 5f)),
            Dm.kv(TEXT_WEST, Dm.list(10f, 5f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:392
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(-16f, -16f)),
            Dm.kv(TEXT_SOUTH, Dm.list(-16f, -16f)),
            Dm.kv(TEXT_EAST, Dm.list(-18f, 0f)),
            Dm.kv(TEXT_WEST, Dm.list(-18f, 0f)));
    }
}

// tg: code/datums/components/riding/riding_vehicle.dm:486
public partial class datum_component_riding_vehicle_golfcart : datum_component_riding_vehicle
{
    // just don't restore anything.
    // restoring layers fucks stuff to do with the rear part
    // tg: code/datums/components/riding/riding_vehicle.dm:491
    public override void restore_parent_layer_and_offsets()
    {
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:496
    [SignalHandler]
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        if (parent is not obj_vehicle_ridden_golfcart cart)
            return base.driver_move(movable_parent, user, direction);
        if (cart.cell == null && !cart.is_hotrod())
            return COMPONENT_DRIVER_BLOCK_MOVE;
        if (cart.cell != null)
        {
            if (Dm.num(cart.cell.charge) <= 0)
                return COMPONENT_DRIVER_BLOCK_MOVE;
        }
        // backing up into the bed's tile is twice as slow
        if (get_turf(cart.child) == get_step(cart, Dm.num(direction)))
            cart.set_movedelay_effect(2);
        else
            cart.set_movedelay_effect(1);
        vehicle_move_delay = cart.movedelay;
        return base.driver_move(movable_parent, user, direction);
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:512
    public override async DmTask<object> handle_ride(mob user = null, object direction = null)
    {
        if (parent is not obj_vehicle_ridden_golfcart cart)
            return await base.handle_ride(user, direction);
        if (cart.cell != null)
        {
            float charge_to_use = Dm.min(cart.charge_per_move, Dm.num(cart.cell.charge));
            await cart.cell.use(charge_to_use);
        }
        return await base.handle_ride(user, direction);
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:521
    public override void update_parent_layer_and_offsets(object dir = null, object animate = null)
    {
        base.update_parent_layer_and_offsets(dir, animate);
        if (parent is obj objectified)
            objectified.update_appearance(UPDATE_ICON);
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:527
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, -16f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 10f)),
            Dm.kv(TEXT_EAST, Dm.list(-8f, 2f)),
            Dm.kv(TEXT_WEST, Dm.list(8f, 2f)));
    }

    // tg: code/datums/components/riding/riding_vehicle.dm:535
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, ABOVE_MOB_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, VEHICLE_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, VEHICLE_LAYER)));
    }
}
