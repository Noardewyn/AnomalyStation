// Translated from tgstation (snapshot 1d99bd7f): code/modules/jobs/job_types/antagonists/space_wizard.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/jobs/job_types/antagonists/space_wizard.dm:1
[DmPath("/datum/job/space_wizard")]
public partial class datum_job_space_wizard : datum_job
{
    // tg: code/modules/jobs/job_types/antagonists/space_wizard.dm:6
    public override DmTask<object> get_roundstart_spawn_point()
    {
        return DmTask<object>.FromResult(Dm.pick(GLOB.wizardstart));
    }

    // tg: code/modules/jobs/job_types/antagonists/space_wizard.dm:9
    public override DmTask<object> get_latejoin_spawn_point()
    {
        return DmTask<object>.FromResult(Dm.pick(GLOB.wizardstart));
    }
}
