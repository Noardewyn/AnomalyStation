// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/shuttle_consoles/white_ship.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the white ship's consoles (their vars are generated): the bridge console's distress signal on the GPS, and
// the navigation computer that a war declaration jams.

/// Console used on the whiteship bridge. Comes with GPS pre-baked.
// tg: code/modules/shuttle/shuttle_consoles/white_ship.dm:10
public partial class obj_machinery_computer_shuttle_white_ship_bridge : obj_machinery_computer_shuttle_white_ship
{
    // tg: code/modules/shuttle/shuttle_consoles/white_ship.dm:15
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_gps), SPACE_SIGNAL_GPSTAG_WHITE_SHIP));
        return dot;
    }
}

// tg: code/modules/shuttle/shuttle_consoles/white_ship.dm:19
public partial class obj_machinery_computer_camera_advanced_shuttle_docker_whiteship : obj_machinery_computer_camera_advanced_shuttle_docker
{
    // tg: code/modules/shuttle/shuttle_consoles/white_ship.dm:31
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        GLOB.jam_on_wardec.Add(this);
        return dot;
    }

    // tg: code/modules/shuttle/shuttle_consoles/white_ship.dm:35
    public override object Destroy(float? force = null)
    {
        GLOB.jam_on_wardec.Remove(this);
        return base.Destroy(force);
    }
}
