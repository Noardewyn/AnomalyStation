// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/greentext/greentext.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/antagonists/greentext/greentext.dm:10
public partial class datum_antagonist_greentext : datum_antagonist
{
    // tg: code/modules/antagonists/greentext/greentext.dm:9
    public override async DmTask forge_objectives(params object[] __extra)
    {
        var succeed_objective = Dm.@new<datum_objective>("Succeed");
        succeed_objective.completed = TRUE;
        succeed_objective.owner = owner;
        objectives.Add(succeed_objective);
    }

    // tg: code/modules/antagonists/greentext/greentext.dm:15
    public override async DmTask on_gain()
    {
        await forge_objectives();
        await base.on_gain();
    }
}
