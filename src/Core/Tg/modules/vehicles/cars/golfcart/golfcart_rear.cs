// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/cars/golfcart/golfcart_rear.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the golf cart's bed, an invisible dense hitbox on the tile behind the cart (golfcart.cs) that follows it, carries
// one crate, dispenser, flatpack cart, machine or potted plant as cargo, or two standing passengers (one lying down), and drops its
// cargo when someone kicks out of a crate on it. The var block is generated (D111); tg's vector() offsets are (x, y, z) lists here.

public sealed partial class TgState
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:23 (var/static/list/list/vector/passenger_offsets)
    internal DmList obj_golfcart_rear__passenger_offsets;
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:36 (var/static/list/list/vector/lying_down_passenger_offsets)
    internal DmList obj_golfcart_rear__lying_down_passenger_offsets;
}

// tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:7
public partial class obj_golfcart_rear : obj
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:1-5  (file-local, #undef at :409-413)
    private const string GOLFCART_RIDING_SOURCE = "riding_golfcart";
    private const float CARGO_HITBOX_LAYER = ABOVE_ALL_MOB_LAYER;
    private const float BELOW_HUMAN_HITBOX_LAYER = ABOVE_MOB_LAYER + 0.01f;
    private const float HUMAN_RIDING_LAYER = BELOW_HUMAN_HITBOX_LAYER + 0.02f;

    ///List of offsets for buckled passengers. Indexed by passenger index, then by direction string.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:23
    public static DmList passenger_offsets => TgState.Current.obj_golfcart_rear__passenger_offsets ??= Dm.list(
        Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(-4f, 0f, 24f)),
            Dm.kv(TEXT_SOUTH, Dm.list(4f, 0f, 4f)),
            Dm.kv(TEXT_EAST, Dm.list(4f, 0f, 13f)),
            Dm.kv(TEXT_WEST, Dm.list(-4f, 0f, 13f))),
        Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(4f, 0f, 20f)),
            Dm.kv(TEXT_SOUTH, Dm.list(-4f, 8f, 0f)),
            Dm.kv(TEXT_EAST, Dm.list(-8f, 0f, 13f)),
            Dm.kv(TEXT_WEST, Dm.list(8f, 0f, 13f))));
    ///Same as [/obj/golfcart_rear/passenger_offsets], except for when the passenger is lying down.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:36
    public static DmList lying_down_passenger_offsets => TgState.Current.obj_golfcart_rear__lying_down_passenger_offsets ??= Dm.list(
        Dm.list(
            Dm.kv(TEXT_NORTH, Dm.list(0f, 0f, 16f)),
            Dm.kv(TEXT_SOUTH, Dm.list(0f, 0f, 8f)),
            Dm.kv(TEXT_EAST, Dm.list(2f, 0f, 8f)),
            Dm.kv(TEXT_WEST, Dm.list(-2f, 0f, 8f))));

    ///Try to load something onto the cart. This proc may fail if the obj is not in allowed_cargo or is in banned_cargo.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:46
    public virtual async DmTask<object> load(obj to_load = null)
    {
        if (to_load == null)
            return null;
        if (cargo != null)
            return null;
        if (Dm.truthy(to_load.anchored))
            return null;
        if (Dm.truthy(to_load.has_buckled_mobs()))
            // can't stack buckles and whatever
            return null;
        if (to_load is obj_structure_closet crate)
            await crate.close();
        await to_load.forceMove(this);
        cargo = to_load;
        layer = CARGO_HITBOX_LAYER;
        parent.update_appearance(UPDATE_ICON);
        return null;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:64
    public virtual async DmTask unload()
    {
        if (cargo == null)
            return;
        DmList candidates = Dm.list(
            get_step(this, Dm.turn(dir, 180)),
            get_step(this, Dm.turn(dir, 90)),
            get_step(this, Dm.turn(dir, 270)));
        atom dropoff = get_turf(this);
        foreach (atom turf in Dm.each<atom>(candidates))
        {
            if (Dm.truthy(await turf.Enter(cargo, this)))
            {
                dropoff = turf;
                break;
            }
        }
        await cargo.forceMove(dropoff);
        cargo = null;
        layer = BELOW_HUMAN_HITBOX_LAYER;
        parent.update_appearance(UPDATE_ICON);
    }

    ///Jiggles the cargo_image as long as someone is trying to jiggle it.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:82
    public virtual object check_if_shake()
    {
        if (cargo == null)
            return FALSE;

        // Assuming we decide to shake again, how long until we check to shake again
        float next_check_time = 0.75f * SECONDS;

        // How long we shake between different calls of Shake(), so that it starts shaking and stops, instead of a steady shake
        float shake_duration = 0.125f * SECONDS;

        foreach (mob_living mob in Dm.each<mob_living>(cargo.contents))
        {
            if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(mob, this)))
            {
                // Shake and queue another check_if_shake
                parent.shake_cargo(1, 6, shake_duration);
                _addtimer(Dm.@new<datum_callback>(this, nameof(check_if_shake)), next_check_time, file: "code/modules/vehicles/cars/golfcart/golfcart_rear.dm", line: 98);
                return TRUE;
            }
        }

        // If we reach here, nobody is resisting, so don't shake
        return FALSE;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:104
    public virtual async DmTask after_escape(obj container = null, mob_living user = null)
    {
        user?.visible_message(
            span_danger(I18n.T("The [] falls off of the []!", container, this)),
            span_userdanger(I18n.T("You knock the crate off the []!", this)));
        container.SpinAnimation(5, 1);
        if (user != null && container is obj_structure_closet closet)
        {
            if (Dm.truthy(closet.can_open(user)))
                await closet.open();
        }
    }

    ///Unload the container from the golfcart if it is cargo
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:116
    public virtual async DmTask easy_escape(mob_living user = null, obj container = null)
    {
        if (cargo == null || cargo != container)
            return;
        await unload();
        await after_escape(container, user);
    }

    ///Unload the container from the golfcart if it is cargo and after a little jiggling and a some time
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:123
    public virtual async DmTask hard_escape(mob_living user = null, obj container = null)
    {
        _addtimer(Dm.@new<datum_callback>(this, nameof(check_if_shake)), 0, file: "code/modules/vehicles/cars/golfcart/golfcart_rear.dm", line: 124);
        if (Dm.truthy(await do_after(user, 5 * SECONDS, target: this, timed_action_flags: IGNORE_USER_LOC_CHANGE)))
        {
            if (cargo == null || cargo != container || !Dm.@in(user, cargo))
                return;
            await unload();
            await after_escape(container, user);
        }
    }

    ///Called when someone resists inside of the cargo hitch.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:132
    public override async DmTask<object> relay_container_resist_act(mob_living user = null, obj container = null)
    {
        user.visible_message(
            span_danger(I18n.T("[] tries to escape the []!", user, container)),
            span_userdanger(I18n.T("You try to escape the []!", container)));
        if (Dm.truthy(parent.has_buckled_mobs()))
        {
            foreach (mob driver in Dm.each<mob>(parent.buckled_mobs))
            {
                if (!parent.is_driver(driver))
                    continue;
                driver.show_message(span_userdanger(I18n.T("The [] shakes violently!", container)));
            }
        }
        if (container is obj_structure_closet closet)
        {
            if (!Dm.truthy(closet.welded))
            {
                await easy_escape(user, container);
                return null;
            }
            await hard_escape(user, container);
            return null;
        }
        await easy_escape(user, container);
        return null;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:150
    public override async DmTask<object> take_damage(object damage_amount = null, string damage_type = null, object damage_flag = null, float? sound_effect = null, object attack_dir = null, float? armour_penetration = null)
    {
        if (parent == null)
            return null;
        return await parent.take_damage(damage_amount, damage_type, damage_flag, sound_effect, attack_dir, armour_penetration);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:155
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        if (cargo != null)
        {
            await unload();
            return TRUE;
        }
        return await base.attack_hand(user, modifiers, __extra);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:161
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        object dot = await base.crowbar_act(user, tool);
        if (cargo == null)
            return dot;
        tool.play_tool_sound(this, 50);
        await unload();
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:169
    public virtual bool can_load(object thing = null)
    {
        return Dm.truthy(is_type_in_typecache(thing, obj_vehicle_ridden_golfcart.allowed_cargo))
            && !Dm.truthy(is_type_in_typecache(thing, obj_vehicle_ridden_golfcart.banned_cargo))
            && !Dm.truthy(has_buckled_mobs());
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:172
    public override async DmTask<object> mouse_drop_receive(atom dropped = null, mob user = null, object @params = null)
    {
        if (!can_load(dropped))
        {
            if (!isliving(dropped) || (Dm.truthy(has_buckled_mobs()) && Dm.length(buckled_mobs) >= max_buckled_mobs))
            {
                balloon_alert_to_viewers(I18n.T("blocked!"));
                return null;
            }
            //Allow either 2 standing mobs or 1 lying down mob
            //If a mob is already lying down it's obviously blocked.
            if (Dm.truthy(has_buckled_mobs()))
            {
                foreach (mob_living_carbon carbon_sitter in Dm.each<mob_living_carbon>(buckled_mobs))
                {
                    if (Dm.eq(carbon_sitter.body_position, LYING_DOWN))
                    {
                        balloon_alert_to_viewers(I18n.T("blocked!"));
                        return null;
                    }
                }
            }
            mob_living dropped_liver = (mob_living)dropped;
            if (Dm.truthy(dropped_liver.has_buckled_mobs()))
            {
                //This sucks
                balloon_alert_to_viewers(I18n.T("blocked!"));
                return null;
            }
            if (dropped_liver is mob_living_carbon dropped_carbon)
            {
                if (Dm.eq(dropped_carbon.body_position, LYING_DOWN) && Dm.truthy(has_buckled_mobs()))
                {
                    balloon_alert_to_viewers(I18n.T("stand up!"));
                    return null;
                }
            }
            return await base.mouse_drop_receive(dropped, user, @params);
        }
        obj dropped_obj = (obj)dropped;
        return await load(dropped_obj);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:199
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        if (parent == null)
        {
            DmList dot = await base.examine(user, __extra) as DmList;
            Dm.append(ref dot, span_warning(I18n.T("A lone golf cart bed must be a bad omen...")));
            return dot;
        }
        return await parent.examine(user);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:206
    public override async DmTask<object> examine_more(mob user = null)
    {
        if (parent == null)
            return await base.examine_more(user);
        return await parent.examine_more(user);
    }

    ///Called if the rear of the golfcart MUST move to destination and must NOT notify the parent about it.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:212
    public virtual async DmTask<object> move_from_parent(atom destination = null)
    {
        moving_from_parent = TRUE;
        currently_z_moving = !Dm.eq(destination.z, loc?.z) ? TRUE : FALSE;
        object dot = await forceMove(destination);
        moving_from_parent = FALSE;
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:218
    public override async DmTask<object> doMove(atom destination = null)
    {
        object dot = await base.doMove(destination);
        if (!Dm.truthy(moving_from_parent))
            return dot;
        foreach (mob buckled_mob in Dm.each<mob>(buckled_mobs))
        {
            if (Dm.truthy(currently_z_moving))
            {
                buckled_mob.currently_z_moving = currently_z_moving;
                await buckled_mob.forceMove(destination);
            }
            else
            {
                // this is not a good hack - this should never happen
                // but stairs are a particularly problematic area
                if (!Dm.truthy(await buckled_mob.Move(destination, dir, glide_size)))
                {
                    // this is a terrible hack because mob/living forwards forceMove calls to buckled
                    // unless currently_z_moving is non-null
                    buckled_mob.currently_z_moving = CURRENTLY_Z_MOVING_GENERIC;
                    await buckled_mob.forceMove(destination);
                    buckled_mob.currently_z_moving = FALSE;
                }
            }
        }
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:239
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        object dot = await base.CanAllowThrough(mover, border_dir);
        if (parent == null)
            return dot;
        if (mover == parent)
            return TRUE;
        if (Dm.@in(mover, parent.buckled_mobs))
            return TRUE;
        if (parent.allow_crawler_through(mover))
            return TRUE;
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:250
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        glide_size_override ??= 0;
        if (Dm.truthy(moving_from_parent))
            return null;

        // pulled by the bed: the cart follows it, the bed facing the puller
        if (pulledby != null)
        {
            object olddir = dir;
            object newdir;
            if (Dm.truthy(Dm.bitand(direct, Dm.bitor(EAST, WEST))))
                newdir = Dm.truthy(Dm.bitand(direct, EAST)) ? EAST : WEST;
            else if (Dm.truthy(Dm.bitand(direct, Dm.bitor(NORTH, SOUTH))))
                newdir = Dm.truthy(Dm.bitand(direct, NORTH)) ? NORTH : SOUTH;
            else
                newdir = direct;
            set_glide_size(Dm.truthy(glide_size_override) ? glide_size_override : pulledby.glide_size);
            object dot = await base.Move(newloc, direct, glide_size_override, update_dir);
            dir = Dm.num(newdir);
            if (get_step(this, Dm.turn(dir, 180)) != get_turf(pulledby))
                await setDir(Dm.turn(dir, 180));
            atom behind = get_step(this, dir);
            if (!Dm.truthy(await behind.Enter(parent)))
            {
                await setDir(olddir);
                behind = get_step(this, dir);
            }
            parent.set_glide_size(Dm.truthy(glide_size_override) ? glide_size_override : pulledby.glide_size);
            await parent.forceMove(behind);
            await parent.setDir(dir);
            parent.update_appearance(UPDATE_ICON);
            return dot;
        }

        return await parent.Move(get_step(parent, get_dir(loc, newloc)), direct);
    }

    ///Called for COMSIG_ATOM_TRIED_PASS on passengers buckled to the cart. Allows them to not block each other's movement / get blocked by the cart.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:281
    [SignalHandler]
    public virtual object allow_movement_between_bed_passengers(atom source = null, atom mover = null)
    {
        if (mover == parent)
            return COMSIG_COMPONENT_PERMIT_PASSAGE;
        if (parent != null && Dm.@in(mover, parent.buckled_mobs))
            return COMSIG_COMPONENT_PERMIT_PASSAGE;
        if (Dm.@in(source, buckled_mobs) && Dm.@in(mover, buckled_mobs))
            return COMSIG_COMPONENT_PERMIT_PASSAGE;
        return null;
    }

    ///Called when the golfcart rear turns in order to keep the buckled mobs in the right places
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:292
    public virtual void update_passenger_layers(object new_dir = null)
    {
        if (new_dir == null)
            new_dir = dir;
        float layer = HUMAN_RIDING_LAYER;
        float invert_layer = FALSE;
        if (Dm.truthy(Dm.bitand(new_dir, SOUTH)))
            invert_layer = TRUE;
        string dir_key = Dm.text("[]", new_dir);
        for (int i = 1; i <= Dm.length(buckled_mobs); i++)
        {
            mob_living passenger = buckled_mobs[i] as mob_living;
            DmList offset;
            if (Dm.eq(passenger.body_position, LYING_DOWN))
                offset = (lying_down_passenger_offsets[i] as DmList)?[dir_key] as DmList;
            else
                offset = (passenger_offsets[i] as DmList)?[dir_key] as DmList;
            passenger.add_offsets(GOLFCART_RIDING_SOURCE,
                x_add: offset[1],
                y_add: offset[2],
                z_add: offset[3],
                animate: FALSE);
            passenger.layer = layer + ((i * 0.01f) - 0.01f) * (-invert_layer);
        }
    }

    ///Called from COMSIG_ATOM_POST_DIR_CHANGE on the rear of the cart. Only used to change buckled mobs' position / layers.
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:315
    [SignalHandler]
    public virtual void on_dir_changed(datum source = null, object old_dir = null, object new_dir = null)
    {
        if (!Dm.truthy(has_buckled_mobs()))
            return;
        update_passenger_layers(new_dir);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:322
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        parent = Dm.arg(__extra, 0) as obj_vehicle_ridden_golfcart;
        layer = BELOW_HUMAN_HITBOX_LAYER;
        RegisterSignal(parent, COMSIG_ATOM_POST_DIR_CHANGE, nameof(on_dir_changed));
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:328
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (Dm.truthy(Dm.bitand(dir, NORTH)))
        {
            var hitbox_overlay = mutable_appearance(icon, "rear_hitbox_overlay", layer) as mutable_appearance;
            hitbox_overlay.pixel_y += 32;
            Dm.append(ref dot, hitbox_overlay);
        }
        else if (Dm.truthy(Dm.bitand(dir, SOUTH)))
            Dm.append(ref dot, mutable_appearance(icon, "rear_hitbox_lower", OBJ_LAYER + 0.01f));
        if (cargo == null)
            return dot;
        var rear_offsets = parent.get_rear_offset();
        Dm.append(ref dot, await parent.generate_cargo_overlay(-rear_offsets.x, -rear_offsets.y, layer: layer));
        return dot;
    }

    ///Called when a passenger tries lying down/getting up. Automatically drops out people who can't stay on
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:342
    [SignalHandler]
    public virtual void passenger_falling_down(atom source = null, object new_bodypos = null, object old_bodypos = null)
    {
        if (!isliving(source))
            return; // should runtime?
        if (Dm.eq(new_bodypos, STANDING_UP))
        {
            update_passenger_layers();
            return;
        }
        if (Dm.length(buckled_mobs) <= 1)
        {
            update_passenger_layers();
            return; // allow 1 laying down mob
        }
        mob_living passenger = (mob_living)source;
        Waiting.NoSleep(unbuckle_mob(passenger, TRUE));
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:356
    public override async DmTask<object> is_buckle_possible(mob_living target = null, float? force = null, float? check_loc = null)
    {
        // these are to_viewers because you can buckle someone on their behalf
        if (cargo != null)
        {
            balloon_alert_to_viewers(I18n.T("blocked!"));
            return FALSE;
        }
        if (!Dm.eq(target.body_position, STANDING_UP))
        {
            if (Dm.truthy(has_buckled_mobs()))
            {
                balloon_alert_to_viewers(I18n.T("stand up!"));
                return FALSE;
            }
            return await base.is_buckle_possible(target, force, check_loc);
        }
        foreach (mob blocker in Dm.each<mob>(buckled_mobs))
        {
            if (!isliving(blocker))
            {
                balloon_alert_to_viewers(I18n.T("blocked!"));
                return FALSE;
            }
            mob_living living_blocker = (mob_living)blocker;
            if (!Dm.eq(living_blocker.body_position, STANDING_UP))
            {
                balloon_alert_to_viewers(I18n.T("blocked!"));
                return FALSE;
            }
        }
        return await base.is_buckle_possible(target, force, check_loc);
    }

    ///Called on COMSIG_MOVABLE_PREBUCKLE for anything that's buckled to us. Disallows stacking buckles
    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:377
    [SignalHandler]
    public virtual object on_attempted_bucklestack()
    {
        return COMPONENT_BLOCK_BUCKLE;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:382
    public override async DmTask post_buckle_mob(mob_living buckled_mob = null)
    {
        if (buckled_mob.pulledby != null)
            await buckled_mob.pulledby.stop_pulling();
        RegisterSignal(buckled_mob, COMSIG_ATOM_TRIED_PASS, nameof(allow_movement_between_bed_passengers));
        RegisterSignal(buckled_mob, COMSIG_LIVING_SET_BODY_POSITION, nameof(passenger_falling_down));
        RegisterSignal(buckled_mob, COMSIG_MOVABLE_PREBUCKLE, nameof(on_attempted_bucklestack));
        await base.post_buckle_mob(buckled_mob);
        update_passenger_layers();
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:390
    public override async DmTask post_unbuckle_mob(mob_living buckled_mob = null)
    {
        UnregisterSignal(buckled_mob, COMSIG_ATOM_TRIED_PASS);
        UnregisterSignal(buckled_mob, COMSIG_LIVING_SET_BODY_POSITION);
        UnregisterSignal(buckled_mob, COMSIG_MOVABLE_PREBUCKLE);
        buckled_mob.remove_offsets(GOLFCART_RIDING_SOURCE);
        if (Dm.eq(buckled_mob.body_position, LYING_DOWN))
            buckled_mob.layer = LYING_MOB_LAYER;
        else
            buckled_mob.layer = Dm.num(initial(buckled_mob, "layer"));
        await base.post_unbuckle_mob(buckled_mob);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart_rear.dm:401
    public override object Destroy(float? force = null)
    {
        if (parent != null)
            UnregisterSignal(parent, COMSIG_ATOM_POST_DIR_CHANGE);
        if (!QDELETED(parent))
            qdel(parent);
        parent = null;
        if (cargo != null && !QDELETED(cargo))
            Waiting.NoSleep(cargo.forceMove(drop_location() as atom));
        cargo = null;
        return base.Destroy(force);
    }
}
