// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/gags_recolorable.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a spray can used on a GAGS item opens the colour menu (GreyscaleModifyMenu) for its configurations; applying it
// spends a charge and recolours the item, which the client draws from the new colours (the GAGS icon name, DV19).

///An element that lets players recolor the item through the greyscale menu with the help of a spraycan.
// tg: code/datums/elements/gags_recolorable.dm:2
public partial class datum_element_gags_recolorable : datum_element
{
    // tg: code/datums/elements/gags_recolorable.dm:4
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isatom(target))
            return ELEMENT_INCOMPATIBLE;
        RegisterSignal(target, COMSIG_ATOM_ITEM_INTERACTION, nameof(on_item_interaction));
        RegisterSignal(target, COMSIG_ATOM_EXAMINE_MORE, nameof(on_examine));
        return dot;
    }

    // tg: code/datums/elements/gags_recolorable.dm:11
    [SignalHandler]
    public virtual void on_examine(atom source = null, mob user = null, DmList examine_text = null)
    {
        Dm.append(ref examine_text, span_notice(I18n.T("Now utilising PPP recolouring technology, capable of absorbing paint and pigments for changing its colours!")));
    }

    // tg: code/datums/elements/gags_recolorable.dm:15
    [SignalHandler]
    public virtual object on_item_interaction(atom_movable source = null, mob_living user = null, obj_item item = null, DmList modifiers = null)
    {
        obj_item_toy_crayon_spraycan can = item as obj_item_toy_crayon_spraycan;
        if (can == null)
            return NONE;

        if (Dm.truthy(can.is_capped))
        {
            user.balloon_alert(user, I18n.T("take the cap off first!"));
            return ITEM_INTERACT_BLOCKING;
        }
        if (Dm.truthy(can.check_empty()))
        {
            user.balloon_alert(user, I18n.T("empty!"));
            return ITEM_INTERACT_BLOCKING;
        }

        Waiting.Detach(open_ui(user, can, source)); // INVOKE_ASYNC
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/datums/elements/gags_recolorable.dm:31
    public virtual async DmTask open_ui(mob user = null, obj_item_toy_crayon_spraycan can = null, atom target = null)
    {
        DmList allowed_configs = Dm.list();
        object config = Dm.initial(target, nameof(atom.greyscale_config));
        if (!Dm.truthy(config))
            return;
        Dm.append(ref allowed_configs, Dm.text("[]", config));
        if (isitem(target))
        {
            obj_item item = target as obj_item;
            if (Dm.truthy(Dm.initial(item, nameof(obj_item.greyscale_config_worn))))
                Dm.append(ref allowed_configs, Dm.text("[]", Dm.initial(item, nameof(obj_item.greyscale_config_worn))));
            if (Dm.truthy(Dm.initial(item, nameof(obj_item.greyscale_config_inhand_left))))
                Dm.append(ref allowed_configs, Dm.text("[]", Dm.initial(item, nameof(obj_item.greyscale_config_inhand_left))));
            if (Dm.truthy(Dm.initial(item, nameof(obj_item.greyscale_config_inhand_right))))
                Dm.append(ref allowed_configs, Dm.text("[]", Dm.initial(item, nameof(obj_item.greyscale_config_inhand_right))));
        }

        // target::post_init_icon_state || target::icon_state: the type's own values
        object initial_icon_state = Dm.initial(target, nameof(atom.post_init_icon_state));
        var menu = Dm.@new<datum_greyscale_modify_menu_spray_paint>(
            target, user, allowed_configs, Dm.@new<datum_callback>(this, nameof(recolor), user, can, target),
            Dm.truthy(initial_icon_state) ? initial_icon_state : Dm.initial(target, nameof(atom.icon_state)), // starting_icon_state
            Dm.initial(target, nameof(atom.greyscale_config)), // starting_config
            target.greyscale_colors, // starting_colors
            can); // used_spraycan
        await menu.ui_interact(user);
    }

    // tg: code/datums/elements/gags_recolorable.dm:55
    public virtual async DmTask recolor(mob user = null, obj_item_toy_crayon_spraycan can = null, atom target = null, datum_greyscale_modify_menu menu = null)
    {
        if (Dm.truthy(can.is_capped) || Dm.truthy(can.check_empty(user)))
        {
            menu.ui_close();
            return;
        }

        await can.use_charges();
        if (Dm.truthy(can.pre_noise))
        {
            target.audible_message(span_hear(I18n.T("You hear spraying.")));
            playsound(target.loc, Dm.resource("sound/effects/spray.ogg"), 5, TRUE, 5);
        }

        await target.set_greyscale(menu.split_colors);
    }
}
