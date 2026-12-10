// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/chronic_illness.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/chronic_illness.dm:1
public partial class datum_quirk_item_quirk_chronic_illness : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/chronic_illness.dm:12
    public override async DmTask add(client client_source = null)
    {
        var hms = Dm.@new<datum_disease_chronic_illness>();
        await quirk_holder.ForceContractDisease(hms, make_copy: FALSE, del_on_fail: TRUE);
    }

    // tg: code/datums/quirks/negative_quirks/chronic_illness.dm:16
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(typeof(obj_item_storage_pill_bottle_sansufentanyl), Dm.list(LOCATION_BACKPACK), flavour_text: I18n.T("You've been provided with medication to help manage your condition. Take it regularly to avoid complications."), notify_player: TRUE);
        await give_item_to_holder(typeof(obj_item_healthanalyzer_simple_disease), Dm.list(LOCATION_BACKPACK));
    }
}
