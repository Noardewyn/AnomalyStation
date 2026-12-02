// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/mecha/mecha_construction_paths.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// An exosuit is built in two stages on its chassis item: the limbs are attached in any order (the unordered chassis
// component), then the frame is wired, boarded, fitted with stock parts and plated step by step; each step shows its own
// sprite from mech_construction.dmi, and the last one turns the chassis into the exosuit.

/// Mecha construction
// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:2
public partial class datum_component_construction_mecha : datum_component_construction
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:25
    public override async DmTask spawn_result()
    {
        if (result == null)
            return;
        // Remove default mech power cell, as we replace it with a new one.
        obj_vehicle_sealed_mecha mech = Dm.@new(result, drop_location(), /* built_manually = */ TRUE) as obj_vehicle_sealed_mecha;
        obj_item_mecha_parts_chassis parent_chassis = parent as obj_item_mecha_parts_chassis;
        foreach (atom_movable content in Dm.each<atom_movable>(parent_chassis.contents))
            await content.forceMove(mech);
        mech.locate_parts();
        SSblackbox.record_feedback("tally", "mechas_created", 1, mech.name);
        ADD_TRAIT(mech, TRAIT_MECHA_CREATED_NORMALLY, REF(mech));
        qdel(parent);
        parent = null;
    }

    // Default proc to generate mech steps.
    // Override if the mech needs an entirely custom process (See HONK mech)
    // Otherwise override specific steps as needed (Ripley, Clarke, Phazon)
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:40
    public virtual DmList get_steps()
    {
        DmList all_steps = Dm.list();
        all_steps.Add(get_frame_steps());
        all_steps.Add(get_circuit_steps());
        all_steps.Add(get_circuit_weapon_steps());
        all_steps.Add(get_stockpart_steps());
        all_steps.Add(get_inner_plating_steps());
        all_steps.Add(get_outer_plating_steps());

        // If you don't set a construction icon state, one will automatically be assigned
        // based on the index of the step in the step list
        //
        // If you do set a custom icon state, it will not be overridden, but the state will still increment.
        //
        // You can use skip_state to prevent a step from increasing the index,
        // useful for steps which don't affect the mech's appearance at all
        // or for steps which have custom icon states that don't follow the normal pattern.
        int state = 0;
        foreach (DmList step_data in Dm.each<DmList>(all_steps))
        {
            if (Dm.truthy(step_data["skip_state"]))
                continue;

            if (!Dm.truthy(step_data["icon_state"]))
                step_data["icon_state"] = Dm.text("[][]", base_icon, state);
            state += 1;
        }

        return all_steps;
    }

    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:65
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        steps ??= get_steps();
        return await base.Initialize(__extra);
    }

    // Default proc for the first steps of mech construction.
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:84
    public virtual DmList get_frame_steps()
    {
        return Dm.list(
            Dm.list(
                Dm.kv("key", TOOL_WRENCH),
                Dm.kv("desc", I18n.T("The hydraulic systems can be connected with a <b>wrench</b>.")),
                Dm.kv("forward_message", I18n.T("connected the hydraulic systems"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_WRENCH),
                Dm.kv("desc", I18n.T("The hydraulic systems are connected, and can be activated with a <b>screwdriver</b>.")),
                Dm.kv("forward_message", I18n.T("activated the hydraulic systems")),
                Dm.kv("backward_message", I18n.T("disconnected the hydraulic systems"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stack_cable_coil)),
                Dm.kv("amount", 5),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The hydraulic systems are active, and the frame can be <b>wired</b>.")),
                Dm.kv("forward_message", I18n.T("added wiring")),
                Dm.kv("backward_message", I18n.T("deactivated the hydraulic systems"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_WIRECUTTER),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The wiring is added, and can be adjusted with <b>wirecutters</b>.")),
                Dm.kv("forward_message", I18n.T("adjusted wiring")),
                Dm.kv("backward_message", I18n.T("removed wiring"))
            )
        );
    }

    // Default proc for the circuit board steps of a mech.
    // Second set of steps by default.
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:118
    public virtual DmList get_circuit_steps()
    {
        return Dm.list(
            Dm.list(
                Dm.kv("key", circuit_control),
                Dm.kv("action", ITEM_DELETE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The wiring is adjusted, and the <b>central control module</b> slot has opened.")),
                Dm.kv("forward_message", I18n.T("added central control module")),
                Dm.kv("backward_message", I18n.T("disconnected wiring"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Central control module is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured central control module")),
                Dm.kv("backward_message", I18n.T("removed central control module"))
            ),
            Dm.list(
                Dm.kv("key", circuit_periph),
                Dm.kv("action", ITEM_DELETE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Central control module is secured, and the <b>peripheral control module</b> slot has opened.")),
                Dm.kv("forward_message", I18n.T("added peripheral control module")),
                Dm.kv("backward_message", I18n.T("unsecured central control module"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Peripheral control module is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured peripheral control module")),
                Dm.kv("backward_message", I18n.T("removed peripheral control module"))
            )
        );
    }

    // Default proc for weapon circuitboard steps
    // Used by combat mechs
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:156
    public virtual DmList get_circuit_weapon_steps()
    {
        if (circuit_weapon == null)
            return Dm.list();

        return Dm.list(
            Dm.list(
                Dm.kv("key", circuit_weapon),
                Dm.kv("action", ITEM_DELETE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Peripherals control module is secured, and the <b>weapon control module</b> slot has opened.")),
                Dm.kv("forward_message", I18n.T("added weapon control module")),
                Dm.kv("backward_message", I18n.T("unsecured peripheral control module"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Weapon control module is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured weapon control module")),
                Dm.kv("backward_message", I18n.T("removed weapon control module"))
            )
        );
    }

    // Default proc for stock part installation
    // Third set of steps by default
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:181
    public virtual DmList get_stockpart_steps()
    {
        string prevstep_text = circuit_weapon != null
            ? I18n.T("Weapon control module is secured, and the <b>scanning module</b> can be added.")
            : I18n.T("Peripherals control module is secured, and the <b>scanning module</b> can be added.");
        string backward_text = circuit_weapon != null ? I18n.T("unsecured weapon control module") : I18n.T("unsecured peripheral module");
        return Dm.list(
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_scanning_module)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", prevstep_text),
                Dm.kv("forward_message", I18n.T("added scanning module")),
                Dm.kv("backward_message", backward_text)
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Scanning module is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured scanning module")),
                Dm.kv("backward_message", I18n.T("removed scanning module"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_capacitor)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Scanning module is secured, the <b>capacitor</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added capacitor")),
                Dm.kv("backward_message", I18n.T("unscecured scanning module"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Capacitor is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured capacitor")),
                Dm.kv("backward_message", I18n.T("removed capacitor"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_servo)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Scanning module is secured, the <b>servo</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added servo")),
                Dm.kv("backward_message", I18n.T("unsecured capacitor"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Servo is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured servo")),
                Dm.kv("backward_message", I18n.T("removed servo"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_power_store_cell)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Servo is secured, and the <b>power cell</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added power cell")),
                Dm.kv("backward_message", I18n.T("unsecured servo"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("The power cell is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured power cell")),
                Dm.kv("backward_message", I18n.T("removed power cell"))
            )
        );
    }

    // Default proc for inner armor plating
    // Fourth set of steps by default
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:250
    public virtual DmList get_inner_plating_steps()
    {
        DmList first_step;
        object plating_name = Dm.initial(inner_plating, (atom p) => p.name);
        if (ispath(inner_plating, typeof(obj_item_stack_sheet)))
        {
            first_step = Dm.list(
                Dm.list(
                    Dm.kv("key", inner_plating),
                    Dm.kv("amount", inner_plating_amount),
                    Dm.kv("back_key", TOOL_SCREWDRIVER),
                    Dm.kv("desc", I18n.T("The power cell is secured, [] sheets of [] can be used as inner plating.", inner_plating_amount, plating_name)),
                    Dm.kv("forward_message", I18n.T("installed internal armor layer")),
                    Dm.kv("backward_message", I18n.T("unsecured power cell"))
                )
            );
        }
        else
        {
            first_step = Dm.list(
                Dm.list(
                    Dm.kv("key", inner_plating),
                    Dm.kv("action", ITEM_DELETE),
                    Dm.kv("back_key", TOOL_SCREWDRIVER),
                    Dm.kv("desc", I18n.T("The power cell is secured, [] can be used as inner plating.", plating_name)),
                    Dm.kv("forward_message", I18n.T("installed internal armor layer")),
                    Dm.kv("backward_message", I18n.T("unsecured power cell"))
                )
            );
        }

        first_step.Add(Dm.list(
            Dm.list(
                Dm.kv("key", TOOL_WRENCH),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Inner plating is installed, and can be <b>wrenched</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured internal armor layer")),
                Dm.kv("backward_message", I18n.T("pried off internal armor layer"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_WELDER),
                Dm.kv("back_key", TOOL_WRENCH),
                Dm.kv("desc", I18n.T("Inner plating is wrenched, and can be <b>welded</b>.")),
                Dm.kv("forward_message", I18n.T("welded internal armor layer")),
                Dm.kv("backward_message", I18n.T("unfastened internal armor layer"))
            )
        ));
        return first_step;
    }

    // Default proc for outer armor plating
    // Fifth set of steps by default
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:295
    public virtual DmList get_outer_plating_steps()
    {
        DmList first_step;
        object plating_name = Dm.initial(outer_plating, (atom p) => p.name);
        if (ispath(outer_plating, typeof(obj_item_stack_sheet)))
        {
            first_step = Dm.list(
                Dm.list(
                    Dm.kv("key", outer_plating),
                    Dm.kv("amount", outer_plating_amount),
                    Dm.kv("back_key", TOOL_WELDER),
                    Dm.kv("desc", I18n.T("Inner plating is welded, [] sheets of [] can be used as external armor.", outer_plating_amount, plating_name)),
                    Dm.kv("forward_message", I18n.T("installed external armor layer")),
                    Dm.kv("backward_message", I18n.T("cut off internal armor layer"))
                )
            );
        }
        else
        {
            first_step = Dm.list(
                Dm.list(
                    Dm.kv("key", outer_plating),
                    Dm.kv("action", ITEM_DELETE),
                    Dm.kv("back_key", TOOL_WELDER),
                    Dm.kv("desc", I18n.T("Inner plating is welded, [] can be used as external armor.", plating_name)),
                    Dm.kv("forward_message", I18n.T("installed external armor layer")),
                    Dm.kv("backward_message", I18n.T("cut off internal armor layer"))
                )
            );
        }

        first_step.Add(Dm.list(
            Dm.list(
                Dm.kv("key", TOOL_WRENCH),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("External armor is installed, and can be <b>wrenched</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured external armor layer")),
                Dm.kv("backward_message", I18n.T("pried off external armor layer"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_WELDER),
                Dm.kv("back_key", TOOL_WRENCH),
                Dm.kv("desc", I18n.T("External armor is wrenched, and can be <b>welded</b>.")),
                Dm.kv("forward_message", I18n.T("welded external armor layer")),
                Dm.kv("backward_message", I18n.T("unfastened external armor layer"))
            )
        ));
        return first_step;
    }

    /// Generic mech construction messages
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:339
    public override async DmTask<object> custom_action(obj_item I = null, mob_living user = null, object diff = null)
    {
        if (!Dm.truthy(await base.custom_action(I, user, diff)))
            return FALSE;

        DmList current_step = steps[index] as DmList;
        if (Dm.eq(diff, FORWARD) && Dm.truthy(current_step["forward_message"]))
        {
            user.balloon_alert_to_viewers(current_step["forward_message"]);
            DmList next_step = Dm.num(index) == steps.len ? null : steps[Dm.num(index) + 1] as DmList;
            if (next_step != null && Dm.truthy(next_step["desc"]))
                to_chat(user, span_smallnoticeital(next_step["desc"] as string));
        }

        else if (Dm.truthy(current_step["backward_message"]))
        {
            user.balloon_alert_to_viewers(current_step["backward_message"]);
            DmList last_step = Dm.num(index) <= 1 ? null : steps[Dm.num(index) - 1] as DmList;
            if (last_step != null && Dm.truthy(last_step["desc"]))
                to_chat(user, span_smallnoticeital(last_step["desc"] as string));
        }

        return TRUE;
    }
}

// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:72
public partial class datum_component_construction_unordered_mecha_chassis : datum_component_construction_unordered
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:70
    public override async DmTask<object> custom_action(obj_item I = null, mob_living user = null, object typepath = null)
    {
        object dot = await user.transferItemToLoc(I, parent);
        if (Dm.truthy(dot))
        {
            atom parent_atom = parent as atom;
            user.balloon_alert_to_viewers(I18n.T("connected []", I));
            parent_atom.add_overlay(I.icon_state + "+o");
            qdel(I);
        }
        return dot;
    }

    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:78
    public override async DmTask spawn_result()
    {
        atom parent_atom = parent as atom;
        parent_atom.icon = Dm.resource("icons/mob/rideables/mech_construction.dmi");
        parent_atom.set_density(TRUE);
        parent_atom.cut_overlays();
        await base.spawn_result();
    }
}

// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:367
public partial class datum_component_construction_mecha_ripley : datum_component_construction_mecha
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:380
    public override DmList get_outer_plating_steps()
    {
        // we yoink the first step of adding plating and modify the flavor a bit
        DmList first_step = base.get_outer_plating_steps()[1] as DmList;
        first_step["desc"] = I18n.T("Plating is welded, and 10 <b>rods</b> can be used to install the cockpit.");
        first_step["forward_message"] = I18n.T("installed cockpit");
        first_step["backward_message"] = I18n.T("cut off plating");

        // then we add our own second step for welding the cockpit in place
        return Dm.list(
            first_step,
            Dm.list(
                Dm.kv("key", TOOL_WELDER),
                Dm.kv("back_key", TOOL_WIRECUTTER),
                Dm.kv("desc", I18n.T("Cockpit wire screen is installed, and can be <b>welded</b>.")),
                Dm.kv("forward_message", I18n.T("welded cockpit")),
                Dm.kv("backward_message", I18n.T("cut off cockpit"))
            )
        );
    }
}

// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:411
public partial class datum_component_construction_mecha_gygax : datum_component_construction_mecha
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:426
    [SignalHandler]
    public override object action(datum source = null, obj_item used_atom = null, mob_living user = null)
    {
        // ASYNC: this never actually sleeps, it calls do_after with a time of 0.
        return Waiting.Detach(check_step(used_atom, user));
    }
}

// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:440
public partial class datum_component_construction_mecha_clarke : datum_component_construction_mecha
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:453
    public override DmList get_frame_steps()
    {
        return Dm.list(
            Dm.list(
                Dm.kv("key", typeof(obj_item_stack_conveyor)),
                Dm.kv("amount", 4),
                Dm.kv("desc", I18n.T("The treads can be added using 4 sheets of conveyor belts.")),
                Dm.kv("forward_message", I18n.T("added tread systems"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_WRENCH),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("The treads are installed, and the hydraulic systems can be connected with a <b>wrench</b>.")),
                Dm.kv("forward_message", I18n.T("connected the hydraulic systems")),
                Dm.kv("backward_message", I18n.T("removed tread systems"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_WRENCH),
                Dm.kv("desc", I18n.T("The hydraulic systems are connected, and can be activated with a <b>screwdriver</b>.")),
                Dm.kv("forward_message", I18n.T("activated hydraulic systems")),
                Dm.kv("backward_message", I18n.T("disconnected hydraulic systems"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stack_cable_coil)),
                Dm.kv("amount", 5),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The hydraulic systems are active, and the frame can be <b>wired</b>.")),
                Dm.kv("forward_message", I18n.T("added wiring")),
                Dm.kv("backward_message", I18n.T("deactivated hydraulic systems"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_WIRECUTTER),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The wiring is added, and can be adjusted with <b>wirecutters</b>.")),
                Dm.kv("forward_message", I18n.T("adjusted wiring")),
                Dm.kv("backward_message", I18n.T("removed wiring"))
            )
        );
    }
}

// The H.O.N.K.'s steps are its var block (the generated steps list): horns between each part.
// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:504
public partial class datum_component_construction_mecha_honker : datum_component_construction_mecha
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:604
    public override DmList get_steps() => steps;

    // HONK doesn't have any construction step icons, so we just set an icon once.
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:608
    public override void update_parent(object step_index = null)
    {
        if (Dm.num(step_index) == 1)
        {
            atom parent_atom = parent as atom;
            parent_atom.icon = Dm.resource("icons/mob/rideables/mech_construct.dmi");
            parent_atom.icon_state = "honker_chassis";
        }
        base.update_parent(step_index);
    }

    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:615
    public override async DmTask<object> custom_action(obj_item I = null, mob_living user = null, object diff = null)
    {
        if (I is obj_item_bikehorn)
        {
            playsound(parent as atom, Dm.resource("sound/items/bikehorn.ogg"), 50, TRUE);
            user.balloon_alert_to_hearers(I18n.T("*HONK*"));
            return TRUE;
        }

        return await base.custom_action(I, user, diff);
    }
}

// tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:661
public partial class datum_component_construction_mecha_phazon : datum_component_construction_mecha
{
    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:677
    public override async DmTask<object> custom_action(obj_item I = null, mob_living user = null, object diff = null)
    {
        if (!Dm.truthy(await base.custom_action(I, user, diff)))
            return FALSE;

        if (I is obj_item_assembly_signaler_anomaly && !istype(I, required_core))
        {
            to_chat(user, span_warning(I18n.T("The anomaly core socket only accepts \\a []!", Dm.initial(required_core, (atom p) => p.name))));
            return FALSE;
        }

        return TRUE;
    }

    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:687
    public override DmList get_stockpart_steps()
    {
        return Dm.list(
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_scanning_module)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Weapon control module is secured, and the <b>scanning module</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added scanning module")),
                Dm.kv("backward_message", I18n.T("unsecured weapon control module"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Scanning module is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured scanning module")),
                Dm.kv("backward_message", I18n.T("removed scanning module"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_capacitor)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Scanning module is secured, and the <b>capacitor</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added capacitor")),
                Dm.kv("backward_message", I18n.T("unsecured scanning module"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Capacitor is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured capacitor")),
                Dm.kv("backward_message", I18n.T("removed capacitor"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_servo)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Capacitor is secured, the <b>servo</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added servo")),
                Dm.kv("backward_message", I18n.T("unsecured capacitor"))
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("Servo is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured servo")),
                Dm.kv("backward_message", I18n.T("removed servo"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stack_ore_bluespace_crystal)),
                Dm.kv("amount", 1),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("Servo is secured, and the <b>bluespace crystal</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added bluespace crystal")),
                Dm.kv("backward_message", I18n.T("unsecured servo"))
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stack_cable_coil)),
                Dm.kv("amount", 5),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("The bluespace crystal is installed, and can be <b>wired</b> to the mech systems.")),
                Dm.kv("forward_message", I18n.T("connected bluespace crystal")),
                Dm.kv("backward_message", I18n.T("removed bluespace crystal")),
                Dm.kv("icon_state", "phazon19")
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_WIRECUTTER),
                Dm.kv("desc", I18n.T("The bluespace crystal is connected, and the system can be engaged with a <b>screwdriver</b>.")),
                Dm.kv("forward_message", I18n.T("engaded bluespace crystal")),
                Dm.kv("backward_message", I18n.T("disconnected bluespace crystal")),
                Dm.kv("icon_state", "phazon20")
            ),
            Dm.list(
                Dm.kv("key", typeof(obj_item_stock_parts_power_store_cell)),
                Dm.kv("action", ITEM_MOVE_INSIDE),
                Dm.kv("back_key", TOOL_SCREWDRIVER),
                Dm.kv("desc", I18n.T("The bluespace crystal is engaged, and the <b>power cell</b> can be added.")),
                Dm.kv("forward_message", I18n.T("added power cell")),
                Dm.kv("backward_message", I18n.T("disengaged bluespace crystal")),
                Dm.kv("icon_state", "phazon21")
            ),
            Dm.list(
                Dm.kv("key", TOOL_SCREWDRIVER),
                Dm.kv("back_key", TOOL_CROWBAR),
                Dm.kv("desc", I18n.T("The power cell is installed, and can be <b>screwed</b> into place.")),
                Dm.kv("forward_message", I18n.T("secured power cell")),
                Dm.kv("backward_message", I18n.T("removed power cell")),
                Dm.kv("icon_state", "phazon21")
            )
        );
    }

    // tg: code/modules/vehicles/mecha/mecha_construction_paths.dm:776
    public override DmList get_outer_plating_steps()
    {
        object core_name = Dm.initial(required_core, (atom p) => p.name);
        DmList all_steps = base.get_outer_plating_steps();
        all_steps.Add(Dm.list(
            Dm.list(
                Dm.kv("key", required_core),
                Dm.kv("action", ITEM_DELETE),
                Dm.kv("back_key", TOOL_WELDER),
                Dm.kv("desc", I18n.T("The external armor is welded, and the <b>[]</b> socket is open.", core_name)),
                Dm.kv("forward_message", I18n.T("inserted []", core_name)),
                Dm.kv("backward_message", I18n.T("cut off external armor")),
                Dm.kv("skip_state", TRUE)
            )
        ));
        return all_steps;
    }
}
