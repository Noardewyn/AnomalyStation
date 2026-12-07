// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/basic/minebots/minebot.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Nanotrasen minebot, a small mining robot that carries a kinetic accelerator, collects ore or fights wildlife,
// obeys its owner's pet commands, takes modkits, repairs and upgrades, and has a settings window (MineBot). The var block, the AI
// controller and its behaviour trees are generated. DEVIATION(DV496): the window's picture of the bot (tg's
// icon2base64(getFlatIcon(src, no_anim = TRUE))) is the bot's icon and state, which the client draws.

public sealed partial class TgState
{
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:44  var/static/list/pet_commands
    internal DmList mob_living_basic_mining_drone__pet_commands;
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:56  var/static/list/possible_colors
    internal DmList mob_living_basic_mining_drone__possible_colors;
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:69  var/static/list/innate_actions (a proc-level static, rules 10.6)
    internal DmList mob_living_basic_mining_drone__Initialize__innate_actions;
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:276  var/static/list/required_access (a proc-level static, rules 10.6)
    internal DmList mob_living_basic_mining_drone__assign_access__required_access;
}

// tg: code/modules/mob/living/basic/minebots/minebot.dm:2
public partial class mob_living_basic_mining_drone : mob_living_basic
{
    ///the commands our owner can give us
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:44  var/static/list/pet_commands
    public static DmList pet_commands => TgState.Current.mob_living_basic_mining_drone__pet_commands ??= Dm.list(
        typeof(datum_pet_command_idle_minebot),
        typeof(datum_pet_command_move),
        typeof(datum_pet_command_protect_owner_minebot),
        typeof(datum_pet_command_minebot_ability_light),
        typeof(datum_pet_command_minebot_ability_dump),
        typeof(datum_pet_command_automate_mining),
        typeof(datum_pet_command_free_minebot),
        typeof(datum_pet_command_follow_start_active),
        typeof(datum_pet_command_attack_minebot));

    ///possible colors the bot can have
    // tg: code/modules/mob/living/basic/minebots/minebot.dm:56  var/static/list/possible_colors
    public static DmList possible_colors => TgState.Current.mob_living_basic_mining_drone__possible_colors ??= Dm.list(
        Dm.kv("Default", null), //default color state
        Dm.kv("Blue", "#70d5e7"),
        Dm.kv("Red", "#ee7fb9"),
        Dm.kv("Green", "#5fea94"));

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:64
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        neutral_overlay = mutable_appearance(Dm.resource("icons/mob/silicon/aibots.dmi"), "mining_drone_grey") as mutable_appearance;
        combat_overlay = mutable_appearance(Dm.resource("icons/mob/silicon/aibots.dmi"), "mining_drone_offense_grey") as mutable_appearance;
        Waiting.NoSleep(AddComponent(typeof(datum_component_obeys_commands), pet_commands));
        Waiting.NoSleep(AddElement(typeof(datum_element_death_drops), typeof(obj_effect_decal_cleanable_blood_gibs_robot_debris_old)));
        add_traits(Dm.list(TRAIT_LAVA_IMMUNE, TRAIT_ASHSTORM_IMMUNE, TRAIT_SNOWSTORM_IMMUNE, TRAIT_MINING_AOE_IMMUNE), INNATE_TRAIT);
        Waiting.NoSleep(AddElement(typeof(datum_element_footstep), FOOTSTEP_OBJ_ROBOT, 1, -6, Dm.named("sound_vary", TRUE)));
        Waiting.NoSleep(AddComponent(
            typeof(datum_component_defaceable),
            Dm.resource("icons/mob/silicon/aibot_faces.dmi"),
            Dm.list(Dm.kv("minebot", FALSE), Dm.kv("minebot_highlight", TRUE)),
            "a face"));

        DmList innate_actions = TgState.Current.mob_living_basic_mining_drone__Initialize__innate_actions ??= Dm.list(
            Dm.kv(typeof(datum_action_cooldown_mob_cooldown_missile_launcher), BB_MINEBOT_MISSILE_ABILITY),
            Dm.kv(typeof(datum_action_cooldown_mob_cooldown_drop_landmine), BB_MINEBOT_LANDMINE_ABILITY),
            Dm.kv(typeof(datum_action_cooldown_mob_cooldown_minedrone_toggle_light), BB_MINEBOT_LIGHT_ABILITY),
            Dm.kv(typeof(datum_action_cooldown_mob_cooldown_minedrone_toggle_meson_vision), null),
            Dm.kv(typeof(datum_action_cooldown_mob_cooldown_minedrone_dump_ore), BB_MINEBOT_DUMP_ABILITY));

