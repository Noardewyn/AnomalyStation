// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/trader/trader_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trader's controllers are data (their behaviour tree is trader.bt.json); the shop setup behaviour. The var
// blocks are generated.

///Triggers the shop setup action and clears the first customer key
// tg: code/modules/mob/living/basic/trader/trader_ai.dm:18
public partial class datum_bt_node_ai_behavior_setup_shop : datum_bt_node_ai_behavior
{
    // tg: code/modules/mob/living/basic/trader/trader_ai.dm:21
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        object async_flags = handle_async();
        if (Dm.truthy(async_flags))
            return async_flags;

        return start_async();
    }

    // tg: code/modules/mob/living/basic/trader/trader_ai.dm:28
    public override async DmTask<object> perform_async(datum_ai_controller controller = null)
    {
        datum_action_setup_shop shop = controller.blackboard[BB_SETUP_SHOP] as datum_action_setup_shop;
        if (!Dm.truthy(async_still_valid()))
            return null;
        if (shop == null || !Dm.truthy(controller.blackboard_key_exists(BB_FIRST_CUSTOMER)))
            return Dm.bitor(AI_BEHAVIOR_DELAY, AI_BEHAVIOR_FAILED);
        object result = await shop.Trigger();
        controller.clear_blackboard_key(BB_FIRST_CUSTOMER);
        finish_async(Dm.truthy(result) ? AI_BEHAVIOR_SUCCEEDED : AI_BEHAVIOR_FAILED);
        return null;
    }
}
