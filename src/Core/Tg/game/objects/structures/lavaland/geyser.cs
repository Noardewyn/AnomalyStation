// Translated from tgstation (snapshot 1d99bd7f): code/game/objects/structures/lavaland/geyser.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the geysers (Lavaland's cave generator places the random one) and the plunger. The var blocks are generated
// (D111).

///A lavaland geyser that spawns chems and can be mining scanned for points. Made to work with the plumbing pump to extract that sweet rare nectar
// tg: code/game/objects/structures/lavaland/geyser.dm:6
public partial class obj_structure_geyser : obj_structure
{
    // tg: code/game/objects/structures/lavaland/geyser.dm:29
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);

        Waiting.NoSleep(AddElement(typeof(datum_element_swabable), CELL_LINE_TABLE_NETHER, CELL_VIRUS_TABLE_GENERIC, 1, 5));

        create_reagents(max_volume, DRAINABLE);
        Waiting.NoSleep(((datum_reagents)reagents).add_reagent(reagent_id, max_volume));

        RegisterSignal(reagents as datum, COMSIG_REAGENTS_HOLDER_UPDATED, nameof(start_chemming));

        if (Dm.truthy(erupting_state))
            icon_state = (string)erupting_state;
        else
        {
            mutable_appearance I = (mutable_appearance)mutable_appearance(Dm.resource("icons/obj/mining_zones/terrain.dmi"), Dm.text("[]_soup", icon_state));
            I.color = mix_color_from_reagents(((datum_reagents)reagents).reagent_list);
            add_overlay(I);
        }
        return dot;
    }

    ///start making those CHHHHHEEEEEEMS. Called whenever chems are removed
    // tg: code/game/objects/structures/lavaland/geyser.dm:47
    public virtual void start_chemming(datum source = null)
    {
        UnregisterSignal(reagents as datum, COMSIG_REAGENTS_HOLDER_UPDATED);

        START_PROCESSING(SSplumbing, this); //Its main function is to be plumbed, so use SSplumbing
    }

    ///Add reagents until we are full
    // tg: code/game/objects/structures/lavaland/geyser.dm:55
    public override object process(object seconds_per_tick = null, params object[] __extra)
    {
        var holder = (datum_reagents)reagents;
        //create more
        if (Dm.num(holder.total_volume) <= Dm.num(holder.maximum_volume))
        {
            Waiting.NoSleep(holder.add_reagent(reagent_id, potency));
            return null;
        }

        //we're full
        RegisterSignal(holder, COMSIG_REAGENTS_HOLDER_UPDATED, nameof(start_chemming));
        return PROCESS_KILL;
    }

    // tg: code/game/objects/structures/lavaland/geyser.dm:65
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (tool is not obj_item_mining_scanner && tool is not obj_item_t_scanner_adv_mining_scanner)
        {
            playsound(this, SFX_INDUSTRIAL_SCAN, 20, TRUE, -2, TRUE, FALSE);
            return NONE; //this runs the plunger code
        }

        if (Dm.truthy(discovered))
        {
            to_chat(user, span_warning(I18n.T("This geyser has already been discovered!")));
            return ITEM_INTERACT_BLOCKING;
        }

        to_chat(user, span_notice(I18n.T("You discovered the geyser and mark it on the GPS system!")));
        playsound(this, Dm.resource("sound/machines/beep/twobeep_high.ogg"), 30);
        user.SEND_SIGNAL(COMSIG_LIVING_DISCOVERED_GEYSER, Dm.list(user, this));
        if (Dm.truthy(discovery_message))
            to_chat(user, discovery_message);

        discovered = TRUE;
        if (Dm.truthy(true_name))
            name = (string)true_name;

        await AddComponent(typeof(datum_component_gps), true_name); //put it on the gps so miners can mark it and chemists can profit off of it

        if (user.get_idcard() is obj_item_card_id card)
        {
            to_chat(user, span_notice(I18n.T("[] mining points have been paid out!", point_value)));
            card.registered_account.mining_points = Dm.num(card.registered_account.mining_points) + Dm.num(point_value);
        }
        return ITEM_INTERACT_SUCCESS;
    }
}