        grant_actions_by_list(innate_actions);

        stored_gun = Dm.@new<obj_item_gun_energy_recharge_kinetic_accelerator_minebot>(this);
        obj_item_implant_radio_mining comms = Dm.@new<obj_item_implant_radio_mining>(this);
        Waiting.NoSleep(comms.implant(this));
        assign_access();
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:93
    public override object set_combat_mode(object new_mode = null, float? silent = null, float? force = null)
    {
        silent ??= TRUE;
        force ??= FALSE;
        object dot = base.set_combat_mode(new_mode, silent, force);
        icon_state = Dm.truthy(combat_mode) ? "mining_drone_offense" : "mining_drone";
        balloon_alert(this, I18n.T("now []", Dm.truthy(combat_mode) ? "attacking" : "collecting"));
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:98
    public override async DmTask<object> examine(mob user = null, params object[] __extra)
    {
        DmList dot = await base.examine(user, __extra) as DmList;
        if (Dm.num(health) < Dm.num(maxHealth))
        {
            if (Dm.num(health) >= Dm.num(maxHealth) * 0.5f)
                Dm.append(ref dot, span_warning(I18n.T("[] look slightly dented.", p_They())));
            else
                Dm.append(ref dot, span_boldwarning(I18n.T("[] look severely dented!", p_They())));
        }

        if (stored_gun == null || !Dm.truthy(stored_gun.max_mod_capacity))
            return dot;

        Dm.append(ref dot, I18n.T("<b>[]%</b> mod capacity remaining.", stored_gun.get_remaining_mod_capacity()));

        foreach (obj_item_borg_upgrade_modkit modkit in Dm.each<obj_item_borg_upgrade_modkit>(stored_gun.modkits))
            Dm.append(ref dot, span_notice(I18n.T("There is \\a [] installed, using <b>[]%</b> capacity.", modkit, modkit.cost)));
        datum_ai_controller controller = ai_controller as datum_ai_controller;
        if (controller != null && Dm.eq(controller.ai_status, AI_STATUS_OFF) && Dm.eq(controller.get_expected_ai_status(), AI_STATUS_ON))
            Dm.append(ref dot, I18n.T("The [] appears to be in <b>sleep mode</b>. You can restore normal functions by <b>tapping</b> it.", this));
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:119
    public override async DmTask<object> welder_act(mob_living user = null, obj_item welder = null)
    {
        if (Dm.truthy(user.combat_mode))
            return FALSE;
        if (Dm.truthy(combat_mode))
        {
            user.balloon_alert(user, I18n.T("can't repair in attack mode!"));
            return TRUE;
        }
        if (Dm.eq(maxHealth, health))
        {
            user.balloon_alert(user, I18n.T("at full integrity!"));
            return TRUE;
        }
        if (Dm.truthy(await welder.use_tool(this, user, 0, volume: 40)))
        {
            await adjust_brute_loss(-15);
            user.balloon_alert(user, I18n.T("successfully repaired!"));
        }
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:134
    public override async DmTask<object> item_interaction(mob_living user = null, obj_item tool = null, DmList modifiers = null, params object[] __extra)
    {
        if (!istype(tool, typeof(obj_item_borg_upgrade_modkit)))
            return await base.item_interaction(user, tool, modifiers, __extra);

        await tool.melee_attack_chain(user, stored_gun, modifiers);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:141
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        await tool.melee_attack_chain(user, stored_gun);
        return ITEM_INTERACT_SUCCESS;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:145
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy((user as mob_living)?.combat_mode))
        {
            datum_ai_controller controller = ai_controller as datum_ai_controller;
            if (controller != null && Dm.eq(controller.ai_status, AI_STATUS_OFF))
                await controller.reset_ai_status(); //wakes a performance-slept bot, no-op if it is off for a real reason
            if (Dm.truthy(LAZYACCESS(modifiers, LEFT_CLICK))) //Lets Right Click be specifically for re-enabling their AI (and avoiding the UI popup), while Left Click simply does both.
                await ui_interact(user);
            return null;
        }
        return await base.attack_hand(user, modifiers, __extra);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:155
    public override async DmTask<object> ui_interact(mob user = null, datum_tgui ui = null, params object[] __extra)
    {
        ui = await SStgui.try_update_ui(user, this, ui) as datum_tgui;
        if (ui == null)
        {
            ui = Dm.@new<datum_tgui>(user, this, "MineBot", name);
            await ui.open();
        }
        return null;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:161
    public override async DmTask<object> ui_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        datum_ai_controller controller = ai_controller as datum_ai_controller;
        data["auto_defend"] = controller.blackboard[BB_MINEBOT_AUTO_DEFEND];
        data["repair_node_drone"] = controller.blackboard[BB_MINEBOT_REPAIR_DRONE];
        data["plant_mines"] = controller.blackboard[BB_MINEBOT_PLANT_MINES];
        data["bot_maintain_distance"] = controller.blackboard[BB_MINIMUM_SHOOTING_DISTANCE];
        data["bot_name"] = name;
        data["bot_mode"] = combat_mode;
        data["bot_health"] = health;
        data["bot_maxhealth"] = maxHealth;
        data["bot_color"] = "";
        object color_value = neutral_overlay.color;
        foreach (object index in Dm.each(possible_colors))
        {
            if (Dm.eq(possible_colors[index], color_value))
            {
                data["bot_color"] = index;
                break;
            }
        }
        return data;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:179
    public override async DmTask<object> ui_static_data(mob user = null)
    {
        await DmTask.CompletedTask;
        DmList data = Dm.list();
        // DEVIATION(DV496): tg's icon2base64(getFlatIcon(src, no_anim = TRUE)), a PNG the server makes; the port sends the icon and state and
        // the client draws tg's sprite (the server reads no .dmi, D104).
        data["bot_icon"] = Dm.list(Dm.kv("icon", Dm.text("[]", icon)), Dm.kv("icon_state", icon_state));
        data["possible_colors"] = Dm.list();
        foreach (object color in Dm.each(possible_colors))
        {
            Dm.append_at(data, "possible_colors", Dm.list(Dm.list(
                Dm.kv("color_name", color),
                Dm.kv("color_value", possible_colors[color]))));
        }
        return data;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:189
    public override async DmTask<object> ui_act(object action = null, DmList @params = null, datum_tgui ui = null, datum_ui_state state = null)
    {
        object dot = await base.ui_act(action, @params, ui, state);
        datum_ai_controller controller = ai_controller as datum_ai_controller;
        switch (action)
        {
            case "change_min_distance":
                {
                    object new_distance = clamp(Dm.num(@params["distance"]), 0, 5);
                    controller.set_blackboard_key(BB_MINIMUM_SHOOTING_DISTANCE, new_distance);
                    break;
                }
            case "toggle_defend":
                {
                    object new_toggle = Dm.truthy(controller.blackboard[BB_MINEBOT_AUTO_DEFEND]) ? FALSE : TRUE;
                    controller.set_blackboard_key(BB_MINEBOT_AUTO_DEFEND, new_toggle);
                    break;
                }
            case "toggle_repair":
                {
                    object new_defend = Dm.truthy(controller.blackboard[BB_MINEBOT_REPAIR_DRONE]) ? FALSE : TRUE;
                    controller.set_blackboard_key(BB_MINEBOT_REPAIR_DRONE, new_defend);
                    break;
                }
            case "toggle_mines":
                {
                    object new_mines = Dm.truthy(controller.blackboard[BB_MINEBOT_PLANT_MINES]) ? FALSE : TRUE;
                    controller.set_blackboard_key(BB_MINEBOT_PLANT_MINES, new_mines);
                    break;
                }
            case "set_name":
                {
                    object input_name = await sanitize_name(@params["chosen_name"], allow_numbers: TRUE);
                    name = Dm.str(Dm.truthy(input_name) ? input_name : Dm.initial(this, (mob_living_basic_mining_drone p) => p.name));
                    break;
                }
            case "toggle_mode":
                set_combat_mode(Dm.truthy(combat_mode) ? FALSE : TRUE);
                break;
            case "set_color":
                await change_color(@params["chosen_color"]);
                await update_static_data(ui.user, ui);
                break;
        }
        return TRUE;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:211
    public virtual async DmTask change_color(object new_color = null)
    {
        selected_color = new_color;
        if (selected_color != null)
        {
            neutral_overlay.color = selected_color;
            combat_overlay.color = selected_color;
        }
        update_appearance();
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:218
    public override async DmTask<object> click_alt(mob user = null, params object[] __extra)
    {
        await DmTask.CompletedTask;
        if (Dm.truthy((user as mob_living).combat_mode))
            return CLICK_ACTION_BLOCKING;
        set_combat_mode(Dm.truthy(combat_mode) ? FALSE : TRUE);
        balloon_alert(user, I18n.T("now []", Dm.truthy(combat_mode) ? "attacking wildlife" : "collecting loose ore"));
        return CLICK_ACTION_SUCCESS;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:225
    public override async DmTask<object> RangedAttack(atom A = null, object modifiers = null)
    {
        if (!Dm.truthy(combat_mode))
            return null;
        await stored_gun.try_fire_gun(A, this, list2params(modifiers as DmList));
        return null;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:230
    public override async DmTask<object> UnarmedAttack(atom A = null, object proximity_flag = null, DmList modifiers = null)
    {
        object dot = await base.UnarmedAttack(A, proximity_flag, modifiers);

        if (!Dm.truthy(dot) || !Dm.truthy(proximity_flag) || Dm.truthy(combat_mode))
            return dot;

        if (istype(A, typeof(obj_item_stack_ore)))
        {
            obj_item target_ore = A as obj_item;
            await target_ore.forceMove(this);
        }
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:240
    public virtual void drop_ore()
    {
        to_chat(this, span_notice(I18n.T("You dump your stored ore.")));
        foreach (obj_item_stack_ore dropped_item in Dm.each<obj_item_stack_ore>(contents))
            Waiting.NoSleep(dropped_item.forceMove(get_turf(this)));
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:245
    public override async DmTask<object> death(object gibbed = null, params object[] __extra)
    {
        drop_ore();

        if (stored_gun == null)
            return await base.death(gibbed, __extra);

        foreach (obj_item_borg_upgrade_modkit modkit in Dm.each<obj_item_borg_upgrade_modkit>(stored_gun.modkits))
            modkit.uninstall(stored_gun);

        return await base.death(gibbed, __extra);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:256
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref stored_gun);
        return base.Destroy(force);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:260
    public override async DmTask<object> early_melee_attack(atom target = null, DmList modifiers = null, float? ignore_cooldown = null)
    {
        object dot = await base.early_melee_attack(target, modifiers, ignore_cooldown);
        if (Dm.truthy(dot))
            return dot;

        if (!istype(target, typeof(mob_living_basic_node_drone)))
            return BASIC_MOB_CONTINUE_ATTACK_CHAIN;
        await repair_node_drone(target as mob_living);
        return BASIC_MOB_END_ATTACK_CHAIN_COOLDOWN;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:270
    public virtual async DmTask repair_node_drone(mob_living my_target = null)
    {
        do_sparks(5, FALSE, source: my_target);
        if (!Dm.truthy(await do_after(this, 6 * SECONDS, my_target)))
            return;
        await my_target.heal_overall_damage(brute: 50);
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:276
    public override async DmTask<object> update_overlays(params object[] __extra)
    {
        DmList dot = await base.update_overlays(__extra) as DmList;
        if (stat == DEAD || selected_color == null)
            return dot;

        Dm.append(ref dot, Dm.truthy(combat_mode) ? combat_overlay : neutral_overlay);
        return dot;
    }

    // tg: code/modules/mob/living/basic/minebots/minebot.dm:283
    public virtual void assign_access()
    {
        DmList required_access = TgState.Current.mob_living_basic_mining_drone__assign_access__required_access;
        if (required_access == null)
        {
            // SSid_access is null only in the bare test worlds, which have no job system (its trims read SSjob and the configuration)
            datum_id_trim access_card = SSid_access?.trim_singletons_by_path[typeof(datum_id_trim_job_shaft_miner)] as datum_id_trim;
            if (access_card == null)
                return;
            required_access = TgState.Current.mob_living_basic_mining_drone__assign_access__required_access = access_card.access;
        }
        Waiting.NoSleep(AddComponent(typeof(datum_component_simple_access), required_access));
    }
}
