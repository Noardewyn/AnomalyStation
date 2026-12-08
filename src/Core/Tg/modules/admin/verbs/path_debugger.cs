// Translated from tgstation (snapshot 1d99bd7f): code/modules/admin/verbs/path_debugger.dm, code/modules/admin/verbs/debug.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The path debugger: the JPS Test action (left click a start, right click an end, the found path is drawn as images on the tiles of the
// admin's own client). Not translated: the Pathmap Test action (sssp.dm's path maps are not in the port: its action stays a
// generated type and is not granted) and the turf blacklist prompt (the prompt takes a typepath but get_path_to's exclude is a turf
// instance, so tg's value never excludes anything). DEVIATION(DV1049): the distances are bounded, and every click and prompt answer
// is held to R_DEBUG again (the actions outlive a deadmin).

public partial class datum_controller_global_vars
{
    // tg: code/modules/admin/verbs/path_debugger.dm:1  GLOBAL_DATUM_INIT(pathfind_dude, /obj/pathfind_guy, new())
    // (made at its first use: an atom made while the globals are made would run its Initialize before the atoms are ready)
    public obj_pathfind_guy pathfind_dude;
}

/// Enables testing/visualization of pathfinding work
// tg: code/modules/admin/verbs/path_debugger.dm:7
public partial class datum_pathfind_debug : datum
{
    // tg: code/modules/admin/verbs/path_debugger.dm:12
    [DmParams("owner")]
    public override async DmTask New(params object[] __extra)
    {
        owner = Dm.arg<datum_admins>(__extra, 0);
        await hook_client();
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:16
    public override object Destroy(float? force = null)
    {
        QDEL_NULL(ref jps_debug);
        QDEL_NULL(ref sssp_debug);
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:21
    public virtual async DmTask hook_client()
    {
        if (owner?.owner == null)
            return;
        QDEL_NULL(ref jps_debug);
        QDEL_NULL(ref sssp_debug);
        jps_debug = Dm.@new<datum_action_innate_path_debug_jps>();
        await jps_debug.Grant(owner.owner.mob);
        // the Pathmap Test action (sssp_debug) needs the path maps: not granted (file header)
        RegisterSignal(owner.owner.mob, COMSIG_MOB_LOGOUT, nameof(on_logout));
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:31
    [SignalHandler]
    public virtual void on_logout(mob logging_out = null)
    {
        UnregisterSignal(logging_out, COMSIG_MOB_LOGOUT);
        mob new_mob = owner?.owner?.mob;
        if (new_mob == null)
        {
            RegisterSignal(logging_out, COMSIG_MOB_LOGIN, nameof(on_login));
            return;
        }
        Waiting.NoSleep(hook_client());
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:39
    [SignalHandler]
    public virtual void on_login(mob logging_in = null)
    {
        UnregisterSignal(logging_in, Dm.list(COMSIG_MOB_LOGOUT, COMSIG_MOB_LOGIN));
        Waiting.NoSleep(hook_client());
    }
}

// tg: code/modules/admin/verbs/path_debugger.dm:45
public partial class datum_action_innate_path_debug : datum_action_innate
{
    // tg: code/modules/admin/verbs/path_debugger.dm:48
    public override async DmTask<object> Activate()
    {
        // the action outlives a deadmin: turning it on is held to the right again
        if (!Dm.truthy(check_rights_for(owner?.client, R_DEBUG)))
            return null;
        object dot = await base.Activate();
        RegisterSignal(owner, COMSIG_MOB_CLICKON, nameof(clicked_somethin));
        active = TRUE;
        return dot;
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:53
    public override async DmTask<object> Deactivate()
    {
        UnregisterSignal(owner, COMSIG_MOB_CLICKON);
        clear_visuals();
        active = FALSE;
        return await base.Deactivate();
    }

    /// The images leave the admin's client when the action goes away while on (testing turned off, or the admin changed mob), not only when it is turned off.
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(active))
            clear_visuals();
        return base.Destroy(force);
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:59
    [SignalHandler]
    public virtual object clicked_somethin(datum source = null, atom clicked = null, DmList modifiers = null)
    {
        // the action outlives a deadmin: the click is held to the right again
        if (!Dm.truthy(check_rights_for(owner?.client, R_DEBUG)))
        {
            Waiting.NoSleep(Deactivate());
            return NONE;
        }
        if (Dm.truthy(modifiers?[SHIFT_CLICK]))
            return NONE;

        turf clunked = get_turf(clicked);
        if (clunked == null)
            return NONE;

        if (Dm.truthy(modifiers?[RIGHT_CLICK]))
            right_clicked(clunked);
        else
            left_clicked(clunked);

        update_visuals();
        if (Dm.truthy(path_ready()))
            pathfind();
        return null;
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:75
    public virtual void left_clicked(turf clicked_on = null)
    {
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:78
    public virtual void right_clicked(turf clicked_on = null)
    {
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:81
    public virtual void update_visuals()
    {
        clear_visuals();
        build_visuals();
        if (owner?.client != null)
            Dm.append(owner.client.images, display_images);
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:86
    public virtual void clear_visuals()
    {
        if (owner?.client != null)
            Dm.remove(owner.client.images, display_images);
        display_images = Dm.list();
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:90
    public virtual void build_visuals()
    {
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:93
    public virtual object path_ready()
    {
        return FALSE;
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:96
    public virtual void pathfind()
    {
        GLOB.pathfind_dude ??= Dm.@new<obj_pathfind_guy>();
        Waiting.Detach(run_the_path(GLOB.pathfind_dude)); // INVOKE_ASYNC
        Waiting.NoSleep(GLOB.pathfind_dude.moveToNullspace());
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:100
    public virtual async DmTask run_the_path(atom_movable middle_man = null)
    {
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:103
    public virtual DmList render_path(DmList draw_list = null)
    {
        return SSpathfinder.render_path_images(draw_list);
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:106
    public virtual image render_turf(turf draw = null, object direction = null)
    {
        return SSpathfinder.render_path_arrow(draw, direction);
    }
}

// tg: code/modules/admin/verbs/path_debugger.dm:112
public partial class datum_action_innate_path_debug_jps : datum_action_innate_path_debug
{
    /// The longest path and the largest minimum distance a prompt may ask for.
    private const float PATH_DEBUG_MAX_DISTANCE = 200;

    // tg: code/modules/admin/verbs/path_debugger.dm:127
    public override async DmTask<object> Activate()
    {
        object dot = await base.Activate();
        if (!Dm.truthy(active))
            return dot;
        max_distance = await tgui_input_number(owner, "How far should we be allowed to try and path", "Max Distance", @default: 30, max_value: PATH_DEBUG_MAX_DISTANCE, min_value: 1);
        min_distance = await tgui_input_number(owner, "How close should we try and get to the target before stopping", "Min Distance", @default: 0, max_value: PATH_DEBUG_MAX_DISTANCE, min_value: 0);
        allowed_on_space = Dm.eq(await tgui_alert(owner, "Are we allowed to path over space?", "Space Pathing", buttons: Dm.list("Yes", "No")), "Yes") ? TRUE : FALSE;
        // the turf blacklist prompt is not asked (file header)
        blacklisted_turf = null;
        diagonal_handling = DIAGONAL_DO_NOTHING;
        switch (Dm.str(await tgui_input_list(owner, "Pick how you want to handle diagonal moves", "Diagonal Moves", Dm.list("Leave Them Be", "Drop All", "Drop Odd Ones"))))
        {
            case "Leave Them Be":
                diagonal_handling = DIAGONAL_DO_NOTHING;
                break;
            case "Drop All":
                diagonal_handling = DIAGONAL_REMOVE_ALL;
                break;
            case "Drop Odd Ones":
                diagonal_handling = DIAGONAL_REMOVE_CLUNKY;
                break;
        }
        // the answers are clamped (a prompt's own bounds are the window's, not a promise of the server)
        max_distance = clamp(Dm.num(max_distance) == 0 ? 30 : Dm.num(max_distance), 1, PATH_DEBUG_MAX_DISTANCE);
        min_distance = clamp(Dm.num(min_distance), 0, PATH_DEBUG_MAX_DISTANCE);
        return dot;
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:146
    public override async DmTask<object> Deactivate()
    {
        source_turf = null;
        target_turf = null;
        display_turfs = Dm.list();
        return await base.Deactivate();
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:152
    public override void left_clicked(turf clicked_on = null)
    {
        source_turf = clicked_on;
        display_turfs = Dm.list();
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:156
    public override void right_clicked(turf clicked_on = null)
    {
        target_turf = clicked_on;
        display_turfs = Dm.list();
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:160
    public override void build_visuals()
    {
        base.build_visuals();
        if (source_turf != null)
        {
            image start = Dm.image(Dm.resource("icons/turf/debug.dmi"), source_turf, "start", PATH_DEBUG_LAYER);
            SET_PLANE_EXPLICIT(start, BALLOON_CHAT_PLANE, source_turf);
            Dm.append(ref display_images, start);
        }
        if (target_turf != null)
        {
            image end = Dm.image(Dm.resource("icons/turf/debug.dmi"), target_turf, "end", PATH_DEBUG_LAYER);
            SET_PLANE_EXPLICIT(end, BALLOON_CHAT_PLANE, target_turf);
            Dm.append(ref display_images, end);
        }

        Dm.append(ref display_images, render_path(display_turfs));
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:173
    public override object path_ready()
    {
        return source_turf != null && target_turf != null ? TRUE : FALSE;
    }

    // tg: code/modules/admin/verbs/path_debugger.dm:176
    public override async DmTask run_the_path(atom_movable middle_man = null)
    {
        await middle_man.forceMove(source_turf);
        // tg passes allowed_on_space where get_path_to takes simulated_only, and no blacklist (file header)
        display_turfs = await get_path_to(middle_man, target_turf, Dm.num(max_distance), min_distance, Dm.list(), Dm.num(allowed_on_space), null, FALSE, Dm.num(diagonal_handling)) as DmList ?? Dm.list();
        // the search took time: the action may have been turned off or removed meanwhile
        if (!Dm.truthy(active) || QDELETED(this))
            return;
        update_visuals();
    }
}

// tg: code/modules/admin/verbs/debug.dm:676  ADMIN_VERB(test_pathfinding, R_DEBUG, "Toggle Pathfind Testing", ...)
public partial class datum_admin_verb_test_pathfinding : datum_admin_verb
{
    public override async DmTask __avd_do_verb(client user, DmList structured_args)
    {
        // BLACKBOX_LOG_ADMIN_VERB("Toggle Pathfind Testing"): the blackbox is not translated
        log_admin(Dm.text("[] [] their pathfinding debug tools", key_name(user), user.holder.path_debug != null ? "disabled" : "enabled"));
        if (user.holder.path_debug == null)
            user.holder.path_debug = Dm.@new<datum_pathfind_debug>(user.holder);
        else
            QDEL_NULL(ref user.holder.path_debug);
        await DmTask.CompletedTask;
    }
}
