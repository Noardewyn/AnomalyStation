// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/baseturf_skipover.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the markers that sit in a turf's baseturfs list (the shuttle's bottom, a trapdoor's bottom, the z-level's bottom).
// The var blocks are generated.

// This is a typepath to just sit in baseturfs and act as a marker for other things.
// tg: code/game/turfs/baseturf_skipover.dm:2
public partial class turf_baseturf_skipover : turf
{
    // tg: code/game/turfs/baseturf_skipover.dm:6
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        stack_trace(Dm.text("[]([]) was instanced which should never happen. Changing into the next baseturf down...", this, type), "code/game/turfs/baseturf_skipover.dm", 8);
        Waiting.NoSleep(ScrapeAway());
        return dot;
    }
}

// tg: code/game/turfs/baseturf_skipover.dm:11
public partial class turf_baseturf_skipover_shuttle : turf_baseturf_skipover
{
}

// tg: code/game/turfs/baseturf_skipover.dm:15
public partial class turf_baseturf_skipover_trapdoor : turf_baseturf_skipover
{
}

// tg: code/game/turfs/baseturf_skipover.dm:19
[DmPath("/turf/baseturf_bottom")]
public partial class turf_baseturf_bottom : turf
{
}
