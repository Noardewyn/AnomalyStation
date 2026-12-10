// Translated from tgstation (snapshot 1d99bd7f): code/datums/keybinding/artificial_intelligence.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. The var blocks are generated (types-converter.md 3.2).

// tg: code/datums/keybinding/artificial_intelligence.dm:5
public partial class datum_keybinding_artificial_intelligence : datum_keybinding
{
    // tg: code/datums/keybinding/artificial_intelligence.dm:5
    public override object can_use(client user = null)
    {
        return Dm.num(isAI(user.mob));
    }
}

// tg: code/datums/keybinding/artificial_intelligence.dm:15
public partial class datum_keybinding_artificial_intelligence_reconnect : datum_keybinding_artificial_intelligence
{
    // tg: code/datums/keybinding/artificial_intelligence.dm:15
    public override async DmTask<object> down(client user = null, turf target = null, object mousepos_x = null, object mousepos_y = null)
    {
        object dot = await base.down(user, target, mousepos_x, mousepos_y);
        if (Dm.truthy(dot))
            return dot;
        mob_living_silicon_ai our_ai = user.mob as mob_living_silicon_ai;
        await our_ai.select_shell(our_ai.redeploy_action.last_used_shell);
        return TRUE;
    }
}
