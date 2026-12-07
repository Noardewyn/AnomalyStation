// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the cyborg mothership's docking ports, circuit boards and consoles (the bridge console's GPS signal, the navigation
// computer that a war declaration jams) and the blackbox holodisk. The var blocks are generated.

/// Console used on the cyborg_mothership bridge. Comes with GPS pre-baked.
// tg: code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm:39
public partial class obj_machinery_computer_shuttle_cyborg_mothership_bridge : obj_machinery_computer_shuttle_cyborg_mothership
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm:44
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_gps), SPACE_SIGNAL_GPSTAG));
        return dot;
    }
}

// tg: code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm:48
public partial class obj_machinery_computer_camera_advanced_shuttle_docker_cyborg_mothership : obj_machinery_computer_camera_advanced_shuttle_docker
{
    // tg: code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm:59
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        GLOB.jam_on_wardec.Add(this);
        return dot;
    }

    // tg: code/modules/mapfluff/ruins/spaceruin_code/cyborgmothership.dm:63
    public override object Destroy(float? force = null)
    {
        GLOB.jam_on_wardec.Remove(this);
        return base.Destroy(force);
    }
}
