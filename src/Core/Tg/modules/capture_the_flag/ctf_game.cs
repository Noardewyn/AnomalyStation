// Translated from tgstation (snapshot 1d99bd7f): code/modules/capture_the_flag/ctf_game.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// PARTIAL: only the reinforced table of the capture the flag arena (the ruins' tables); the game itself is not ported. The var block is
// generated.

// tg: code/modules/capture_the_flag/ctf_game.dm:469
public partial class obj_structure_table_reinforced_ctf : obj_structure_table_reinforced
{
    // tg: code/modules/capture_the_flag/ctf_game.dm:472
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER, TOOL_ACT_SECONDARY));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_WRENCH, TOOL_ACT_SECONDARY));
        return dot;
    }
}
