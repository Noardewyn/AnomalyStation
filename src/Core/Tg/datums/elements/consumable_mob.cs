// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/consumable_mob.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a bite out of an edible mob (the butter bear, the cake cat) feeds whoever hits it in combat mode. The var block is
// generated (D111).

/**
 * element for mobs that can be consumed!
 */
// tg: code/datums/elements/consumable_mob.dm:4
public partial class datum_element_consumable_mob : datum_element
{
    // tg: code/datums/elements/consumable_mob.dm:10
    [DmParams("reagents_list")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        var reagents_list = Dm.arg(__extra, 0) as DmList;
        object dot = await base.Attach(target, __extra);
        if (!isliving(target))
            return ELEMENT_INCOMPATIBLE;
        if (reagents_list == null)
            stack_trace("No valid reagents list provided!", "code/datums/elements/consumable_mob.dm", 15);

        this.reagents_list = reagents_list;
        RegisterSignal(target, COMSIG_ATOM_ATTACK_HAND, nameof(on_consume));
        return dot;
    }

    // tg: code/datums/elements/consumable_mob.dm:20
    public override object Detach(datum target = null, params object[] __extra)
    {
        object dot = base.Detach(target, __extra);
        UnregisterSignal(target, COMSIG_ATOM_ATTACK_HAND);
        return dot;
    }

    // tg: code/datums/elements/consumable_mob.dm:24
    [SignalHandler]
    public virtual void on_consume(atom_movable source = null, mob_living consumer = null)
    {
        if (!Dm.truthy(consumer.combat_mode) || consumer.reagents == null || HAS_TRAIT(consumer, TRAIT_PACIFISM))
            return;
        foreach (object reagent_type in Dm.each(reagents_list))
        {
            if (reagents_list[reagent_type] == null)
                return;
            Waiting.NoSleep((consumer.reagents as datum_reagents).add_reagent(reagent_type, reagents_list[reagent_type]));
        }
    }
}
