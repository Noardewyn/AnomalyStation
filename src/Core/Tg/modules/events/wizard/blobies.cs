// Translated from tgstation (snapshot 1d99bd7f): code/modules/events/wizard/blobies.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/events/wizard/blobies.dm:10
public partial class datum_round_event_wizard_blobies : datum_round_event_wizard
{
    // tg: code/modules/events/wizard/blobies.dm:10
    public override async DmTask<object> start()
    {
        foreach (var corpse in Dm.each<mob_living_carbon_human>(GLOB.dead_mob_list))
            Dm.@new<mob_living_basic_blob_minion_spore_minion>(corpse.loc);
        return null;
    }
}
