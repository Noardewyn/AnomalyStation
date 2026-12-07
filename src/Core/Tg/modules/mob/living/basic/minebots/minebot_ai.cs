// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/minebots/minebot_ai.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the minebot's AI. Its controller, its two subtrees and their trees are generated (the trees are tg's compiled
// .bt.json files, BehaviorTrees/); here are the behaviours the trees use (mining at range, the SOS message, repairing a node
// drone, collecting ore, a befriend check, ranged attacks that avoid friendly fire), the targeting strategies for miners and for
// unconscious humans, and the pet commands its owner gives.

/// Mineral wall finder that skips turfs in the blacklist and the previously unreachable wall.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:25
public partial class datum_bt_node_ai_behavior_find_mineral_wall_minebot : datum_bt_node_ai_behavior_find_mineral_wall
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:27
    public override async DmTask<object> check_if_mineable(datum_ai_controller controller = null, turf target_wall = null)
    {
        DmList forbidden = controller.blackboard[BB_BLACKLIST_MINERAL_TURFS] as DmList;
        turf previous_unreachable = controller.blackboard[BB_PREVIOUS_UNREACHABLE_WALL] as turf;
        if (Dm.truthy(is_type_in_list(target_wall, forbidden)) || target_wall == previous_unreachable)
            return FALSE;
        controller.clear_blackboard_key(BB_PREVIOUS_UNREACHABLE_WALL);
        return await base.check_if_mineable(controller, target_wall);
    }
}

/// Mines a mineral turf at range using RangedAttack rather than ai_interact.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:36
public partial class datum_bt_node_ai_behavior_minebot_mine_turf : datum_bt_node_ai_behavior
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:40
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living_basic living_pawn = controller.pawn as mob_living_basic;
        turf target = controller.blackboard[target_key] as turf;
        if (QDELETED(target))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        if (Dm.truthy(check_obstacles_in_path(controller, target)))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        if (!Dm.truthy(living_pawn.combat_mode))
            living_pawn.set_combat_mode(TRUE);
        Waiting.NoSleep(living_pawn.RangedAttack(target));
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:51
    public virtual object check_obstacles_in_path(datum_ai_controller controller = null, turf target = null)
    {
        mob_living source = controller.pawn as mob_living;
        DmList turfs_in_path = Dm.sub(get_line(source, target), target) as DmList;
        foreach (turf turf_ in Dm.each<turf>(turfs_in_path))
        {
            if (Dm.truthy(Waiting.NoSleep(turf_.is_blocked_turf(ignore_atoms: Dm.list(source)))))
            {
                controller.set_blackboard_key(BB_PREVIOUS_UNREACHABLE_WALL, target);
                return TRUE;
            }
        }
        return FALSE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:60
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        controller.clear_blackboard_key(target_key);
    }
}

/// Sends a radio SOS message for a dead or unconscious miner. Clears the target key on finish.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:64
public partial class datum_bt_node_ai_behavior_send_sos_message : datum_bt_node_ai_behavior
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:68
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living_carbon target = controller.blackboard[target_key] as mob_living_carbon;
        mob_living living_pawn = controller.pawn as mob_living;
        if (QDELETED(target) || Dm.truthy(is_station_level(target.z)))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        turf target_turf = get_turf(target) as turf;
        obj_item_implant_radio radio_implant = Dm.locate<obj_item_implant_radio>(living_pawn.contents);
        if (radio_implant == null)
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        string message = Dm.text("ALERT, [] in need of help at coordinates: [], [], []!", target, target_turf.x, target_turf.y, target_turf.z);
        radio_implant.radio.talk_into(living_pawn, message, RADIO_CHANNEL_SUPPLY);
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:80
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        controller.clear_blackboard_key(target_key);
    }
}

/// Moves adjacent to an allied node drone and repairs it if its health is below the threshold.
/// Fails if the drone is healthy, not allied, or repair is disabled.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:86
public partial class datum_bt_node_ai_behavior_repair_drone : datum_bt_node_ai_behavior
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:90
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living target = controller.blackboard[target_key] as mob_living;
        if (QDELETED(target))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        if (!Dm.truthy(controller.blackboard[BB_MINEBOT_REPAIR_DRONE]))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        mob_living living_pawn = controller.pawn as mob_living;
        if (!Dm.truthy(living_pawn.has_ally(target)))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        if (Dm.num(target.health) >= Dm.num(target.maxHealth) * Dm.num(repair_threshold))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        Waiting.Detach(living_pawn.say(Dm.text("REPAIRING []!", target))); // INVOKE_ASYNC
        Waiting.Detach(controller.ai_interact(target)); // INVOKE_ASYNC
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }
}

/// Turns off combat mode then interacts with a nearby ore to collect it. Clears the target key on finish.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:114
public partial class datum_bt_node_ai_behavior_collect_ore_minebot : datum_bt_node_ai_behavior_collect_ore
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:118
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        obj_item_stack_ore target = controller.blackboard[target_key] as obj_item_stack_ore;
        if (QDELETED(target))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        mob_living living_pawn = controller.pawn as mob_living;
        if (Dm.truthy(living_pawn.combat_mode))
            living_pawn.set_combat_mode(FALSE);
        Waiting.Detach(controller.ai_interact(target)); // INVOKE_ASYNC
        return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_SUCCEEDED;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:128
    public override async DmTask finish_action(datum_ai_controller controller = null, object succeeded = null)
    {
        await base.finish_action(controller, succeeded);
        controller.clear_blackboard_key(target_key);
    }
}

