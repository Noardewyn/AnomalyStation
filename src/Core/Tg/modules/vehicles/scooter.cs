// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/scooter.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the scooter, the skateboards (the plain, pro, improvised and admin boards, the hoverboard and the holy board),
// their crashes and table grinds, the scooter frame they are built from, and the wheels that the wheelys, the roller skates and
// the ski shoes pop out as a vehicle. The riding components are in riding_vehicle.cs, the ollie and the kickflip in
// vehicle_actions.cs. The var blocks are generated (D111), but the wheelys' (it holds its shoes, a var the generator types as a
// path).

// tg: code/modules/vehicles/scooter.dm:1
public partial class obj_vehicle_ridden_scooter : obj_vehicle_ridden
{
    // tg: code/modules/vehicles/scooter.dm:8
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        make_ridable();
        return dot;
    }

    // tg: code/modules/vehicles/scooter.dm:12
    public virtual void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_scooter)));
    }

    // tg: code/modules/vehicles/scooter.dm:15
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        await base.wrench_act(user, tool);
        to_chat(user, span_notice(I18n.T("You begin to remove the handlebars...")));
        if (!Dm.truthy(await tool.use_tool(this, user, 40, volume: 50)))
            return TRUE;
        var skater = Dm.@new<obj_vehicle_ridden_scooter_skateboard_improvised>(drop_location());
        Dm.@new<obj_item_stack_rods>(drop_location(), 2);
        to_chat(user, span_notice(I18n.T("You remove the handlebars from [].", this)));
        if (Dm.truthy(has_buckled_mobs()))
        {
            var carbons = buckled_mobs[1] as mob_living;
            await unbuckle_mob(carbons);
            await skater.buckle_mob(carbons);
        }
        qdel(this);
        return TRUE;
    }

    // tg: code/modules/vehicles/scooter.dm:30
    public override async DmTask<object> Moved(atom old_loc = null, object movement_dir = null, object forced = null, DmList old_locs = null, float? momentum_change = null)
    {
        object dot = await base.Moved(old_loc, movement_dir, forced, old_locs, momentum_change ?? TRUE);
        foreach (mob_living buckled_mob in Dm.each<mob_living>(buckled_mobs))
        {
            if (buckled_mob.num_legs > 0)
                buckled_mob.pixel_y = 5;
            else
                buckled_mob.pixel_y = -4;
        }
        return dot;
    }
}

// tg: code/modules/vehicles/scooter.dm:38
public partial class obj_vehicle_ridden_scooter_skateboard : obj_vehicle_ridden_scooter
{
    // tg: code/modules/vehicles/scooter.dm:59
    [DmParams("mapload", "board_item")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object given_board = Dm.arg(__extra, 0);
        object dot = base.Initialize(mapload, __extra);
        sparks = Dm.@new<datum_effect_system_basic_spark_spread>(this, 1, FALSE);
        sparks.attach(this);
        if (!(given_board is obj_item_melee_skateboard board))
            board_item = Dm.@new(board_item_type, this) as obj_item_melee_skateboard;
        else
            board_item = board;
        return dot;
    }

