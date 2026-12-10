// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/musician.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/musician.dm:1
public partial class datum_quirk_item_quirk_musician : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/positive_quirks/musician.dm:12
    public override async DmTask add_unique(client client_source = null)
    {
        await give_item_to_holder(typeof(obj_item_choice_beacon_music), Dm.list(LOCATION_BACKPACK, LOCATION_HANDS));
    }
}
