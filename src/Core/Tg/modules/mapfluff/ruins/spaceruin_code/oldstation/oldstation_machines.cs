// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_machines.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the old computer of the derelicts and the meta central domain, its keyboard and screen picked at random. The var
// block is generated.

// tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_machines.dm:1
public partial class obj_machinery_computer_old : obj_machinery_computer
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/oldstation/oldstation_machines.dm:6
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        icon_keyboard = Dm.str(pick("generic_key", "med_key"));
        icon_screen = Dm.str(pick("generic", "comm_monitor", "comm_logs"));
        return base.Initialize(mapload, __extra);
    }
}
