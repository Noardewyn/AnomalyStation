// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/cult/cult_comms.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/cult/cult_comms.dm:4
public partial class datum_action_innate_cult : datum_action_innate
{
    // tg: code/modules/antagonists/cult/cult_comms.dm:12
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        if (!Dm.truthy(IS_CULTIST(owner)))
            return FALSE;
        return await base.IsAvailable(feedback ?? FALSE);
    }
}