/// befriend_target variant that fails immediately if the target is already an ally used to gate the drone-defend block.
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:133
public partial class datum_bt_node_ai_behavior_befriend_target_check_ally : datum_bt_node_ai_behavior_befriend_target
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:135
    public override object perform(object seconds_per_tick = null, datum_ai_controller controller = null)
    {
        mob_living living_pawn = controller.pawn as mob_living;
        mob_living living_target = controller.blackboard[target_key] as mob_living;
        if (QDELETED(living_target) || Dm.truthy(living_pawn.has_ally(living_target)))
            return AI_BEHAVIOR_DELAY | AI_BEHAVIOR_FAILED;
        return base.perform(seconds_per_tick, controller);
    }
}

/// Accepts humans with TRAIT_ROCK_STONER (miners).
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:146
public partial class datum_targeting_strategy_rock_stoner : datum_targeting_strategy
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:148
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        if (!istype(target, typeof(mob_living_carbon_human)))
            return FALSE;
        return HAS_TRAIT(target, TRAIT_ROCK_STONER);
    }
}

/// Accepts unconscious or dead humans that have a mind (i.e., real players/NPCs that need SOS).
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:157
public partial class datum_targeting_strategy_unconscious_human : datum_targeting_strategy
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:159
    public override async DmTask<object> is_valid_target(mob_living living_mob = null, atom target = null, object vision_range = null, datum_ai_controller controller = null)
    {
        object dot = await base.is_valid_target(living_mob, target, vision_range, controller);
        if (!Dm.truthy(dot))
            return FALSE;
        if (!istype(target, typeof(mob_living_carbon_human)))
            return FALSE;
        mob_living_carbon_human human_target = target as mob_living_carbon_human;
        return IS_UNCONSCIOUS_OR_CRIT(human_target) && human_target.mind != null;
    }
}

///pet commands
// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:169
public partial class datum_pet_command_free_minebot : datum_pet_command_free
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:171
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        controller.set_blackboard_key(BB_AUTOMATED_MINING, FALSE);
        return await base.execute_action(controller);
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:175
public partial class datum_pet_command_automate_mining : datum_pet_command
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:182
    public override object valid_callout_target(mob_living speaker = null, object callout = null, atom target = null)
    {
        return ismineralturf(target);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:185
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return Dm.text("signals [] to start mining!", living_pet);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:188
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        await DmTask.CompletedTask;
        controller.set_blackboard_key(BB_AUTOMATED_MINING, TRUE);
        controller.clear_blackboard_key(BB_ACTIVE_PET_COMMAND);
        return null;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:192
public partial class datum_pet_command_minebot_ability : datum_pet_command
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:199
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        await DmTask.CompletedTask;
        datum_action_cooldown ability = controller.blackboard[ability_key] as datum_action_cooldown;
        if (ability == null || !Dm.truthy(Waiting.NoSleep(ability.IsAvailable())))
            return null;
        Waiting.Detach(ability.Trigger()); // INVOKE_ASYNC
        controller.clear_blackboard_key(BB_ACTIVE_PET_COMMAND);
        return null;
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:205
public partial class datum_pet_command_minebot_ability_light : datum_pet_command_minebot_ability
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:211
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return Dm.text("signals [] to toggle its lights!", living_pet);
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:214
public partial class datum_pet_command_minebot_ability_dump : datum_pet_command_minebot_ability
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:220
    public override object retrieve_command_text(atom living_pet = null, atom target = null)
    {
        return Dm.text("signals [] to dump its ore!", living_pet);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:223
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        controller.set_blackboard_key(BB_AUTOMATED_MINING, FALSE); //else bro will just pick it up
        return await base.execute_action(controller);
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:227
public partial class datum_pet_command_attack_minebot : datum_pet_command_attack
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:230
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        controller.set_blackboard_key(BB_AUTOMATED_MINING, FALSE);
        mob_living living_pawn = controller.pawn as mob_living;
        if (!Dm.truthy(living_pawn.combat_mode))
            living_pawn.set_combat_mode(TRUE);
        return await base.execute_action(controller);
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:237
public partial class datum_pet_command_idle_minebot : datum_pet_command_idle
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:239
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        controller.set_blackboard_key(BB_AUTOMATED_MINING, FALSE);
        return await base.execute_action(controller);
    }
}

// tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:243
public partial class datum_pet_command_protect_owner_minebot : datum_pet_command_protect_owner
{
    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:245
    public override async DmTask<object> set_command_target(mob_living parent = null, atom target = null)
    {
        await DmTask.CompletedTask;
        datum_ai_controller parent_controller = parent.ai_controller as datum_ai_controller;
        if (!Dm.truthy(parent_controller.blackboard[BB_MINEBOT_AUTO_DEFEND]))
            return FALSE;
        if (!Dm.truthy(parent_controller.blackboard_key_exists(BB_CURRENT_TARGET)) && !QDELETED(target)) //we are already dealing with something,
            parent_controller.set_blackboard_key(BB_CURRENT_TARGET, target);
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot_ai.dm:252
    public override async DmTask<object> execute_action(datum_ai_controller controller = null)
    {
        await DmTask.CompletedTask;
        if (Dm.truthy(controller.blackboard[BB_MINEBOT_AUTO_DEFEND]))
        {
            mob_living living_pawn = controller.pawn as mob_living;
            living_pawn.set_combat_mode(TRUE);
        }
        controller.clear_blackboard_key(BB_ACTIVE_PET_COMMAND);
        return null;
    }
}
