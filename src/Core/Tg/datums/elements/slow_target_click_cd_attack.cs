// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/slow_target_click_cd_attack.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the Windseeker fantasy suffix). The var blocks are generated.

/// Applied to items: Applies a status effect to the target that slows their click CD
// tg: code/datums/elements/slow_target_click_cd_attack.dm:2
public partial class datum_element_slow_target_click_cd_attack : datum_element
{
    // tg: code/datums/elements/slow_target_click_cd_attack.dm:8
    [DmParams("target", "reduction")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object reduction = Dm.arg(__extra, 0) ?? 0.2f * SECONDS;
        object dot = await base.Attach(target, Dm.forward(__extra, reduction));
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;

        this.reduction = reduction;
        RegisterSignal(target, COMSIG_ITEM_AFTERATTACK, nameof(try_slow));
        return dot;
    }

    // tg: code/datums/elements/slow_target_click_cd_attack.dm:16
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_ITEM_AFTERATTACK);
        return dot;
    }

    // tg: code/datums/elements/slow_target_click_cd_attack.dm:20
    [SignalHandler]
    public virtual void try_slow(obj_item source = null, atom hit = null, mob user = null)
    {
        if (!isliving(hit))
            return;
        mob_living target = hit as mob_living;
        Waiting.NoSleep(target.apply_status_effect(typeof(datum_status_effect_cd_slow), reduction, REF(this)));
    }
}

/// Applied by [/datum/element/slow_target_click_cd_attack] to slow the target's click CD
// tg: code/datums/elements/slow_target_click_cd_attack.dm:29
public partial class datum_status_effect_cd_slow : datum_status_effect
{
    // tg's `var/source` holds the element's text ref (REF(src)); the generated field is typed as a typepath, so the ref is
    // kept here.
    private object source_ref;

    // tg: code/datums/elements/slow_target_click_cd_attack.dm:40
    [DmParams("new_owner", "reduction", "source")]
    public override async DmTask<object> on_creation(mob_living new_owner = null, params object[] __extra)
    {
        object reduction = Dm.arg(__extra, 0);
        object source = Dm.arg(__extra, 1);
        this.reduction = reduction;
        this.source_ref = source;
        return await base.on_creation(new_owner, __extra);
    }

    // tg looks for an earlier slow from the same source among the owner's contents, where status effects never are, so the
    // slows stack (STATUS_EFFECT_MULTIPLE) and each adds its reduction. Kept as tg has it.
    // tg: code/datums/elements/slow_target_click_cd_attack.dm:45
    public override async DmTask<object> on_apply(params object[] __extra)
    {
        foreach (datum_status_effect_cd_slow slow in Dm.each<datum_status_effect_cd_slow>(owner.contents))
        {
            if (Dm.eq(slow.source_ref, this.source_ref))
            {
                slow.reduction = Dm.max(Dm.num(slow.reduction), Dm.num(this.reduction));
                return FALSE;
            }
        }

        return TRUE;
    }

    // tg: code/datums/elements/slow_target_click_cd_attack.dm:53
    public override object nextmove_adjust()
    {
        return reduction;
    }
}
