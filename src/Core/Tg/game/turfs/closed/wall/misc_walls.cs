// Translated from tgstation (snapshot 1d99bd7f): code/game/turfs/closed/wall/misc_walls.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The runed metal wall, the rusted wall and the rusted reinforced wall (Lavaland's cult altar, greed and pride ruins, the fountain hall,
// the envy ruin, the shoe factory and the space ruins), and the living meat wall (its meat material). The var blocks are generated.

// tg: code/game/turfs/closed/wall/misc_walls.dm:2
public partial class turf_closed_wall_mineral_cult : turf_closed_wall_mineral
{
    // tg: code/game/turfs/closed/wall/misc_walls.dm:14
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        Dm.@new<obj_effect_temp_visual_cult_turf>(this);
        return base.Initialize(mapload, __extra);
    }

    // tg: code/game/turfs/closed/wall/misc_walls.dm:18
    public override async DmTask devastate_wall()
    {
        Dm.@new(sheet_type, get_turf(this), sheet_amount);
        await DmTask.CompletedTask;
    }
}

// tg: code/game/turfs/closed/wall/misc_walls.dm:45
public partial class turf_closed_wall_rust : turf_closed_wall
{
    // tg: code/game/turfs/closed/wall/misc_walls.dm:49
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_rust)));
        return dot;
    }
}

// tg: code/game/turfs/closed/wall/misc_walls.dm:60
public partial class turf_closed_wall_r_wall_rust : turf_closed_wall_r_wall
{
    // tg: code/game/turfs/closed/wall/misc_walls.dm:65
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddElement(typeof(datum_element_rust)));
        return dot;
    }
}

// tg: code/game/turfs/closed/wall/misc_walls.dm:116
public partial class turf_closed_wall_material_meat : turf_closed_wall_material
{
    // tg: code/game/turfs/closed/wall/misc_walls.dm:122
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(set_custom_materials(Dm.list(Dm.kv(Waiting.NoSleep(SSmaterials.get_material(typeof(datum_material_meat))), SHEET_MATERIAL_AMOUNT))));
        return dot;
    }
}
