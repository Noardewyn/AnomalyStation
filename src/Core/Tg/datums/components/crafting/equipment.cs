// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/crafting/equipment.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the recipes that take a radio (the radio gloves, and the black market uplink of market_uplink.dm:166) keep headsets and
// intercoms out of it. The other equipment recipes only set vars; the var blocks are generated (D111), the shared blacklist lives in
// TgState (rules 10.6).

// tg: code/datums/components/crafting/equipment.dm:36
public partial class datum_crafting_recipe_radio_containing : datum_crafting_recipe
{
    /// Shared blacklist of all the radio types for anything that uses a radio in its construction, so we don't repeat it.
    // tg: code/datums/components/crafting/equipment.dm:39  var/static/list/radio_types_blacklist (a type-level static, rules 10.6)
    private static ref DmList radio_types_blacklist => ref TgState.Current.datum_crafting_recipe_radio_containing__radio_types_blacklist;

    // tg: code/datums/components/crafting/equipment.dm:41
    [DmParams()]
    public override async DmTask New(params object[] __extra)
    {
        if (radio_types_blacklist == null)
        {
            // because we got shit like /obj/item/radio/off ... WHY!?!
            radio_types_blacklist = typecacheof(Dm.list(typeof(obj_item_radio_headset), typeof(obj_item_radio_intercom))) as DmList;
        }
        blacklist = radio_types_blacklist;
        await base.New(__extra);
    }
}

public sealed partial class TgState
{
    // tg: code/datums/components/crafting/equipment.dm:39  var/static/list/radio_types_blacklist
    internal DmList datum_crafting_recipe_radio_containing__radio_types_blacklist;
}
