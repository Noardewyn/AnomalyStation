// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/poster_tearer.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a mob with it (the regal rat) tears a poster off the wall by clicking it, a player's click or its AI's attack.
// The var block is generated (D111).

/// Allows mobs with this element attached to just simply tear down any poster they desire to.
// tg: code/datums/elements/poster_tearer.dm:2
public partial class datum_element_poster_tearer : datum_element
{
    // tg: code/datums/elements/poster_tearer.dm:10
    [DmParams("tear_time", "interaction_key")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;

        this.tear_time = Dm.arg(__extra, 0) ?? 2 * SECONDS;
        this.interaction_key = Dm.arg(__extra, 1);

        RegisterSignals(target, Dm.list(COMSIG_HOSTILE_PRE_ATTACKINGTARGET, COMSIG_LIVING_UNARMED_ATTACK), nameof(on_attacked_poster));
        return dot;
    }

    // tg: code/datums/elements/poster_tearer.dm:20
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, Dm.list(COMSIG_HOSTILE_PRE_ATTACKINGTARGET, COMSIG_LIVING_UNARMED_ATTACK));
        return dot;
    }

    /// Try to tear up a poster on the wall
    // tg: code/datums/elements/poster_tearer.dm:25
    [SignalHandler]
    public virtual object on_attacked_poster(mob_living user = null, atom target = null, object proximity_flag = null)
    {
        if (target is not obj_structure_sign_poster poster)
            return NONE; // don't care we move on

        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, target)) || (interaction_key != null && Dm.truthy(DOING_INTERACTION(user, interaction_key))))
        {
            user.balloon_alert(user, I18n.T("busy!")); // tg names the poster as the viewer, who sees nothing; the busy mob sees it here, as in wall_tearer.cs
            return COMPONENT_CANCEL_ATTACK_CHAIN;
        }

        Waiting.Detach(tear_it_down(user, poster)); // INVOKE_ASYNC
        return COMPONENT_CANCEL_ATTACK_CHAIN;
    }

    /// Actually work on tearing down that poster
    // tg: code/datums/elements/poster_tearer.dm:38
    public virtual async DmTask tear_it_down(mob_living user = null, obj_structure_sign_poster target = null)
    {
        if (!Dm.truthy(target.check_tearability(user))) // this proc will handle user feedback
            return;

        target.balloon_alert(user, I18n.T("tearing down the poster..."));
        if (!Dm.truthy(await do_after(user, tear_time, target, interaction_key: interaction_key))) // just in case the user actually enjoys art
            return;
        await target.tear_poster(user);
    }
}
