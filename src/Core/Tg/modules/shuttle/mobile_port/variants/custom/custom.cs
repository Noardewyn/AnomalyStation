// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/mobile_port/variants/custom/custom.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the mobile docking port of a custom shuttle, which remembers its default area, its master blueprints and its two
// consoles, and flies only with engines. The var block is generated.

// tg: code/modules/shuttle/mobile_port/variants/custom/custom.dm:1
public partial class obj_docking_port_mobile_custom : obj_docking_port_mobile
{
    // tg: code/modules/shuttle/mobile_port/variants/custom/custom.dm:10
    [DmParams("mapload", "areas")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        DmList areas = Dm.arg<DmList>(__extra, 0);
        object dot = base.Initialize(mapload, __extra);
        default_area = areas[1] as area;
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom.dm:14
    public override object Destroy(float? force = null)
    {
        object dot = base.Destroy(force);
        qdel(default_area);
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom.dm:18
    public override object canMove()
    {
        return Dm.truthy(base.canMove()) && current_engine_power > 0 ? TRUE : FALSE;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom.dm:21
    [DmParams("mod")]
    public override float get_engine_coeff(float mod = 0)
    {
        float thrust_ratio = ((current_engine_power + mod) * CUSTOM_ENGINE_POWER_MULTIPLIER) / (turf_count + CUSTOM_ENGINE_POWER_TURF_COUNT_OFFSET);
        float calculated_multiplier = 2 * (1 - Dm.pow(NUM_E, -thrust_ratio));
        return calculated_multiplier != 0 ? Math.Clamp(1 / calculated_multiplier, CUSTOM_ENGINE_COEFF_MIN, CUSTOM_ENGINE_COEFF_MAX) : CUSTOM_ENGINE_COEFF_MAX;
    }
}
