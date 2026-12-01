// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/strip_accessible_storage.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Apply to an atom to allow it people to access its storage through the strip menu directly
// tg: code/datums/elements/strip_accessible_storage.dm:2
public partial class datum_element_strip_accessible_storage : datum_element
{
    // tg: code/datums/elements/strip_accessible_storage.dm:4
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isitem(target) || (target as obj_item).atom_storage == null)
            return ELEMENT_INCOMPATIBLE;

        RegisterSignal(target, COMSIG_ITEM_GET_STRIPPABLE_ALT_ACTIONS, nameof(get_strippable_alternate_actions));
        RegisterSignal(target, COMSIG_ITEM_STRIPPABLE_ALT_ACTION, nameof(do_strippable_action));
        ADD_TRAIT(target, TRAIT_SKIP_BASIC_REACH_CHECK, ELEMENT_TRAIT(type));
        return dot;
    }

    // tg: code/datums/elements/strip_accessible_storage.dm:13
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_ITEM_GET_STRIPPABLE_ALT_ACTIONS);
        UnregisterSignal(source, COMSIG_ITEM_STRIPPABLE_ALT_ACTION);
        REMOVE_TRAIT(source, TRAIT_SKIP_BASIC_REACH_CHECK, ELEMENT_TRAIT(type));
        (source as obj_item).atom_storage?.close_all_non_wearers();
        return dot;
    }

    // tg: code/datums/elements/strip_accessible_storage.dm:20
    [SignalHandler]
    public virtual void get_strippable_alternate_actions(obj_item source = null, atom owner = null, mob user = null, DmList alt_actions = null)
    {
        if (!Dm.truthy(can_access_storage(source, owner, user as mob_living)))
            return;
        Dm.append(ref alt_actions, "access_storage");
    }

    // tg: code/datums/elements/strip_accessible_storage.dm:26
    [SignalHandler]
    public virtual object do_strippable_action(obj_item source = null, atom owner = null, mob user = null, object action_key = null)
    {
        if (!Dm.eq(action_key, "access_storage"))
            return NONE;
        if (!isliving(user))
            return NONE;

        Waiting.Detach(attempt_access(source, owner, user as mob_living)); // INVOKE_ASYNC
        return COMPONENT_ALT_ACTION_DONE;
    }

    // tg: code/datums/elements/strip_accessible_storage.dm:36
    public virtual object can_access_storage(obj_item source = null, atom owner = null, mob_living user = null)
    {
        if (QDELETED(source) || QDELETED(owner) || QDELETED(user))
            return FALSE;
        if (Dm.truthy(source.atom_storage.locked))
            return FALSE;
        if (!Dm.truthy(Dm.bitand(user.mobility_flags, MOBILITY_STORAGE)))
            return FALSE;
        if (Dm.truthy(source.atom_storage.quickdraw))
            return FALSE;
        return TRUE;
    }

    // tg: code/datums/elements/strip_accessible_storage.dm:47
    public virtual async DmTask attempt_access(obj_item source = null, atom owner = null, mob_living user = null)
    {
        owner.visible_message(
            span_warning(I18n.T("[] tries to open []'s []...", user, owner, source)),
            span_userdanger(I18n.T("[] is trying to open your []!", user, source)),
            blind_message: span_hear(I18n.T("You hear rustling.")),
            ignored_mobs: user);
        to_chat(user, span_notice(I18n.T("You try to open []'s []...", owner, source)));
        if (Dm.truthy((owner as mob)?.is_blind()))
            to_chat(owner, span_userdanger(I18n.T("Someone is trying to open your []!", source)));

        if (!Dm.truthy(await do_after(user, source.strip_delay + 1 * SECONDS, owner, extra_checks: Dm.@new<datum_callback>(this, nameof(can_access_storage), source, owner, user))))
            return;
        await source.atom_storage.open_storage(user);
    }
}
