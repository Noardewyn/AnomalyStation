// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/chain_lightning_attack.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file (the Thunderfury fantasy prefix). The var block is generated.

/// Applied to an item: Causes the item to deal shock damage to a target and jump to other targets
// tg: code/datums/elements/chain_lightning_attack.dm:2
public partial class datum_element_chain_lightning_attack : datum_element
{
    // tg: code/datums/elements/chain_lightning_attack.dm:12
    [DmParams("target", "shock_damage", "shock_range", "chain_limit")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object shock_damage = Dm.arg(__extra, 0) ?? 10;
        object shock_range = Dm.arg(__extra, 1) ?? 2;
        object chain_limit = Dm.arg(__extra, 2) ?? 3;
        object dot = await base.Attach(target, Dm.forward(__extra, shock_damage, shock_range, chain_limit));
        if (!isitem(target))
            return ELEMENT_INCOMPATIBLE;

        this.shock_damage = shock_damage;
        this.shock_range = shock_range;
        this.chain_limit = chain_limit;
        RegisterSignal(target, COMSIG_ITEM_AFTERATTACK, nameof(try_chain));
        return dot;
    }

    // tg: code/datums/elements/chain_lightning_attack.dm:22
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        UnregisterSignal(source, COMSIG_ITEM_AFTERATTACK);
        return dot;
    }

    // tg: code/datums/elements/chain_lightning_attack.dm:26
    [SignalHandler]
    public virtual void try_chain(obj_item source = null, atom hit = null, mob user = null)
    {
        if (!isliving(hit))
            return;
        Waiting.NoSleep(do_chain(source, hit as mob_living, user, Dm.list(user)));
    }

    // tg: code/datums/elements/chain_lightning_attack.dm:33
    public virtual async DmTask do_chain(obj_item source = null, mob_living next_target = null, atom last_target = null, DmList dont_hit = null)
    {
        dont_hit ??= Dm.list();
        if (!Dm.truthy(await next_target.electrocute_act(shock_damage, source, flags: Dm.num(Dm.bitor(SHOCK_NOGLOVES, SHOCK_NOSTUN)))))
            return;
        if (last_target != next_target)
            last_target.Beam(next_target, icon_state: Dm.text("lightning[]", rand(1, 12)), time: 0.5f * SECONDS);
        dont_hit.Add(next_target);
        if (Dm.length(dont_hit) >= Dm.num(chain_limit) + 1)
            return;

        foreach (mob_living other_victim in Dm.each<mob_living>(view(next_target, shock_range)))
        {
            if (Dm.@in(other_victim, dont_hit))
                continue;
            await do_chain(source, other_victim, next_target, dont_hit);
            break;
        }
    }
}
