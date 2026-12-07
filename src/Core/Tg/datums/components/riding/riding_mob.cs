// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/riding/riding_mob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The riding creature base and the animals' variants (gaps package C4), the charger holoparasite's (syndicate X2), the cyborg's (silicons SI2),
// the bots' (the MULE's platform and the ED-209's saddle), the human's (the piggyback and the fireman carry): the jungle leaper's
// variant waits with its host (a row).
// The goliath's, goldgrub's, raptors' and wolf's variants come with the Lavaland and ice moon fauna; the vatbeast's and the
// banana glutton's with cytology.

// For any mob that can be ridden
// tg: code/datums/components/riding/riding_mob.dm:3
public partial class datum_component_riding_creature : datum_component_riding
{
    // tg: code/datums/components/riding/riding_mob.dm:19
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        mob_living riding_mob = Dm.arg(__extra, 0) as mob_living;
        if (!isliving(parent))
            return COMPONENT_INCOMPATIBLE;
        object dot = await base.Initialize(__extra);
        mob_living living_parent = parent as mob_living;
        Waiting.NoSleep(living_parent.stop_pulling()); // was only used on humans previously, may change some other behavior
        log_riding(living_parent, riding_mob);
        riding_mob.set_glide_size(living_parent.glide_size);
        update_parent_layer_and_offsets(living_parent.dir);

        if (Dm.truthy(can_use_abilities))
            setup_abilities(riding_mob);

        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:37
    public override object Destroy(float? force = null)
    {
        unequip_buckle_inhands(parent as atom_movable);
        parent.remove_traits(Dm.list(TRAIT_AI_PAUSED, TRAIT_AI_MOVEMENT_HALTED), REF(this));
        return base.Destroy(force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:45
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_MOB_EMOTE, nameof(check_emote));
        if (Dm.truthy(can_be_driven))
            RegisterSignal(parent, COMSIG_RIDDEN_DRIVER_MOVE, nameof(driver_move)); // this isn't needed on riding humans or cyborgs since the rider can't control them
    }