// tg: code/game/objects/structures/lavaland/geyser.dm:117
public partial class obj_structure_geyser_random : obj_structure_geyser
{
    // tg: code/game/objects/structures/lavaland/geyser.dm:119
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        reagent_id = (Type)get_random_reagent_id();

        true_name = Dm.text("[] geyser", Dm.initial(reagent_id, (datum_reagent p) => p.name));

        discovery_message = Dm.text("It's a []! How does any of this even work?", true_name); //it doesnt

        return base.Initialize(mapload, __extra);
    }
}

///A wearable tool that lets you empty plumbing machinery and some other stuff
// tg: code/game/objects/structures/lavaland/geyser.dm:129
public partial class obj_item_plunger : obj_item
{
    // tg: code/game/objects/structures/lavaland/geyser.dm:152
    public override async DmTask<object> attack_atom(atom attacked_atom = null, mob_living user = null, DmList modifiers = null, DmList attack_modifiers = null)
    {
        var attacked_obj = attacked_atom as obj;
        if (Dm.truthy(layer_mode))
        {
            attacked_obj?.SEND_SIGNAL(COMSIG_MOVABLE_CHANGE_DUCT_LAYER, Dm.list(attacked_obj, attacked_obj, target_layer));
            return await base.attack_atom(attacked_atom, user, modifiers, attack_modifiers);
        }
        else
        {
            if (attacked_obj == null || !Dm.truthy(await attacked_obj.plunger_act(this, user, reinforced)))
                return await base.attack_atom(attacked_atom, user, modifiers, attack_modifiers);
        }
        return null;
    }

    // tg: code/game/objects/structures/lavaland/geyser.dm:160
    public override object throw_impact(atom hit_atom = null, datum_thrownthing throwingdatum = null, params object[] __extra)
    {
        object dot = base.throw_impact(hit_atom, throwingdatum, __extra);
        if (!Dm.eq(throwingdatum?.target_zone, BODY_ZONE_HEAD))
            return dot;
        if (iscarbon(hit_atom))
        {
            var victim = (mob_living_carbon)hit_atom;
            if (Dm.truthy(Waiting.NoSleep(victim.equip_to_slot_if_possible(this, ITEM_SLOT_MASK, disable_warning: TRUE))))
                victim.visible_message(span_warning(I18n.T("The plunger slams into []'s face!", victim)), span_warning(I18n.T("The plunger suctions to your face!")));
        }
        return dot;
    }

    // tg: code/game/objects/structures/lavaland/geyser.dm:169
    public override async DmTask<object> attack_self(mob user = null, object modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_self(user, modifiers, __extra);

        layer_mode = Dm.truthy(layer_mode) ? FALSE : TRUE;

        if (!Dm.truthy(layer_mode))
        {
            icon_state = Dm.initial(this, (obj_item_plunger p) => p.icon_state);
            to_chat(user, span_notice(I18n.T("You set the plunger to 'Plunger Mode'.")));
        }
        else
        {
            icon_state = layer_mode_sprite;
            to_chat(user, span_notice(I18n.T("You set the plunger to 'Layer Mode'.")));
        }

        playsound(this, "sound/machines/click.ogg", 10, TRUE);
        return dot;
    }

    // tg: code/game/objects/structures/lavaland/geyser.dm:183
    public override async DmTask<object> click_alt(mob user = null, params object[] __extra)
    {
        object new_layer = await tgui_input_list(user, I18n.T("Select a layer"), I18n.T("Layer"), GLOB.plumbing_layers);
        if (new_layer == null || !Dm.truthy(await user.can_perform_action(this)))
            return CLICK_ACTION_BLOCKING;
        target_layer = Dm.num(GLOB.plumbing_layers[new_layer]);
        return CLICK_ACTION_SUCCESS;
    }
}
