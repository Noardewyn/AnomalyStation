// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/targeting_strategies/befriendable_cultist.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Accepts carbon cultists that the pawn has not already befriended.
// tg: code/datums/ai/basic_mobs/targeting_strategies/befriendable_cultist.dm:2
public partial class datum_targeting_strategy_befriendable_cultist : datum_targeting_strategy
{
    // tg: code/datums/ai/basic_mobs/targeting_strategies/befriendable_cultist.dm:4
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        if (!iscarbon(target))
            return FALSE;
        mob_living_carbon carbon_target = (mob_living_carbon)target;
        if (!Dm.truthy(IS_CULTIST(carbon_target)))
            return FALSE;
        return Dm.num(!Dm.truthy(living_mob.has_ally(carbon_target)));
    }
}