    // The same table in every animal variant of the file.
    protected static DmList creature_parent_offsets() => Dm.list(
        Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
        Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
        Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
        Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)));

    // tg: code/datums/components/riding/riding_mob.dm:233
    public override void handle_buckle(mob_living rider = null)
    {
        base.handle_buckle(rider);
        mob_living ridden = parent as mob_living;
        if (!Dm.truthy(require_minigame) || Dm.truthy(ridden.has_ally(rider)))
            return;
        ridden.Shake(pixelshiftx: 1, pixelshifty: 0, duration: 1 * SECONDS);
        ridden.spin(spintime: 1 * SECONDS, speed: 1);
        ridden.balloon_alert(rider, "tries to shake you off!");
        Dm.@new<datum_riding_minigame>(ridden, rider);
    }

    /// Creatures need to be logged when being mounted
    // tg: code/datums/components/riding/riding_mob.dm:52
    public virtual void log_riding(mob_living living_parent = null, mob_living rider = null)
    {
        // The game log's two lines: admin tooling (a row).
    }

    // this applies to humans and most creatures, but is replaced again for cyborgs
    // tg: code/datums/components/riding/riding_mob.dm:60
    public override object ride_check(mob_living rider = null, object consequences = null)
    {
        consequences ??= TRUE;
        bool dot = true;
        mob_living living_parent = parent as mob_living;
        if (!Dm.eq(living_parent.body_position, STANDING_UP)) // if we move while on the ground, the rider falls off
            dot = false;
        // for piggybacks and (redundant?) borg riding, check if the rider is stunned/restrained
        else if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_ARMS)) && (HAS_TRAIT(rider, TRAIT_RESTRAINED) || Dm.truthy(INCAPACITATED_IGNORING(rider, Dm.bitor(INCAPABLE_RESTRAINTS, INCAPABLE_GRAB)))))
            dot = false;
        // for fireman carries, check if the ridden is stunned/restrained
        else if (Dm.truthy(Dm.bitand(ride_check_flags, CARRIER_NEEDS_ARM)) && (HAS_TRAIT(living_parent, TRAIT_RESTRAINED) || Dm.truthy(INCAPACITATED_IGNORING(living_parent, Dm.bitor(INCAPABLE_RESTRAINTS, INCAPABLE_GRAB)))))
            dot = false;
        else if (Dm.truthy(Dm.bitand(ride_check_flags, JUST_FRIEND_RIDERS)) && !Dm.truthy(living_parent.has_ally(rider)))
            dot = false;

        if (dot || !Dm.truthy(consequences))
            return dot ? TRUE : FALSE;

        rider.visible_message(span_warning(Dm.text("[] falls off of []!", rider, living_parent)),
                        span_warning(Dm.text("You fall off of []!", living_parent)));
        Waiting.NoSleep(rider.Paralyze(1 * SECONDS));
        Waiting.NoSleep(rider.Knockdown(4 * SECONDS));
        Waiting.NoSleep(living_parent.unbuckle_mob(rider));
        return FALSE;
    }

    // tg: code/datums/components/riding/riding_mob.dm:84
    public override void vehicle_mob_buckle(datum source = null, mob_living rider = null, object force = null)
    {
        mob_living ridden = source as mob_living;
        // Ensure that the /mob/post_buckle_mob(mob/living/M) does not mess us up with layers
        // If we do not do this override we'll be stuck with the above proc (+0.1)-ing our rider's layer incorrectly
        rider.layer = Dm.num(initial(rider, "layer"));
        if (Dm.truthy(can_be_driven))
        {
            //let the rider drive if it's a pet etc.
            if (Dm.truthy(Dm.bitand(ai_behavior_while_ridden, RIDING_PAUSE_AI_PLANNING)))
                ADD_TRAIT(ridden, TRAIT_AI_PAUSED, REF(this));
            if (Dm.truthy(Dm.bitand(ai_behavior_while_ridden, RIDING_PAUSE_AI_MOVEMENT)))
                ADD_TRAIT(ridden, TRAIT_AI_MOVEMENT_HALTED, REF(this));
        }
        base.vehicle_mob_buckle(source, rider, force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:96
    public override void vehicle_mob_unbuckle(datum source = null, mob_living former_rider = null, object force = null)
    {
        mob_living formerly_ridden = source as mob_living;
        remove_abilities(former_rider);
        if (Dm.length(formerly_ridden.buckled_mobs) == 0)
            formerly_ridden.remove_traits(Dm.list(TRAIT_AI_PAUSED, TRAIT_AI_MOVEMENT_HALTED), REF(this));
        // We gotta reset those layers at some point, don't we?
        former_rider.layer = MOB_LAYER;
        formerly_ridden.layer = MOB_LAYER;
        base.vehicle_mob_unbuckle(source, former_rider, force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:108
    public override object Process_Spacemove(object direction = null, object continuous_move = null)
    {
        mob_living living_parent = parent as mob_living;
        return Dm.truthy(override_allow_spacemove) || Dm.truthy(Waiting.NoSleep(living_parent.Process_Spacemove(Dm.num(direction), Dm.num(continuous_move)))) ? TRUE : FALSE;
    }

    // tg: code/datums/components/riding/riding_mob.dm:112
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        if (!(vehicle_move_cooldown <= world.time) || !Dm.truthy(Process_Spacemove(direction)))
            return COMPONENT_DRIVER_BLOCK_MOVE;
        if (!Dm.truthy(keycheck(user)))
        {
            if (ispath(keytype, typeof(obj_item)))
                to_chat(user, span_warning(Dm.text("You need a [] to ride []!", initial(keytype, "name"), movable_parent)));
            return COMPONENT_DRIVER_BLOCK_MOVE;
        }
        mob_living living_parent = parent as mob_living;
        Waiting.Detach(step(living_parent, Dm.num(direction)));
        float modified_move_delay = get_move_delay(living_parent, user, direction);
        // If we're moving diagonally, we need to adjust the move delay
        if (Dm.truthy(NSCOMPONENT(Dm.num(direction))) && Dm.truthy(EWCOMPONENT(Dm.num(direction))))
            modified_move_delay = FLOOR(modified_move_delay * Dm.sqrt(2), world.tick_lag);
        vehicle_move_cooldown = world.time + modified_move_delay;
        return base.driver_move(movable_parent, user, direction);
    }

    /// Yeets the rider off, used for animals and cyborgs, redefined for humans who shove their piggyback rider off
    // tg: code/datums/components/riding/riding_mob.dm:129
    public virtual float get_move_delay(mob_living living_parent = null, mob_living user = null, object direction = null)
    {
        float modified_move_delay = Dm.truthy(uses_native_speed) ? Dm.num(living_parent.cached_multiplicative_slowdown) : vehicle_move_delay;
        if (HAS_TRAIT(user, TRAIT_ROUGHRIDER)) // YEEHAW!
            modified_move_delay *= get_roughrider_mult(user);
        return modified_move_delay;
    }

    /// If we're a cowboy, we can ride faster on a horse
    // tg: code/datums/components/riding/riding_mob.dm:135
    public virtual float get_roughrider_mult(mob_living user = null)
    {
        if (HAS_TRAIT(user, TRAIT_PRIMITIVE))
            return 0.8f;
        switch (user.mob_mood?.sanity_level)
        {
            case SANITY_LEVEL_GREAT:
                return 0.8f;
            case SANITY_LEVEL_NEUTRAL:
                return 0.9f;
            case SANITY_LEVEL_DISTURBED:
                return 1f;
            case SANITY_LEVEL_CRAZY:
                return 1.1f;
            case SANITY_LEVEL_INSANE:
                return 1.2f;
        }
        return 1f;
    }

    /// Yeets the rider off, used for animals and cyborgs, redefined for humans who shove their piggyback rider off
    // tg: code/datums/components/riding/riding_mob.dm:152
    public virtual void force_dismount(mob_living rider = null, object throw_range = null, object throw_speed = null, object gentle = null)
    {
        throw_range ??= 8f;
        throw_speed ??= 3f;
        gentle ??= FALSE;
        atom_movable movable_parent = parent as atom_movable;
        Waiting.NoSleep(movable_parent.unbuckle_mob(rider));
        Waiting.NoSleep(rider.Knockdown(3 * SECONDS));
        if (Dm.num(throw_range) == 0)
            return;
        if (!iscyborg(movable_parent) && !isanimal_or_basicmob(movable_parent))
            return;
        turf target = get_edge_target_turf(movable_parent, movable_parent.dir) as turf;
        rider.visible_message(span_warning(Dm.text("[] is thrown clear of []!", rider, movable_parent)),
        span_warning(Dm.text("You're thrown clear of []!", movable_parent)));
        Waiting.Detach(rider.throw_at(target, Dm.num(throw_range), Dm.num(throw_speed), movable_parent, gentle: Dm.num(gentle)));
    }

    /// If we're a cyborg or animal and we spin, we yeet whoever's on us off us
    // tg: code/datums/components/riding/riding_mob.dm:166
    [SignalHandler]
    public virtual void check_emote(mob_living user = null, datum_emote emote = null)
    {
        if ((!iscyborg(user) && !isanimal_or_basicmob(user)) || emote is not datum_emote_spin)
            return;
        foreach (mob yeet_mob in Dm.each<mob>(user.buckled_mobs))
            force_dismount(yeet_mob as mob_living, gentle: !Dm.truthy(user.combat_mode) ? TRUE : FALSE); // gentle on help, byeeee if not
    }

    /// If the ridden creature has abilities, and some var yet to be made is set to TRUE, the rider will be able to control those abilities
    // tg: code/datums/components/riding/riding_mob.dm:176
    public virtual void setup_abilities(mob_living rider = null)
    {
        if (!isliving(parent))
            return;
        mob_living ridden_creature = parent as mob_living;
        foreach (datum_action action in Dm.each_cast<datum_action>(ridden_creature.actions))
        {
            if (Dm.truthy(is_type_in_list(action, blacklist_abilities)))
                continue;
            if (!Dm.truthy(action.can_be_shared) && !Dm.truthy(is_type_in_list(action, override_unsharable_abilities)))
                continue;
            Waiting.NoSleep(action.GiveAction(rider));
        }
    }

    /// Takes away the riding parent's abilities from the rider
    // tg: code/datums/components/riding/riding_mob.dm:190
    public virtual void remove_abilities(mob_living rider = null)
    {
        if (!isliving(parent))
            return;
        mob_living ridden_creature = parent as mob_living;
        foreach (datum_action action in Dm.each_cast<datum_action>(ridden_creature.actions))
        {
            if (action is datum_action_cooldown cooldown_action && rider.click_intercept == action)
                Waiting.NoSleep(cooldown_action.unset_click_ability(rider, refund_cooldown: TRUE));
            action.HideFrom(rider);
        }
    }

    // tg: code/datums/components/riding/riding_mob.dm:202
    public override object riding_can_z_move(atom_movable movable_parent = null, object direction = null, turf start = null, turf destination = null, object z_move_flags = null, mob_living rider = null)
    {
        if (!Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_CAN_FLY_CHECKS)))
            return COMPONENT_RIDDEN_ALLOW_Z_MOVE;
        if (!Dm.truthy(can_be_driven))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(Dm.text("[] cannot be driven around. Unbuckle from [] first.", movable_parent, movable_parent.p_them())));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }
        if (!Dm.truthy(ride_check(rider, FALSE)))
        {
            if (Dm.truthy(Dm.bitand(z_move_flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(Dm.text("You're unable to ride [] right now!", movable_parent)));
            return COMPONENT_RIDDEN_STOP_Z_MOVE;
        }
        return COMPONENT_RIDDEN_ALLOW_Z_MOVE;
    }
}

