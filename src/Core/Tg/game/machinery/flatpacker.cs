// Translated from tgstation (snapshot 1d99bd7f): code/game/machinery/flatpacker.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the flatpacker takes a machine board and the materials of its parts and packs them into a flatpack, which
// unpacks into the machine. The var block is generated (D111).
// DEVIATION(DV851): the window's board picture is the machine's icon and icon state, which the client draws from tg's sprite;
// tg sends a PNG the server renders (icon2base64), and the server reads no .dmi files.

// tg: code/game/machinery/flatpacker.dm:4
public partial class obj_machinery_flatpacker : obj_machinery
{
    ///Incremets an an value assosiated by an key in the list creating that value if nessassary
    // tg: code/game/machinery/flatpacker.dm:2  #define CREATE_AND_INCREMENT(L, I, increment)
    private static void CREATE_AND_INCREMENT(DmList L, object I, float increment)
    {
        if (!Dm.@in(I, L))
            L[I] = 0;
        L[I] = Dm.num(L[I]) + increment;
    }

    // tg: code/game/machinery/flatpacker.dm:33
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        register_context();

        materials = Dm.@new<datum_material_container>(
            this,
            SSmaterials.get_materials_by_flag(MATERIAL_SILO_STORED),
            0,
            MATCONTAINER_EXAMINE,
            Dm.named("container_signals", Dm.list(Dm.kv(COMSIG_MATCONTAINER_ITEM_CONSUMED, nameof(obj_machinery_flatpacker.AfterMaterialInsert))))
        );

