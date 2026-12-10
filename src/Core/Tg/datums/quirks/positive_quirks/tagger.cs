// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/tagger.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/tagger.dm:1
public partial class datum_quirk_item_quirk_tagger : datum_quirk_item_quirk
{
    // tg: code/datums/quirks/positive_quirks/tagger.dm:21
    public override async DmTask add_unique(client client_source = null)
    {
        var can = Dm.@new<obj_item_toy_crayon_spraycan>();
        can.set_painting_tool_color(client_source?.prefs.read_preference(typeof(datum_preference_color_paint_color)));
        await give_item_to_holder(can, Dm.list(LOCATION_BACKPACK, LOCATION_HANDS));
    }
}
