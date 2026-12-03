// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/cursed.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the cursed element, which makes an item float and gives it the cursed AI that throws it at people until it
// equips itself on one (the curse of hunger adds it to an item that let go of its wearer).

/**
 * # cursed element!
 *
 *Attaching this element to something will make it float, and get a special ai controller!
 */
// tg: code/datums/elements/cursed.dm:6
public partial class datum_element_cursed : datum_element
{
    // tg: code/datums/elements/cursed.dm:8
    [DmParams("target", "slot")]
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object slot = Dm.arg(__extra, 0);
        object dot = await base.Attach(target, __extra);
        if (!isitem(target))
            return COMPONENT_INCOMPATIBLE;
        var master = (obj_item)target;
        var ai = Dm.@new<datum_ai_controller_cursed>(master);
        ai.set_blackboard_key(BB_TARGET_SLOT, slot);
        master.ai_controller = ai;
        await master.AddElement(typeof(datum_element_movetype_handler));
        ADD_TRAIT(master, TRAIT_MOVE_FLYING, ELEMENT_TRAIT(type));
        return dot;
    }

    // tg: code/datums/elements/cursed.dm:19
    public override object Detach(datum source = null, params object[] __extra)
    {
        object dot = base.Detach(source, __extra);
        var master = (obj_item)source;
        QDEL_NULL(ref master.ai_controller);
        REMOVE_TRAIT(master, TRAIT_MOVE_FLYING, ELEMENT_TRAIT(type));
        master.RemoveElement(typeof(datum_element_movetype_handler));
        return dot;
    }
}
