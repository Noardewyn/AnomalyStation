// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/redirect_attack_hand_from_turf.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a light switch or a fire alarm takes the empty-handed clicks on the wall it is drawn on (the turf its pixel
// offset puts it over), and an airlock or a morgue door the clicks on its own floor. The var block is generated.

/// Will redirect touching the turf it is on with your hand to the attack_hand of the parent object.
// tg: code/datums/components/redirect_attack_hand_from_turf.dm:2
public partial class datum_component_redirect_attack_hand_from_turf : datum_component
{
    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:17
    [DmParams("adjust_for_pixel_shift", "screentip_texts", "interact_check")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object adjust_for_pixel_shift = Dm.arg(__extra, 0) ?? TRUE;
        DmList screentip_texts = Dm.arg<DmList>(__extra, 1);
        datum_callback interact_check = Dm.arg<datum_callback>(__extra, 2);
        object dot = await base.Initialize(Dm.forward(__extra, adjust_for_pixel_shift, screentip_texts, interact_check));

        if (!ismovable(parent))
            return COMPONENT_INCOMPATIBLE;

        this.adjust_for_pixel_shift = adjust_for_pixel_shift;
        this.screentip_texts = screentip_texts;
        this.interact_check = interact_check;

        connect_to_new_turf();
        return dot;
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:33
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        RegisterSignal(parent, COMSIG_MOVABLE_MOVED, nameof(on_moved));
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:37
    public override object Destroy(float? force = null)
    {
        interact_check = null;
        disconnect_from_old_turf();
        return base.Destroy(force);
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:42
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, COMSIG_MOVABLE_MOVED);
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:46
    public virtual turf find_turf()
    {
        atom_movable movable_parent = (atom_movable)parent;

        if (!isturf(movable_parent.loc))
            return null;

        return (Dm.truthy(adjust_for_pixel_shift) ? get_turf_pixel(movable_parent) : movable_parent.loc) as turf;
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:56
    [SignalHandler]
    public virtual void on_moved(atom_movable source = null, params object[] __extra)
    {
        disconnect_from_old_turf();
        connect_to_new_turf();
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:63
    public virtual object check_blacklisted_turf(turf next_turf = null)
    {
        return Dm.locate<obj_structure_falsewall>(next_turf);
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:67
    public virtual void connect_to_new_turf()
    {
        turf next_turf = find_turf();

        if (next_turf == null)
            return;

        if (Dm.truthy(check_blacklisted_turf(next_turf)))
            return;

        current_turf = next_turf;

        RegisterSignals(current_turf, Dm.list(
            COMSIG_ATOM_ATTACK_HAND,
            COMSIG_ATOM_ATTACK_HAND_SECONDARY,
            COMSIG_ATOM_ATTACK_ROBOT,
            COMSIG_ATOM_ATTACK_ROBOT_SECONDARY), nameof(on_attack_hand));

        if (screentip_texts != null)
        {
            Dm.combine(ref current_turf.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1);
            RegisterSignal(current_turf, COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, nameof(on_requesting_context_from_item));
        }
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:91
    public virtual void disconnect_from_old_turf()
    {
        if (current_turf == null)
            return;

        UnregisterSignal(current_turf, Dm.list(
            COMSIG_ATOM_ATTACK_HAND,
            COMSIG_ATOM_ATTACK_HAND_SECONDARY,
            COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM,
            COMSIG_ATOM_ATTACK_ROBOT,
            COMSIG_ATOM_ATTACK_ROBOT_SECONDARY));
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:105
    [SignalHandler]
    public virtual object on_attack_hand(turf source = null, mob user = null, DmList modifiers = null)
    {
        atom_movable movable_parent = (atom_movable)parent;
        if (!Dm.truthy(Waiting.NoSleep(movable_parent.can_interact(user))))
            return NONE;

        if (interact_check != null && !Dm.truthy(Waiting.NoSleep(interact_check.Invoke(user))))
            return NONE;

        Waiting.Detach(user.UnarmedAttack((atom)parent, proximity_flag: TRUE, modifiers: modifiers)); // INVOKE_ASYNC(user, TYPE_PROC_REF(/mob, UnarmedAttack), ...)

        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    // tg: code/datums/components/redirect_attack_hand_from_turf.dm:120
    [SignalHandler]
    public virtual object on_requesting_context_from_item(datum source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        if (!isliving(user))
            return NONE;

        if (held_item != null)
            return NONE;

        if (interact_check != null && !Dm.truthy(Waiting.NoSleep(interact_check.Invoke(user))))
            return NONE;

        if (screentip_texts["lmb_text"] != null)
            context[SCREENTIP_CONTEXT_LMB] = screentip_texts["lmb_text"];

        if (screentip_texts["rmb_text"] != null)
            context[SCREENTIP_CONTEXT_RMB] = screentip_texts["rmb_text"];

        return CONTEXTUAL_SCREENTIP_SET;
    }
}
