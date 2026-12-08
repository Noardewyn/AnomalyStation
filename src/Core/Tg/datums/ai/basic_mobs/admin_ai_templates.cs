// Translated from tgstation (snapshot 1d99bd7f): code/datums/ai/basic_mobs/admin_ai_templates.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public static partial class GlobalProcs
{
    /// The mob abilities by their menu name ("Name (/type)"), as give_mob_action and the ability templates list them.
    // tg: code/modules/admin/admin_verbs.dm:353  the static actions_by_name (and the copies in admin_ai_templates.dm:199, :264)
    // DEVIATION(DV1031): the types whose system is not translated (inert types) are left out.
    public static DmList admin_mob_actions_by_name()
    {
        DmList actions_by_name = Dm.list();
        foreach (object mob_cooldown in Dm.each<Type>(sort_list(subtypesof(typeof(datum_action_cooldown_mob_cooldown)), "/proc/" + nameof(cmp_typepaths_asc)) as DmList))
        {
            if (InertSeam.IsInertType((Type)mob_cooldown))
                continue;
            actions_by_name[Dm.text("[] ([])", Dm.initial(mob_cooldown, nameof(datum_action.name)), mob_cooldown)] = mob_cooldown;
        }
        return actions_by_name;
    }
}

/// Used to set up a basic AI controller on a mob for admin ease of use
public partial class datum_admin_ai_template : datum
{
    /// Actually perform the process
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:17
    public virtual async DmTask apply(mob_living target = null, client user = null)
    {
        if (QDELETED(target) || !isliving(target))
        {
            to_chat(user, span_warning("Invalid target for AI controller."));
            return;
        }
        if (await gather_information(target, user))
            await apply_controller(target, user);
    }

    /// Set up any stored variables before we actually apply the controller
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:24
    public virtual async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        override_client = await tgui_alert(user, "Would you like this controller to be active even while the mob has a client controlling it?", "Override Client?", Dm.list("Yes", "No"));
        if (override_client == null)
            return false;
        override_client = Dm.eq(override_client, "Yes");

        idle_chance = await tgui_input_number(user, "How likely (% chance per second) should this mob be to move to another tile when it's not doing anything else?", "Walk Chance", max_value: 100, min_value: 0);
        if (idle_chance == null)
            return false;

        if (make_hostile == null)
        {
            make_hostile = await tgui_alert(user, "Do you want to override this mob's faction with the hostile faction?", "Override Faction?", Dm.list("Yes", "No"));
            if (make_hostile == null)
                return false;
            make_hostile = Dm.eq(make_hostile, "Yes");
        }

        if (minimum_stat == null)
        {
            DmList stat_types = Dm.list(
                Dm.kv("Stable", STABLE),
                Dm.kv("Soft Crit", SOFT_CRIT),
                Dm.kv("Hard Crit", HARD_CRIT),
                Dm.kv("Dead (will probably get stuck punching a corpse forever)", DEAD));
            object selected_stat = await tgui_input_list(user, "Attack targets at the maximum health level of...?", "Persistence Level", stat_types, "Soft Crit");
            if (selected_stat == null)
                return false;
            minimum_stat = stat_types[selected_stat];
        }

        return true;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:54
    public virtual async DmTask apply_controller(mob_living target = null, client user = null)
    {
        if (QDELETED(target))
        {
            to_chat(user, span_warning("Target stopped existing while you were answering prompts :("));
            return;
        }

        QDEL_NULL(ref target.ai_controller);
        target.ai_controller = Dm.@new(controller_type, target);

        if (Dm.truthy(make_hostile))
        {
            target.set_faction(Dm.list(FACTION_HOSTILE));
            target.set_allies(Dm.list(REF(target)));
        }

        var controller = (datum_ai_controller)target.ai_controller;
        controller.set_blackboard_key(BB_BASIC_MOB_IDLE_WALK_CHANCE, idle_chance);
        controller.set_blackboard_key(BB_TARGET_MINIMUM_STAT, minimum_stat);
        if (Dm.truthy(override_client))
        {
            controller.continue_processing_when_client = TRUE;
            await controller.reset_ai_status();
        }
    }

