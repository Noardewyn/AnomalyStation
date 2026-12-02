// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/cursed/cursed_behaviors.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file. tg's cursed.bt.json throws with the haunted variant; this one is declared but no tree uses it.

/// Cursed variant: keeps target if still in range when throws are exhausted.
// tg: code/datums/ai/cursed/cursed_behaviors.dm:2
public partial class datum_bt_node_ai_behavior_throw_attack_cursed : datum_bt_node_ai_behavior_throw_attack
{
    // tg: code/datums/ai/cursed/cursed_behaviors.dm:4
    public override object on_throws_exhausted(datum_ai_controller controller = null, atom throw_target = null, object target_key = null, object throw_count_key = null)
    {
        controller.set_blackboard_key(throw_count_key, 0);
        if (get_dist(throw_target, controller.pawn) > CURSED_VIEW_RANGE)
            controller.clear_blackboard_key(target_key);
        return Dm.bitor(AI_BEHAVIOR_INSTANT, AI_BEHAVIOR_FAILED);
    }
}