// The human's riding: the piggyback (the rider holds on with both arms) and the fireman carry (the carrier holds the
// rider lying across his shoulders with one arm).
// tg: code/datums/components/riding/riding_mob.dm:217
public partial class datum_component_riding_creature_human : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:220
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        mob_living riding_mob = Dm.arg(__extra, 0) as mob_living;
        object dot = await base.Initialize(__extra);
        mob_living_carbon_human human_parent = parent as mob_living_carbon_human;
        await human_parent.add_movespeed_modifier(typeof(datum_movespeed_modifier_human_carry));

        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_ARMS))) // piggyback
        {
            human_parent.buckle_lying = 0;
            // the riding mob is made nondense so they don't bump into any dense atoms the carrier is pulling,
            // since pulled movables are moved before buckled movables
            ADD_TRAIT(riding_mob, TRAIT_UNDENSE, VEHICLE_TRAIT);
        }
        else if (Dm.truthy(Dm.bitand(ride_check_flags, CARRIER_NEEDS_ARM))) // fireman
            human_parent.buckle_lying = 90;
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:243
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_LIVING_UNARMED_ATTACK, nameof(on_host_unarmed_melee));
        RegisterSignal(parent, COMSIG_LIVING_SET_BODY_POSITION, nameof(check_carrier_fall_over));
    }

    // tg: code/datums/components/riding/riding_mob.dm:248
    public override void log_riding(mob_living living_parent = null, mob_living rider = null)
    {
        if (living_parent is null || rider is null)
            return;

        if (Dm.truthy(Dm.bitand(ride_check_flags, RIDER_NEEDS_ARMS))) // piggyback
        {
            living_parent.log_message(Dm.text("started giving [] a piggyback ride.", rider), LOG_GAME, color: "pink");
            rider.log_message(Dm.text("started piggyback riding [].", living_parent), LOG_GAME, color: "pink");
        }
        else if (Dm.truthy(Dm.bitand(ride_check_flags, CARRIER_NEEDS_ARM))) // fireman
        {
            living_parent.log_message(Dm.text("started fireman carrying [].", rider), LOG_GAME, color: "pink");
            rider.log_message(Dm.text("was fireman carried by [].", living_parent), LOG_GAME, color: "pink");
        }
    }

    // tg: code/datums/components/riding/riding_mob.dm:259
    public override void vehicle_mob_unbuckle(datum source = null, mob_living former_rider = null, object force = null)
    {
        unequip_buckle_inhands(parent as atom_movable);
        mob_living_carbon_human H = parent as mob_living_carbon_human;
        H.remove_movespeed_modifier(typeof(datum_movespeed_modifier_human_carry));
        REMOVE_TRAIT(former_rider, TRAIT_UNDENSE, VEHICLE_TRAIT);
        base.vehicle_mob_unbuckle(source, former_rider, force);
    }

    /// If the carrier shoves the person they're carrying, force the carried mob off
    // tg: code/datums/components/riding/riding_mob.dm:267
    [SignalHandler]
    public virtual object on_host_unarmed_melee(mob_living source = null, atom target = null, object proximity = null, object modifiers = null)
    {
        if (Dm.truthy(LAZYACCESS(modifiers as DmList, RIGHT_CLICK)) && Dm.@in(target, source.buckled_mobs))
        {
            force_dismount(target as mob_living);
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }
        return NONE;
    }

    /// If the carrier gets knocked over, force the rider(s) off and see if someone got hurt
    // tg: code/datums/components/riding/riding_mob.dm:276
    [SignalHandler]
    public virtual void check_carrier_fall_over(mob_living_carbon_human human_parent = null, params object[] __extra)
    {
        foreach (mob_living rider in Dm.each<mob_living>(human_parent.buckled_mobs))
        {
            Waiting.NoSleep(human_parent.unbuckle_mob(rider));
            Waiting.NoSleep(rider.Paralyze(1 * SECONDS));
            Waiting.NoSleep(rider.Knockdown(4 * SECONDS));
            human_parent.visible_message(
                span_danger(I18n.T("[] topples off of [] as they both fall to the ground!", rider, human_parent)),
                span_warning(I18n.T("You fall to the ground, bringing [] with you!", rider)),
                span_hear("You hear two consecutive thuds."),
                COMBAT_MESSAGE_RANGE,
                ignored_mobs: rider,
                visible_message_flags: ALWAYS_SHOW_SELF_MESSAGE);
            to_chat(rider, span_danger(I18n.T("[] falls to the ground, bringing you with []!", human_parent, human_parent.p_them())));
        }
    }

    // tg: code/datums/components/riding/riding_mob.dm:293
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        mob_living_carbon_human seat = parent as mob_living_carbon_human;
        // fireman carry
        if (Dm.truthy(seat.buckle_lying))
            return Dm.list(
                Dm.kv(TEXT_NORTH, Dm.list(0f, 6f, MOB_ABOVE_PIGGYBACK_LAYER)),
                Dm.kv(TEXT_SOUTH, Dm.list(0f, 6f, MOB_BELOW_PIGGYBACK_LAYER)),
                Dm.kv(TEXT_EAST, Dm.list(0f, 6f, MOB_BELOW_PIGGYBACK_LAYER)),
                Dm.kv(TEXT_WEST, Dm.list(0f, 6f, MOB_BELOW_PIGGYBACK_LAYER)));
        // piggyback
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 8f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 8f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(-6f, 8f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(6f, 8f, MOB_BELOW_PIGGYBACK_LAYER)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:311
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:319
    public override void force_dismount(mob_living rider = null, object throw_range = null, object throw_speed = null, object gentle = null)
    {
        atom_movable seat = parent as atom_movable;
        Waiting.NoSleep(seat.unbuckle_mob(rider));
        Waiting.NoSleep(rider.Paralyze(1 * SECONDS));
        Waiting.NoSleep(rider.Knockdown(4 * SECONDS));
        rider.visible_message(
            span_warning(I18n.T("[] pushes [] off of []!", seat, rider, seat.p_them())),
            span_warning(I18n.T("[] pushes you off of []!", seat, seat.p_them())));
    }
}

