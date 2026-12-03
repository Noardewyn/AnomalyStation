// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/targeting_strategies/treatable_hydro.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

/// Accepts hydroponics trays that need watering (if pawn holds a watering can) or weeding/dead plant removal.
/// Reads thresholds from the controller blackboard.
// tg: code/datums/ai/basic_mobs/targeting_strategies/treatable_hydro.dm:3
public partial class datum_targeting_strategy_treatable_hydro : datum_targeting_strategy
{
    // tg: code/datums/ai/basic_mobs/targeting_strategies/treatable_hydro.dm:5
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        obj_machinery_hydroponics hydro = target as obj_machinery_hydroponics;
        if (hydro == null || hydro.myseed == null)
            return FALSE;
        if (controller == null)
            return FALSE;
        object waterlevel_threshold = controller.blackboard[BB_WATERLEVEL_THRESHOLD];
        object weedlevel_threshold = controller.blackboard[BB_WEEDLEVEL_THRESHOLD];
        if (hydro.waterlevel < Dm.num(waterlevel_threshold))
        {
            if (Dm.locate<obj_item_reagent_containers_cup_watering_can>(living_mob) != null)
                return TRUE;
        }
        return Dm.num(hydro.weedlevel > Dm.num(weedlevel_threshold) || hydro.plant_status == HYDROTRAY_PLANT_DEAD);
    }
}
