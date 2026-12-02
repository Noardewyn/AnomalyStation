// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob_spawn/ghost_roles/golem_roles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the golem shells a ghost takes. A free golem gets the buff of the mineral its shell was made of and is kept off the
// station; the adamantine one gets the golems' radio cords; a servant golem (from a xenobiology adamantine extract or a servant
// shell) is bound to serve its creator. A crowbar takes a finished shell apart. The var blocks are generated.

//Golem shells: Spawns in Free Golem ships in lavaland. Ghosts become mineral golems and are advised to spread personal freedom.
// tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:4
public partial class obj_effect_mob_spawn_ghost_role_human_golem : obj_effect_mob_spawn_ghost_role_human
{
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:64  var/static/list/allowed_areas (a proc-level static, rules 10.6)
    private static ref DmList golem_allowed_areas => ref TgState.Current.obj_effect_mob_spawn_ghost_role_human_golem__try_keep_home__allowed_areas;

    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:27
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        initial_type = Dm.arg(__extra, 1); // made_of
        object dot = base.Initialize(mapload, __extra);
        var init_area = get_area(this) as area;
        if (!Dm.truthy(mapload) && init_area != null)
        {
            notify_ghosts(
                I18n.T("A golem shell has been completed in \\the [].", init_area.name),
                source: this,
                header: "Golem Shell",
                click_interact: TRUE,
                ignore_key: POLL_IGNORE_GOLEM,
                notify_flags: NOTIFY_CATEGORY_NOFLASH);
        }
        return dot;
    }

    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:41
    public override void special(mob_living spawned_mob = null, mob mob_possessor = null, object apply_prefs = null)
    {
        base.special(spawned_mob, mob_possessor, apply_prefs);
        if (Dm.truthy(is_path_in_list(initial_type, GLOB.golem_stack_food_directory)))
        {
            var initial_buff = GLOB.golem_stack_food_directory[initial_type] as datum_golem_food_buff;
            initial_buff.apply_effects(spawned_mob as mob_living_carbon);
        }
        give_directive(spawned_mob);
        if (ishuman(spawned_mob))
        {
            var human_spawn = (mob_living_carbon_human)spawned_mob;
            Waiting.NoSleep(human_spawn.set_cloned_appearance());
        }
    }

    /// Gives lavaland golems some noble ideas, and enslaved ones a master
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:52
    public virtual void give_directive(mob_living new_spawn = null)
    {
        new_spawn.log_message("possessed a free golem shell.", LOG_GAME);
        log_admin(Dm.text("[] possessed a free golem shell.", key_name(new_spawn)));

        if (Dm.truthy(is_station_level(new_spawn.z)))
            return;
        to_chat(new_spawn, I18n.T("Build golem shells in the autolathe, and feed refined mineral sheets to the shells to bring them to life! You are generally a peaceful group unless provoked."));
        try_keep_home(new_spawn);
    }

    /// Makes free golems slow and sad on the space station
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:63
    public virtual void try_keep_home(mob new_spawn = null)
    {
        golem_allowed_areas ??= typecacheof(Dm.list(typeof(area_icemoon), typeof(area_lavaland), typeof(area_ruin), typeof(area_misc_survivalpod), typeof(area_golem))) as DmList;
        ADD_TRAIT(new_spawn, TRAIT_FORBID_MINING_SHUTTLE_CONSOLE_OUTSIDE_STATION, INNATE_TRAIT);
        Waiting.NoSleep(new_spawn.AddComponent(typeof(datum_component_hazard_area), /* area_blacklist = */ null, /* area_whitelist = */ golem_allowed_areas));
    }

    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:117
    public override async DmTask<object> crowbar_act(mob_living user = null, obj_item tool = null)
    {
        if (Dm.truthy(DOING_INTERACTION_WITH_TARGET(user, this)))
            return ITEM_INTERACT_SUCCESS;

        if (Dm.truthy(user.combat_mode))
            return null;
        to_chat(user, span_notice(I18n.T("You begin prying load-bearing chunks from the completed shell.")));
        playsound(user, Dm.resource("sound/items/tools/crowbar.ogg"), 70);

        if (Dm.truthy(await do_after(user, delay: deconstruct_time, target: this)))
        {
            Dm.@new<obj_item_stack_sheet_mineral_adamantine>(get_turf(this));
            if (Dm.truthy(initial_type))
            {
                // a made_of that is no path (the adamantine extract's user) is a runtime in tg: nothing more drops
                if (initial_type is Type made_of)
                    Dm.@new(made_of, get_turf(this), 5);
            }
            else
                Dm.@new<obj_item_stack_sheet_iron_five>(get_turf(this));

            to_chat(user, span_notice(I18n.T("The Golem crumbles in on itself!")));
            playsound(this, Dm.resource("sound/effects/rock/rock_break.ogg"), 60);
            qdel(this);
        }

        return ITEM_INTERACT_SUCCESS;
    }
}

// Subtype which can yell at other golems
// tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:71
public partial class obj_effect_mob_spawn_ghost_role_human_golem_adamantine : obj_effect_mob_spawn_ghost_role_human_golem
{
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:75
    public override void special(mob_living spawned_mob = null, mob mob_possessor = null, object apply_prefs = null)
    {
        base.special(spawned_mob, mob_possessor, apply_prefs);
        if (!ishuman(spawned_mob))
            return;
        var new_golem = (mob_living_carbon_human)spawned_mob;
        var free_golem_radio = Dm.@new<obj_item_organ_vocal_cords_adamantine>();
        Waiting.NoSleep(free_golem_radio.Insert(new_golem));
    }
}

// Subtype which follows orders
// tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:85
public partial class obj_effect_mob_spawn_ghost_role_human_golem_servant : obj_effect_mob_spawn_ghost_role_human_golem
{
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:93
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        var creator = Dm.arg(__extra, 0) as mob_living;
        if (creator == null)
            return dot;
        owner_ref = WEAKREF(creator) as datum_weakref;
        return dot;
    }

    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:99
    public override void give_directive(mob_living new_spawn = null)
    {
        var real_owner = owner_ref?.resolve() as mob_living;
        if (QDELETED(real_owner))
        {
            new_spawn.log_message("possessed a servant golem shell with no owner.", LOG_GAME);
            log_admin(Dm.text("[] possessed a servant golem shell with no owner.", key_name(new_spawn)));
            return; // Guess you're free now
        }
        if (new_spawn.mind == null)
            throw Dm.CRASH(Dm.text("[] created a golem without a mind.", type), "code/modules/mob_spawn/ghost_roles/golem_roles.dm", 107);

        Waiting.NoSleep(new_spawn.mind.enslave_mind_to_creator(real_owner));
        to_chat(new_spawn, span_userdanger(I18n.T("Serve [], and assist [] in completing [] goals at any cost.", real_owner.real_name, real_owner.p_them(), real_owner.p_their())));
    }

    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:111
    public override void name_mob(mob_living spawned_mob = null, object forced_name = null)
    {
        if (owner_ref?.resolve() != null)
            forced_name = Dm.text("Golem ([])", rand(1, 999));
        base.name_mob(spawned_mob, forced_name);
    }
}

public sealed partial class TgState
{
    // tg: code/modules/mob_spawn/ghost_roles/golem_roles.dm:64 (the areas a free golem may roam without the hazard's slowdown)
    internal DmList obj_effect_mob_spawn_ghost_role_human_golem__try_keep_home__allowed_areas;
}