//Now onto cyborg riding//
// tg: code/datums/components/riding/riding_mob.dm:332
public partial class datum_component_riding_creature_cyborg : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:335
    public override object ride_check(mob_living rider = null, object consequences = null)
    {
        consequences ??= TRUE;
        mob_living_silicon_robot robot_parent = (mob_living_silicon_robot)parent;
        if (!iscarbon(rider))
            return TRUE;
        object dot = rider.usable_hands;
        if (!Dm.truthy(dot) && Dm.truthy(consequences))
        {
            Unbuckle(rider);
            to_chat(rider, span_warning(I18n.T("You can't grab onto [] with no hands!", robot_parent)));
        }
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:345
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        mob_living_silicon_robot robot_parent = (mob_living_silicon_robot)parent;
        return robot_parent.model?.ride_offsets ?? Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(-6f, 3f)),
            Dm.kv(TEXT_WEST, Dm.list(6f, 3f))); // DEFAULT_ROBOT_RIDING_OFFSETS
    }

    // tg: code/datums/components/riding/riding_mob.dm:349
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)));
    }
}

// tg: code/datums/components/riding/riding_mob.dm:356
public partial class datum_component_riding_creature_mulebot : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:358
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 12f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 12f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 12f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 12f, MOB_BELOW_PIGGYBACK_LAYER)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:366
    public override DmList get_parent_offsets_and_layers()
    {
        return null;
    }
}

