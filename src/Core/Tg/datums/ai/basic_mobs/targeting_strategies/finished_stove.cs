// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/targeting_strategies/finished_stove.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Accepts closed ovens whose tray holds finished (no longer bakeable) goods.
// tg: code/datums/ai/basic_mobs/targeting_strategies/finished_stove.dm:2
public partial class datum_targeting_strategy_finished_stove : datum_targeting_strategy
{
    // tg: code/datums/ai/basic_mobs/targeting_strategies/finished_stove.dm:4
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        obj_machinery_oven_range candidate = target as obj_machinery_oven_range;
        if (candidate == null || Dm.truthy(candidate.open) || Dm.length(candidate.used_tray?.contents) == 0)
            return FALSE;
        foreach (atom baking in Dm.each<atom>(candidate.used_tray.contents))
        {
            if (HAS_TRAIT(baking, TRAIT_BAKEABLE))
                return FALSE;
        }
        return TRUE;
    }
}