    // tg: code/modules/vehicles/scooter.dm:68
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_scooter_skateboard)));
    }

    // tg: code/modules/vehicles/scooter.dm:71
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref sparks);
        return base.Destroy(force);
    }

    // tg: code/modules/vehicles/scooter.dm:75
    public override async DmTask<object> relaymove(mob_living user = null, object direction = null)
    {
        if (Dm.truthy(grinding) || world.time < Dm.num(next_crash))
            return FALSE;
        return await base.relaymove(user, direction);
    }

    // tg: code/modules/vehicles/scooter.dm:80
    public override void generate_actions()
    {
        base.generate_actions();
        initialize_controller_action_type(typeof(datum_action_vehicle_ridden_scooter_skateboard_ollie), VEHICLE_CONTROL_DRIVE);
        initialize_controller_action_type(typeof(datum_action_vehicle_ridden_scooter_skateboard_kickflip), VEHICLE_CONTROL_DRIVE);
    }

    //allows skateboards to be non-dense but still allows 2 skateboarders to collide with each other
    // tg: code/modules/vehicles/scooter.dm:85
    public override async DmTask post_buckle_mob(mob_living M = null)
    {
        set_density(TRUE);
        await base.post_buckle_mob(M);
    }

    // tg: code/modules/vehicles/scooter.dm:89
    public override async DmTask post_unbuckle_mob(mob_living M = null)
    {
        if (!Dm.truthy(has_buckled_mobs()))
            set_density(FALSE);
        await base.post_unbuckle_mob(M);
    }

    // tg: code/modules/vehicles/scooter.dm:94
    public override async DmTask<object> Bump(atom bumped_thing = null)
    {
        object dot = await base.Bump(bumped_thing);
        if (!Dm.truthy(bumped_thing.density) || !Dm.truthy(has_buckled_mobs()) || world.time < Dm.num(next_crash))
            return dot;
        var rider = buckled_mobs[1] as mob_living;
        if (rider.move_intent == MOVE_INTENT_WALK && Dm.truthy(can_slow_down)) //Going slow prevents you from crashing.
            return dot;

        next_crash = world.time + 10;
        await rider.adjust_stamina_loss(instability * 6);
        playsound(this, Dm.resource("sound/effects/bang.ogg"), 40, TRUE);
        if (!iscarbon(rider) || Dm.num(rider.get_stamina_loss()) >= 100 || Dm.truthy(grinding) || iscarbon(bumped_thing))
        {
            var throw_target = get_edge_target_turf(rider, pick(GLOB.cardinals)) as atom;
            await unbuckle_mob(rider);
            if (bumped_thing is obj_machinery_disposal_bin)
            {
                await rider.Paralyze(8 * SECONDS);
                await rider.forceMove(bumped_thing);
                await forceMove(bumped_thing);
                visible_message(span_danger(I18n.T("[] crashes into [], and gets dumped straight into it!", this, bumped_thing)));
                return dot;
            }
            await rider.throw_at(throw_target, 3, 2);
            var head_slot = rider.get_item_by_slot(ITEM_SLOT_HEAD);
            if (head_slot == null || !(head_slot is obj_item_clothing_head_helmet || head_slot is obj_item_clothing_head_utility_hardhat))
            {
                await rider.adjust_organ_loss(ORGAN_SLOT_BRAIN, 5);
                await rider.updatehealth();
            }
            visible_message(span_danger(I18n.T("[] crashes into [], sending [] flying!", this, bumped_thing, rider)));
            await rider.Paralyze(8 * SECONDS);
            if (bumped_thing is mob_living_carbon victim)
            {
                float grinding_mulitipler = 1;
                if (Dm.truthy(grinding))
                    grinding_mulitipler = 2;
                await victim.Knockdown(4 * grinding_mulitipler * SECONDS);
            }
        }
        else
        {
            var backdir = REVERSE_DIR(dir);
            await step(this, Dm.num(backdir));
            rider.spin(4, 1);
        }
        return dot;
    }

    ///Moves the vehicle forward and if it lands on a table, repeats
    // tg: code/modules/vehicles/scooter.dm:133
    public virtual async DmTask grind()
    {
        await step(this, dir);
        if (!Dm.truthy(has_buckled_mobs()) || Dm.locate<obj_structure_table>(loc) == null && Dm.locate<obj_structure_fluff_tram_rail>(loc) == null)
        {
            obj_flags = CAN_BE_HIT;
            grinding = FALSE;
            icon_state = Dm.text($"{initial(this, "icon_state")}");
            return;
        }

        var skater = buckled_mobs[1] as mob_living;
        await skater.adjust_stamina_loss(instability * 0.3f);
        if (Dm.num(skater.get_stamina_loss()) >= 100)
        {
            obj_flags = CAN_BE_HIT;
            playsound(this, Dm.resource("sound/effects/bang.ogg"), 20, TRUE);
            await unbuckle_mob(skater);
            var throw_target = get_edge_target_turf(this, pick(GLOB.cardinals)) as atom;
            await skater.throw_at(throw_target, 2, 2);
            visible_message(span_danger(I18n.T("[] loses [] footing and slams on the ground!", skater, skater.p_their())));
            await skater.Paralyze(4 * SECONDS);
            grinding = FALSE;
            icon_state = Dm.text($"{initial(this, "icon_state")}");
            return;
        }
        playsound(this, Dm.resource("sound/vehicles/skateboard_roll.ogg"), 50, TRUE);
        var location = get_turf(this);

        if (location != null)
        {
            if (prob(25))
            {
                location.hotspot_expose(1000, 1000);
                await sparks.start(); //the most radical way to start plasma fires
            }
        }
        foreach (mob_living_carbon victim in Dm.each<mob_living_carbon>(location))
        {
            if (Dm.eq(victim.body_position, LYING_DOWN))
            {
                playsound(location, Dm.resource("sound/items/trayhit/trayhit2.ogg"), 40);
                await victim.apply_damage(damage: 25, damagetype: BRUTE, def_zone: victim.get_random_valid_zone(even_weights: TRUE), wound_bonus: 20);
                await victim.Paralyze(1.5f * SECONDS);
                await skater.adjust_stamina_loss(instability);
                victim.visible_message(span_danger(I18n.T("[] straight up gets grinded into the ground by []'s []! Radical!", victim, skater, this)));
            }
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(grind)), 0.1f * SECONDS, file: "code/modules/vehicles/scooter.dm", line: 168);
    }

    // tg: code/modules/vehicles/scooter.dm:170
    public override async DmTask<object> mouse_drop_dragged(atom over_object = null, mob user = null, object src_location = null, object over_location = null, object @params = null)
    {
        if (!(user is mob_living_carbon skater))
            return null;
        if (over_object == skater)
            await pick_up_board(skater);
        return null;
    }

    // tg: code/modules/vehicles/scooter.dm:177
    public virtual async DmTask pick_up_board(mob_living_carbon skater = null, float? forced = null)
    {
        if ((Dm.truthy(skater.incapacitated) || !Dm.truthy(await Adjacent(skater))) && !Dm.truthy(forced))
            return;
        if (Dm.truthy(has_buckled_mobs()))
        {
            to_chat(skater, span_warning(I18n.T("You can't lift this up when somebody's on it.")));
            return;
        }
        await skater.put_in_hands(board_item);
        qdel(this);
    }

    // tg: code/modules/vehicles/scooter.dm:271
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        return null;
    }
}

