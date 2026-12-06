// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/cult/cult_items.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the cult's whetstone (the cult altar ruin's); the cult's blades, armour and tools are the antagonist's (inert with it).
// The var block is generated.

// tg: code/modules/antagonists/cult/cult_items.dm:568
public partial class obj_item_sharpener_cult : obj_item_sharpener
{
    // tg: code/modules/antagonists/cult/cult_items.dm:577
    public override async DmTask<object> update_icon_state(params object[] __extra)
    {
        icon_state = Dm.text("cult_sharpener[]", uses == 0 ? "_used" : "");
        return await base.update_icon_state(__extra);
    }
}
