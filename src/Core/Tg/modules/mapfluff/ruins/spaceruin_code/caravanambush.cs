// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/caravanambush.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the caravan ambush's tools, circuit boards and shuttle consoles; a war declaration jams every navigation computer on
// the jam list. The var blocks are generated.

// tg: code/modules/mapfluff/ruins/spaceruin_code/caravanambush.dm:66
public partial class obj_machinery_computer_camera_advanced_shuttle_docker_caravan : obj_machinery_computer_camera_advanced_shuttle_docker
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/caravanambush.dm:66
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        GLOB.jam_on_wardec.Add(this);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/caravanambush.dm:70
    public override object Destroy(float? force = null)
    {
        GLOB.jam_on_wardec.Remove(this);
        return base.Destroy(force);
    }
}
