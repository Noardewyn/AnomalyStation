// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/cars/golfcart/golfcart.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the golf cart, a two-tile vehicle (the front the driver sits in, its bed golfcart_rear.cs) that runs on a power
// cell or, with a V8 engine wrenched and welded in under its hood, as a hotrod that flings the people it hits and runs over the
// ones lying down; its parts kit, its key, its cargo drawn on the bed. Its riding component is in riding_vehicle.cs.
// The var block is generated (D111), but the cell's and the cargo image's: the generator types the cell var as a path, and tg's
// cargo image holds the visual overlay object the vis overlays subsystem makes, so both are declared here with the constructor.
// tg's vector() offsets are (x, y) tuples here: the port has no BYOND vector type, and they never leave the file.

public sealed partial class TgState
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:40 (var/static/list/allowed_cargo)
    internal DmList obj_vehicle_ridden_golfcart__allowed_cargo;
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:51 (var/static/list/banned_cargo)
    internal DmList obj_vehicle_ridden_golfcart__banned_cargo;
}

// tg: code/modules/vehicles/cars/golfcart/golfcart.dm:10
public partial class obj_vehicle_ridden_golfcart : obj_vehicle_ridden
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:1-8  (file-local, #undef at :669-676)
    protected const int ENGINE_UNWRENCHED = 0;
    protected const int ENGINE_WRENCHED = 1;
    protected const int ENGINE_WELDED = 2;
    private const float CARGO_HITBOX_LAYER = ABOVE_ALL_MOB_LAYER;
    private const float CART_ROOF_LAYER = CARGO_HITBOX_LAYER + 0.01f;
    private const float CART_LOWER_LAYER = OBJ_LAYER;
    private const float GOLFCART_RUN_OVER_DAMAGE = 25;

    ///Base movespeed before any modifiers. Humans run at 1.5 movedelay.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:25 (var/static, never changed: a constant)
    public const float base_movedelay = 1.25f;
    ///Base movespeed for the hotrod before any modifiers
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:27 (var/static, never changed: a constant)
    public const float hotrod_base_movedelay = 0.65f;

    ///The power source for the cart. Can be replaced with an engine.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:33
    public obj_item_stock_parts_power_store_cell cell = null;
    ///Seperate image for the cargo buckled to the rear
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:31
    public obj_effect_overlay_vis cargo_image = null;

    ///Objects that can be buckled to the cargo hitch
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:40
    public static DmList allowed_cargo => TgState.Current.obj_vehicle_ridden_golfcart__allowed_cargo ??= typecacheof(Dm.list(
        typeof(obj_structure_closet_crate),
        typeof(obj_structure_reagent_dispensers),
        typeof(obj_structure_flatpack_cart),
        typeof(obj_machinery),
        typeof(obj_item_kirbyplants))) as DmList;
    ///Has the final say on whether something can be buckled.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:51
    public static DmList banned_cargo => TgState.Current.obj_vehicle_ridden_golfcart__banned_cargo ??= typecacheof(Dm.list(
        typeof(obj_structure_reagent_dispensers_wall),
        // i mean it's a fucking door
        typeof(obj_machinery_door))) as DmList;

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:11  (the generated constructor, kept here: hand mode, see the header)
    public obj_vehicle_ridden_golfcart()
    {
        name = "golf cart";
        desc = "An all-purpose cargo hauling vehicle.";
        icon = Dm.resource("icons/obj/toys/golfcart_split.dmi");
        icon_state = "front";
        max_integrity = 100;
        armor_type = typeof(datum_armor_none);
        pass_flags_self = 8193; // parent_type::pass_flags_self | LETPASSCLICKS
        integrity_failure = 0.5f;
        layer = 4.1f;
        max_occupants = 1;
        key_type = typeof(obj_item_key_golfcart);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:105
    public override async DmTask<object> atom_break(object damage_flag = null)
    {
        object dot = await base.atom_break(damage_flag);
        if (smoke != null)
            return dot;
        smoke = Dm.@new<obj_effect_abstract_particle_holder>(this, typeof(particles_smoke_ash));
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:111
    public override async DmTask atom_fix()
    {
        await base.atom_fix();
        if (smoke != null)
        {
            qdel(smoke);
            smoke = null;
        }
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:116
    public override async DmTask atom_destruction(object damage_flag = null)
    {
        await explosion(this, devastation_range: -1, light_impact_range: 2, flame_range: 3, flash_range: 4);
        await base.atom_destruction(damage_flag);
    }

    ///Jiggles the cargo_image up and down.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:121
    public virtual void shake_cargo(float pixelshiftx = 2, float pixelshifty = 2, object duration = null)
    {
        if (cargo_image == null)
            return;
        float inital_pixel_x = cargo_image.pixel_x;
        float inital_pixel_y = cargo_image.pixel_y;
        animate(cargo_image, Dm.named("pixel_x", inital_pixel_x + rand(-pixelshiftx, pixelshiftx)), Dm.named("pixel_y", inital_pixel_y + rand(pixelshifty / 2, pixelshifty)), Dm.named("time", duration), Dm.named("flags", ANIMATION_PARALLEL));
        animate(Dm.named("pixel_x", inital_pixel_x), Dm.named("pixel_y", inital_pixel_y), Dm.named("time", duration));
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:129
    public virtual bool is_hotrod()
    {
        return engine != null && Dm.eq(engine_state, ENGINE_WELDED);
    }

    ///Called when something we crash into lands after being flinged
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:133
    [SignalHandler]
    public virtual void thrown_mob_landed(atom_movable thrown_atom = null, object throwingdatum = null)
    {
        if (!isliving(thrown_atom))
        {
            UnregisterSignal(thrown_atom, COMSIG_MOVABLE_THROW_LANDED);
            return;
        }
        mob_living thrown_mob = (mob_living)thrown_atom;
        Waiting.NoSleep(thrown_mob.Knockdown(3 * SECONDS));
        UnregisterSignal(thrown_atom, COMSIG_MOVABLE_THROW_LANDED);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:142
    public override async DmTask<object> Bump(atom bumped_atom = null)
    {
        if (Dm.truthy(await base.Bump(bumped_atom)))
            return null;
        if (!is_hotrod())
            return null;
        if (!isliving(bumped_atom))
            return null;
        mob_living mob = (mob_living)bumped_atom;
        if (Dm.@in(mob, child.buckled_mobs))
            return null;
        Waiting.Detach(mob.throw_at(get_edge_target_turf(mob, Dm.num(dir)) as atom, 2, 3));
        RegisterSignal(mob, COMSIG_MOVABLE_THROW_LANDED, nameof(thrown_mob_landed));
        mob.visible_message(
            span_danger(I18n.T("[] hits [] at full speed!", this, mob)),
            span_userdanger(I18n.T("[] slams into you!", this)));
        return null;
    }

    ///Called when a resting victim is run over
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:159
    public virtual async DmTask run_over(mob_living victim = null)
    {
        if (!Dm.truthy(has_gravity()))
        {
            Waiting.Detach(victim.throw_at(get_edge_target_turf(victim, Dm.num(dir)) as atom, 4, 3));
            RegisterSignal(victim, COMSIG_MOVABLE_THROW_LANDED, nameof(thrown_mob_landed));
            return;
        }
        if (victim is mob_living_carbon person)
        {
            if (Dm.eq(person.body_position, LYING_DOWN))
            {
                log_combat(this, victim, "run over", addition: Dm.text("(DAMTYPE: [])", uppertext(BRUTE)));
                playsound(this, Dm.resource("sound/effects/pop_expl.ogg"), 50, TRUE);
                playsound(this, Dm.resource("sound/effects/splat.ogg"), 50, TRUE);
                victim.visible_message(
                    span_danger(I18n.T("[] drives over []!", this, victim)),
                    span_userdanger(I18n.T("[] drives over you!", this)));

                float damage = rand(GOLFCART_RUN_OVER_DAMAGE - GOLFCART_RUN_OVER_DAMAGE / 5, GOLFCART_RUN_OVER_DAMAGE + GOLFCART_RUN_OVER_DAMAGE / 5);
                //adds up to exactly 1
                await person.apply_damage((1f / 3) * damage, BRUTE, BODY_ZONE_HEAD);
                await person.apply_damage((1f / 3) * damage, BRUTE, BODY_ZONE_CHEST);
                await person.apply_damage((1f / 12) * damage, BRUTE, BODY_ZONE_L_LEG);
                await person.apply_damage((1f / 12) * damage, BRUTE, BODY_ZONE_R_LEG);
                await person.apply_damage((1f / 12) * damage, BRUTE, BODY_ZONE_L_ARM);
                await person.apply_damage((1f / 12) * damage, BRUTE, BODY_ZONE_R_ARM);

                await add_mob_blood(person);
                turf below_us = get_turf(this);
                await below_us.add_mob_blood(person);

                await AddComponent(typeof(datum_component_blood_walk),
                    Dm.named("blood_type", typeof(obj_effect_decal_cleanable_blood_tracks)),
                    Dm.named("target_dir_change", TRUE),
                    Dm.named("transfer_blood_dna", TRUE),
                    Dm.named("max_blood", 4));
            }
        }
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:190
    public override async DmTask<object> Moved(atom old_loc = null, object movement_dir = null, object forced = null, DmList old_locs = null, float? momentum_change = null)
    {
        object dot = await base.Moved(old_loc, movement_dir, forced, old_locs, momentum_change);
        if (!is_hotrod())
            return dot;
        foreach (mob_living future_pancake in Dm.each<mob_living>(loc?.contents))
        {
            if (!Dm.@in(future_pancake, child.buckled_mobs))
                await run_over(future_pancake);
        }
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:198
    public override async DmTask<object> mouse_drop_receive(atom dropped = null, mob user = null, object @params = null)
    {
        if (child.can_load(dropped))
            return await child.mouse_drop_receive(dropped, user, @params);
        return await base.mouse_drop_receive(dropped, user, @params);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:203
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item attacking_item = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(hood_open))
            return await base.item_interaction(user, attacking_item, modifiers, __extra);
        if (attacking_item is obj_item_v8_engine)
        {
            if (engine != null || cell != null)
            {
                balloon_alert(user, I18n.T("already has an engine!"));
                return ITEM_INTERACT_BLOCKING;
            }
            await user.transferItemToLoc(attacking_item, this);
            engine = (obj_item_v8_engine)attacking_item;
            engine_state = ENGINE_UNWRENCHED;
            balloon_alert(user, I18n.T("installed \\the []", engine));
            return ITEM_INTERACT_SUCCESS;
        }
        if (attacking_item is obj_item_stock_parts_power_store_cell)
        {
            if (cell != null || engine != null)
            {
                balloon_alert(user, I18n.T("already has an engine!"));
                return ITEM_INTERACT_BLOCKING;
            }
            await user.transferItemToLoc(attacking_item, this);
            cell = (obj_item_stock_parts_power_store_cell)attacking_item;
            balloon_alert(user, I18n.T("installed \\the []", cell));
            return ITEM_INTERACT_SUCCESS;
        }
        return await base.item_interaction(user, attacking_item, modifiers, __extra);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:227
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(hood_open))
            return await base.attack_hand(user, modifiers, __extra);
        if (engine != null && Dm.eq(engine_state, ENGINE_UNWRENCHED))
        {
            obj_item engine_item = engine;
            engine_state = null;
            engine = null;
            if (Dm.truthy(await user.put_in_hands(engine_item)))
                return TRUE;
            await engine_item.forceMove(drop_location() as atom);
            return TRUE;
        }
        if (cell == null)
            return await base.attack_hand(user, modifiers, __extra);
        obj_item_stock_parts_power_store_cell cell_to_take = cell;
        cell = null;
        if (Dm.truthy(await user.put_in_hands(cell_to_take)))
            return TRUE;
        await cell_to_take.forceMove(drop_location() as atom);
        return TRUE;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:255
    public virtual object can_wrench_engine()
    {
        return Dm.truthy(hood_open) && engine != null && (Dm.eq(engine_state, ENGINE_UNWRENCHED) || Dm.eq(engine_state, ENGINE_WRENCHED)) ? TRUE : FALSE;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:258
    public virtual object can_weld_engine()
    {
        return Dm.truthy(hood_open) && engine != null && (Dm.eq(engine_state, ENGINE_WRENCHED) || Dm.eq(engine_state, ENGINE_WELDED)) ? TRUE : FALSE;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:261
    public virtual void set_engine_state(object state = null)
    {
        engine_state = state;
        if (Dm.eq(engine_state, ENGINE_WELDED) && !Dm.eq(icon, Dm.resource("icons/obj/toys/golfcart_hotrod_split.dmi")))
        {
            icon = Dm.resource("icons/obj/toys/golfcart_hotrod_split.dmi");
            update_appearance(UPDATE_ICON);
        }
        else if (!Dm.eq(engine_state, ENGINE_WELDED) && !Dm.eq(icon, initial(this, "icon")))
            icon = initial(this, "icon");
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:269
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        if (!Dm.truthy(can_wrench_engine()))
            return await base.wrench_act(user, tool);
        tool.play_tool_sound(this, 50);
        if (!Dm.truthy(await tool.use_tool(this, user, 3 * SECONDS, extra_checks: Dm.@new<datum_callback>(this, nameof(can_wrench_engine)))))
            return ITEM_INTERACT_BLOCKING;
        if (Dm.eq(engine_state, ENGINE_WRENCHED))
            set_engine_state(ENGINE_UNWRENCHED);
        else if (Dm.eq(engine_state, ENGINE_UNWRENCHED))
            set_engine_state(ENGINE_WRENCHED);
        playsound(this, Dm.resource("sound/items/deconstruct.ogg"), 50, TRUE);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:282
    public override async DmTask<object> welder_act(mob_living user = null, obj_item tool = null)
    {
        if (Dm.truthy(user.combat_mode))
            return null;
        if (!Dm.truthy(tool.tool_start_check(user, heat_required: HIGH_TEMPERATURE_REQUIRED, amount: 1)))
            return ITEM_INTERACT_BLOCKING;
        object dot = ITEM_INTERACT_SUCCESS;
        if (Dm.truthy(hood_open))
        {
            if (!Dm.truthy(await tool.use_tool(this, user, 3 * SECONDS, amount: 1, volume: 50, extra_checks: Dm.@new<datum_callback>(this, nameof(can_weld_engine)))))
                return ITEM_INTERACT_BLOCKING;
            if (Dm.eq(engine_state, ENGINE_WRENCHED))
                set_engine_state(ENGINE_WELDED);
            else if (Dm.eq(engine_state, ENGINE_WELDED))
                set_engine_state(ENGINE_WRENCHED);
        }
        else
        {
            if (Dm.truthy(DOING_INTERACTION(user, this)))
            {
                balloon_alert(user, I18n.T("already repairing it!"));
                return dot;
            }
            if (Dm.num(atom_integrity) >= max_integrity)
            {
                balloon_alert(user, I18n.T("it's not damaged!"));
                return dot;
            }
            // takes 10 seconds to repair from full
            balloon_alert(user, I18n.T("started repairing"));
            if (!Dm.truthy(await tool.use_tool(this, user, (max_integrity - Dm.num(atom_integrity)) / max_integrity * 10 * SECONDS, volume: 50)))
            {
                balloon_alert(user, I18n.T("repair interrupted!"));
                return dot;
            }
            await repair_damage(max_integrity - Dm.num(atom_integrity));
            balloon_alert(user, I18n.T("repaired"));
        }
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:310
    public virtual void toggle_hood()
    {
        hood_open = !Dm.truthy(hood_open) ? TRUE : FALSE;
        update_appearance(UPDATE_ICON);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:314
    public override async DmTask<object> click_alt(mob user = null, params object[] __extra)
    {
        // tg: a rider's alt-click takes the key out; anyone else's pops the hood (and is told to sit down for the key)
        if (Dm.@in(user, buckled_mobs))
            return await base.click_alt(user, __extra);
        else
            to_chat(user, span_warning(I18n.T("You must be sitting down to remove the key!")));
        toggle_hood();
        if (Dm.truthy(hood_open))
            to_chat(user, span_notice(I18n.T("You pop \\the []'s hood.", this)));
        else
            to_chat(user, span_notice(I18n.T("You shut \\the []'s hood.", this)));
        return CLICK_ACTION_SUCCESS;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:325
    public override async DmTask<object> examine_more(mob user = null)
    {
        DmList dot = await base.examine_more(user) as DmList;
        if (child.cargo == null)
            return dot;
        Dm.append(ref dot, span_slightly_larger(I18n.T("It is currently transporting the []", child.cargo)));
        Dm.append(ref dot, await child.cargo.examine(user));
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:332
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        Dm.append(ref dot, span_notice(I18n.T("Pop the hood by alt-clicking while not riding it.")));
        if (child.cargo != null)
            Dm.append(ref dot, span_info(I18n.T("The bed is holding \\the [].", child.cargo)));
        if (!Dm.truthy(in_range(user, this)) && !issilicon(user) && !isobserver(user))
        {
            Dm.append(ref dot, span_warning(I18n.T("You're too far away to examine [] closely.", this)));
            return dot;
        }
        if (engine == null)
        {
            float power = 0;
            if (cell != null)
                power = Dm.floor(Dm.num(cell.charge) / Dm.num(cell.maxcharge) * 100);
            Dm.append(ref dot, span_info(I18n.T("It is currently is at []% charge.", power)));
        }
        if (Dm.truthy(hood_open))
        {
            Dm.append(ref dot, span_warning(I18n.T("The hood is open!")));
            if (engine != null)
            {
                Dm.append(ref dot, span_info(I18n.T("You can see \\the [] inside.", engine)));
                if (Dm.eq(engine_state, ENGINE_UNWRENCHED))
                    Dm.append(ref dot, span_notice(I18n.T("It needs to be [] into place.", EXAMINE_HINT(I18n.T("wrenched")))));
                else if (Dm.eq(engine_state, ENGINE_WRENCHED))
                    Dm.append(ref dot, span_notice(I18n.T("It needs to be [] down.", EXAMINE_HINT(I18n.T("welded")))));
                // last state is ENGINE_WELDED
            }
            else if (cell != null)
            {
                Dm.append(ref dot, span_info(I18n.T("You can see \\the [] inside.", cell)));
                Dm.append(ref dot, span_smallnotice(I18n.T("If you remove the cell you could probably install another power source...")));
            }
            else
                Dm.append(ref dot, span_info(I18n.T("There is no power cell installed.")));
        }
        return dot;
    }

    ///Called when something tries to pass us. Returns TRUE if it is trying to crawl past us.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:362
    public virtual bool allow_crawler_through(atom crawler = null)
    {
        if (!isliving(crawler))
            return false;
        mob_living living_crawler = (mob_living)crawler;
        return Dm.eq(living_crawler.body_position, LYING_DOWN);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:368
    public override async DmTask<object> CanAllowThrough(atom_movable mover = null, object border_dir = null)
    {
        object dot = await base.CanAllowThrough(mover, border_dir);
        if (mover == child)
            return TRUE;
        if (Dm.@in(mover, child.buckled_mobs))
            return TRUE;
        if (allow_crawler_through(mover))
            return TRUE;
        return dot;
    }

    ///Called for COMSIG_MOVABLE_PRE_MOVE on the golfcart front. If the rear of the cart doesn't fit where we want to go, block movement.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:378
    [SignalHandler]
    public virtual object pre_move(atom source = null, atom new_loc = null)
    {
        // see if space behind new loc is free
        atom behind = get_step(new_loc, Dm.turn(dir, 180));
        if (!Dm.truthy(Waiting.NoSleep(behind.Enter(child, child.loc))) && behind != get_step(this, 0))
            return COMPONENT_MOVABLE_BLOCK_PRE_MOVE;
        // otherwise permit move
        return null;
    }

    ///Makes movedelay a factor of base_movedelay
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:389
    public virtual void set_movedelay_effect(float modification)
    {
        float base_movedelay_effect = base_movedelay;
        if (is_hotrod())
            base_movedelay_effect = hotrod_base_movedelay;
        movedelay = base_movedelay_effect * modification;
        child.set_glide_size(DELAY_TO_GLIDE_SIZE(movedelay));
    }

    ///Sets perform_extra_step to TRUE if we are going up stairs.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:398
    public override async DmTask<object> zMove(object dir = null, turf target = null, float? z_move_flags = null, params object[] __extra)
    {
        bool can_do_extra_step = false;
        if (Dm.eq(currently_z_moving, CURRENTLY_Z_ASCENDING))
            can_do_extra_step = true;
        object dot = await base.zMove(dir, target, z_move_flags, __extra);
        if (!Dm.truthy(dot))
            return dot;
        perform_extra_step = Dm.truthy(perform_extra_step) || can_do_extra_step ? TRUE : FALSE;
        return dot;
    }

    ///Creates a fake glide effect on the golfcart and anything buckled to it. Called when moving up stairs as moving up stairs creates a two-tile move.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:408
    public virtual void fake_glide(object direct = null)
    {
        float px = 0;
        float py = 0;
        if (Dm.truthy(Dm.bitand(direct, NORTH)))
            py -= 32;
        else if (Dm.truthy(Dm.bitand(direct, SOUTH)))
            py += 32;
        if (Dm.truthy(Dm.bitand(direct, EAST)))
            px -= 32;
        else if (Dm.truthy(Dm.bitand(direct, WEST)))
            px += 32;
        pixel_x += px;
        pixel_y += py;
        child.pixel_x += px;
        child.pixel_y += py;
        animate(this, Dm.named("time", movedelay), Dm.named("pixel_x", 0), Dm.named("pixel_y", 0));
        animate(child, Dm.named("time", movedelay), Dm.named("pixel_x", 0), Dm.named("pixel_y", 0));
        foreach (mob buckled in Dm.each<mob>(Dm.add(buckled_mobs, child.buckled_mobs)))
        {
            float inital_pixel_x = buckled.pixel_x;
            float inital_pixel_y = buckled.pixel_y;
            buckled.pixel_x += px;
            buckled.pixel_y += py;
            animate(buckled, Dm.named("time", movedelay), Dm.named("pixel_x", inital_pixel_x), Dm.named("pixel_y", inital_pixel_y));
            if (buckled.client != null)
            {
                client client = buckled.client;
                float initial_client_pixel_x = client.pixel_x;
                float initial_client_pixel_y = client.pixel_y;
                client.pixel_x += px;
                client.pixel_y += py;
                animate(client, Dm.named("time", movedelay), Dm.named("pixel_x", initial_client_pixel_x), Dm.named("pixel_y", initial_client_pixel_y));
            }
        }
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:438
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        glide_size_override ??= 0;
        update_dir ??= TRUE;
        perform_extra_step = FALSE;
        atom old_loc = get_turf(this);
        object old_dir = dir;
        object dot;
        // backing up: the cart moves into its bed's tile facing the way it faced
        if (get_turf(child) == newloc)
        {
            set_movedelay_effect(2);
            dot = await base.Move(newloc, Dm.turn(direct, 180));
        }
        else
        {
            set_movedelay_effect(1);
            dot = await base.Move(newloc, direct, glide_size_override, update_dir);
        }
        atom behind = get_step(this, Dm.turn(dir, 180));
        if (!Dm.eq(old_dir, dir) && get_turf(this) == old_loc)
        {
            if (!Dm.truthy(await behind.Enter(child, child.loc)))
            {
                await setDir(old_dir);
                behind = get_step(this, Dm.turn(dir, 180));
            }
        }
        update_appearance(UPDATE_ICON);
        await child.move_from_parent(behind);
        // working theory is that somehow the cart can't move onto stairs -> perform_extra_step is true but loc is never set to newloc
        if ((Dm.truthy(perform_extra_step) && !Dm.eq(loc.z, old_loc.z)) || loc.z < old_loc.z)
        {
            // this should be called when descending Z levels, or when going up stairs
            if (!Dm.truthy(await Move(get_step(this, dir), dir, glide_size_override, update_dir)))
                return dot;
            fake_glide(dir);
        }
        return dot;
    }

    ///Called for COMSIG_ATOM_TRIED_PASS on the golfcart front. Allows mobs buckled to the rear of the cart to not get blocked by the front of the cart.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:467
    [SignalHandler]
    public virtual object allow_movement_between_passengers(atom source = null, atom mover = null)
    {
        if (Dm.@in(mover, child.buckled_mobs))
            return COMSIG_COMPONENT_PERMIT_PASSAGE;
        return null;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:473
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object direction = Dm.arg(__extra, 0);
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_golfcart)));
        RegisterSignal(this, COMSIG_MOVABLE_PRE_MOVE, nameof(pre_move));
        child = Dm.@new<obj_golfcart_rear>(null, this);
        if (direction == null)
        {
            if (Dm.truthy(Waiting.NoSleep(get_step(this, NORTH).Enter(child))))
                direction = NORTH;
            else if (Dm.truthy(Waiting.NoSleep(get_step(this, EAST).Enter(child))))
                direction = EAST;
            else if (Dm.truthy(Waiting.NoSleep(get_step(this, WEST).Enter(child))))
                direction = WEST;
            else if (Dm.truthy(Waiting.NoSleep(get_step(this, SOUTH).Enter(child))))
                direction = SOUTH;
            else
                direction = SOUTH;
            direction = Dm.turn(direction, 180);
        }
        Waiting.NoSleep(setDir(direction));
        child.loc = get_step(this, Dm.turn(dir, 180));
        update_appearance();
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:501
    public override object update_appearance(float? updates = null)
    {
        updates ??= ALL;
        object dot = base.update_appearance(updates);
        // the bed is made in Initialize after the base Initialize, which may redraw the cart before it exists
        if (child == null)
            return dot;
        Waiting.NoSleep(child.setDir(dir));
        child.update_appearance(updates);
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:506
    public virtual (float x, float y) get_cargo_offsets()
    {
        float crate_x_offset = 0;
        float crate_y_offset = 0;
        if (Dm.truthy(Dm.bitand(dir, NORTH)))
            crate_y_offset += -30;
        else if (Dm.truthy(Dm.bitand(dir, SOUTH)))
            crate_y_offset += 30;
        else if (Dm.truthy(Dm.bitand(dir, EAST)))
            crate_x_offset += -32;
        else if (Dm.truthy(Dm.bitand(dir, WEST)))
            crate_x_offset += 32;
        return (crate_x_offset, crate_y_offset);
    }

    ///Flattens the attached cargo into a list of mutable_appearances with proper layering to fit between layer and max_layer
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:520
    public virtual async DmTask<DmList> generate_cargo_overlay(float crate_x_offset = 0, float crate_y_offset = 0, float? layer = null, float? max_layer = null, bool shift_all = true)
    {
        if (child.cargo == null)
            return null;
        obj cargo = child.cargo;
        if (!Dm.truthy(layer))
            layer = this.layer;
        if (!Dm.truthy(max_layer))
            max_layer = ABOVE_ALL_MOB_LAYER;
        var offsets = get_cargo_offsets();
        offsets.x += crate_x_offset;
        offsets.y += crate_y_offset;
        float crate_layer_offset = 0;
        if (Dm.truthy(Dm.bitand(dir, NORTH)))
            crate_layer_offset = 0.01f;
        else if (Dm.truthy(Dm.bitand(dir, SOUTH)))
            crate_layer_offset = -0.01f;
        DmList overlays = Dm.list();
        if (Dm.truthy(cargo.icon))
            Dm.append(ref overlays, mutable_appearance(cargo.icon, cargo.icon_state, cargo.layer));
        Dm.append(ref overlays, await cargo.update_overlays());
        float base_cargo_layer = (float)layer + crate_layer_offset;
        for (int i = 1; i <= Dm.length(overlays); i++)
        {
            object entry = overlays[i];
            mutable_appearance overlay = entry as mutable_appearance;
            if (Dm.istext(entry))
            {
                overlay = mutable_appearance(cargo.icon, Dm.str(entry), base_cargo_layer) as mutable_appearance;
                overlays[i] = overlay;
            }
            // nested lists may exist and i can't be asked to flatten them
            if (overlay != null)
            {
                // preserves relative offsets
                if (overlay.layer > 0)
                    overlay.layer = Dm.min(base_cargo_layer + (overlay.layer - Dm.num(cargo.layer)), (float)max_layer);
                else
                    overlay.layer = Dm.min(base_cargo_layer + (overlay.layer * -0.01f) - 0.01f, (float)max_layer);
                if (shift_all || i == 1)
                {
                    overlay.pixel_x += offsets.x;
                    overlay.pixel_y += offsets.y;
                    overlay.pixel_z += 11;
                }
            }
        }
        return overlays;
    }

    ///Gets the pixel offsets of the rear part of the golf cart
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:563
    public virtual (float x, float y) get_rear_offset()
    {
        float x = 0;
        float y = 0;
        if (Dm.truthy(Dm.bitand(dir, NORTH)))
            y = -32;
        else if (Dm.truthy(Dm.bitand(dir, SOUTH)))
            y = 32;
        else if (Dm.truthy(Dm.bitand(dir, EAST)))
            x = -32;
        else if (Dm.truthy(Dm.bitand(dir, WEST)))
            x = 32;
        return (x, y);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:577
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        // the overlays for the cart are fairly complicated.
        // the main three are the front, rear, and lower overlays
        // the front/rear overlay are the same layer
        // but the lower overlay is always below buckled mobs and the cargo

        var lower_overlay = mutable_appearance(icon, "lower", CART_LOWER_LAYER) as mutable_appearance;
        mutable_appearance roof_overlay = null;
        var rear_overlay = mutable_appearance(icon, "rear", layer) as mutable_appearance;
        var rear_offsets = get_rear_offset();
        rear_overlay.pixel_x = rear_offsets.x;
        rear_overlay.pixel_y = rear_offsets.y;
        if (Dm.truthy(Dm.bitand(dir, SOUTH)))
        {
            // however, specifically when facing south, we require another overlay.
            // it is effectively an extension of the lower overlay, but it has to be on a different tile so it has to be a different overlay
            var floor_overlay = mutable_appearance(icon, "floor", CART_LOWER_LAYER) as mutable_appearance;
            floor_overlay.pixel_y += 25;
            Dm.append(ref dot, floor_overlay);

            lower_overlay.pixel_y = 32;

            roof_overlay = mutable_appearance(icon, "roof", CART_ROOF_LAYER) as mutable_appearance;
            roof_overlay.pixel_y = 32;
        }
        else if (Dm.truthy(Dm.bitand(dir, EAST)))
        {
            lower_overlay.pixel_x = -32;
            lower_overlay.layer -= 0.02f;

            roof_overlay = mutable_appearance(icon, "roof", CART_ROOF_LAYER) as mutable_appearance;
            roof_overlay.pixel_y = 31;
            roof_overlay.pixel_x = -10;
        }
        else if (Dm.truthy(Dm.bitand(dir, WEST)))
        {
            lower_overlay.pixel_x = 32;
            lower_overlay.layer -= 0.02f;

            roof_overlay = mutable_appearance(icon, "roof", CART_ROOF_LAYER) as mutable_appearance;
            roof_overlay.pixel_y = 31;
            roof_overlay.pixel_x = 10;
        }
        Dm.append(ref dot, lower_overlay);
        Dm.append(ref dot, rear_overlay);
        if (Dm.truthy(hood_open))
            Dm.append(ref dot, mutable_appearance(icon, "hood", layer + 0.01f));
        if (roof_overlay != null)
            Dm.append(ref dot, roof_overlay);

        if (child?.cargo != null)
        {
            // the cargo is a seperate vis_overlay so that it can be animate()d
            Dm.remove(vis_contents, cargo_image);
            cargo_image = null;
            var offsets = get_cargo_offsets();
            DmList overlays = await generate_cargo_overlay(max_layer: CARGO_HITBOX_LAYER, shift_all: false);
            if (Dm.length(overlays) > 0)
            {
                mutable_appearance base_overlay = overlays[1] as mutable_appearance;
                Dm.remove(overlays, base_overlay);
                cargo_image = SSvis_overlays.add_vis_overlay(this, base_overlay.icon, base_overlay.icon_state, base_overlay.layer, plane, dir) as obj_effect_overlay_vis;
                cargo_image.overlays = overlays;
                cargo_image.pixel_x = offsets.x;
                cargo_image.pixel_y = offsets.y;
                cargo_image.pixel_z = 11;
                cargo_image.layer = base_overlay.layer;
                Dm.append(vis_contents, cargo_image);
            }
        }
        else
            cargo_image = null;
        return dot;
    }

    ///Allows mobs sitting in the rear of the cart to not shoot either the front of the cart or the driver of the cart.
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:645
    [SignalHandler]
    public virtual object dodge_friendly_fire(mob source = null, obj_projectile projectile = null)
    {
        if (projectile.firer == null)
            return null;
        if (QDELETED(projectile.firer))
            return null;
        // so that you don't murder your driver when shooting off the back
        if (Dm.@in(projectile.firer, child.buckled_mobs))
            return PROJECTILE_INTERRUPT_HIT_PHASE;
        return null;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:656
    public override async DmTask post_buckle_mob(mob_living M = null)
    {
        if (M.pulling != null)
            await M.stop_pulling();
        RegisterSignal(M, COMSIG_PROJECTILE_PREHIT, nameof(dodge_friendly_fire));
        RegisterSignal(M, COMSIG_ATOM_TRIED_PASS, nameof(allow_movement_between_passengers));
        await base.post_buckle_mob(M);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:663
    public override async DmTask post_unbuckle_mob(mob_living M = null)
    {
        update_appearance(UPDATE_ICON); // because for some reason the overlays aren't properly redrawn
        UnregisterSignal(M, COMSIG_ATOM_TRIED_PASS);
        UnregisterSignal(M, COMSIG_PROJECTILE_PREHIT);
        await base.post_unbuckle_mob(M);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:669
    public override object Destroy(float? force = null)
    {
        UnregisterSignal(this, COMSIG_MOVABLE_PRE_MOVE);
        if (!QDELETED(child))
            qdel(child);
        child = null;
        return base.Destroy(force);
    }
}

// tg: code/modules/vehicles/cars/golfcart/golfcart.dm:491
public partial class obj_vehicle_ridden_golfcart_loaded : obj_vehicle_ridden_golfcart
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:491
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        cell = Dm.@new<obj_item_stock_parts_power_store_cell_lead>(this);
        return dot;
    }
}

// tg: code/modules/vehicles/cars/golfcart/golfcart.dm:495
public partial class obj_vehicle_ridden_golfcart_hotrod : obj_vehicle_ridden_golfcart
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:495
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        engine = Dm.@new<obj_item_v8_engine>(this);
        set_engine_state(ENGINE_WELDED);
        return dot;
    }
}

// tg: code/modules/vehicles/cars/golfcart/golfcart.dm:61
public partial class obj_item_golfcart_kit : obj_item
{
    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:72
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        Dm.append(ref dot, span_notice(I18n.T("The instructions say that it needs to be [] together.", EXAMINE_HINT(I18n.T("screwed")))));
        return dot;
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:76
    public virtual async DmTask play_building_noises(mob_living user = null, float duration = 0)
    {
        duration = Dm.max(duration - (1 * SECONDS), 0.5f * SECONDS);
        playsound(this, Dm.resource("sound/items/poster/poster_ripped.ogg"), 50, TRUE);
        await sleep(1 * SECONDS);
        if (!Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, this)))
            return;
        playsound(this, Dm.resource("sound/items/tools/screwdriver_operating.ogg"), 50, TRUE);
        await sleep(duration / 2);
        if (!Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, this)))
            return;
        playsound(this, Dm.resource("sound/items/tools/ratchet.ogg"), 50, TRUE);
        await sleep(duration / 2);
        if (!Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, this)))
            return;
        playsound(this, Dm.resource("sound/items/tools/screwdriver.ogg"), 50, TRUE);
    }

    // tg: code/modules/vehicles/cars/golfcart/golfcart.dm:93
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        if (!isturf(loc))
        {
            user.balloon_alert(user, I18n.T("set down first!"));
            return ITEM_INTERACT_BLOCKING;
        }
        user.visible_message(span_notice(I18n.T("[] starts putting together the []...", user, this)), span_notice(I18n.T("You start assembling the []...", this)));
        float unboxing_duration = 7 * SECONDS;
        Waiting.Detach(play_building_noises(user, unboxing_duration * Dm.num(tool.toolspeed))); // INVOKE_ASYNC
        if (!Dm.truthy(await tool.use_tool(this, user, unboxing_duration)))
            return ITEM_INTERACT_BLOCKING;
        if (!isturf(loc))
            return ITEM_INTERACT_BLOCKING;
        var cart = Dm.@new<obj_vehicle_ridden_golfcart>(get_turf(this));
        user.visible_message(span_notice(I18n.T("[] assembles the []!", user, cart)), span_notice(I18n.T("You assemble the [].", cart)));
        qdel(this);
        return null;
    }
}
