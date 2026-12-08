// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/motorized_wheelchair.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the motorized wheelchair, driven on its power cell at a speed set by its servos (riding_vehicle.cs), its
// parts swapped behind the screwdrivered panel, ramming whatever it bumps at high speed, and the emag's hidden bomb; the
// improved one of the deathmatches. The var blocks are generated (D111).

// tg: code/modules/vehicles/motorized_wheelchair.dm:1
public partial class obj_vehicle_ridden_wheelchair_motorized : obj_vehicle_ridden_wheelchair
{
    // tg: code/modules/vehicles/motorized_wheelchair.dm:29
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_component_parts();
        refresh_parts();
        return dot;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:34
    public virtual void add_component_parts()
    {
        // Add tier 1 stock parts so that non-crafted wheelchairs aren't empty
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_capacitor)]);
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_servo)]);
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_servo)]);
        power_cell = Dm.@new<obj_item_stock_parts_power_store_cell>(this);
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:41
    public override void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_wheelchair_motorized)));
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:44
    public override async DmTask on_craft_completion(DmList components = null, datum_crafting_recipe current_recipe = null, atom crafter = null)
    {
        await base.on_craft_completion(components, current_recipe, crafter);

        // This wheelchair was crafted, so clean out default parts
        qdel(power_cell);
        power_cell = null;

        component_parts = Dm.list();
        foreach (obj_item_stock_parts part in Dm.each<obj_item_stock_parts>(contents))
        {
            // power cell, physically moves into the wheelchair
            if (part is obj_item_stock_parts_power_store_cell cell)
            {
                power_cell = cell;
                continue;
            }

            // find matching datum/stock_part for this part and add to component list
            var newstockpart = GLOB.stock_part_datums_per_object[part.GetType()] as datum_stock_part;
            if (newstockpart == null)
                throw CRASH(Dm.text("No corresponding datum/stock_part for []", part.GetType()), "code/modules/vehicles/motorized_wheelchair.dm", 59);
            Dm.append(ref component_parts, newstockpart);
            qdel(part);
        }
        refresh_parts();
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:65
    public virtual void refresh_parts()
    {
        speed = 1; // Should never be under 1
        foreach (datum_stock_part_servo servo in Dm.each<datum_stock_part_servo>(component_parts))
            speed += Dm.num(servo.tier);
        string chair_icon = Dm.text("motorized_wheelchair[]", speed > delay_multiplier ? "_fast" : "");
        if (Dm.str(icon_state) != chair_icon)
            overlay_icon = chair_icon + "_overlay";

        icon_state = chair_icon;

        foreach (datum_stock_part_capacitor capacitor in Dm.each<datum_stock_part_capacitor>(component_parts))
            power_efficiency = Dm.num(capacitor.tier);
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:78
    public override object get_cell(atom_movable @interface = null, mob user = null) => power_cell;

    // tg: code/modules/vehicles/motorized_wheelchair.dm:81
    public override async DmTask<object> relaymove(mob_living user = null, object direction = null)
    {
        if (power_cell == null)
        {
            to_chat(user, span_warning(I18n.T("There seems to be no cell installed in [].", this)));
            canmove = FALSE;
            _addtimer(Dm.@new<datum_callback>(this, nameof(restore_canmove)), 2 * SECONDS, file: "code/modules/vehicles/motorized_wheelchair.dm", line: 85);
            return FALSE;
        }
        if (power_cell.charge < energy_usage / Dm.max(power_efficiency, 1))
        {
            to_chat(user, span_warning(I18n.T("The display on [] blinks 'Out of Power'.", this)));
            canmove = FALSE;
            _addtimer(Dm.@new<datum_callback>(this, nameof(restore_canmove)), 2 * SECONDS, file: "code/modules/vehicles/motorized_wheelchair.dm", line: 90);
            return FALSE;
        }
        return await base.relaymove(user, direction);
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:85  VARSET_CALLBACK(src, canmove, TRUE)
    [DmCallable]
    public virtual void restore_canmove() => canmove = TRUE;

    // tg: code/modules/vehicles/motorized_wheelchair.dm:94
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        if (power_cell == null || !Dm.truthy(panel_open))
            return await base.attack_hand(user, modifiers, __extra);
        to_chat(user, span_notice(I18n.T("You remove [] from [].", power_cell, this)));
        await user.put_in_hands(power_cell);
        power_cell = null;
        return null;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:101
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        object dot = await base.item_interaction(user, tool, modifiers, __extra);
        if (Dm.truthy(dot))
            return dot;

        if (!Dm.truthy(panel_open) || Dm.truthy(user.combat_mode))
            return NONE;

        if (tool is obj_item_stock_parts_power_store_cell new_cell)
        {
            if (power_cell != null)
            {
                to_chat(user, span_warning(I18n.T("There is a power cell already installed.")));
                return ITEM_INTERACT_BLOCKING;
            }

            await tool.forceMove(this);
            power_cell = new_cell;
            to_chat(user, span_notice(I18n.T("You install the [].", tool)));
            refresh_parts();
            return ITEM_INTERACT_SUCCESS;
        }

        if (tool is not obj_item_stock_parts)
            return NONE;

        var newstockpart = GLOB.stock_part_datums_per_object[tool.GetType()] as datum_stock_part;
        if (newstockpart == null)
            throw CRASH(Dm.text("No corresponding datum/stock_part for []", tool.GetType()), "code/modules/vehicles/motorized_wheelchair.dm", 125);

        bool replacement_occured = false;
        foreach (datum_stock_part oldstockpart in Dm.each<datum_stock_part>(component_parts))
        {
            System.Type type_to_check = null;
            foreach (object pathtype in Dm.each(required_parts))
            {
                if (ispath(oldstockpart.GetType(), (System.Type)pathtype))
                {
                    type_to_check = (System.Type)pathtype;
                    break;
                }
            }

            if (!istype(newstockpart, type_to_check) || !istype(oldstockpart, type_to_check) || Dm.num(newstockpart.tier) <= Dm.num(oldstockpart.tier))
                continue;

            // delete the part in the users hand and add the datum part to the component_list
            qdel(tool);
            Dm.append(ref component_parts, newstockpart);
            // create an new instance of the old datum stock part physical type & put it in the users hand
            var part = Dm.@new(oldstockpart.physical_object_type) as obj_item_stock_parts;
            await user.put_in_hands(part);
            Dm.remove(ref component_parts, oldstockpart);
            // user message
            user.visible_message(span_notice(I18n.T("[] replaces [] with [] in [].", user, oldstockpart.name(), newstockpart.name(), this)), span_notice(I18n.T("You replace [] with [].", oldstockpart.name(), newstockpart.name())));
            replacement_occured = true;
            break;
        }

        refresh_parts();
        return replacement_occured ? ITEM_INTERACT_SUCCESS : ITEM_INTERACT_BLOCKING;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:153
    public override async DmTask handle_deconstruct(float? disassembled = null)
    {
        await base.handle_deconstruct(disassembled);
        if (!Dm.truthy(disassembled))
            return;

        var drop = drop_location() as atom;
        Dm.@new<obj_item_stack_rods>(drop, 2);
        Dm.@new<obj_item_stack_sheet_iron>(drop, 6);
        foreach (datum_stock_part part in Dm.each<datum_stock_part>(component_parts))
            Dm.@new(part.physical_object_type, drop);
        if (power_cell != null)
        {
            await power_cell.forceMove(drop);
            power_cell = null;
        }
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:167
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        tool.play_tool_sound(this);
        panel_open = Dm.truthy(panel_open) ? FALSE : TRUE;
        bool open = Dm.truthy(panel_open);
        user.visible_message(span_notice(I18n.T("[] [] the maintenance panel on [].", user, open ? I18n.T("opens") : I18n.T("closes"), this)), span_notice(I18n.T("You [] the maintenance panel.", open ? I18n.T("open") : I18n.T("close"))));
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:173
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)) && Dm.truthy(panel_open))
            Dm.append(ref dot, I18n.T("There is a bomb under the maintenance panel."));
        bool close = Dm.truthy(in_range(user, this)) || isobserver(user);
        Dm.append(ref dot, I18n.T("There is a small screen on it, []", close ? (power_cell != null ? I18n.T("it reads:") : I18n.T("but it is dark.")) : I18n.T("but you can't see it from here.")));
        if (power_cell == null || !close)
            return dot;
        Dm.append(ref dot, I18n.T("Speed: []", speed));
        Dm.append(ref dot, I18n.T("Energy efficiency: []", power_efficiency));
        Dm.append(ref dot, I18n.T("Power: [] out of []", display_energy(power_cell.charge), display_energy(power_cell.maxcharge)));
        return dot;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:184
    public override async DmTask<object> Move(atom newloc = null, object direct = null, float? glide_size_override = null, float? update_dir = null)
    {
        object dot = await base.Move(newloc, direct, glide_size_override, update_dir);
        if (Dm.truthy(dot))
            return dot;
        if (!Dm.truthy(has_buckled_mobs()))
            return dot;
        foreach (mob_living guy in Dm.each<mob_living>(newloc?.contents))
        {
            if (!Dm.@in(guy, buckled_mobs))
                await Bump(guy);
        }
        return dot;
    }

    /// Detonate an armed explosive on this wheelchair
    // tg: code/modules/vehicles/motorized_wheelchair.dm:195
    public override void detonate_bomb()
    {
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)))
        {
            visible_message(span_boldwarning(I18n.T("[] explodes!!", this)));
            Waiting.NoSleep(explosion(this, devastation_range: -1, heavy_impact_range: 1, light_impact_range: 3, flash_range: 2, adminlog: FALSE));
        }
        base.detonate_bomb();
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:201
    public override async DmTask<object> Bump(atom bumped_atom = null)
    {
        object dot = await base.Bump(bumped_atom);
        // Here is the shitty emag functionality.
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)) && (isclosedturf(bumped_atom) || isliving(bumped_atom)))
        {
            detonate_bomb();
            return dot;
        }
        // If the speed is higher than delay_multiplier throw the person on the wheelchair away
        if (Dm.truthy(bumped_atom.density) && speed > delay_multiplier && Dm.truthy(has_buckled_mobs()))
        {
            var disabled = buckled_mobs[1] as mob_living;
            var throw_target = get_edge_target_turf(disabled, pick(GLOB.cardinals)) as atom;
            await unbuckle_mob(disabled);
            await disabled.throw_at(throw_target, 2, 3);
            await disabled.Knockdown(10 * SECONDS);
            await disabled.adjust_stamina_loss(40);
            if (bumped_atom is mob_living ramtarget)
            {
                throw_target = get_edge_target_turf(ramtarget, pick(GLOB.cardinals)) as atom;
                await ramtarget.throw_at(throw_target, 2, 3);
                await ramtarget.Knockdown(8 * SECONDS);
                await ramtarget.adjust_stamina_loss(35);
                visible_message(span_danger(I18n.T("[] crashes into [], sending [] and [] flying!", this, ramtarget, disabled, ramtarget)));
            }
            else
                visible_message(span_danger(I18n.T("[] crashes into [], sending [] flying!", this, bumped_atom, disabled)));
            playsound(this, Dm.resource("sound/effects/bang.ogg"), 50, 1);
        }
        return dot;
    }

    // tg: code/modules/vehicles/motorized_wheelchair.dm:226
    public override async DmTask<object> emag_act(mob user = null, obj_item_card_emag emag_card = null, params object[] __extra)
    {
        if (Dm.truthy(Dm.bitand(obj_flags, EMAGGED)))
            return FALSE;

        if (!Dm.truthy(panel_open))
        {
            balloon_alert(user, I18n.T("panel is closed!"));
            return FALSE;
        }

        if (bomb_attached == null)
            RegisterSignal(this, COMSIG_WHEELCHAIR_BELL_RANG, nameof(on_bell_rang));
        balloon_alert(user, I18n.T("bomb implanted...?"));
        visible_message(span_warning(I18n.T("A bomb appears in [], what the fuck?", this)));
        obj_flags = Dm.bitor(obj_flags, EMAGGED);
        return TRUE;
    }
}

///Version with slightly better components. Used by deathmatches.
// tg: code/modules/vehicles/motorized_wheelchair.dm:242
public partial class obj_vehicle_ridden_wheelchair_motorized_improved : obj_vehicle_ridden_wheelchair_motorized
{
    // tg: code/modules/vehicles/motorized_wheelchair.dm:244
    public override void add_component_parts()
    {
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_capacitor)]);
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_servo_tier2)]);
        Dm.append(ref component_parts, GLOB.stock_part_datums[typeof(datum_stock_part_servo)]);
        power_cell = Dm.@new<obj_item_stock_parts_power_store_cell_upgraded_plus>(this);
    }
}
