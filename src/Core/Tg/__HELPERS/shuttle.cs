// Translated from tgstation (snapshot 1d99bd7f): code/__HELPERS/shuttle.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the shuttle frame (the connected turfs of an incomplete shuttle that the construction lattices and the shuttle
// rods' floors mark) and the helpers that check a frame and build, expand or shrink a custom shuttle from it. The var block of the
// frame is generated. TURF-IDENTITY: the frame's lists and the global index are keyed by turfs; a ChangeTurf of a listed turf
// rekeys them (game/turfs/change_turf.cs, dm_replace_shuttle_frame_turf), as tg's location references stay valid.

public partial class datum_controller_global_vars
{
    // tg: code/__HELPERS/shuttle.dm:1  GLOBAL_LIST_EMPTY(shuttle_frames_by_turf)
    public DmList shuttle_frames_by_turf;

    // tg: code/__HELPERS/shuttle.dm:1  (GLOBAL_MANAGED(shuttle_frames_by_turf, list()), __DEFINES/__globals.dm:5)
    public virtual void InitGlobalshuttle_frames_by_turf()
    {
        shuttle_frames_by_turf = Dm.list();
        Dm.append(ref gvars_datum_init_order, "shuttle_frames_by_turf");
    }
}

// tg: code/__HELPERS/shuttle.dm:3
public partial class datum_shuttle_frame : datum
{
    // tg: code/__HELPERS/shuttle.dm:22
    [DmParams("initial_turfs")]
    public override async DmTask New(params object[] __extra)
    {
        DmList initial_turfs = Dm.arg<DmList>(__extra, 0);
        if (initial_turfs != null)
            add_turfs(initial_turfs);
        await DmTask.CompletedTask;
    }

    // tg: code/__HELPERS/shuttle.dm:26
    public virtual void start_tracking_turf_for_shuttles(turf to_track = null, object dir = null)
    {
        if (!Dm.truthy(shuttle_tracking_turfs[to_track]))
        {
            object shuttle = SSshuttle.get_containing_shuttle(to_track);
            if (shuttle is obj_docking_port_mobile_custom custom_shuttle)
            {
                if (!Dm.truthy(adjacent_shuttles[custom_shuttle]))
                    start_tracking_shuttle(custom_shuttle);
                ((DmList)adjacent_shuttles[custom_shuttle])[to_track] = TRUE;
            }
            RegisterSignals(to_track, Dm.list(COMSIG_TURF_ON_SHUTTLE_MOVE, COMSIG_TURF_REMOVED_FROM_SHUTTLE), nameof(shuttle_leave_react));
            RegisterSignals(to_track, Dm.list(COMSIG_TURF_AFTER_SHUTTLE_MOVE, COMSIG_TURF_ADDED_TO_SHUTTLE), nameof(shuttle_arrive_react));
        }
        shuttle_tracking_turfs[to_track] = Dm.bitor(shuttle_tracking_turfs[to_track], dir);
    }

    // tg: code/__HELPERS/shuttle.dm:37
    public virtual void stop_tracking_turf_for_shuttles(turf to_stop_tracking = null)
    {
        foreach (obj_docking_port_mobile_custom shuttle in Dm.each<obj_docking_port_mobile_custom>(adjacent_shuttles))
        {
            DmList turfs_tracking_shuttle = adjacent_shuttles[shuttle] as DmList;
            if (Dm.truthy(turfs_tracking_shuttle[to_stop_tracking]))
            {
                Dm.remove(turfs_tracking_shuttle, to_stop_tracking);
                if (!Dm.truthy(length(turfs_tracking_shuttle)))
                    stop_tracking_shuttle(shuttle);
            }
        }
        Dm.remove(shuttle_tracking_turfs, to_stop_tracking);
        UnregisterSignal(to_stop_tracking, Dm.list(COMSIG_TURF_ON_SHUTTLE_MOVE, COMSIG_TURF_REMOVED_FROM_SHUTTLE, COMSIG_TURF_AFTER_SHUTTLE_MOVE, COMSIG_TURF_ADDED_TO_SHUTTLE));
    }

    // tg: code/__HELPERS/shuttle.dm:47
    [SignalHandler]
    public virtual void shuttle_leave_react(turf source = null)
    {
        foreach (obj_docking_port_mobile_custom shuttle in Dm.each<obj_docking_port_mobile_custom>(adjacent_shuttles))
        {
            DmList turfs_tracking_shuttle = adjacent_shuttles[shuttle] as DmList;
            if (Dm.truthy(turfs_tracking_shuttle[source]))
            {
                Dm.remove(turfs_tracking_shuttle, source);
                if (!Dm.truthy(length(turfs_tracking_shuttle)))
                    stop_tracking_shuttle(shuttle);
                break;
            }
        }
    }

