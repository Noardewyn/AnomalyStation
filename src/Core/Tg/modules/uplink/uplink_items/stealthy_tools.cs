// Translated from tgstation (snapshot 1d99bd7f): code/modules/uplink/uplink_items/stealthy_tools.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The entries' procs (the entries and their categories are the generated var blocks).

// tg: code/modules/uplink/uplink_items/stealthy_tools.dm:60
public partial class datum_uplink_item_stealthy_tools_emplight : datum_uplink_item_stealthy_tools
{
    // tg: code/modules/uplink/uplink_items/stealthy_tools.dm:68
    public override async DmTask New(params object[] __extra)
    {
        await base.New(__extra);
        if (HAS_TRAIT(SSstation, STATION_TRAIT_CYBERNETIC_REVOLUTION))
            cost *= 3;
    }
}

// tg: code/modules/uplink/uplink_items/stealthy_tools.dm:114
public partial class datum_uplink_item_stealthy_tools_telecomm_blackout : datum_uplink_item_stealthy_tools
{
    // tg: code/modules/uplink/uplink_items/stealthy_tools.dm:124
    public override async DmTask<object> spawn_item(object spawn_path = null, mob user = null, datum_uplink_handler uplink_handler = null, atom_movable source = null)
    {
        await force_event(typeof(datum_round_event_control_communications_blackout), "a syndicate virus");
        return source; //For log icon
    }
}

// tg: code/modules/uplink/uplink_items/stealthy_tools.dm:128
public partial class datum_uplink_item_stealthy_tools_blackout : datum_uplink_item_stealthy_tools
{
    // tg: code/modules/uplink/uplink_items/stealthy_tools.dm:138
    public override async DmTask<object> spawn_item(object spawn_path = null, mob user = null, datum_uplink_handler uplink_handler = null, atom_movable source = null)
    {
        await force_event(typeof(datum_round_event_control_grid_check), "a syndicate virus");
        return source; //For log icon
    }
}