    // The retaliating templates add the element that makes a mob answer the one who hit it.
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:225  (and the same lines of :235, :245, :270, :287)
    internal static async DmTask add_retaliate_element(mob_living target)
    {
        if (!HAS_TRAIT_FROM(target, TRAIT_SUBTREE_REQUIRED_OPERATIONAL_DATUM, typeof(datum_element_ai_retaliate))) // Not really what this is for but it should work
            await target.AddElement(typeof(datum_element_ai_retaliate));
    }

    // The ability the template gives: the mob's own action of the type, or a new one.
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:165  (and :204)
    internal static async DmTask<datum_action_cooldown> admin_ai_ability_of(mob_living target, object ability_type)
    {
        datum_action_cooldown ability = null;
        foreach (datum_action_cooldown existing in Dm.each<datum_action_cooldown>(target.actions))
        {
            if (((Type)ability_type).IsInstanceOfType(existing))
            {
                ability = existing;
                break;
            }
        }
        if (ability == null)
        {
            ability = await Dm.new_async((Type)ability_type, target) as datum_action_cooldown;
            await ability.Grant(target);
        }
        return ability;
    }

    // The two distance questions the ranged templates and the ability templates share.
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:126  (and :222)
    internal static async DmTask<(bool ok, object min_range, object max_range)> ask_min_max_range(client user)
    {
        object min_range = await tgui_input_number(user, "How far should this mob try to stay away from its target?", "Min Distance", 2, 9, 0);
        if (min_range == null)
            return (false, null, null);

        object max_range = await tgui_input_number(user, "How close should this mob try to stay to its target?", "Max Distance", 6, 9, 1);
        if (max_range == null)
            return (false, null, null);

        return (true, min_range, max_range);
    }
}

/// Walks away from a guy and attacks
public partial class datum_admin_ai_template_hostile_ranged : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:98
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        if (!await base.gather_information(target, user))
            return false;

        if (!await setup_ranged_attacks(target, user))
            return false;

        return await decide_min_max_range(target, user);
    }

    /// Give target a gun
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:108
    public virtual async DmTask<bool> setup_ranged_attacks(mob_living target = null, client user = null)
    {
        if (target.GetComponent(typeof(datum_component_ranged_attacks)) != null)
            return true;

        DmList all_projectiles = subtypesof(typeof(obj_projectile));
        // These don't really browsable user-friendly names because there's a lot of duplicates, sorry admins
        object projectile = await tgui_input_list(user, "What projectile should we fire?", "Select ammo", all_projectiles);
        if (projectile == null)
            return false;
        projectile_type = (Type)projectile;

        fire_cooldown = await tgui_input_number(user, "How many seconds between shots?", "Fire Rate", 1, 10, 0.2f, round_value: FALSE);
        if (fire_cooldown == null)
            return false;
        fire_cooldown = Dm.num(fire_cooldown) * SECONDS;

        burst_shots = await tgui_input_number(user, "How many shots to fire per burst?", "Burst Count", 1, 100, 1);
        if (burst_shots == null)
            return false;
        if (Dm.num(burst_shots) > 1)
        {
            burst_interval = await tgui_input_number(user, "How many seconds delay between burst shots?", "Burst Rate", 0.2f, 2, 0.1f, round_value: FALSE);
            if (burst_interval == null)
                return false;
            burst_interval = Dm.num(burst_interval) * SECONDS;
        }

        object pick_sound = await tgui_alert(user, "Select a firing sound effect?", "Select Sound", Dm.list("Yes", "No"));
        if (pick_sound == null)
            return false;
        if (Dm.eq(pick_sound, "Yes"))
        {
            // input() as null|sound is BYOND's file upload dialog: the client has no such picker
            Dm.Deferred("code/datums/ai/basic_mobs/admin_ai_templates.dm:140", "Hostile Ranged: the firing sound is picked from an uploaded sound file (input() as null|sound); the projectile keeps its own sound");
            to_chat(user, span_warning("Picking a sound file is not available; the projectile keeps its own sound."));
        }

        return true;
    }

    /// Decide our movement details
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:146
    public virtual async DmTask<bool> decide_min_max_range(mob_living target = null, client user = null)
    {
        var (ok, min, max) = await ask_min_max_range(user);
        min_range = min;
        max_range = max;
        return ok;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:156
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);

        var controller = (datum_ai_controller)target.ai_controller;
        controller.set_blackboard_key(BB_RANGED_SKIRMISH_MIN_DISTANCE, min_range);
        controller.set_blackboard_key(BB_RANGED_SKIRMISH_MAX_DISTANCE, max_range);

        if (projectile_type == null)
            return;

        await target.AddComponent(typeof(datum_component_ranged_attacks),
            Dm.named("cooldown_time", fire_cooldown),
            Dm.named("projectile_type", projectile_type),
            Dm.named("projectile_sound", projectile_sound),
            Dm.named("burst_shots", burst_shots),
            Dm.named("burst_intervals", burst_interval));

        if (Dm.num(fire_cooldown) <= 1 * SECONDS)
            await target.AddComponent(typeof(datum_component_ranged_mob_full_auto));
    }
}

