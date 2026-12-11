// Translated from tgstation (snapshot 1d99bd7f): code/modules/mob/living/navigation.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the Navigate verb (the HUD's navigate button runs it), its list of destinations (the navigate destination
// landmarks, the nearest way up or down), the path to the one picked and the line of images laid on that path for the
// navigator's client alone. The images lie flat on their tiles (FloorLayers: HIGH_PIPE_LAYER on the game plane); the client plays
// the shine that tg animates on them (NavigationShine), as image animations are not replicated.

// tg: code/modules/mob/living/navigation.dm:3 (the vars navigating and navigate_cooldown are generated)
public partial class mob_living : mob
{
    // tg: code/modules/mob/living/navigation.dm:1 (a file-local define)
    private const int MAX_NAVIGATE_RANGE = 125;

    // tg: code/modules/mob/living/navigation.dm:13  GAME_VERB_HIDDEN(/mob/living, navigate, "Navigate") expands (__DEFINES/verb.dm:66,
    // :12-31) to the type /datum/verb_metadata/mob/living/navigate (generated), the verb below, which calls __gvb_navigate(arglist(args)),
    // and the proc __gvb_navigate with the body. The HUD's navigate button calls the verb as a proc (screen_objects.dm:142).
    public virtual void navigate(params object[] __extra)
    {
        DmList args = Dm.args(__extra);
        Waiting.NoSleep(Dm.Call(this, nameof(__gvb_navigate), Dm.arglist(args)));
    }

