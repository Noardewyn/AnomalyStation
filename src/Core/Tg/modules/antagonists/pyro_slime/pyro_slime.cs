// Translated from tgstation (snapshot 1d99bd7f): code/modules/antagonists/pyro_slime/pyro_slime.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the antagonist datum of the ghost who plays the slime a pyroclastic anomaly leaves, and its one objective (stay
// alive). The var blocks are generated (D111).

// tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:1
public partial class datum_antagonist_pyro_slime : datum_antagonist
{
    // tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:10
    public override async DmTask on_gain()
    {
        await forge_objectives();
        await base.on_gain();
    }

    // tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:14
    public override async DmTask greet()
    {
        await base.greet();
        await owner.announce_objectives();
    }

    // tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:24
    public override async DmTask forge_objectives(params object[] __extra)
    {
        datum_objective_pyro_slime objective = Dm.@new<datum_objective_pyro_slime>();
        objective.owner = owner;
        Dm.append(ref objectives, objective);
        await DmTask.CompletedTask;
    }
}

// tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:18
public partial class datum_objective_pyro_slime : datum_objective
{
    // tg: code/modules/antagonists/pyro_slime/pyro_slime.dm:21
    public override object check_completion()
    {
        return owner.current != null && owner.current.stat != DEAD ? TRUE : FALSE;
    }
}