    // tg: code/__HELPERS/shuttle.dm:57
    [SignalHandler]
    public virtual void shuttle_arrive_react(turf source = null)
    {
        object shuttle = SSshuttle.get_containing_shuttle(source);
        if (shuttle is obj_docking_port_mobile_custom custom_shuttle)
            start_tracking_shuttle(custom_shuttle);
        // tg indexes adjacent_shuttles[shuttle] unguarded: a shuttle that is no custom one (a whiteship arriving over a tracked turf)
        // has no entry there and the assignment is a runtime error; here it is skipped
        if (shuttle != null && adjacent_shuttles[shuttle] is DmList tracking)
            tracking[source] = TRUE;
    }

    // tg: code/__HELPERS/shuttle.dm:64
    public virtual void start_tracking_shuttle(obj_docking_port_mobile_custom shuttle = null)
    {
        adjacent_shuttles[shuttle] = Dm.list();
    }

    // tg: code/__HELPERS/shuttle.dm:67
    public virtual void stop_tracking_shuttle(obj_docking_port_mobile_custom shuttle = null)
    {
        Dm.remove(adjacent_shuttles, shuttle);
    }

    // tg: code/__HELPERS/shuttle.dm:70
    public virtual void add_turf(turf new_turf = null)
    {
        if (Dm.truthy(GLOB.shuttle_frames_by_turf[new_turf]))
        {
            stack_trace("turf already assigned to shuttle frame", "code/__HELPERS/shuttle.dm", 72);
            return;
        }
        turfs[new_turf] = TRUE;
        if (Dm.truthy(SSshuttle.get_containing_shuttle(new_turf)))
            shuttle_covered_turfs[new_turf] = TRUE;
        if (Dm.truthy(shuttle_tracking_turfs[new_turf]))
            stop_tracking_turf_for_shuttles(new_turf);
        RegisterSignal(new_turf, COMSIG_TURF_ON_SHUTTLE_MOVE, nameof(shuttle_uncover_react));
        RegisterSignal(new_turf, COMSIG_TURF_AFTER_SHUTTLE_MOVE, nameof(shuttle_cover_react));
        GLOB.shuttle_frames_by_turf[new_turf] = this;
        foreach (object dir in Dm.each(GLOB.cardinals))
        {
            turf neighbor = get_step(new_turf, Dm.num(dir));
            if (Dm.truthy(turfs[neighbor]))
                continue;
            start_tracking_turf_for_shuttles(neighbor, REVERSE_DIR(Dm.num(dir)));
        }
    }

    // tg: code/__HELPERS/shuttle.dm:88
    public virtual void shuttle_cover_react(turf source = null)
    {
        shuttle_covered_turfs[source] = TRUE;
    }

    // tg: code/__HELPERS/shuttle.dm:91
    public virtual void shuttle_uncover_react(turf source = null)
    {
        Dm.remove(shuttle_covered_turfs, source);
    }

    // tg: code/__HELPERS/shuttle.dm:94
    public virtual void add_turfs(DmList turfs = null)
    {
        foreach (turf turf in Dm.each<turf>(turfs))
            add_turf(turf);
    }

    // tg: code/__HELPERS/shuttle.dm:98
    public virtual void remove_turf(turf removed_turf = null)
    {
        if (Dm.truthy(possibly_valid_changing_turfs[removed_turf]))
            return;
        UnregisterSignal(removed_turf, Dm.list(COMSIG_TURF_ON_SHUTTLE_MOVE, COMSIG_TURF_AFTER_SHUTTLE_MOVE));
        foreach (object dir in Dm.each(GLOB.cardinals))
        {
            turf check_turf = get_step(removed_turf, Dm.num(dir));
            if (!Dm.truthy(turfs[check_turf]))
            {
                shuttle_tracking_turfs[check_turf] = Dm.bitand(shuttle_tracking_turfs[check_turf], Dm.bitnot(REVERSE_DIR(Dm.num(dir))));
                if (!Dm.truthy(shuttle_tracking_turfs[check_turf]))
                    stop_tracking_turf_for_shuttles(check_turf);
                continue;
            }
            else
                shuttle_tracking_turfs[removed_turf] = Dm.bitor(shuttle_tracking_turfs[removed_turf], dir);
            deferred_update_turfs[check_turf] = TRUE;
        }
        Dm.remove(shuttle_covered_turfs, removed_turf);
        Dm.remove(turfs, removed_turf);
        Dm.remove(GLOB.shuttle_frames_by_turf, removed_turf);
        if (!Dm.truthy(length(turfs)))
            qdel(this);
        else
            _addtimer(Dm.@new<datum_callback>(this, nameof(auto_propagate_turf_removal)), 0, Dm.bitor(TIMER_UNIQUE, TIMER_DELETE_ME), file: "code/__HELPERS/shuttle.dm", line: 117);
    }

    // tg: code/__HELPERS/shuttle.dm:120
    public virtual void remove_turfs(DmList turfs = null)
    {
        foreach (turf turf in Dm.each<turf>(turfs))
            remove_turf(turf);
    }