// tg: code/datums/components/riding/riding_mob.dm:369
public partial class datum_component_riding_creature_cow : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:371
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 8f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(-2f, 8f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 8f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:379
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:387
public partial class datum_component_riding_creature_pig : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:389
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 8f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(-2f, 8f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 8f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:397
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:405
public partial class datum_component_riding_creature_pony : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:410
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 9f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 9f)),
            Dm.kv(TEXT_EAST, Dm.list(-2f, 9f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 9f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:418
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }

    // tg: code/datums/components/riding/riding_mob.dm:426
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        object dot = base.driver_move(movable_parent, user, direction);

        if (Dm.eq(dot, COMPONENT_DRIVER_BLOCK_MOVE) || !(pony_trot_cooldown <= world.time))
            return dot;

        mob_living_carbon_human human_user = user as mob_living_carbon_human;

        if (human_user != null && Dm.truthy(is_clown_job(human_user.mind?.assigned_role)))
        {
            // there's a new sheriff in town
            playsound(movable_parent, Dm.resource("sound/mobs/non-humanoids/pony/clown_gallup.ogg"), 50);
            pony_trot_cooldown = world.time + 500 * MILLISECONDS;
        }
        return dot;
    }
}

// tg: code/datums/components/riding/riding_mob.dm:439
public partial class datum_component_riding_creature_bear : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:442
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(1f, 8f)),
            Dm.kv(TEXT_SOUTH, Dm.list(1f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(-3f, 6f)),
            Dm.kv(TEXT_WEST, Dm.list(3f, 6f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:450
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:458
public partial class datum_component_riding_creature_carp : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:461
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 13f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 15f)),
            Dm.kv(TEXT_EAST, Dm.list(-2f, 12f)),
            Dm.kv(TEXT_WEST, Dm.list(2f, 12f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:469
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:477
public partial class datum_component_riding_creature_megacarp : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:480
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(1f, 8f)),
            Dm.kv(TEXT_SOUTH, Dm.list(1f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(-3f, 6f)),
            Dm.kv(TEXT_WEST, Dm.list(3f, 6f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:488
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:789
public partial class datum_component_riding_creature_spider : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:793
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 10f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 10f)),
            Dm.kv(TEXT_EAST, Dm.list(-5f, 10f)),
            Dm.kv(TEXT_WEST, Dm.list(5f, 10f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:801
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:602  (syndicate X2: the charger holoparasite carries its summoner)
public partial class datum_component_riding_creature_guardian : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:605
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(-6f, 3f)),
            Dm.kv(TEXT_WEST, Dm.list(6f, 3f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:613
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:621
    public override object ride_check(mob_living rider = null, object consequences = null)
    {
        consequences ??= TRUE;
        mob_living_basic_guardian charger = parent as mob_living_basic_guardian;
        if (charger == null)
            return base.ride_check(rider, consequences);
        return Dm.num(charger.summoner == rider);
    }
}

// tg: code/datums/components/riding/riding_mob.dm:496
public partial class datum_component_riding_creature_vatbeast : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:500
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 15f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 15f)),
            Dm.kv(TEXT_EAST, Dm.list(-10f, 15f)),
            Dm.kv(TEXT_WEST, Dm.list(10f, 15f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:508
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:584
public partial class datum_component_riding_creature_glutton : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:586
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 24f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 24f)),
            Dm.kv(TEXT_EAST, Dm.list(-16f, 24f)),
            Dm.kv(TEXT_WEST, Dm.list(16f, 24f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:594
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)));
    }
}

