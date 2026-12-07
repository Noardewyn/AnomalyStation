// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/cult/rune_spawn_action.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/cult/rune_spawn_action.dm:3
public partial class datum_action_innate_cult_create_rune : datum_action_innate_cult
{
    // tg: code/modules/antagonists/cult/rune_spawn_action.dm:19
    public override async DmTask<object> IsAvailable(float? feedback = null)
    {
        if (rune_type == null || cooldown > world.time)
            return FALSE;
        return await base.IsAvailable(feedback ?? FALSE);
    }
}
