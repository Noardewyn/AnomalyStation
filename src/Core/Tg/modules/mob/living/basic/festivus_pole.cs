// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/festivus_pole.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg: code/modules/mob/living/basic/festivus_pole.dm:4
public partial class mob_living_basic_festivus : mob_living_basic
{
    ///how much charge we give off to cells around us when rubbed
    // tg: code/modules/mob/living/basic/festivus_pole.dm:2
    public const float FESTIVUS_RECHARGE_VALUE = 0.075f * STANDARD_CELL_CHARGE;

    // tg: code/modules/mob/living/basic/festivus_pole.dm:46
    [DmParams("mapload")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        Waiting.NoSleep(AddComponent(typeof(datum_component_seethrough_mob)));
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_item_stack_rods)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_aggro_emote), Dm.named("emote_list", string_list(Dm.list("growls"))), Dm.named("emote_chance", 20)));
        grant_actions_by_list(Dm.list(Dm.kv(typeof(datum_action_cooldown_mob_cooldown_charge_apc), BB_FESTIVE_APC)));
        return dot;
    }

    // tg: code/modules/mob/living/basic/festivus_pole.dm:62
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        object dot = await base.attack_hand(user, modifiers, __extra);
        if (user is mob_living living_user && Dm.truthy(living_user.combat_mode))
            return dot;
        visible_message(span_warning(I18n.T("[] crackles with static electricity!", this)));
        foreach (atom affected in Dm.each<atom>(range(2, get_turf(this))))
        {
            if (affected is obj_item_stock_parts_power_store_cell cell)
            {
                await cell.give(FESTIVUS_RECHARGE_VALUE);
                cell.update_appearance();
            }
            if (affected is mob_living_silicon_robot robot)
            {
                if (robot.cell is obj_item_stock_parts_power_store robot_cell)
                    await robot_cell.give(FESTIVUS_RECHARGE_VALUE);
            }
            if (affected is obj_machinery_power_apc apc_target)
            {
                if (apc_target.cell is obj_item_stock_parts_power_store apc_cell)
                    await apc_cell.give(FESTIVUS_RECHARGE_VALUE);
            }
        }
        return dot;
    }
}
