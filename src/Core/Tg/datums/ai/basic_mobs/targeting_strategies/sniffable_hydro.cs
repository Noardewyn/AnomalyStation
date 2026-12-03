// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/targeting_strategies/sniffable_hydro.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Accepts hydroponics trays with a growing seed that are not too weedy or pest-ridden, and visible.
// tg: code/datums/ai/basic_mobs/targeting_strategies/sniffable_hydro.dm:2
public partial class datum_targeting_strategy_sniffable_hydro : datum_targeting_strategy
{
    // tg: code/datums/ai/basic_mobs/targeting_strategies/sniffable_hydro.dm:4
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        obj_machinery_hydroponics candidate = target as obj_machinery_hydroponics;
        if (candidate == null)
            return FALSE;
        if (candidate.myseed == null)
            return FALSE;
        if (candidate.weedlevel > 5 || candidate.pestlevel > 5)
            return FALSE;
        return can_see(living_mob, candidate, vision_range);
    }
}
