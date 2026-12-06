// Translated from tgstation (snapshot 1d99bd7f): code/game/area/areas/centcom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: the supply pod loading bays, which register themselves for the pod launcher; the other CentCom areas only change vars.
// The var blocks are generated.

// tg: code/game/area/areas/centcom.dm:87
public partial class area_centcom_central_command_areas_supplypod_loading : area_centcom_central_command_areas_supplypod
{
    // tg: code/game/area/areas/centcom.dm:91
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        if (!Dm.truthy(loading_id))
            throw Dm.CRASH(Dm.text("[] created without a loading_id", type), "code/game/area/areas/centcom.dm", 93);
        if (Dm.truthy(GLOB.supplypod_loading_bays[loading_id]))
            throw Dm.CRASH(Dm.text("Duplicate loading bay area: [] ([])", type, loading_id), "code/game/area/areas/centcom.dm", 95);
        GLOB.supplypod_loading_bays[loading_id] = this;
        return dot;
    }
}
