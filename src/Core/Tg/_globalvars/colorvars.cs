// Translated from tgstation (snapshot 1d99bd7f): code/_globalvars/colorvars.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class datum_controller_global_vars
{
    // tg: code/_globalvars/colorvars.dm:1  GLOBAL_LIST_INIT(color_vars, list("color"))
    public DmList color_vars;

    // tg: code/_globalvars/colorvars.dm:1
    public virtual void InitGlobalcolor_vars()
    {
        color_vars = Dm.list("color");
        Dm.append(ref gvars_datum_init_order, "color_vars");
    }
}
