// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/mission_code/murderdome.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the indestructible grille (the ruins' fences and cult altar walls); the arena's other types are data. The var block is generated.

// tg: code/modules/awaymissions/mission_code/murderdome.dm:10
public partial class obj_structure_grille_indestructible : obj_structure_grille
{
    // tg: code/modules/awaymissions/mission_code/murderdome.dm:15
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER, TOOL_ACT_PRIMARY));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_WIRECUTTER, TOOL_ACT_PRIMARY));
        return dot;
    }
}