// tg: code/modules/vehicles/scooter.dm:186
public partial class obj_vehicle_ridden_scooter_skateboard_pro : obj_vehicle_ridden_scooter_skateboard
{
    // tg: code/modules/vehicles/scooter.dm:193
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_scooter_skateboard_pro)));
    }
}

// tg: code/modules/vehicles/scooter.dm:196
public partial class obj_vehicle_ridden_scooter_skateboard_hoverboard : obj_vehicle_ridden_scooter_skateboard
{
    // tg: code/modules/vehicles/scooter.dm:203
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_scooter_skateboard_hover)));
    }

    // tg: code/modules/vehicles/scooter.dm:206
    public override object can_z_move(object direction = null, turf start = null, turf destination = null, float? z_move_flags = null, mob_living rider = null)
    {
        object dot = base.can_z_move(direction, start, destination, z_move_flags ?? ZMOVE_FLIGHT_FLAGS, rider);
        if (!Dm.truthy(dot))
            return dot;
        float flags = z_move_flags ?? ZMOVE_FLIGHT_FLAGS;
        if (rider != null && Dm.truthy(Dm.bitand(flags, ZMOVE_CAN_FLY_CHECKS)) && Dm.eq(direction, UP))
        {
            if (Dm.truthy(Dm.bitand(flags, ZMOVE_FEEDBACK)))
                to_chat(rider, span_warning(I18n.T("[] [] not powerful enough to fly upwards.", this, p_are())));
            return FALSE;
        }
        return dot;
    }
}

// tg: code/modules/vehicles/scooter.dm:215
public partial class obj_vehicle_ridden_scooter_skateboard_hoverboard_holyboarded : obj_vehicle_ridden_scooter_skateboard_hoverboard
{
    // tg: code/modules/vehicles/scooter.dm:222
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_scooter_skateboard_hover_holy)));
    }

    // tg: code/modules/vehicles/scooter.dm:225
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_anti_magic), Dm.bitor(MAGIC_RESISTANCE, MAGIC_RESISTANCE_HOLY)));
        return dot;
    }
}

