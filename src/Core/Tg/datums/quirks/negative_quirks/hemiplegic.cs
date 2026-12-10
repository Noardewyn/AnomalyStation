// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/hemiplegic.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block and the constant data are generated.

// tg: code/datums/quirks/negative_quirks/hemiplegic.dm:1
public partial class datum_quirk_hemiplegic : datum_quirk
{
    // tg: code/datums/quirks/negative_quirks/hemiplegic.dm:19
    public override async DmTask add(client client_source = null)
    {
        object side_choice = GLOB.side_choice_hemiplegic[client_source?.prefs?.read_preference(typeof(datum_preference_choiced_hemiplegic))];
        if (side_choice == null) // Client gone or they chose a random side
            side_choice = GLOB.side_choice_hemiplegic[pick(GLOB.side_choice_hemiplegic)];

        var human_holder = quirk_holder as mob_living_carbon_human;

        medical_record_text = I18n.T("Patient has an untreatable impairment in motor function on the [] half of their body.",
            Dm.initial(side_choice, (datum_brain_trauma_severe_paralysis p) => p.paralysis_type));
        await human_holder.gain_trauma(side_choice, TRAUMA_RESILIENCE_ABSOLUTE);
    }

    // tg: code/datums/quirks/negative_quirks/hemiplegic.dm:29
    public override DmTask remove(params object[] __extra)
    {
        var human_holder = quirk_holder as mob_living_carbon_human;
        human_holder.cure_trauma_type(typeof(datum_brain_trauma_severe_paralysis_hemiplegic), TRAUMA_RESILIENCE_ABSOLUTE);
        return DmTask.CompletedTask;
    }
}