// tg: code/datums/components/riding/riding_mob.dm:517
public partial class datum_component_riding_creature_goliath : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:536
    public override object driver_move(atom_movable movable_parent = null, mob_living user = null, object direction = null)
    {
        if (speed_boost != maximum_boost)
            return base.driver_move(movable_parent, user, direction);
        // At maximum acceleration, start spawning afterimages
        turf old_loc = movable_parent.loc as turf;
        object dot = base.driver_move(movable_parent, user, direction);
        if (Dm.truthy(Dm.bitand(dot, COMPONENT_DRIVER_BLOCK_MOVE)))
            return dot;
        if (!Dm.truthy(spawned_last_move) && old_loc != null)
            Dm.@new<obj_effect_temp_visual_decoy_fading>(old_loc, movable_parent, 150);
        spawned_last_move = Dm.not(spawned_last_move);
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:548
    public override float get_move_delay(mob_living living_parent = null, mob_living user = null, object direction = null)
    {
        float move_delay = Dm.num(living_parent.cached_multiplicative_slowdown) + flat_speed_mod;
        // We give grace of 2 ticks of stopped movement, or 0.1 seconds, in case of SSinput not being able to process all inputs in a single tick
        if (!Dm.eq(last_move_dir, direction) || vehicle_move_cooldown + 0.1f * SECONDS < world.time)
        {
            last_move_dir = direction;
            // If we're "drifting" only halve our speed instead
            if (Dm.truthy(Dm.bitand(last_move_dir, direction)))
                speed_boost /= 2;
            else
                speed_boost = 0;
        }

        float modified_move_delay = move_delay + Dm.max(maximum_boost, speed_boost);
        speed_boost += rush_speed_boost * (modified_move_delay / move_delay);

        // Apply roughrider boost last
        if (HAS_TRAIT(user, TRAIT_ROUGHRIDER))
            modified_move_delay *= get_roughrider_mult(user);
        return modified_move_delay;
    }

    // tg: code/datums/components/riding/riding_mob.dm:568
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 12f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 12f)),
            Dm.kv(TEXT_EAST, Dm.list(-4f, 12f)),
            Dm.kv(TEXT_WEST, Dm.list(3f, 12f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:576
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)));
    }
}

