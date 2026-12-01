// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/cuffable_item.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a pair of handcuffs used with the right click on the item binds it to the user's other wrist (the cuffed
// item status effect, status_effects/cuffed_item.cs). The var block is generated.

///This element allows the item it's attached to be bound to oneself's arm with a pair of handcuffs (sold separately). Borgs need not to apply
// tg: code/datums/elements/cuffable_item.dm:2
public partial class datum_element_cuffable_item : datum_element
{
    // tg: code/datums/elements/cuffable_item.dm:4
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);

        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;

        RegisterSignal(target, COMSIG_ATOM_EXAMINE_MORE, nameof(on_examine_more));
        RegisterSignal(target, COMSIG_ATOM_ITEM_INTERACTION_SECONDARY, nameof(item_interaction));

        atom atom_target = target as atom;
        Dm.combine(ref atom_target.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1);
        RegisterSignal(atom_target, COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, nameof(on_requesting_context_from_item));
        return dot;
    }

    ///Tell the player about the interaction if they examine the item twice.
    // tg: code/datums/elements/cuffable_item.dm:18
    [SignalHandler]
    public virtual void on_examine_more(obj_item source = null, mob user = null, DmList examine_list = null)
    {
        // length(held_items) is never below zero: tg's check, kept
        if (length(user.held_items) < 0 || iscyborg(user) || Dm.truthy(source.anchored))
            return;
        Dm.append(ref examine_list, span_smallnotice(I18n.T("You could bind [] to your wrist with a pair of handcuffs...", source.p_them())));
    }

    ///Give context to players holding a pair of handcuffs when hovering the item
    // tg: code/datums/elements/cuffable_item.dm:26
    [SignalHandler]
    public virtual object on_requesting_context_from_item(datum source = null, DmList context = null, obj_item held_item = null, mob user = null)
    {
        if (!istype(held_item, typeof(obj_item_restraints_handcuffs)))
            return NONE;
        obj_item_restraints_handcuffs cuffs = held_item as obj_item_restraints_handcuffs;
        if (!Dm.truthy(cuffs.used))
        {
            context[SCREENTIP_CONTEXT_RMB] = "Cuff to your wrist";
            return CONTEXTUAL_SCREENTIP_SET;
        }
        return null;
    }

    // tg: code/datums/elements/cuffable_item.dm:36
    [SignalHandler]
    public virtual object item_interaction(obj_item source = null, mob_living user = null, obj_item tool = null, DmList modifiers = null)
    {
        if (!istype(tool, typeof(obj_item_restraints_handcuffs)) || iscyborg(user) || Dm.truthy(source.anchored) || !Dm.truthy(Waiting.NoSleep(source.IsReachableBy(user))))
            return NONE;

        Waiting.Detach(apply_cuffs(source, user, tool as obj_item_restraints_handcuffs)); // INVOKE_ASYNC
        return ITEM_INTERACT_SUCCESS;
    }

    ///The proc responsible for adding the status effect to the player and all...
    // tg: code/datums/elements/cuffable_item.dm:46
    public virtual async DmTask<object> apply_cuffs(obj_item source = null, mob_living user = null, obj_item_restraints_handcuffs cuffs = null)
    {
        if (Dm.truthy(cuffs.used) || Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, source)))
            return null;

        foreach (datum_status_effect_cuffed_item effect in Dm.each<datum_status_effect_cuffed_item>(user.status_effects))
        {
            if (effect.cuffed == source)
            {
                to_chat(user, span_warning(I18n.T("[] is already cuffed to your wrist!", source)));
                return null;
            }
            if (Dm.eq(effect.cuffed_to, user.get_inactive_hand()))
            {
                to_chat(user, span_warning(I18n.T("You already have something cuffed to your opposite wrist!")));
                return null;
            }
        }

        if (!Dm.truthy(user.get_inactive_hand()))
        {
            to_chat(user, span_warning(I18n.T("You don't have another hand to cuff [] to!", source)));
            return null;
        }

        if (Dm.truthy(await cuffs.handcuffs_clumsiness_check(user)))
            return null;

        if (Dm.truthy(Dm.bitand(source.SEND_SIGNAL(COMSIG_ITEM_PRE_CUFFED_TO_MOB, Dm.list(source, user, cuffs)), BLOCK_ITEM_CUFF)))
            return null;

        source.balloon_alert(user, I18n.T("cuffing item..."));
        playsound(source, cuffs.cuffsound, 30, TRUE, -2);
        if (!Dm.truthy(await do_after(user, cuffs.get_handcuff_time(user), source)))
            return null;

        playsound(source, cuffs.cuffsuccesssound, 30, TRUE, -2);

        if (Dm.truthy(await user.apply_status_effect(typeof(datum_status_effect_cuffed_item), source, cuffs)))
        {
            source.balloon_alert(user, I18n.T("item cuffed to wrist"));
            return null;
        }

        source.balloon_alert(user, I18n.T("couldn't cuff to wrist!"));
        return null;
    }
}
