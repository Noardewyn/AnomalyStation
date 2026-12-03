// Translated from tgstation (snapshot 1d99bd7f): code/modules/mapfluff/ruins/objects_and_mobs/museum.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The museum's cafeteria hotdog vendor, free and screwed shut. The rest of the file (the museum ruin's exhibits, keycards and
// guards) comes with the space ruins. The var block is generated.

// tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:162
public partial class obj_machinery_vending_hotdog_museum : obj_machinery_vending_hotdog
{
    // tg: code/modules/mapfluff/ruins/objects_and_mobs/museum.dm:165
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_SCREWDRIVER, TOOL_ACT_PRIMARY));
        Waiting.NoSleep(AddElement(typeof(datum_element_tool_blocker), TOOL_CROWBAR, TOOL_ACT_PRIMARY));
        return dot;
    }
}
