// Translated from tgstation (snapshot 1d99bd7f): code/modules/vehicles/wheelchair.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the hand-driven wheelchair (its speed from the rider's usable hands, in riding_vehicle.cs), the gold one, the
// folded wheelchair item, and the desk bell and the TTV that can be attached to one. The var blocks are generated (D111).

// tg: code/modules/vehicles/wheelchair.dm:1
public partial class obj_vehicle_ridden_wheelchair : obj_vehicle_ridden
{
    // tg: code/modules/vehicles/wheelchair.dm:34
    public override void generate_actions()
    {
        base.generate_actions();
        if (bell_attached == null)
            return;
        initialize_controller_action_type(typeof(datum_action_vehicle_ridden_wheelchair_bell), VEHICLE_CONTROL_DRIVE);
    }

    // tg: code/modules/vehicles/wheelchair.dm:40
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        make_ridable();
        ADD_TRAIT(this, TRAIT_NO_IMMOBILIZE, INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_simple_rotation))); //Since it's technically a chair I want it to have chair properties
        Waiting.NoSleep(AddElement(typeof(datum_element_noisy_movement), Dm.named("volume", 75)));
        return dot;
    }

    // tg: code/modules/vehicles/wheelchair.dm:47
    public override async DmTask handle_deconstruct(float? disassembled = null)
    {
        remove_bell();
        remove_bomb();
        Dm.@new<obj_item_stack_rods>(drop_location(), Dm.truthy(disassembled) ? 6 : 1);
        Dm.@new<obj_item_stack_sheet_iron>(drop_location(), Dm.truthy(disassembled) ? 4 : 1);
        await base.handle_deconstruct(disassembled);
    }

    // tg: code/modules/vehicles/wheelchair.dm:54
    public override async DmTask post_buckle_mob(mob_living user = null)
    {
        await base.post_buckle_mob(user);
        update_appearance();
    }

    // tg: code/modules/vehicles/wheelchair.dm:58
    public override async DmTask post_unbuckle_mob(mob_living unbuckled_mob = null)
    {
        await base.post_unbuckle_mob(unbuckled_mob);
        update_appearance();
    }

    /// When you ring your bell and are armed try to explode
    // tg: code/modules/vehicles/wheelchair.dm:63
    [SignalHandler]
    public virtual void on_bell_rang(obj source = null, mob user = null)
    {
        if (prob(80))
            return;
        if (bomb_attached != null)
            bomb_attached.add_hiddenprint(user);
        detonate_bomb();
    }

    //Attackby should stop it attacking the wheelchair after moving away during decon
    // tg: code/modules/vehicles/wheelchair.dm:71
    public override async DmTask<object> wrench_act(mob_living user = null, obj_item tool = null)
    {
        await base.wrench_act(user, tool);
        balloon_alert(user, I18n.T("disassembling"));
        if (!Dm.truthy(await tool.use_tool(this, user, 4 * SECONDS, volume: 50)))
            return ITEM_INTERACT_SUCCESS;
        to_chat(user, span_notice(I18n.T("You detach the wheels and deconstruct the chair.")));
        await deconstruct(disassembled: TRUE);
        qdel(this);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/vehicles/wheelchair.dm:81
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (Dm.truthy(has_buckled_mobs()))
        {
            var wheel_overlay = mutable_appearance(icon, overlay_icon, ABOVE_MOB_LAYER, this, appearance_flags: KEEP_APART) as mutable_appearance;
            wheel_overlay = color_atom_overlay(wheel_overlay) as mutable_appearance;
            Dm.append(ref dot, wheel_overlay);
        }
        if (bell_attached != null)
            Dm.append(ref dot, "wheelchair_bell");
        if (bomb_attached != null)
            Dm.append(ref dot, mutable_appearance(icon, Dm.text("[][][]", ttv_icon, bomb_attached.tank_two != null ? "l" : "", bomb_attached.tank_one != null ? "r" : ""), ABOVE_MOB_LAYER));
        return dot;
    }

    /// Detonate an armed explosive on this wheelchair
    // tg: code/modules/vehicles/wheelchair.dm:93
    public virtual void detonate_bomb()
    {
        if (bomb_attached != null)
            Waiting.NoSleep(bomb_attached.toggle_valve());
    }

    /// I assign the ridable element in this so i don't have to fuss with hand wheelchairs and motor wheelchairs having different subtypes
    // tg: code/modules/vehicles/wheelchair.dm:97
    public virtual void make_ridable()
    {
        Waiting.NoSleep(AddElement(typeof(datum_element_ridable), typeof(datum_component_riding_vehicle_wheelchair_hand)));
    }

    //Lets you collapse wheelchair
    // tg: code/modules/vehicles/wheelchair.dm:100
    public override async DmTask<object> mouse_drop_dragged(atom over_object = null, mob user = null, object src_location = null, object over_location = null, object @params = null)
    {
        if (over_object != user || foldabletype == null || !ishuman(user))
            return FALSE;
        if (Dm.truthy(has_buckled_mobs()))
            return FALSE;
        remove_bell();
        remove_bomb();
        user.visible_message(span_notice(I18n.T("[] collapses [].", user, this)), span_notice(I18n.T("You collapse [].", this)));
        var wheelchair_folded = Dm.@new(foldabletype, get_turf(this)) as obj_item;
        await user.put_in_hands(wheelchair_folded);
        qdel(this);
        return null;
    }

    /// Attaches bell to the wheelchair
    // tg: code/modules/vehicles/wheelchair.dm:113
    public virtual void attach_bell(obj_structure_desk_bell bell = null)
    {
        bell_attached = bell;
        Waiting.NoSleep(bell.forceMove(this));
        generate_actions();
        update_appearance();
    }

    /// Attaches TTV to the wheelchair
    // tg: code/modules/vehicles/wheelchair.dm:120
    public virtual void attach_bomb(obj_item_transfer_valve bomb = null)
    {
        if (!Dm.truthy(Dm.bitand(obj_flags, EMAGGED)))
            RegisterSignal(this, COMSIG_WHEELCHAIR_BELL_RANG, nameof(on_bell_rang));
        bomb_attached = bomb;
        Waiting.NoSleep(bomb.forceMove(this));
        update_appearance();
    }

    // tg: code/modules/vehicles/wheelchair.dm:127
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (bell_attached != null)
            Dm.append(ref dot, span_notice(I18n.T("There is \\a [] attached to the handle.", bell_attached)));
        if (bomb_attached != null)
            Dm.append(ref dot, span_warning(I18n.T("There are a pair of gas tanks attached to the frame.")));
        return dot;
    }

    // tg: code/modules/vehicles/wheelchair.dm:134
    public virtual void remove_bell()
    {
        if (bell_attached == null)
            return;
        Waiting.NoSleep(bell_attached.forceMove(get_turf(this)));
        visible_message(span_notice(I18n.T("[] falls off!", bell_attached)));
        bell_attached = null;
        update_appearance();
    }

    // tg: code/modules/vehicles/wheelchair.dm:142
    public virtual void remove_bomb()
    {
        if (bomb_attached == null)
            return;
        Waiting.NoSleep(bomb_attached.forceMove(get_turf(this)));
        visible_message(span_notice(I18n.T("[] falls off!", bomb_attached)));
        bomb_attached = null;
        update_appearance();
    }
}

/// Handheld wheelchair item
// tg: code/modules/vehicles/wheelchair.dm:162
public partial class obj_item_wheelchair : obj_item
{
    /// Deploys wheelchair vehicle on in-hand use
    // tg: code/modules/vehicles/wheelchair.dm:177
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        deploy_wheelchair(user, user.loc);
        return null;
    }

    // tg: code/modules/vehicles/wheelchair.dm:180
    public override async DmTask<object> interact_with_atom(atom interacting_with = null, mob_living user = null, DmList modifiers = null)
    {
        if (isopenturf(interacting_with))
        {
            deploy_wheelchair(user, interacting_with);
            return ITEM_INTERACT_SUCCESS;
        }
        return NONE;
    }

    // tg: code/modules/vehicles/wheelchair.dm:186
    public virtual void deploy_wheelchair(mob user = null, atom location = null)
    {
        var wheelchair_unfolded = Dm.@new(unfolded_type, location) as obj_vehicle_ridden_wheelchair;
        wheelchair_unfolded.add_fingerprint(user);
        qdel(this);
    }
}
