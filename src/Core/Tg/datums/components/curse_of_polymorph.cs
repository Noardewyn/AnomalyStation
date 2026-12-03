// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/curse_of_polymorph.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var block is generated.

/**
 * curse of polymorph component;
 *
 * Used as a rpgloot suffix and wizard spell!
 */
// tg: code/datums/components/curse_of_polymorph.dm:6
public partial class datum_component_curse_of_polymorph : datum_component
{
    // tg: code/datums/components/curse_of_polymorph.dm:9
    [DmParams("polymorph_type")]
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        object polymorph_type = Dm.arg(__extra, 0);
        object dot = await base.Initialize(__extra);
        if (!isitem(parent))
            return COMPONENT_INCOMPATIBLE;
        this.polymorph_type = polymorph_type;
        return dot;
    }

    // tg: code/datums/components/curse_of_polymorph.dm:15
    public override async DmTask RegisterWithParent()
    {
        await base.RegisterWithParent();
        obj_item cursed_item = parent as obj_item;
        RegisterSignal(cursed_item, COMSIG_ITEM_EQUIPPED, nameof(on_equip));
    }

    // tg: code/datums/components/curse_of_polymorph.dm:20
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        await base.UnregisterFromParent(__extra);
        UnregisterSignal(parent, Dm.list(
            COMSIG_ITEM_EQUIPPED));
    }

    ///signal called from equipping parent
    // tg: code/datums/components/curse_of_polymorph.dm:27
    [SignalHandler]
    public virtual void on_equip(datum source = null, mob_living equipper = null, object slot = null)
    {
        obj_item polymorpher_item = parent as obj_item;
        // Items with no slot flags curse on pickup (because hand slot)
        if (Dm.truthy(polymorpher_item.slot_flags) && !Dm.truthy(Dm.bitand(polymorpher_item.slot_flags, slot)))
            return;
        spawn(-1, async () =>
        {
            await equipper.dropItemToGround(polymorpher_item, TRUE);
            await equipper.wabbajack(polymorph_type);
        });
    }
}