    // tg: code/__HELPERS/shuttle.dm:124
    public virtual void auto_propagate_turf_removal()
    {
        DmList islands = Dm.list();
        DmList island_queues = Dm.list();
        foreach (object deferred_update_turf in Dm.each(deferred_update_turfs))
        {
            if (!Dm.truthy(turfs[deferred_update_turf]))
                continue;
            DmList new_island = Dm.list();
            new_island[deferred_update_turf] = TRUE;
            Dm.append(ref islands, Dm.list(Dm.list()));
            Dm.append(ref island_queues, Dm.list(new_island));
        }
        deferred_update_turfs.Cut();
        bool islands_modified = true;
        while (islands_modified && length(islands) > 1)
        {
            islands_modified = false;
            float island_count = length(islands);
            for (float island_idx = 1; island_idx <= island_count; island_idx++)
            {
                DmList island = islands[island_idx] as DmList;
                DmList queue = island_queues[island_idx] as DmList;
                if (!Dm.truthy(length(queue)))
                    continue;
                turf check_turf = popleft(queue) as turf;
                if (!Dm.truthy(turfs[check_turf]))
                    continue;
                island[check_turf] = TRUE;
                islands_modified = true;
                DmList to_enqueue = Dm.list();
                foreach (object dir in Dm.each(GLOB.cardinals))
                {
                    turf next_check_turf = get_step(check_turf, Dm.num(dir));
                    if (!(next_check_turf != null && Dm.truthy(turfs[next_check_turf])) || Dm.truthy(island[next_check_turf]) || Dm.truthy(queue[next_check_turf]))
                        continue;
                    to_enqueue[next_check_turf] = TRUE;
                }
                DmList merge_indices = Dm.list();
                float other_island_count = length(islands);
                for (float other_island_idx = 1; other_island_idx <= other_island_count; other_island_idx++)
                {
                    if (island_idx == other_island_idx)
                        continue;
                    foreach (turf enqueued_turf in Dm.each<turf>(to_enqueue))
                    {
                        if (Dm.truthy(((DmList)islands[other_island_idx])[enqueued_turf]))
                        {
                            Dm.combine(ref merge_indices, other_island_idx);
                            Dm.remove(to_enqueue, enqueued_turf);
                        }
                    }
                }
                foreach (object merge_index in Dm.each(merge_indices))
                {
                    Dm.combine(island, islands[merge_index]);
                    Dm.combine(queue, island_queues[merge_index]);
                }
                Dm.combine(queue, to_enqueue);
                float total_removed = 0;
                foreach (object merge_index in Dm.each(merge_indices))
                {
                    float effective_index = Dm.num(merge_index) - total_removed;
                    islands.Cut(effective_index, effective_index + 1);
                    island_queues.Cut(effective_index, effective_index + 1);
                    total_removed++;
                }
                if (Dm.truthy(total_removed))
                    break;
            }
        }
        if (length(islands) < 2)
            return;
        popleft(islands);
        foreach (DmList other_island in Dm.each<DmList>(islands))
        {
            remove_turfs(other_island);
            Dm.@new<datum_shuttle_frame>(other_island);
        }
    }
}

public static partial class GlobalProcs
{
    // tg: code/__HELPERS/shuttle.dm:181
    public static void assign_shuttle_construction_turf_to_frame(turf new_turf = null)
    {
        DmList adjacent_frames = Dm.list();
        foreach (object dir in Dm.each(GLOB.cardinals))
        {
            turf neighbor = get_step(new_turf, Dm.num(dir));
            if (neighbor == null)
                continue;
            datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[neighbor] as datum_shuttle_frame;
            if (frame == null)
                continue;
            Dm.combine(ref adjacent_frames, frame);
        }
        switch (length(adjacent_frames))
        {
            case 0:
                Dm.@new<datum_shuttle_frame>(Dm.list(new_turf));
                break;
            case 1:
            {
                datum_shuttle_frame frame = adjacent_frames[1] as datum_shuttle_frame;
                frame.add_turf(new_turf);
                break;
            }
            default:
            {
                datum_shuttle_frame frame = popleft(adjacent_frames) as datum_shuttle_frame;
                foreach (datum_shuttle_frame other_frame in Dm.each<datum_shuttle_frame>(adjacent_frames))
                {
                    DmList turfs = other_frame.turfs.Copy();
                    other_frame.remove_turfs(turfs);
                    frame.add_turfs(turfs);
                }
                frame.add_turf(new_turf);
                break;
            }
        }
    }