/// Walks at a guy while shooting and attacks
public partial class datum_admin_ai_template_hostile_ranged_and_melee : datum_admin_ai_template_hostile_ranged
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:182
    public override async DmTask<bool> decide_min_max_range(mob_living target = null, client user = null)
    {
        await DmTask.CompletedTask;
        return true;
    }
}

/// Maintain distance from a guy and use an ability on cooldown
public partial class datum_admin_ai_template_ability : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:194
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        if (!await base.gather_information(target, user))
            return false;

        // We'll limit it to mob actions because they're mostly set up for random mobs already, and spells take some extra finagling for wizard clothing etc
        DmList actions_by_name = admin_mob_actions_by_name();

        object picked = await tgui_input_list(user, "Which ability should it use?", "Select Ability", actions_by_name);
        if (picked == null)
            return false;

        ability_type = actions_by_name[picked];
        return await decide_min_max_range(target, user);
    }

    /// Decide our movement details, some copy/paste here unfortunately
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:215
    public virtual async DmTask<bool> decide_min_max_range(mob_living target = null, client user = null)
    {
        var (ok, min, max) = await ask_min_max_range(user);
        min_range = min;
        max_range = max;
        return ok;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:224
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);

        datum_action_cooldown ability = await admin_ai_ability_of(target, ability_type);

        var controller = (datum_ai_controller)target.ai_controller;
        controller.set_blackboard_key(BB_TARGETED_ACTION, ability);
        controller.set_blackboard_key(BB_RANGED_SKIRMISH_MIN_DISTANCE, min_range);
        controller.set_blackboard_key(BB_RANGED_SKIRMISH_MAX_DISTANCE, max_range);
    }
}

/// Walks at a guy and uses an ability on that guy
public partial class datum_admin_ai_template_ability_melee : datum_admin_ai_template_ability
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:243
    public override async DmTask<bool> decide_min_max_range(mob_living target = null, client user = null)
    {
        await DmTask.CompletedTask;
        return true;
    }
}

/// Stays away from a guy and uses an ability on that guy
public partial class datum_admin_ai_template_hostile_ranged_ability : datum_admin_ai_template_hostile_ranged
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:253
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        if (!await base.gather_information(target, user))
            return false;

        // Sadly gotta copy/paste this here too
        DmList actions_by_name = admin_mob_actions_by_name();

        object picked = await tgui_input_list(user, "Which ability should it use?", "Select Ability", actions_by_name);
        if (picked == null)
            return false;
        ability_type = actions_by_name[picked];
        return true;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:272
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);

        datum_action_cooldown ability = await admin_ai_ability_of(target, ability_type);

        var controller = (datum_ai_controller)target.ai_controller;
        controller.set_blackboard_key(BB_TARGETED_ACTION, ability);
    }
}

/// Chill unless you throw hands
public partial class datum_admin_ai_template_retaliate : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:290
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        await add_retaliate_element(target);
    }
}

/// Shoots anyone who attacks them
public partial class datum_admin_ai_template_hostile_ranged_ability_retaliate : datum_admin_ai_template_hostile_ranged_ability
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:298
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        await add_retaliate_element(target);
    }
}

/// Uses their signature move on anyone who attacks them
public partial class datum_admin_ai_template_ability_retaliate : datum_admin_ai_template_ability
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:309
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        await add_retaliate_element(target);
    }
}

