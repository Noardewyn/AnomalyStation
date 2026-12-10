// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/neutral_quirks/phobia.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/neutral_quirks/phobia.dm:1
public partial class datum_quirk_phobia : datum_quirk
{
    // Phobia will follow you between transfers
    // tg: code/datums/quirks/neutral_quirks/phobia.dm:14
    public override async DmTask add(client client_source = null)
    {
        object phobia = client_source?.prefs.read_preference(typeof(datum_preference_choiced_phobia));
        if (!Dm.truthy(phobia))
            return;

        var human_holder = quirk_holder as mob_living_carbon_human;
        await human_holder.gain_trauma(Dm.@new<datum_brain_trauma_mild_phobia>(phobia), TRAUMA_RESILIENCE_ABSOLUTE);
    }

    // tg: code/datums/quirks/neutral_quirks/phobia.dm:22
    public override DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.cure_trauma_type(typeof(datum_brain_trauma_mild_phobia), TRAUMA_RESILIENCE_ABSOLUTE);
        return DmTask.CompletedTask;
    }
}