    /// Helper proc that tests to ensure all whiteship templates can spawn at their docking port, and logs their sizes
    /// This should be a unit test, but too much of our other code breaks during shuttle movement, so not yet, not yet.
    // tg: code/__HELPERS/shuttle.dm:207
    public static async DmTask test_whiteship_sizes()
    {
        Type port_type = typeof(obj_docking_port_stationary_picked_whiteship);
        datum_turf_reservation docking_yard = await SSmapping.request_turf_block_reservation(
            Dm.initial(port_type, (obj_docking_port_stationary p) => p.width),
            Dm.initial(port_type, (obj_docking_port_stationary p) => p.height),
            1) as datum_turf_reservation;
        turf bottom_left = docking_yard.bottom_left_turfs[1] as turf;
        turf spawnpoint = locate(
            bottom_left.x + Dm.initial(port_type, (obj_docking_port_stationary p) => p.dwidth),
            bottom_left.y + Dm.initial(port_type, (obj_docking_port_stationary p) => p.dheight),
            bottom_left.z) as turf;

        obj_docking_port_stationary_picked_whiteship port = Dm.@new<obj_docking_port_stationary_picked_whiteship>(spawnpoint);
        DmList ids = port.shuttlekeys;
        float height = 0;
        float width = 0;
        float dheight = 0;
        float dwidth = 0;
        float delta_height = 0;
        float delta_width = 0;
        foreach (object id in Dm.each(ids))
        {
            datum_map_template_shuttle our_template = SSmapping.shuttle_templates[id] as datum_map_template_shuttle;
            // We do a standard load here so any errors will properly runtimes
            obj_docking_port_mobile ship = await SSshuttle.action_load(our_template, port) as obj_docking_port_mobile;
            if (ship != null)
            {
                await ship.jumpToNullSpace();
                ship = null;
            }
            // Yes this is very hacky, but we need to both allow loading a template that's too big to be an error state
            // And actually get the sizing information from every shuttle
            await SSshuttle.load_template(our_template);
            obj_docking_port_mobile theoretical_ship = SSshuttle.preview_shuttle;
            if (theoretical_ship != null)
            {
                height = Math.Max(theoretical_ship.height, height);
                width = Math.Max(theoretical_ship.width, width);
                dheight = Math.Max(theoretical_ship.dheight, dheight);
                dwidth = Math.Max(theoretical_ship.dwidth, dwidth);
                delta_height = Math.Max(theoretical_ship.height - theoretical_ship.dheight, delta_height);
                delta_width = Math.Max(theoretical_ship.width - theoretical_ship.dwidth, delta_width);
                await theoretical_ship.jumpToNullSpace();
            }
        }
        qdel(port, force: TRUE);
        log_world(Dm.text("Whiteship sizing information. Use this to set the docking port, and the map size\nMax Height: [] \nMax Width: [] \nMax DHeight: [] \nMax DWidth: [] \nThe following are the safest bet for map sizing. Anything smaller then this could in the worst case not fit in the docking port\nMax Combined Width: [] \nMax Combinded Height []",
            height, width, dheight, dwidth, height + dheight, width + dwidth));
    }

    // tg: code/__HELPERS/shuttle.dm:258
    public static object custom_shuttle_room_check(obj_docking_port_mobile_custom shuttle = null, DmList neighboring_areas = null, turf check_turf = null)
    {
        neighboring_areas ??= Dm.list();
        if (!Dm.eq(SSshuttle.get_containing_shuttle(check_turf), shuttle))
            return EXTRA_ROOM_CHECK_SKIP;
        area check_area = check_turf.loc as area;
        if (check_area != shuttle.default_area)
        {
            neighboring_areas[check_area] = TRUE;
            return EXTRA_ROOM_CHECK_SKIP;
        }
        object move_mode = MOVE_AREA;
        move_mode = check_turf.fromShuttleMove(move_mode: move_mode);
        if (Dm.truthy(Dm.bitand(move_mode, Dm.bitor(MOVE_CONTENTS, MOVE_TURF))))
            return null;
        foreach (atom_movable movable in Dm.each<atom_movable>(check_turf.contents))
        {
            CHECK_TICK();
            if (movable.loc != check_turf)
                continue;
            move_mode = movable.hypotheticalShuttleMove(0, move_mode, shuttle);
        }
        if (!Dm.truthy(Dm.bitand(move_mode, Dm.bitor(MOVE_CONTENTS, MOVE_TURF))))
            return EXTRA_ROOM_CHECK_SKIP;
        return null;
    }

    // tg: code/__HELPERS/shuttle.dm:277
    public static object shuttle_build_check(turf origin = null, DmList turfs = null, DmList areas = null)
    {
        object dot = null;
        float z = origin.z;
        bool using_prepassed_turfs = Dm.truthy(length(turfs));
        if (using_prepassed_turfs && !Dm.truthy(turfs[origin]))
            dot = Dm.bitor(dot, ORIGIN_NOT_ON_SHUTTLE);
        if (length(SSshuttle.custom_shuttles) >= Dm.num(config.Get(typeof(datum_config_entry_number_max_shuttle_count)))) // CONFIG_GET(number/max_shuttle_count)
            dot = Dm.bitor(dot, TOO_MANY_SHUTTLES);
        float max_turfs = Dm.num(config.Get(typeof(datum_config_entry_number_max_shuttle_size))); // CONFIG_GET(number/max_shuttle_size)
        if (!using_prepassed_turfs)
        {
            datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[origin] as datum_shuttle_frame;
            if (frame == null)
                dot = Dm.bitor(dot, ORIGIN_NOT_ON_SHUTTLE);
            else
                Dm.append(ref turfs, Dm.sub(frame.turfs, frame.shuttle_covered_turfs));
        }
        float turf_count = length(turfs);
        if (turf_count > max_turfs)
            dot = Dm.bitor(dot, ABOVE_MAX_SHUTTLE_SIZE);
        dot = Dm.bitor(dot, shuttle_area_check(turfs?.Copy(), areas, z));
        return dot;
    }

