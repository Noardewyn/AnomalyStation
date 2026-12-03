// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/targeting_strategies/beamable_hydro.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Accepts hydroponics trays whose plant health is below the seed's endurance threshold.
// tg: code/datums/ai/basic_mobs/targeting_strategies/beamable_hydro.dm:2
public partial class datum_targeting_strategy_beamable_hydro : datum_targeting_strategy
{
    // tg: code/datums/ai/basic_mobs/targeting_strategies/beamable_hydro.dm:4
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        obj_machinery_hydroponics hydro = target as obj_machinery_hydroponics;
        if (hydro == null || hydro.myseed == null)
            return FALSE;
        return Dm.num(Dm.num(hydro.plant_health) < hydro.myseed.endurance);
    }
}
