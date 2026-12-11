// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/trader/trader.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the trader, a basic mob dressed from a corpse spawner with a gun in hand, who sells and buys through its trader
// component, shoots back when attacked and sets up shop for its first customer; Mr. Bones is data. The var blocks are generated.

// tg: code/modules/mob/living/basic/trader/trader.dm:1
public partial class mob_living_basic_trader : mob_living_basic
{
    // tg: code/modules/mob/living/basic/trader/trader.dm:44
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        apply_dynamic_human_appearance(this, species_path: species_path, mob_spawn_path: spawner_path, r_hand: held_weapon_visual);

        datum_trader_data trader_data = Dm.@new(trader_data_path) as datum_trader_data;
        Waiting.NoSleep(AddComponent(typeof(datum_component_trader), Dm.named("trader_data", trader_data)));
        Waiting.NoSleep(AddComponent(typeof(datum_component_ranged_attacks), Dm.named("casing_type", ranged_attack_casing), Dm.named("projectile_sound", ranged_attack_sound), Dm.named("cooldown_time", 3 * SECONDS)));
        Waiting.NoSleep(AddElement(typeof(datum_element_ai_retaliate)));
        Waiting.NoSleep(AddElement(typeof(datum_element_ai_swap_combat_mode), BB_CURRENT_TARGET, string_list(trader_data.say_phrases[TRADER_BATTLE_START_PHRASE] as DmList), string_list(trader_data.say_phrases[TRADER_BATTLE_END_PHRASE] as DmList)));
        if (Dm.truthy(LAZYLEN(loot)))
        {
            loot = string_list(loot) as DmList;
            Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), loot));
        }

        datum_action_setup_shop setup_shop = Dm.@new<datum_action_setup_shop>(this, trader_data.shop_spot_type, trader_data.sign_type, trader_data.sell_sound, trader_data.say_phrases[TRADER_SHOP_OPENING_PHRASE]);
        Waiting.NoSleep(setup_shop.Grant(this));
        ((datum_ai_controller)ai_controller).set_blackboard_key(BB_SETUP_SHOP, setup_shop);
        return dot;
    }

    // tg: code/modules/mob/living/basic/trader/trader.dm:63
    public override object get_unconscious_appearance()
    {
        return get_generic_humanoid_static_appearance();
    }
}