//CONSTRUCTION
// tg: code/modules/vehicles/scooter.dm:243
public partial class obj_item_scooter_frame : obj_item
{
    // tg: code/modules/vehicles/scooter.dm:251
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!(tool is obj_item_stack_sheet_iron))
            return NONE;
        if (!Dm.truthy(tool.tool_start_check(user, amount: 5)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You begin to add wheels to [].", this)));
        if (!Dm.truthy(await tool.use_tool(this, user, 80, volume: 50, amount: 5)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You finish making wheels for [].", this)));
        Dm.@new<obj_vehicle_ridden_scooter_skateboard_improvised>(user.loc);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/scooter.dm:264
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        to_chat(user, span_notice(I18n.T("You deconstruct [].", this)));
        Dm.@new<obj_item_stack_rods>(drop_location(), 10);
        tool.play_tool_sound(this);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/modules/vehicles/scooter.dm:236
public partial class obj_vehicle_ridden_scooter_skateboard_improvised : obj_vehicle_ridden_scooter_skateboard
{
    // tg: code/modules/vehicles/scooter.dm:274
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        object dot = await base.item_interaction(user, tool, modifiers, __extra);
        if (Dm.truthy(dot))
            return dot;
        if (!(tool is obj_item_stack_rods))
            return NONE;
        if (!Dm.truthy(tool.tool_start_check(user, amount: 2)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You begin making handlebars for [].", this)));
        if (!Dm.truthy(await tool.use_tool(this, user, 25, volume: 50, amount: 2)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You add the rods to [], creating handlebars.", this)));
        var skaterskoot = Dm.@new<obj_vehicle_ridden_scooter>(loc);
        if (Dm.truthy(has_buckled_mobs()))
        {
            var skaterboy = buckled_mobs[1] as mob_living;
            await unbuckle_mob(skaterboy);
            await skaterskoot.buckle_mob(skaterboy);
        }
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/scooter.dm:294
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        object dot = await base.screwdriver_act(user, tool);
        if (Dm.truthy(dot))
            return dot;
        to_chat(user, span_notice(I18n.T("You begin to deconstruct and remove the wheels on []...", this)));
        if (!Dm.truthy(await tool.use_tool(this, user, 20, volume: 50)))
            return ITEM_INTERACT_BLOCKING;
        to_chat(user, span_notice(I18n.T("You deconstruct the wheels on [].", this)));
        Dm.@new<obj_item_stack_sheet_iron>(drop_location(), 5);
        Dm.@new<obj_item_scooter_frame>(drop_location());
        if (Dm.truthy(has_buckled_mobs()))
        {
            var skatergirl = buckled_mobs[1] as mob_living;
            await unbuckle_mob(skatergirl);
        }
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }
}

//Wheelys
// tg: code/modules/vehicles/scooter.dm:311
public partial class obj_vehicle_ridden_scooter_skateboard_wheelys : obj_vehicle_ridden_scooter_skateboard
{
    ///Stores the shoes associated with the vehicle
    // tg: code/modules/vehicles/scooter.dm:318
    public obj_item_clothing_shoes_wheelys shoes;
    ///Name of the wheels, for visible messages
    // tg: code/modules/vehicles/scooter.dm:320
    public string wheel_name = "wheels";
    ///Component typepath to attach in [/obj/vehicle/ridden/scooter/skateboard/wheelys/proc/make_ridable()]
    // tg: code/modules/vehicles/scooter.dm:322
    public Type component_type = typeof(datum_component_riding_vehicle_scooter_skateboard_wheelys);

    // tg: code/modules/vehicles/scooter.dm:311  (the generated constructor, kept here: hand mode, see the header)
    public obj_vehicle_ridden_scooter_skateboard_wheelys()
    {
        name = "Wheely-Heels";
        desc = "Uses patented retractable wheel technology. Never sacrifice speed for style - not that this provides much of either.";
        icon_state = null;
        density = 0;
        instability = 12;
    }

    // tg: code/modules/vehicles/scooter.dm:324
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), component_type));
    }

    // tg: code/modules/vehicles/scooter.dm:327
    public override async DmTask post_unbuckle_mob(mob_living M = null)
    {
        if (!Dm.truthy(has_buckled_mobs()))
        {
            to_chat(M, span_notice(I18n.T("You pop the [] back into place.", wheel_name)));
            await moveToNullspace();
            await shoes.toggle_wheels(FALSE);
        }
        await base.post_unbuckle_mob(M);
    }

    // tg: code/modules/vehicles/scooter.dm:334
    public override async DmTask pick_up_board(mob_living_carbon skater = null, float? forced = null)
    {
    }

    // tg: code/modules/vehicles/scooter.dm:337
    public override async DmTask post_buckle_mob(mob_living M = null)
    {
        to_chat(M, span_notice(I18n.T("You pop out the [].", wheel_name)));
        await shoes.toggle_wheels(TRUE);
        await base.post_buckle_mob(M);
    }

    ///Sets the shoes that the vehicle is associated with, called when the shoes are initialized
    // tg: code/modules/vehicles/scooter.dm:343
    public virtual void link_shoes(obj_item_clothing_shoes_wheelys newshoes = null)
    {
        shoes = newshoes;
    }
}
