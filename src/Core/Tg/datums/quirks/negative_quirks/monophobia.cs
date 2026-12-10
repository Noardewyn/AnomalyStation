// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/monophobia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/monophobia.dm:1
public partial class datum_quirk_monophobia : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/monophobia.dm:9
    public override async DmTask add(client client_source = null)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.gain_trauma(Dm.@new<datum_brain_trauma_severe_monophobia>(), TRAUMA_RESILIENCE_ABSOLUTE);
    }

    // tg: code/datums/quirks/negative_quirks/monophobia.dm:13
    public override DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.cure_trauma_type(typeof(datum_brain_trauma_severe_monophobia), TRAUMA_RESILIENCE_ABSOLUTE);
        return DmTask.CompletedTask;
    }
}
