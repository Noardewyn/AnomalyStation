// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/signpost.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the lit signpost (the island brawl domain's), the salvation signpost that offers the way home
// (datums/components/houlihan_teleport.cs) and the void's signpost. The var blocks are generated.

// tg: code/modules/awaymissions/signpost.dm:1
public partial class obj_structure_signpost : obj_structure
{
    // tg: code/modules/awaymissions/signpost.dm:16
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        base.Initialize(mapload, __extra);
        Waiting.NoSleep(set_light(2));
        return INITIALIZE_HINT_LATELOAD;
    }

    // tg: code/modules/awaymissions/signpost.dm:21
    public override void LateInitialize(params object[] __extra)
    {
        // This is here cause we wanna be super sure zlevels is properly initialized
        if (Dm.truthy(teleports))
            Waiting.NoSleep(AddComponent(typeof(datum_component_houlihan_teleport), question, zlevels));
    }
}

// tg: code/modules/awaymissions/signpost.dm:34
public partial class obj_structure_signpost_void : obj_structure_signpost
{
    // tg: code/modules/awaymissions/signpost.dm:43
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(set_light(range, power));
        return dot;
    }
}