    // tg: code/__HELPERS/shuttle.dm:296
    public static object shuttle_expand_check(turf origin = null, obj_docking_port_mobile shuttle = null, DmList turfs = null, DmList areas = null)
    {
        object dot = null;
        float z = origin.z;
        bool using_prepassed_turfs = Dm.truthy(length(turfs));
        if (using_prepassed_turfs && !Dm.truthy(turfs[origin]))
            dot = Dm.bitor(dot, ORIGIN_NOT_ON_SHUTTLE);
        float max_turfs = Dm.num(config.Get(typeof(datum_config_entry_number_max_shuttle_size))) - shuttle.turf_count; // CONFIG_GET(number/max_shuttle_size)
        DmList adjacent_shuttles = null;
        if (!using_prepassed_turfs)
        {
            datum_shuttle_frame frame = GLOB.shuttle_frames_by_turf[origin] as datum_shuttle_frame;
            if (frame == null)
                dot = Dm.bitor(dot, ORIGIN_NOT_ON_SHUTTLE);
            else
            {
                Dm.append(ref turfs, Dm.sub(frame.turfs, frame.shuttle_covered_turfs));
                adjacent_shuttles = frame.adjacent_shuttles;
            }
        }
        float turf_count = length(turfs);
        if (turf_count > max_turfs)
            dot = Dm.bitor(dot, ABOVE_MAX_SHUTTLE_SIZE);
        if (adjacent_shuttles != null && !Dm.truthy(adjacent_shuttles[shuttle]))
            dot = Dm.bitor(dot, FRAME_NOT_ADJACENT_TO_LINKED_SHUTTLE);
        dot = Dm.bitor(dot, shuttle_area_check(turfs?.Copy(), areas, z));
        return dot;
    }

    /*
     * Check to see if the following conditions are met:
     * 1. All turfs in the region are within whitelisted areas
     * 2. The region does not contain the APC of a non-custom area
     * 3. If the region contains the APC of a custom area, it contains the entire area
     */
    // tg: code/__HELPERS/shuttle.dm:323
    public static object shuttle_area_check(DmList turfs = null, DmList areas = null, object z = null)
    {
        object dot = null;
        turfs ??= Dm.list();
        foreach (area custom_area in Dm.each<area>(GLOB.custom_areas))
        {
            DmList area_turfs = custom_area.get_turfs_by_zlevel(z) as DmList;
            float turf_count = length(area_turfs);
            if (!Dm.truthy(turf_count))
                continue;
            DmList turfs_not_in_frame = Dm.sub(area_turfs, turfs) as DmList;
            float turfs_not_in_frame_count = length(turfs_not_in_frame);
            if (turfs_not_in_frame_count == turf_count)
                continue;
            if (Dm.truthy(turfs_not_in_frame_count))
            {
                if (custom_area.apc != null)
                {
                    obj_machinery_power_apc apc = custom_area.apc;
                    if (Dm.truthy(turfs[get_turf(apc)]))
                        dot = Dm.bitor(dot, CUSTOM_AREA_NOT_COMPLETELY_CONTAINED);
                }
            }
            else if (areas != null)
                areas[custom_area] = Dm.sub(area_turfs, turfs_not_in_frame);
            Dm.remove(turfs, area_turfs);
        }
        while (Dm.truthy(length(turfs)))
        {
            turf checked_turf = pick(turfs) as turf;
            area checked_area = checked_turf.loc as area;
            DmList area_turfs = checked_area.get_turfs_by_zlevel(z) as DmList;
            if (!Dm.truthy(checked_area.allow_shuttle_docking))
                dot = Dm.bitor(dot, INTERSECTS_NON_WHITELISTED_AREA);
            if (checked_area.apc != null)
            {
                obj_machinery_power_apc apc = checked_area.apc;
                if (Dm.truthy(turfs[get_turf(apc)]))
                    dot = Dm.bitor(dot, CONTAINS_APC_OF_NON_CUSTOM_AREA);
            }
            Dm.remove(turfs, area_turfs);
        }
        return dot;
    }