/// Who knows what this guy will do, he's a loose cannon
public partial class datum_admin_ai_template_grumpy : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:325
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        if (!await base.gather_information(target, user))
            return false;

        flipout_chance = await tgui_input_number(user, "What's the % chance per second we'll get mad for no reason?", "Tantrum Chance", 0.5f, 100, 0, round_value: FALSE);
        if (flipout_chance == null)
            return false;

        calm_down_chance = await tgui_input_number(user, "What's the % chance per second we'll stop being mad?", "Zen Chance", 10, 100, 0, round_value: FALSE);
        if (calm_down_chance == null)
            return false;

        return true;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:339
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        var controller = (datum_ai_controller)target.ai_controller;
        controller.set_blackboard_key(BB_RANDOM_AGGRO_CHANCE, flipout_chance);
        controller.set_blackboard_key(BB_RANDOM_DEAGGRO_CHANCE, calm_down_chance);

        await add_retaliate_element(target);
    }
}

/// Doesn't like violence
public partial class datum_admin_ai_template_skittish : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:364
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        await add_retaliate_element(target);
    }
}

/// You gottit boss
public partial class datum_admin_ai_template_goon : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:376
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        if (!await base.gather_information(target, user))
            return false;

        object find_a_mob = await tgui_alert(user, "Make this mob a minion of a mob in your tile? (If you don't do this you will need to use the befriend proc)", "Set Master?", Dm.list("Yes", "No"));
        if (override_client == null) // tg tests override_client here, not find_a_mob
            return false;
        find_a_mob = Dm.eq(find_a_mob, "Yes");
        if (!Dm.truthy(find_a_mob))
            return true;

        return await grab_mob(target, user);
    }

    /// Find a mob to make the boss
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:388
    public virtual async DmTask<bool> grab_mob(mob_living target = null, client user = null)
    {
        DmList mobs_in_my_tile = Dm.list();
        foreach (mob_living dude in Dm.each<mob_living>(range(0, user.mob)))
        {
            if (dude == target)
                continue;
            mobs_in_my_tile[dude.real_name] = dude;
        }

        if (length(mobs_in_my_tile) != 0)
        {
            DmList choices = mobs_in_my_tile.Copy();
            choices.Add("Try Again");
            object picked = await tgui_input_list(user, "Select new master.", "Set Master", choices, "Try Again");
            if (picked == null)
                return false;
            if (Dm.eq(picked, "Try Again"))
                return await grab_mob(target, user);

            da_boss = mobs_in_my_tile[picked] as mob_living;
            return true;
        }

        object find_a_mob = await tgui_alert(user, "No applicable mobs found. Try again?", "Try Again?", Dm.list("Yes", "No"));
        if (find_a_mob == null)
            return false;
        if (!Dm.eq(find_a_mob, "Yes"))
            return true;
        return await grab_mob(target, user);
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:411
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        await base.apply_controller(target, user);
        // There's not really much point making this customisable at the moment
        DmList pet_commands = Dm.list(
            typeof(datum_pet_command_idle),
            typeof(datum_pet_command_move),
            typeof(datum_pet_command_attack),
            typeof(datum_pet_command_follow_start_active),
            typeof(datum_pet_command_protect_owner));
        await target.AddComponent(typeof(datum_component_obeys_commands), pet_commands);

        if (da_boss == null)
            return;

        await target.befriend(da_boss);
    }
}

/// Whatever it was doing before we fucked with it (mostly, can't do this with total confidence)
public partial class datum_admin_ai_template_reset : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:434
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        await DmTask.CompletedTask;
        return true;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:437
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        QDEL_NULL(ref target.ai_controller);
        object controller_type = Dm.initial(target, nameof(atom.ai_controller));
        // tg builds it with `src` (this template) as the pawn, which cannot run; the mob is the pawn
        if (ispath(controller_type))
            target.ai_controller = Dm.@new((Type)controller_type, target);
        await DmTask.CompletedTask;
    }
}

/// Like I'm doing nothing at all, nothing at all
public partial class datum_admin_ai_template_clear : datum_admin_ai_template
{
    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:446
    public override async DmTask<bool> gather_information(mob_living target = null, client user = null)
    {
        await DmTask.CompletedTask;
        return true;
    }

    // tg: code/datums/ai/basic_mobs/admin_ai_templates.dm:449
    public override async DmTask apply_controller(mob_living target = null, client user = null)
    {
        QDEL_NULL(ref target.ai_controller);
        await DmTask.CompletedTask;
    }
}
