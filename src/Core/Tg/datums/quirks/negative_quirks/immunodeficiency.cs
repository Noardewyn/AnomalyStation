// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/negative_quirks/immunodeficiency.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var block is generated.

// tg: code/datums/quirks/negative_quirks/immunodeficiency.dm:1
public partial class datum_quirk_item_quirk_immunodeficiency : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/negative_quirks/immunodeficiency.dm:15
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(
            typeof(obj_item_clothing_mask_surgical),
            Dm.list(
                LOCATION_MASK,
                LOCATION_BACKPACK,
                LOCATION_HANDS));
        await give_item_to_holder(
            typeof(obj_item_storage_pill_bottle_immunodeficiency),
            Dm.list(
                LOCATION_LPOCKET,
                LOCATION_RPOCKET,
                LOCATION_BACKPACK,
                LOCATION_HANDS));
    }
}