    // tg: code/__HELPERS/shuttle.dm:353
    public static void convert_areas_to_shuttle_areas(DmList turfs = null, DmList in_areas = null, DmList out_areas = null, DmList underlying_areas = null, Type area_type = null)
    {
        area_type ??= typeof(area_shuttle_custom);
        foreach (area area in Dm.each<area>(in_areas))
        {
            area new_area = Dm.@new(area_type) as area;
            new_area.setup(area.name);
            Dm.append(out_areas, new_area);
            DmList area_turfs = in_areas[area] as DmList;
            datum_component_custom_area custom_area = area.GetComponent(typeof(datum_component_custom_area)) as datum_component_custom_area;
            if (custom_area != null)
                Dm.append(underlying_areas, Dm.bitand(custom_area.previous_areas, area_turfs));
            set_turfs_to_area(area_turfs, new_area);
            Dm.remove(turfs, area_turfs);
            new_area.reg_in_areas_in_z();
            new_area.create_area_lighting_objects();
            new_area.power_change();
            foreach (obj_machinery_door_firedoor firelock in Dm.each<obj_machinery_door_firedoor>(area.firedoors))
                firelock.CalculateAffectingAreas();
            if (!Dm.truthy(area.has_contained_turfs()))
                qdel(area);
        }
    }

