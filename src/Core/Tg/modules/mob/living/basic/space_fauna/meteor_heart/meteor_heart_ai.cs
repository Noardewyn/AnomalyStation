// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the meteor heart's AI controller (a spellcasting AI that does not move; its tree is tg's meteor_heart.bt.json) and
// the behavior that stands it down after a while without a target. The var blocks are generated.

/// After enough time with no target, calls deaggro() on the meteor heart to shut down the AI and reset visuals.
// tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm:10
public partial class datum_bt_node_ai_behavior_meteor_heart_deaggro : datum_bt_node_ai_behavior
{
    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm:14
    public override async DmTask<object> setup(datum_ai_controller controller = null)
    {
        object dot = await base.setup(controller);
        timerid = _addtimer(Dm.@new<datum_callback>(this, nameof(finish_action), controller, TRUE), deaggro_delay, Dm.bitor(TIMER_UNIQUE, TIMER_STOPPABLE), file: "code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm", line: 16);
        return dot;
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm:18
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        return AI_BEHAVIOR_DELAY;
    }

    // tg: code/modules/mob/living/basic/space_fauna/meteor_heart/meteor_heart_ai.dm:21
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        deltimer(timerid);
        timerid = null;
        if (!Dm.truthy(succeeded))
            return;
        mob_living_basic_meteor_heart heart = controller.pawn as mob_living_basic_meteor_heart;
        if (heart != null)
            await heart.deaggro();
    }
}
