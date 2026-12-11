// Translated from tgstation (snapshot 1d99bd7f): code/modules/awaymissions/mission_code/murderdome.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the indestructible grille (the ruins' fences and cult altar walls) and the arena's barricade, which leaves a dead
// barrier that puts it back three minutes later. The var blocks are generated.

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

// tg: code/modules/awaymissions/mission_code/murderdome.dm:24
public partial class obj_structure_barricade_security_murderdome : obj_structure_barricade_security
{
    // tg: code/modules/awaymissions/mission_code/murderdome.dm:28
    public override void make_debris()
    {
        Dm.@new<obj_effect_murderdome_dead_barricade>(get_turf(this));
    }
}

// tg: code/modules/awaymissions/mission_code/murderdome.dm:31
public partial class obj_effect_murderdome_dead_barricade : obj_effect_murderdome
{
    // tg: code/modules/awaymissions/mission_code/murderdome.dm:38
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        _addtimer(Dm.@new<datum_callback>(this, nameof(respawn)), 3 * MINUTES, file: "code/modules/awaymissions/mission_code/murderdome.dm", line: 40);
        return dot;
    }

    // tg: code/modules/awaymissions/mission_code/murderdome.dm:42
    public virtual void respawn()
    {
        if (!QDELETED(this))
        {
            Dm.@new<obj_structure_barricade_security_murderdome>(get_turf(this));
            qdel(this);
        }
    }
}