    // tg: code/__HELPERS/shuttle.dm:372
    public static async DmTask<object> create_shuttle(mob user = null, turf origin = null, DmList turfs = null, DmList areas = null, object shuttle_dir = null, float? port_dir = null, Type area_type = null, Type docking_port_type = null, obj_docking_port_stationary dock_at = null, object name = null, object id = null, object replace = null, float? custom = null, object force = null)
    {
        port_dir ??= NORTH;
        area_type ??= typeof(area_shuttle_custom);
        docking_port_type ??= typeof(obj_docking_port_mobile_custom);
        custom ??= TRUE;
        if (!ispath(docking_port_type, typeof(obj_docking_port_mobile)))
            throw Dm.CRASH("docking_port_type must be /obj/docking_port/mobile or a subpath", "code/__HELPERS/shuttle.dm", 374);
        if (!ispath(area_type, typeof(area_shuttle)))
            throw Dm.CRASH("area_type must be /area/shuttle or a subpath", "code/__HELPERS/shuttle.dm", 376);
        if (dock_at == null)
        {
            dock_at = Dm.@new<obj_docking_port_stationary>(origin);
            dock_at.unregister();
            dock_at.delete_after = TRUE;
            dock_at.shuttle_id = null;
            area origin_area = get_area(origin) as area;
            dock_at.name = origin_area.name;
            dock_at.dir = port_dir.Value;
        }

        DmList default_area_turfs = turfs.Copy();
        // Convert each custom area into a shuttle area, then remove the affected turfs from the list of turfs to add to the default area
        DmList shuttle_areas = Dm.list();
        DmList underlying_areas = Dm.list();
        convert_areas_to_shuttle_areas(default_area_turfs, areas, shuttle_areas, underlying_areas, area_type);
        foreach (turf turf in Dm.each<turf>(default_area_turfs))
            underlying_areas[turf] = turf.loc;

        // Merge the remaining frame turfs into a default shuttle area
        DmList affected_areas = Dm.list();
        area default_area = Dm.@new(area_type) as area;
        default_area.setup(name);
        set_turfs_to_area(default_area_turfs, default_area, affected_areas);
        default_area.reg_in_areas_in_z();
        default_area.create_area_lighting_objects();
        default_area.power_change();
        foreach (object area_name in Dm.each(affected_areas))
        {
            area merged_area = affected_areas[area_name] as area;
            foreach (obj_machinery_door_firedoor firelock in Dm.each<obj_machinery_door_firedoor>(merged_area.firedoors))
                firelock.CalculateAffectingAreas();
            if (!Dm.truthy(merged_area.has_contained_turfs()))
                qdel(merged_area);
        }
        shuttle_areas.Insert(1, default_area);

        obj_docking_port_mobile mobile_port = Dm.@new(docking_port_type, origin, shuttle_areas) as obj_docking_port_mobile;
        Dm.append(mobile_port.underlying_areas_by_turf, underlying_areas);
        mobile_port.name = Dm.str(name);
        mobile_port.shuttle_id = id;
        mobile_port.port_direction = REVERSE_DIR(Dm.num(shuttle_dir));
        mobile_port.dir = port_dir.Value;
        mobile_port.calculate_docking_port_information();
        mobile_port.turf_count = length(turfs);

        foreach (turf turf in Dm.each<turf>(turfs))
        {
            await turf.stack_below_baseturf(typeof(turf_open_floor_plating), typeof(turf_baseturf_skipover_shuttle));
            // SEND_SIGNAL(turf, COMSIG_TURF_ADDED_TO_SHUTTLE, mobile_port) (rules 11.1 (e), a statement)
            if (Dm.truthy(turf._listen_lookup?[COMSIG_TURF_ADDED_TO_SHUTTLE]))
                turf._SendSignal(COMSIG_TURF_ADDED_TO_SHUTTLE, Dm.list(turf, mobile_port));
            if (!Dm.truthy(turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_shuttle))))
                continue;
            turf new_ceiling = get_step_multiz(turf, UP) as turf; // check if a ceiling is needed
            if (new_ceiling != null)
            {
                // generate ceiling
                if (!(istype(new_ceiling, typeof(turf_open_floor_engine_hull_ceiling)) || Dm.truthy(new_ceiling.depth_to_find_baseturf(typeof(turf_open_floor_engine_hull_ceiling)))))
                {
                    if (istype(new_ceiling, typeof(turf_open_openspace)) || istype(new_ceiling, typeof(turf_open_space_openspace)))
                        await new_ceiling.place_on_top(typeof(turf_open_floor_engine_hull_ceiling));
                    else
                    {
                        await new_ceiling.stack_ontop_of_baseturf(typeof(turf_open_openspace), typeof(turf_open_floor_engine_hull_ceiling));
                        await new_ceiling.stack_ontop_of_baseturf(typeof(turf_open_space_openspace), typeof(turf_open_floor_engine_hull_ceiling));
                    }
                }
            }
        }

        mobile_port.register(replace, custom);
        if (!Dm.eq(mobile_port.get_docked(), dock_at))
            await mobile_port.initiate_docking(dock_at, force: TRUE);

        message_admins(Dm.text("[] has created a shuttle at [].", key_name(user), ADMIN_VERBOSEJMP(origin)));
        log_shuttle(Dm.text("[] has created a shuttle at [].", key_name(user), get_area(origin)));

        return mobile_port;
    }

    // tg: code/__HELPERS/shuttle.dm:443
    public static async DmTask expand_shuttle(mob user = null, obj_docking_port_mobile shuttle = null, DmList turfs = null, DmList areas = null)
    {
        DmList default_area_turfs = turfs.Copy();
        // Convert each custom area into a shuttle area, then remove the affected turfs from the list of turfs to add to the default area
        DmList shuttle_areas = Dm.list();
        DmList underlying_areas = Dm.list();
        convert_areas_to_shuttle_areas(default_area_turfs, areas, shuttle_areas, underlying_areas, shuttle.area_type);
        foreach (turf turf in Dm.each<turf>(default_area_turfs))
            underlying_areas[turf] = turf.loc;

        DmList affected_areas = Dm.list();
        area default_area = shuttle.shuttle_areas[1] as area;
        set_turfs_to_area(default_area_turfs, default_area, affected_areas);
        default_area.power_change();

        foreach (object area_name in Dm.each(affected_areas))
        {
            area merged_area = affected_areas[area_name] as area;
            foreach (obj_machinery_door_firedoor firelock in Dm.each<obj_machinery_door_firedoor>(merged_area.firedoors))
                firelock.CalculateAffectingAreas();
            if (!Dm.truthy(merged_area.has_contained_turfs()))
                qdel(merged_area);
        }

        foreach (area shuttle_area in Dm.each<area>(shuttle_areas))
            shuttle.shuttle_areas[shuttle_area] = TRUE;

        DmList bounds = shuttle.return_coords();
        float x0 = Dm.num(bounds[1]);
        float y0 = Dm.num(bounds[2]);
        float x1 = Dm.num(bounds[3]);
        float y1 = Dm.num(bounds[4]);
        bool bounds_need_recalculation = false;
        foreach (turf turf in Dm.each<turf>(turfs))
        {
            await turf.stack_below_baseturf(typeof(turf_open_floor_plating), typeof(turf_baseturf_skipover_shuttle));
            // SEND_SIGNAL(turf, COMSIG_TURF_ADDED_TO_SHUTTLE, shuttle) (rules 11.1 (e), a statement)
            if (Dm.truthy(turf._listen_lookup?[COMSIG_TURF_ADDED_TO_SHUTTLE]))
                turf._SendSignal(COMSIG_TURF_ADDED_TO_SHUTTLE, Dm.list(turf, shuttle));
            if (Dm.truthy(turf.depth_to_find_baseturf(typeof(turf_baseturf_skipover_shuttle))))
            {
                turf new_ceiling = get_step_multiz(turf, UP) as turf; // check if a ceiling is needed
                if (new_ceiling != null)
                {
                    // generate ceiling
                    if (!(istype(new_ceiling, typeof(turf_open_floor_engine_hull_ceiling)) || Dm.truthy(new_ceiling.depth_to_find_baseturf(typeof(turf_open_floor_engine_hull_ceiling)))))
                    {
                        if (istype(new_ceiling, typeof(turf_open_openspace)) || istype(new_ceiling, typeof(turf_open_space_openspace)))
                            await new_ceiling.place_on_top(typeof(turf_open_floor_engine_hull_ceiling));
                        else
                        {
                            await new_ceiling.stack_ontop_of_baseturf(typeof(turf_open_openspace), typeof(turf_open_floor_engine_hull_ceiling));
                            await new_ceiling.stack_ontop_of_baseturf(typeof(turf_open_space_openspace), typeof(turf_open_floor_engine_hull_ceiling));
                        }
                    }
                }
            }
            if (bounds_need_recalculation)
                continue;
            if (!(ISINRANGE(turf.x, x0, x1) && ISINRANGE(turf.y, y0, y1)))
                bounds_need_recalculation = true;
        }

        shuttle.turf_count += length(turfs);
        Dm.append(shuttle.underlying_areas_by_turf, underlying_areas);
        // SEND_SIGNAL(shuttle, COMSIG_SHUTTLE_EXPANDED, turfs) (rules 11.1 (e), a statement)
        if (Dm.truthy(shuttle._listen_lookup?[COMSIG_SHUTTLE_EXPANDED]))
            shuttle._SendSignal(COMSIG_SHUTTLE_EXPANDED, Dm.list(shuttle, turfs));
        if (bounds_need_recalculation)
        {
            QDEL_NULL(ref shuttle.assigned_transit);
            shuttle.calculate_docking_port_information();
        }
        await shuttle.initiate_docking(shuttle.get_docked() as obj_docking_port_stationary, force: TRUE);

        message_admins(Dm.text("[] has expanded [] at [].", key_name(user), shuttle, ADMIN_VERBOSEJMP(user)));
        log_shuttle(Dm.text("[] expanded [] at [].", key_name(user), shuttle, get_area(user)));
    }

    // tg: code/__HELPERS/shuttle.dm:502
    public static async DmTask clear_empty_shuttle_turfs(obj_docking_port_mobile shuttle = null)
    {
        float shuttle_z = shuttle.z;
        bool bounds_need_recalculation = false;
        bool docking_port_needs_relocated = false;
        DmList bounds = shuttle.return_coords();
        float x0 = Dm.num(bounds[1]);
        float y0 = Dm.num(bounds[2]);
        float x1 = Dm.num(bounds[3]);
        float y1 = Dm.num(bounds[4]);
        foreach (area area in Dm.each<area>(shuttle.shuttle_areas))
        {
            DmList turfs = area.get_turfs_by_zlevel(shuttle_z) as DmList;
            turfs = turfs.Copy();
            foreach (turf turf in Dm.each<turf>(turfs))
            {
                object move_mode = turf.fromShuttleMove(move_mode: MOVE_AREA);
                if (Dm.truthy(Dm.bitand(move_mode, Dm.bitor(Dm.bitor(MOVE_TURF, MOVE_CONTENTS), MOVE_SPECIAL))))
                    continue;
                foreach (atom_movable movable in Dm.each<atom_movable>(turf.contents))
                {
                    //CHECK_TICK
                    if (movable.loc != turf)
                        continue;
                    if (movable == shuttle)
                        continue;
                    move_mode = movable.hypotheticalShuttleMove(0, move_mode, shuttle);
                }
                if (Dm.truthy(Dm.bitand(move_mode, Dm.bitor(MOVE_TURF, MOVE_CONTENTS))))
                    continue;
                if (shuttle.loc == turf)
                {
                    docking_port_needs_relocated = true;
                    bounds_need_recalculation = true;
                }
                area new_area = shuttle.underlying_areas_by_turf[turf] as area;
                if (new_area == null)
                    new_area = GLOB.areas_by_type[typeof(area_space)] as area; // SHUTTLE_DEFAULT_UNDERLYING_AREA (__DEFINES/shuttles.dm)
                if (new_area == null)
                    new_area = Dm.@new(typeof(area_space), (object)null) as area;
                Dm.remove(shuttle.underlying_areas_by_turf, turf);
                shuttle.turf_count--;
                Dm.remove(turfs, turf);
                turf.change_area(area, new_area);
                // SEND_SIGNAL(turf, COMSIG_TURF_REMOVED_FROM_SHUTTLE, shuttle) (rules 11.1 (e), a statement)
                if (Dm.truthy(turf._listen_lookup?[COMSIG_TURF_REMOVED_FROM_SHUTTLE]))
                    turf._SendSignal(COMSIG_TURF_REMOVED_FROM_SHUTTLE, Dm.list(turf, shuttle));
                if (bounds_need_recalculation)
                    continue;
                if (turf.x == x0 || turf.x == x1 || turf.y == y0 || turf.y == y1)
                    bounds_need_recalculation = true;
            }
            if (!Dm.truthy(length(turfs)))
            {
                obj_docking_port_mobile_custom as_custom = shuttle as obj_docking_port_mobile_custom;
                if (!(as_custom != null && area == as_custom.default_area))
                {
                    Dm.remove(shuttle.shuttle_areas, area);
                    qdel(area);
                }
            }
        }
        if (!Dm.truthy(shuttle.turf_count))
        {
            qdel(shuttle);
            return;
        }
        if (docking_port_needs_relocated)
            await shuttle.forceMove(pick(shuttle.underlying_areas_by_turf) as atom);
        if (bounds_need_recalculation)
        {
            QDEL_NULL(ref shuttle.assigned_transit);
            shuttle.calculate_docking_port_information();
        }
    }
}