// tg: code/datums/components/riding/riding_mob.dm:628
public partial class datum_component_riding_creature_goldgrub : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:630
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        mob_living_basic_mining_goldgrub goldgrub = parent as mob_living_basic_mining_goldgrub;
        await goldgrub.add_movespeed_modifier(typeof(datum_movespeed_modifier_goldgrub_mount));
        RegisterSignal(goldgrub, COMSIG_PROFICIENT_MINER_MINED, nameof(on_mined));
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:636
    public override object Destroy(float? force = null)
    {
        mob_living_basic_mining_goldgrub goldgrub = parent as mob_living_basic_mining_goldgrub;
        goldgrub?.remove_movespeed_modifier(typeof(datum_movespeed_modifier_goldgrub_mount));
        return base.Destroy(force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:641
    [SignalHandler]
    public virtual void on_mined(datum source = null, turf rock = null, mob_living user = null)
    {
        // Reset movement cooldown once you've dug a tile
        vehicle_move_cooldown = 0; // COOLDOWN_RESET(src, vehicle_move_cooldown)
    }

    // tg: code/datums/components/riding/riding_mob.dm:646
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 3f)),
            Dm.kv(TEXT_SOUTH, Dm.list(1f, 7f)),
            Dm.kv(TEXT_EAST, Dm.list(-3f, 3f)),
            Dm.kv(TEXT_WEST, Dm.list(3f, 3f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:654
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:663
public partial class datum_component_riding_creature_leaper : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:667
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 46f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 51f)),
            Dm.kv(TEXT_EAST, Dm.list(-6f, 46f)),
            Dm.kv(TEXT_WEST, Dm.list(6f, 46f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:675
    public override DmList get_parent_offsets_and_layers()
    {
        // Unlike creature_parent_offsets(), the leaper stays above its rider when facing east or west.
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:682
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        RegisterSignal(Dm.arg(__extra, 0) as mob_living, COMSIG_MOVABLE_POINTED, nameof(attack_pointed));
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:686
    [SignalHandler]
    public virtual void attack_pointed(mob_living rider = null, atom pointed = null, obj_effect_temp_visual_point point = null)
    {
        if (!isclosedturf(pointed))
            return;
        var basic_parent = (mob_living_basic)parent;
        if (!Dm.truthy(Waiting.NoSleep(pointed.IsReachableBy(basic_parent))))
            return;
        Waiting.NoSleep(basic_parent.melee_attack(pointed));
    }
}

// tg's unbuckle cleanup sits on /datum/component/riding/leaper, a sibling of the creature component the leaper uses.
// tg: code/datums/components/riding/riding_mob.dm:695
public partial class datum_component_riding_leaper : datum_component_riding
{
    // tg: code/datums/components/riding/riding_mob.dm:695
    public override void handle_unbuckle(mob_living rider = null)
    {
        base.handle_unbuckle(rider);
        UnregisterSignal(rider, COMSIG_MOVABLE_POINTED);
    }
}

// tg: code/datums/components/riding/riding_mob.dm:700
public partial class datum_component_riding_creature_raptor : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:704
    [DmParams("riding_mob", "force", "ride_check_flags")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object dot = await base.Initialize(__extra);
        RegisterSignal(parent, COMSIG_PROJECTILE_PREHIT, nameof(on_bullet_hit));
        RegisterSignal(parent, COMSIG_MOB_AFTER_APPLY_DAMAGE, nameof(on_attacked));
        return dot;
    }

    // tg: code/datums/components/riding/riding_mob.dm:709
    [SignalHandler]
    public virtual void on_bullet_hit(atom target = null, obj_projectile hit_projectile = null)
    {
        if (Dm.eq(hit_projectile.armor_flag, ENERGY))
            freak_out();
    }

    // tg: code/datums/components/riding/riding_mob.dm:715
    [SignalHandler]
    public virtual void on_attacked(mob_living source = null, object damage_dealt = null, object damagetype = null, object def_zone = null, object blocked = null, object wound_bonus = null, object exposed_wound_bonus = null, object sharpness = null, object attack_direction = null, obj_item attacking_item = null)
    {
        if (Dm.eq(damagetype, STAMINA))
            freak_out();
    }

    // tg: code/datums/components/riding/riding_mob.dm:721
    public virtual void freak_out()
    {
        mob_living living_parent = parent as mob_living;
        if (Dm.truthy(lavaland_equipment_pressure_check(get_turf(living_parent))) || Dm.length(living_parent.buckled_mobs) == 0)
            return;
        living_parent.balloon_alert_to_viewers("freaks out!");
        living_parent.spin(spintime: 2 * SECONDS, speed: 1);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(living_parent.buckled_mobs))
            force_dismount(buckled_mob, throw_range: 2, gentle: TRUE);
    }

    // tg: code/datums/components/riding/riding_mob.dm:730
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(-1f, 7f)),
            Dm.kv(TEXT_SOUTH, Dm.list(2f, 10f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 7f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 7f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:738
    public override DmList get_parent_offsets_and_layers()
    {
        return creature_parent_offsets();
    }
}

// tg: code/datums/components/riding/riding_mob.dm:747 (combat: ai_behavior_while_ridden only, a var)

// tg: code/datums/components/riding/riding_mob.dm:750
public partial class datum_component_riding_creature_raptor_healer : datum_component_riding_creature_raptor
{
    // tg: code/datums/components/riding/riding_mob.dm:749
    public override void vehicle_mob_buckle(datum source = null, mob_living rider = null, object force = null)
    {
        RegisterSignal(rider, COMSIG_MOB_STATCHANGE, nameof(on_buckled_stat_change));
        base.vehicle_mob_buckle(source, rider, force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:753
    public override void vehicle_mob_unbuckle(datum source = null, mob_living former_rider = null, object force = null)
    {
        UnregisterSignal(former_rider, COMSIG_MOB_STATCHANGE);
        base.vehicle_mob_unbuckle(source, former_rider, force);
    }

    // tg: code/datums/components/riding/riding_mob.dm:757
    [SignalHandler]
    public virtual void on_buckled_stat_change(mob_living source = null, object new_stat = null, object old_stat = null)
    {
        mob_living_basic_raptor raptor = source.buckled as mob_living_basic_raptor;
        if (raptor == null) // what
        {
            UnregisterSignal(source, COMSIG_MOB_STATCHANGE);
            return;
        }

        datum_ai_controller controller = raptor.ai_controller as datum_ai_controller;
        // Heal the owner and flee whatever might've attacked them
        if (Dm.eq(new_stat, STABLE) || Dm.eq(new_stat, DEAD) || !Dm.eq(old_stat, STABLE) || controller == null)
        {
            ADD_TRAIT(raptor, TRAIT_AI_PAUSED, REF(this));
            return;
        }

        REMOVE_TRAIT(raptor, TRAIT_AI_PAUSED, REF(this));
        // Rip bozo, but you're not our friend
        if (Dm.@in(source, controller.blackboard[BB_FRIENDS_LIST]))
            controller.set_blackboard_key(BB_INJURED_RAPTOR, source);

        foreach (mob_living possible_hostile in Dm.each<mob_living>(view(5, raptor)))
        {
            if (IS_UNCONSCIOUS_OR_CRIT(possible_hostile) || possible_hostile.invisibility > raptor.see_invisible || Dm.truthy(source.faction_check_atom(possible_hostile)))
                continue;
            controller.set_blackboard_key(BB_BASIC_MOB_FLEE_TARGET, possible_hostile);
            break;
        }
    }
}

// tg: code/datums/components/riding/riding_mob.dm:781
public partial class datum_component_riding_creature_raptor_small : datum_component_riding_creature_raptor
{
    // tg: code/datums/components/riding/riding_mob.dm:781
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(-1f, 5f)),
            Dm.kv(TEXT_SOUTH, Dm.list(2f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 5f)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 5f)));
    }
}

