// Translated from tgstation (snapshot 1d99bd7f): code/datums/quirks/positive_quirks/settler.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file; the var blocks are generated.

// tg: code/datums/quirks/positive_quirks/settler.dm:1
public partial class datum_quirk_settler : datum_quirk
{
    // tg: code/datums/quirks/positive_quirks/settler.dm:26
    public override async DmTask add(client client_source = null)
    {
        var human_quirkholder = quirk_holder as mob_living_carbon_human;
        await human_quirkholder.set_mob_height(HUMAN_HEIGHT_SHORTEST);
        await human_quirkholder.add_movespeed_modifier(typeof(datum_movespeed_modifier_settler));
        human_quirkholder.add_traits(settler_traits, QUIRK_TRAIT);
    }

    // tg: code/datums/quirks/positive_quirks/settler.dm:32
    public override async DmTask remove(params object[] __extra)
    {
        if (QDELING(quirk_holder))
            return;
        var human_quirkholder = quirk_holder as mob_living_carbon_human;
        await human_quirkholder.set_mob_height(HUMAN_HEIGHT_MEDIUM);
        human_quirkholder.remove_movespeed_modifier(typeof(datum_movespeed_modifier_settler));
        human_quirkholder.remove_traits(settler_traits, QUIRK_TRAIT);
    }
}
