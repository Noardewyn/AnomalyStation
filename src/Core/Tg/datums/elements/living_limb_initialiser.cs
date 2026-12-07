// Translated from tgstation (snapshot 1d99bd7f): code/datums/elements/living_limb_initialiser.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the element of the flesh limbs that makes a living limb flesh inside them when they are attached.

/// Spawns a living limb mob inside a limb upon attachment if it doesn't have one
// tg: code/datums/elements/living_limb_initialiser.dm:2
public partial class datum_element_living_limb_initialiser : datum_element
{
    // tg: code/datums/elements/living_limb_initialiser.dm:4
    public override async DmTask<object> Attach(datum target = null, params object[] __extra)
    {
        object dot = await base.Attach(target, __extra);
        if (!isbodypart(target))
            return ELEMENT_INCOMPATIBLE;
        RegisterSignal(target, COMSIG_BODYPART_CHANGED_OWNER, nameof(try_animate_limb));
        return dot;
    }

    // tg: code/datums/elements/living_limb_initialiser.dm:10
    public override object Detach(datum source = null, params object[] __extra)
    {
        UnregisterSignal(source, COMSIG_BODYPART_CHANGED_OWNER);
        return base.Detach(source, __extra);
    }

    /// Create a living limb mob inside the limb if it doesn't already have one
    // tg: code/datums/elements/living_limb_initialiser.dm:15
    [SignalHandler]
    public virtual void try_animate_limb(obj_item_bodypart part = null)
    {
        if (Dm.locate<mob_living_basic_living_limb_flesh>(part.contents) != null)
            return;
        Dm.@new<mob_living_basic_living_limb_flesh>(part, part);
    }
}