    // tg: code/modules/mob/living/navigation.dm:13 (the body of navigate, :15)
    public virtual void __gvb_navigate(DmList structured_args = null)
    {
        if (Dm.truthy(incapacitated))
            return;
        if (length(client?.navigation_images) > 0)
        {
            _addtimer(Dm.@new<datum_callback>(this, nameof(cut_navigation)), world.tick_lag, file: "code/modules/mob/living/navigation.dm", line: 18);
            balloon_alert(this, I18n.T("navigation path removed"));
            return;
        }
        if (Dm.truthy(navigating))
        {
            balloon_alert(this, I18n.T("busy navigating!"));
            return;
        }
        if (!(navigate_cooldown < world.time)) // COOLDOWN_FINISHED(src, navigate_cooldown), inline (rules 11.1 (a))
        {
            balloon_alert(this, I18n.T("navigation on cooldown!"));
            return;
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(create_navigation)), world.tick_lag, file: "code/modules/mob/living/navigation.dm", line: 27);
    }

    // tg: code/modules/mob/living/navigation.dm:29
    public virtual async DmTask create_navigation()
    {
        DmList destination_list = Dm.list();
        foreach (atom destination in Dm.each_cast<atom>(GLOB.navigate_destinations))
        {
            if (Dm.num(get_dist(destination, this)) > MAX_NAVIGATE_RANGE)
                continue;
            object destination_name = GLOB.navigate_destinations[destination];
            if (destination.z != z && Dm.truthy(is_multi_z_level(z))) // up or down is just a good indicator "we're on the station", we don't need to check specifics
                destination_name = Dm.truthy(Dm.bitand(get_dir_multiz(get_turf(this), get_turf(destination)), UP)) ? I18n.T("[] (Above)", destination_name) : I18n.T("[] (Below)", destination_name);

            destination_list[destination_name] = destination;
        }

        object can_go_down = SSmapping.level_trait(z, ZTRAIT_DOWN);
        object can_go_up = SSmapping.level_trait(z, ZTRAIT_UP);
        if (Dm.truthy(can_go_down))
            destination_list[I18n.T("Nearest Way Down")] = DOWN;
        if (Dm.truthy(can_go_up))
            destination_list[I18n.T("Nearest Way Up")] = UP;

        if (length(destination_list) == 0)
        {
            balloon_alert(this, I18n.T("no navigation signals!"));
            return;
        }

        object platform_code = await tgui_input_list(this, I18n.T("Select a location"), I18n.T("Navigate"), sort_list(destination_list) as DmList);
        object navigate_target = platform_code == null ? null : destination_list[platform_code];
        create_navigation_line(navigate_target);
    }

    // tg: code/modules/mob/living/navigation.dm:55
    public virtual void create_navigation_line(object navigate_target = null)
    {
        if (navigate_target == null || Dm.truthy(incapacitated))
            return;

        cut_navigation();

        float finding_zchange = FALSE;
        navigate_cooldown = world.time + 15 * SECONDS; // COOLDOWN_START(src, navigate_cooldown, 15 SECONDS), inline (rules 11.1 (a))
        if (Dm.eq(navigate_target, UP) || Dm.eq(navigate_target, DOWN) || (navigate_target is atom target_atom && target_atom.z != z))
        {
            // lowering the cooldown to 5 seconds if we're navigating to a ladder or staircase instead of a proper destination
            // (so we can decide to move to another destination right off the bat, rather than needing to wait)
            navigate_cooldown = world.time + 5 * SECONDS; // COOLDOWN_START(src, navigate_cooldown, 5 SECONDS)
            string direction_name = isatom(navigate_target) ? I18n.T("there") : (Dm.eq(navigate_target, UP) ? I18n.T("up") : I18n.T("down"));
            object nav_dir = navigate_target is atom over ? Dm.bitand(get_dir_multiz(get_turf(this), get_turf(over)), Dm.bitor(UP, DOWN)) : navigate_target;
            atom new_target = find_nearest_stair_or_ladder(nav_dir) as atom;

            if (new_target == null)
            {
                balloon_alert(this, I18n.T("can't find ladder or staircase going []!", direction_name));
                return;
            }

            navigate_target = new_target;
            finding_zchange = TRUE;
        }

        if (navigate_target is not atom destination)
            throw Dm.CRASH(Dm.text("Navigate target ([]) is not an atom, somehow.", navigate_target), "code/modules/mob/living/navigation.dm", 82);

        navigating = TRUE;
        DmList await_ = Dm.list(Dm.@new<datum_callback>(this, nameof(finish_navigation), destination, finding_zchange));
        if (!Dm.truthy(SSpathfinder.pathfind(this, destination, MAX_NAVIGATE_RANGE, mintargetdist: 1, access: get_access(), skip_first: FALSE, on_finish: await_)))
        {
            navigating = FALSE;
            balloon_alert(this, I18n.T("failed to begin navigation!"));
        }
    }

    // tg: code/modules/mob/living/navigation.dm:90 (navigate_target is typed /turf there; a ladder or a staircase comes too)
    public virtual void finish_navigation(atom navigate_target = null, object finding_zchange = null, DmList path = null)
    {
        navigating = FALSE;
        if (client == null)
            return;
        if (length(path) == 0)
        {
            balloon_alert(this, I18n.T("no valid path with current access!"));
            return;
        }
        Dm.combine(ref path, get_turf(navigate_target)); // path |= get_turf(navigate_target)
        for (int i = 1; i <= path.len; i++)
        {
            turf current_turf = path[i] as turf;
            image path_image = image(icon: Dm.resource("icons/effects/navigation.dmi"), layer: HIGH_PIPE_LAYER, loc: current_turf);
            SET_PLANE(path_image, GAME_PLANE, current_turf);
            path_image.color = COLOR_CYAN;
            path_image.alpha = 0;
            float dir_1 = 0;
            float dir_2 = 0;
            if (i == 1)
                dir_2 = REVERSE_DIR(Dm.num(angle2dir(Dm.num(get_angle(path[i + 1] as atom, current_turf)))));
            else if (i == path.len)
                dir_2 = REVERSE_DIR(Dm.num(angle2dir(Dm.num(get_angle(path[i - 1] as atom, current_turf)))));
            else
            {
                dir_1 = REVERSE_DIR(Dm.num(angle2dir(Dm.num(get_angle(path[i + 1] as atom, current_turf)))));
                dir_2 = REVERSE_DIR(Dm.num(angle2dir(Dm.num(get_angle(path[i - 1] as atom, current_turf)))));
                if (dir_1 > dir_2)
                {
                    dir_1 = dir_2;
                    dir_2 = REVERSE_DIR(Dm.num(angle2dir(Dm.num(get_angle(path[i + 1] as atom, current_turf)))));
                }
            }
            path_image.icon_state = Dm.text("[]-[]", dir_1, dir_2);
            client.images.Add(path_image); // client.images += path_image
            Dm.append(ref client.navigation_images, path_image);
            animate(path_image, Dm.named("time", 0.5f * SECONDS), Dm.named("alpha", 150));
        }
        _addtimer(Dm.@new<datum_callback>(this, nameof(shine_navigation)), 0.5f * SECONDS, file: "code/modules/mob/living/navigation.dm", line: 117);
        RegisterSignal(this, COMSIG_LIVING_DEATH, nameof(cut_navigation));
        if (Dm.truthy(finding_zchange))
            RegisterSignal(this, COMSIG_MOVABLE_Z_CHANGED, nameof(cut_navigation));
        balloon_alert(this, I18n.T("navigation path created"));
    }

    // tg: code/modules/mob/living/navigation.dm:123
    public virtual async DmTask shine_navigation()
    {
        for (int i = 1; i <= length(client?.navigation_images); i++)
        {
            if (length(client?.navigation_images) == 0)
                return;
            animate(client.navigation_images[i], Dm.named("time", 1 * SECONDS), Dm.named("loop", -1), Dm.named("alpha", 200), Dm.named("color", "#bbffff"), Dm.named("easing", Dm.bitor(BACK_EASING, EASE_OUT)));
            animate(Dm.named("time", 2 * SECONDS), Dm.named("loop", -1), Dm.named("alpha", 150), Dm.named("color", "#00ffff"), Dm.named("easing", Dm.bitor(CUBIC_EASING, EASE_OUT)));
            await stoplag(0.1f * SECONDS);
        }
    }

    // tg: code/modules/mob/living/navigation.dm:131 (SIGNAL_HANDLER; a client gone since the line was laid has nothing to cut, where
    // tg's proc would runtime on the null client)
    public virtual void cut_navigation()
    {
        if (length(client?.navigation_images) == 0)
            return;

        foreach (image navigation_path in Dm.each_cast<image>(client.navigation_images))
            Dm.remove(client.images, navigation_path);
        client.navigation_images.Cut();
        UnregisterSignal(this, Dm.list(COMSIG_LIVING_DEATH, COMSIG_MOVABLE_Z_CHANGED));
    }

    /**
     * Finds nearest ladder or staircase either up or down.
     *
     * Arguments:
     * * direction - UP or DOWN.
     */
    // tg: code/modules/mob/living/navigation.dm:148
    public virtual object find_nearest_stair_or_ladder(object direction = null)
    {
        if (!Dm.truthy(direction))
            return null;
        if (!Dm.eq(direction, UP) && !Dm.eq(direction, DOWN))
            return null;

        atom target = null;
        foreach (obj_structure_ladder lad in Dm.each_cast<obj_structure_ladder>(GLOB.ladders))
        {
            if (lad.z != z)
                continue;
            if (Dm.eq(direction, UP) && lad.up == null)
                continue;
            if (Dm.eq(direction, DOWN) && lad.down == null)
                continue;
            if (target == null)
            {
                target = lad;
                continue;
            }
            if (Dm.num(get_dist_euclidean(lad, this)) > Dm.num(get_dist_euclidean(target, this)))
                continue;
            target = lad;
        }

        foreach (obj_structure_stairs stairs_bro in Dm.each_cast<obj_structure_stairs>(GLOB.stairs))
        {
            if (Dm.eq(direction, UP) && stairs_bro.z != z) //if we're going up, we need to find stairs on our z level
                continue;
            if (Dm.eq(direction, DOWN) && stairs_bro.z != z - 1) //if we're going down, we need to find stairs on the z level beneath us
                continue;
            if (target == null)
            {
                target = stairs_bro.z == z ? stairs_bro : get_step_multiz(stairs_bro, UP) as atom; //if the stairs aren't on our z level, get the turf above them (on our zlevel) to path to instead
                continue;
            }
            if (Dm.num(get_dist_euclidean(stairs_bro, this)) > Dm.num(get_dist_euclidean(target, this)))
                continue;
            target = stairs_bro.z == z ? stairs_bro : get_step_multiz(stairs_bro, UP) as atom;
        }

        return target;
    }
}
