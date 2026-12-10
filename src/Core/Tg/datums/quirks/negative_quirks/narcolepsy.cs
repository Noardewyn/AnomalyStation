// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/narcolepsy.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/narcolepsy.dm:1
public partial class datum_quirk_item_quirk_narcolepsy : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/narcolepsy.dm:14
    public override async DmTask add(client client_source = null)
    {
        var carbon_user = quirk_holder as mob_living_carbon;
        await carbon_user.gain_trauma(typeof(datum_brain_trauma_severe_narcolepsy_permanent), TRAUMA_RESILIENCE_ABSOLUTE);
    }

    // tg: code/datums/quirks/negative_quirks/narcolepsy.dm:18
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(
            typeof(obj_item_storage_pill_bottle_prescription_stimulant),
            Dm.list(
                LOCATION_BACKPACK,
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_HANDS),
            flavour_text: I18n.T("Given to you to aid in staying awake this shift..."),
            notify_player: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/narcolepsy.dm:31
    public override DmTask remove(params object[] __extra)
    {
        if (!QDELETED(quirk_holder) && Dm.truthy(quirk_holder.get_organ_by_type(typeof(obj_item_organ_brain))))
        {
            var carbon_user = quirk_holder as mob_living_carbon;
            carbon_user?.cure_trauma_type(typeof(datum_brain_trauma_severe_narcolepsy_permanent), TRAUMA_RESILIENCE_ABSOLUTE);
        }
        return DmTask.CompletedTask;
    }
}
