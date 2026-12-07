// Translated from tgstation (snapshot 1d99bd7f): code/controllers/subsystem/dynamic/dynamic_ruleset_roundstart.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/controllers/subsystem/dynamic/dynamic_ruleset_roundstart.dm:147
[DmPath("/datum/dynamic_ruleset/roundstart/wizard")]
public partial class datum_dynamic_ruleset_roundstart_wizard : datum_dynamic_ruleset_roundstart
{
    // DEVIATION(DV1016): Roundstart Wizard is available through the host queue only.
    public override object get_weight(float? population_size = null, float? tier = null) => 0;

    // tg: code/controllers/subsystem/dynamic/dynamic_ruleset_roundstart.dm:164
    public override DmTask prepare_for_role(datum_mind candidate = null)
    {
        LAZYSET(ref SSjob.forced_occupations, candidate, typeof(datum_job_space_wizard));
        return DmTask.CompletedTask;
    }

    // tg: code/controllers/subsystem/dynamic/dynamic_ruleset_roundstart.dm:167
    public override async DmTask assign_role(datum_mind candidate = null, params object[] __extra)
    {
        await candidate.add_antag_datum(typeof(datum_antagonist_wizard));
    }

    // tg: code/controllers/subsystem/dynamic/dynamic_ruleset_roundstart.dm:170
    public override object round_result()
    {
        foreach (var wizard in Dm.each<datum_mind>(selected_minds))
            if (Dm.truthy(considered_alive(wizard)) && !Dm.truthy(considered_exiled(wizard)))
                return FALSE;
        SSticker.news_report = WIZARD_KILLED;
        return TRUE;
    }
}