// tg: code/datums/components/riding/riding_mob.dm:810
public partial class datum_component_riding_creature_ed_bot : datum_component_riding_creature
{
    // tg: code/datums/components/riding/riding_mob.dm:815
    public override DmList get_rider_offsets_and_layers(object pass_index = null, mob offsetter = null)
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 7f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 7f)),
            Dm.kv(TEXT_EAST, Dm.list(-10f, 7f)),
            Dm.kv(TEXT_WEST, Dm.list(10f, 7f)));
    }

    // tg: code/datums/components/riding/riding_mob.dm:823
    public override DmList get_parent_offsets_and_layers()
    {
        return Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, MOB_ABOVE_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_EAST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)),
            Dm.kv(TEXT_WEST, Dm.list(0f, 0f, MOB_BELOW_PIGGYBACK_LAYER)));
    }

    // Only a switched-on, emagged ED-209 lets anyone climb on.
    // tg: code/datums/components/riding/riding_mob.dm:831
    public override object ride_check(mob_living rider = null, object consequences = null)
    {
        consequences ??= TRUE;
        object dot = base.ride_check(rider, consequences);
        if (!Dm.truthy(dot))
            return dot;
        mob_living_basic_bot_secbot my_bot = (mob_living_basic_bot_secbot)parent;
        if (!Dm.truthy(Dm.bitand(my_bot.bot_mode_flags, BOT_MODE_ON)))
            return FALSE;
        return Dm.bitand(my_bot.bot_access_flags, BOT_COVER_EMAGGED);
    }
}

// tg: code/datums/components/riding/riding_mob.dm:840
public partial class datum_component_riding_creature_ed_bot_nukie : datum_component_riding_creature_ed_bot
{
    // The nuclear operatives' ED-209 carries its own faction, whatever its cover.
    // tg: code/datums/components/riding/riding_mob.dm:842
    public override object ride_check(mob_living rider = null, object consequences = null)
    {
        mob_living_basic_bot_secbot my_bot = (mob_living_basic_bot_secbot)parent;
        return my_bot.faction_check_atom(rider);
    }
}