        return base.Initialize(mapload, __extra);
    }

    // tg: code/game/machinery/flatpacker.dm:46
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref materials);
        QDEL_NULL(ref inserted_board);
        QDEL_LIST(flatpacked_components);
        return base.Destroy(force);
    }

    // tg: code/game/machinery/flatpacker.dm:52
    public override object add_context(atom source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        object dot = NONE;
        if (!QDELETED(inserted_board))
        {
            context[SCREENTIP_CONTEXT_CTRL_LMB] = "Eject board";

            if (held_item != null && Dm.@in(held_item.type, inserted_board.flatpack_components))
            {
                context[SCREENTIP_CONTEXT_LMB] = "Insert flatpack component";
                return CONTEXTUAL_SCREENTIP_SET;
            }

            dot = CONTEXTUAL_SCREENTIP_SET;
        }

        if (held_item != null)
        {
            if (held_item is obj_item_circuitboard_machine)
            {
                context[SCREENTIP_CONTEXT_LMB] = "Insert board";
                return CONTEXTUAL_SCREENTIP_SET;
            }
            else if (Dm.eq(held_item.tool_behaviour, TOOL_SCREWDRIVER))
            {
                context[SCREENTIP_CONTEXT_LMB] = Dm.text("[] panel", Dm.truthy(panel_open) ? "Close" : "Open");
                return CONTEXTUAL_SCREENTIP_SET;
            }
            else if (Dm.eq(held_item.tool_behaviour, TOOL_CROWBAR) && Dm.truthy(panel_open))
            {
                context[SCREENTIP_CONTEXT_LMB] = "Deconstruct";
                return CONTEXTUAL_SCREENTIP_SET;
            }
        }
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:74
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        object dot = null;
        Dm.append(ref dot, await base.examine(user, __extra));
        if (!Dm.truthy(in_range(user, this)) && !isobserver(user))
            return dot;

        Dm.append(ref dot, span_notice(I18n.T("The status display reads:")));
        Dm.append(ref dot, span_notice(I18n.T("Capable of packing up to <b>Tier []</b>.", max_part_tier)));
        Dm.append(ref dot, span_notice(I18n.T("Storing up to <b>[]</b> material units.", materials.max_amount)));
        Dm.append(ref dot, span_notice(I18n.T("Material consumption at <b>[]%</b>.", creation_efficiency * 100)));

        Dm.append(ref dot, span_notice(I18n.T("Its maintenance panel can be [] [].", EXAMINE_HINT("screwed"), Dm.truthy(panel_open) ? "close" : "open")));
        if (Dm.truthy(panel_open))
            Dm.append(ref dot, span_notice(I18n.T("It can be [] apart.", EXAMINE_HINT("pried"))));
        if (!QDELETED(inserted_board))
        {
            Dm.append(ref dot, span_notice(I18n.T("The board can be ejected via [].", EXAMINE_HINT("Ctrl Click"))));
            if (Dm.truthy(Dm.length(inserted_board.flatpack_components)))
            {
                DmList to_insert = null;
                foreach (object component in Dm.each(inserted_board.flatpack_components))
                {
                    float inserted = get_flatpack_component_count(component as Type);
                    object required = inserted_board.req_components[component];
                    if (Dm.eq(inserted, required))
                        continue;
                    LAZYADDASSOC(ref to_insert, get_flatpack_component_name(component as Type), Dm.text("[]/[]", inserted, required));
                }
                if (Dm.truthy(Dm.length(to_insert)))
                {
                    Dm.append(ref dot, span_warning(I18n.T("The following components must be inserted by hand before packaging:")));
                    foreach (object component_name in Dm.each(to_insert))
                        Dm.append(ref dot, span_warning(I18n.T("[]: [].", component_name, to_insert[component_name])));
                }
            }
        }
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:102
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        object dot = await base.update_overlays(__extra);

        if (!QDELETED(inserted_board))
            Dm.append(ref dot, mutable_appearance(icon, Dm.text("[]_c", base_icon_state)));
        return dot;
    }

    /**
     * Returns the name of this component. Vending canistors & maybe other types in the future require special parsing
     *
     * Arguments
     * * obj/item/component - the component typepath we are trying to get the name
     */
    // tg: code/game/machinery/flatpacker.dm:114
    private object get_flatpack_component_name(Type component = null)
    {
        if (Dm.truthy(ispath(component, typeof(obj_item_vending_refill))))
            return Dm.text("\\improper [] restocking unit", Dm.initial(component, (obj_item_vending_refill p) => p.machine_name));

        return Dm.initial(component, (obj_item p) => p.name);
    }

    /**
     * Returns count of inserted flatpack component parts
     *
     * Arguments
     * * obj/item/type - the component type we are trying to count
     */
    // tg: code/game/machinery/flatpacker.dm:130
    private float get_flatpack_component_count(Type type = null)
    {
        float dot = 0;
        foreach (obj_item test in Dm.each_cast<obj_item>(flatpacked_components))
        {
            if (test.type == type)
                dot += 1;
        }
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:138
    public override async DmTask<object> Exited(atom_movable gone = null, object direction = null)
    {
        object dot = await base.Exited(gone, direction);
        if (gone == inserted_board)
        {
            inserted_board = null;
            needed_mats.Cut();
            print_tier = 1;
            update_appearance(UPDATE_OVERLAYS);
        }
        if (Dm.@in(gone, flatpacked_components))
            Dm.remove(ref flatpacked_components, gone);
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:148
    public override async DmTask<object> RefreshParts()
    {
        object dot = await base.RefreshParts();

        float mat_capacity = 0;
        foreach (datum_stock_part_matter_bin new_matter_bin in Dm.each<datum_stock_part_matter_bin>(component_parts))
            mat_capacity += Dm.num(new_matter_bin.tier) * 25 * SHEET_MATERIAL_AMOUNT;
        materials.max_amount = mat_capacity;

        datum_stock_part_servo servo = Dm.locate<datum_stock_part_servo>(component_parts);
        max_part_tier = Dm.num(servo.tier);
        flatpack_time = Dm.initial(GetType(), (obj_machinery_flatpacker p) => p.flatpack_time) - Dm.num(servo.tier) / 2; // T4 = 2 seconds off
        float efficiency = Dm.initial(GetType(), (obj_machinery_flatpacker p) => p.creation_efficiency);
        foreach (datum_stock_part_micro_laser laser in Dm.each<datum_stock_part_micro_laser>(component_parts))
            efficiency -= Dm.num(laser.tier) * 0.2f;
        creation_efficiency = max(1.2f, round(efficiency, 0.1f));
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:164
    [SignalHandler]
    public virtual void AfterMaterialInsert(object container = null, obj_item item_inserted = null, object last_inserted_id = null, object mats_consumed = null, object amount_inserted = null, atom context = null)
    {
        //we use initial(active_power_usage) because higher tier parts will have higher active usage but we have no benefit from it
        if (Dm.truthy(Waiting.NoSleep(directly_use_energy(ROUND_UP((Dm.num(amount_inserted) / (MAX_STACK_SIZE * SHEET_MATERIAL_AMOUNT)) * 0.4f * Dm.initial(GetType(), (obj_machinery m) => m.active_power_usage))))))
        {
            flick_overlay_view(mutable_appearance(Dm.resource("icons/obj/machines/lathes.dmi"), "flatpacker_bar"), 1 * SECONDS);

            datum_material highest_mat_ref = null;
            float highest_mat = 0;
            foreach (datum_material mat in Dm.each_cast<datum_material>(mats_consumed))
            {
                float present_mat = Dm.num(((DmList)mats_consumed)[mat]);
                if (present_mat > highest_mat)
                {
                    highest_mat = present_mat;
                    highest_mat_ref = mat;
                }
            }

            flick_overlay_view(material_insertion_animation(highest_mat_ref), 1 * SECONDS);
        }
    }

    /**
     * Attempts to find the total material cost of a typepath (including our creation efficiency), modifying a list
     * The list is modified as an assoc list: Material datum typepath = Cost
     * If the type is found on a techweb, uses material costs from there
     * Otherwise, the typepath is created in nullspace and fetches materials from the initialized one, then deleted.
     *
     * Args:
     * * part_type - Typepath of the item we are trying to find the costs of
     * * costs - Assoc list we modify and return
     * * count - the number of parts to compute the cost of
     */
    // tg: code/game/machinery/flatpacker.dm:192
    private async DmTask<DmList> analyze_cost(object part_type = null, DmList costs = null, object count = null)
    {
        object comp_type = part_type;
        if (Dm.truthy(ispath(part_type, typeof(datum_stock_part))))
        {
            comp_type = Dm.initial((Type)part_type, (datum_stock_part p) => p.physical_object_type);
            float tier = Dm.num(Dm.initial((Type)part_type, (datum_stock_part p) => p.tier));
            if (tier > print_tier)
                print_tier = tier;
        }

        var item_design = SSresearch.techweb_designs[LAZYACCESS(SSresearch.item_to_design[comp_type], 1)] as datum_design;
        DmList mat_list;
        obj_item null_comp = null;
        if (item_design != null)
            mat_list = item_design.materials;
        else
        {
            var part = GLOB.stock_part_datums_per_object[comp_type] as datum_stock_part;
            if (part != null)
                mat_list = part.physical_object_reference.custom_materials;
            else
            {
                null_comp = await Dm.new_async((Type)comp_type) as obj_item;
                mat_list = null_comp.custom_materials;
            }
        }

        foreach ((object required_material, object required_amount) in Dm.pairs(mat_list))
            CREATE_AND_INCREMENT(costs, ((datum)required_material).type, Dm.num(required_amount) * Dm.num(count));

        if (null_comp != null)
            qdel(null_comp);
        return costs;
    }

    // tg: code/game/machinery/flatpacker.dm:222
    public override async DmTask<object> base_item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null)
    {
        obj_item attacking_item = tool;
        if (Dm.truthy(Dm.bitand(attacking_item.flags_1, HOLOGRAM_1)))
            return ITEM_INTERACT_SKIP_TO_ATTACK;

        if (attacking_item is obj_item_circuitboard_machine)
        {
            if (Dm.truthy(busy))
            {
                balloon_alert(user, I18n.T("busy!"));
                return ITEM_INTERACT_BLOCKING;
            }
            if (!Dm.truthy(await user.transferItemToLoc(attacking_item, this)))
                return ITEM_INTERACT_BLOCKING;

            // If insertion was successful and there's already a diskette in the console, eject the old one.
            if (inserted_board != null)
                await inserted_board.forceMove(drop_location() as atom);
            inserted_board = attacking_item as obj_item_circuitboard_machine;

            //compute the needed mats from its stock parts
            foreach ((object required_component, object required_amount) in Dm.pairs(inserted_board.req_components))
            {
                //these don't count to the final cost as they have to inserted manually
                if (Dm.@in(required_component, inserted_board.flatpack_components))
                    continue;
                needed_mats = await analyze_cost(required_component, needed_mats, required_amount);
            }

            // 5 sheets of iron and 5 of cable coil
            CREATE_AND_INCREMENT(needed_mats, typeof(datum_material_iron), (SHEET_MATERIAL_AMOUNT * 5 + (SHEET_MATERIAL_AMOUNT / 20f)));
            CREATE_AND_INCREMENT(needed_mats, typeof(datum_material_glass), (SHEET_MATERIAL_AMOUNT / 20f));

            update_appearance(UPDATE_OVERLAYS);
            return ITEM_INTERACT_SUCCESS;
        }
        else if (!QDELETED(inserted_board) && Dm.@in(attacking_item.type, inserted_board.flatpack_components))
        {
            if (Dm.eq(get_flatpack_component_count(attacking_item.type), inserted_board.req_components[attacking_item.type]))
            {
                balloon_alert(user, I18n.T("max count reached!"));
                return ITEM_INTERACT_BLOCKING;
            }

            if (!Dm.truthy(await user.transferItemToLoc(attacking_item, this)))
            {
                to_chat(user, span_warning(I18n.T("[] is stuck in hand!", attacking_item)));
                return ITEM_INTERACT_BLOCKING;
            }

            LAZYADD(ref flatpacked_components, attacking_item);
            return ITEM_INTERACT_SUCCESS;
        }

        return await base.base_item_interaction(user, tool, modifiers);
    }

    // tg: code/game/machinery/flatpacker.dm:264
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        object dot = await base.update_icon_state(__extra);
        icon_state = Dm.truthy(panel_open) ? Dm.text("[]_o", base_icon_state) : (string)base_icon_state;
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:268
    public override async DmTask<object> screwdriver_act(mob_living user = null, obj_item tool = null)
    {
        return default_deconstruction_screwdriver(user, tool);
    }

    // tg: code/game/machinery/flatpacker.dm:271
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        return await default_deconstruction_crowbar(user, tool);
    }

    // tg: code/game/machinery/flatpacker.dm:274
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (!Dm.truthy(ui))
        {
            ui = Dm.@new<datum_tgui>(user, this, "Flatpacker");
            await ui.open();
        }
        return null;
    }

    // tg: code/game/machinery/flatpacker.dm:280
    public override async DmTask<object> ui_assets(mob user = null)
    {
        // list(get_asset_datum(/datum/asset/spritesheet_batched/sheetmaterials), get_asset_datum(/datum/asset/spritesheet_batched/research_designs)):
        // the asset transport is the client's (DV44); the Flatpacker window draws the sheets and the board's machine from its own copy
        // of tg's .dmi files.
        return Dm.list();
    }

    // tg: code/game/machinery/flatpacker.dm:286
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        return await materials.ui_static_data();
    }

    // tg: code/game/machinery/flatpacker.dm:289
    public override async DmTask<object> ui_data(mob user = null)
    {
        DmList dot = Dm.list();

        dot["materials"] = await materials.ui_data();
        dot["busy"] = busy;

        DmList design = null;
        if (!QDELETED(inserted_board))
        {
            DmList cost_mats = Dm.list();
            foreach (Type mat_type in Dm.each_cast<Type>(needed_mats))
            {
                DmList new_entry = Dm.list();
                new_entry["name"] = Dm.initial(mat_type, (datum_material p) => p.name);
                new_entry["amount"] = OPTIMAL_COST(Dm.num(needed_mats[mat_type]) * creation_efficiency);
                Dm.append(ref cost_mats, Dm.list(new_entry));
            }

            Type build = Dm.initial(inserted_board.GetType(), (obj_item_circuitboard p) => p.build_path);

            object disableReason = "";
            if (print_tier > max_part_tier)
                disableReason = "This design is too advanced for this machine. ";
            else if (!await materials.has_materials(needed_mats, creation_efficiency))
                disableReason = "Not enough materials. ";
            else
            {
                foreach (object component in Dm.each(inserted_board.flatpack_components))
                {
                    float diff = Dm.num(inserted_board.req_components[component]) - get_flatpack_component_count(component as Type);
                    if (diff != 0)
                    {
                        disableReason = Dm.text("Please insert [] []", diff, get_flatpack_component_name(component as Type));
                        break;
                    }
                }
            }
            design = Dm.list(
                Dm.kv("name", build != null ? Dm.initial(build, (atom p) => p.name) : null),
                Dm.kv("requiredMaterials", cost_mats),
                // DEVIATION(DV851): tg's icon2base64(icon(initial(build.icon), initial(build.icon_state), frame = 1))
                Dm.kv("icon", build != null ? Dm.text("[]", Dm.initial(build, (atom p) => p.icon)) : null),
                Dm.kv("icon_state", build != null ? Dm.initial(build, (atom p) => p.icon_state) : null),
                Dm.kv("disableReason", disableReason)
            );
        }
        dot["design"] = design;
        return dot;
    }

    // tg: code/game/machinery/flatpacker.dm:325
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        if (Dm.truthy(dot))
            return dot;

        switch (action as string)
        {
            case "build":
                if (Dm.truthy(busy))
                    return dot;

                if (QDELETED(inserted_board))
                    return dot;
                if (print_tier > max_part_tier)
                {
                    await say(I18n.T("Design too complex."));
                    return dot;
                }
                foreach (object component in Dm.each(inserted_board.flatpack_components))
                {
                    if (!Dm.eq(inserted_board.req_components[component], get_flatpack_component_count(component as Type)))
                    {
                        await say(I18n.T("Not enough [].", get_flatpack_component_name(component as Type)));
                        return dot;
                    }
                }
                if (!await materials.has_materials(needed_mats, creation_efficiency))
                {
                    await say(I18n.T("Not enough materials to begin production."));
                    return dot;
                }
                playsound(this, Dm.resource("sound/items/tools/rped.ogg"), 50, TRUE);

                busy = TRUE;
                flick_overlay_view(mutable_appearance(Dm.resource("icons/obj/machines/lathes.dmi"), "flatpacker_bar"), flatpack_time);
                _addtimer(Dm.@new<datum_callback>(this, nameof(finish_build), inserted_board), flatpack_time, file: "code/game/machinery/flatpacker.dm", line: 351);
                return TRUE;

            case "ejectBoard":
                await try_put_in_hand(inserted_board, ui.user as mob_living);
                return TRUE;

            case "eject":
            {
                datum_material material = Dm.locate_ref(@params["ref"]) as datum_material;
                if (material == null)
                    return dot;

                object amount = @params["amount"];
                if (amount == null)
                    return dot;

                amount = text2num(amount);
                if (amount == null)
                    return dot;

                //we use initial(active_power_usage) because higher tier parts will have higher active usage but we have no benefit from it
                if (!Dm.truthy(await directly_use_energy(ROUND_UP((Dm.num(amount) / MAX_STACK_SIZE) * 0.4f * Dm.initial(GetType(), (obj_machinery m) => m.active_power_usage)))))
                {
                    await say(I18n.T("No power to dispense sheets"));
                    return dot;
                }

                await materials.retrieve_stack(amount, material);
                return TRUE;
            }
        }
        return dot;
    }

    /**
     * Turns the supplied board into a flatpack, and sets the machine as not busy
     * Arguments
     *
     * * board - the board to put inside the flatpack
     */
    // tg: code/game/machinery/flatpacker.dm:385
    public virtual async DmTask finish_build(obj_item_circuitboard_machine board = null)
    {
        busy = FALSE;

        await materials.use_materials(needed_mats, creation_efficiency);
        var box = await Dm.new_async<obj_item_flatpack>(drop_location(), board);
        foreach (obj_item component in Dm.each_cast<obj_item>(flatpacked_components))
            await component.forceMove(box);

        SStgui.update_uis(this);
    }

    // tg: code/game/machinery/flatpacker.dm:397
    public override async DmTask<object> click_ctrl(mob user = null)
    {
        if (QDELETED(inserted_board) || Dm.truthy(busy))
            return CLICK_ACTION_BLOCKING;

        await try_put_in_hand(inserted_board, user as mob_living);
        object drop = drop_location();
        foreach (obj_item component in Dm.each_cast<obj_item>(flatpacked_components))
            await component.forceMove(drop as atom);

        return CLICK_ACTION_SUCCESS;
    }
}
