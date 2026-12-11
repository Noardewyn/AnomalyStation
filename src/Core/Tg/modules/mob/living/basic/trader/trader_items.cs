// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/trader/trader_items.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trader's holographic store sign; its armor, Mr. Bones' corpse spawner and outfit are data. The var blocks are
// generated.

///Sale signs
// tg: code/modules/mob/living/basic/trader/trader_items.dm:2
public partial class obj_structure_trader_sign : obj_structure
{
    // tg: code/modules/mob/living/basic/trader/trader_items.dm:20
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        add_overlay("sign");
        makeHologram();
        return dot;
    }
}
