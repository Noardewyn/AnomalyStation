// Translated from tgstation (snapshot 1d99bd7f): code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: the flight control console and the navigation computer of a custom shuttle. Built on a shuttle frame they link to
// the shuttle when it is completed, built on a finished one they link at once. The var blocks are generated.

// tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:1
public partial class obj_machinery_computer_shuttle_custom_shuttle : obj_machinery_computer_shuttle
{
    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:9  (var/static/list, rules 10.6)
    private static ref DmList connections => ref TgState.Current.obj_machinery_computer_shuttle_custom_shuttle__connections;

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:11
    public override async DmTask on_construction(mob user = null, params object[] __extra)
    {
        circuit_value.configure_machine(this);
        if (!Dm.truthy(shuttleId))
            await AddElement(typeof(datum_element_connect_loc), connections);
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:16
    [SignalHandler]
    public virtual void on_loc_added_to_shuttle(turf source = null, obj_docking_port_mobile_custom port = null)
    {
        if (port == null)
            Waiting.NoSleep(say(I18n.T("Cannot link to this kind of shuttle!")));
        else
        {
            if (Dm.truthy(Waiting.NoSleep(connect_to_shuttle(TRUE, port))))
                RemoveElement(typeof(datum_element_connect_loc), connections);
        }
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:23
    public override async DmTask<object> connect_to_shuttle(object mapload = null, obj_docking_port_mobile port = null, obj_docking_port_stationary dock = null)
    {
        obj_docking_port_mobile_custom custom_port = port as obj_docking_port_mobile_custom;
        if (custom_port != null)
        {
            if (Dm.truthy(custom_port.control_console?.resolve()))
            {
                await say(I18n.T("Control console already present!"));
                return FALSE;
            }
        }
        object dot = await base.connect_to_shuttle(mapload, port, dock);
        if (!Dm.truthy(dot))
            return dot;
        if (custom_port != null)
            custom_port.control_console = WEAKREF(this) as datum_weakref;
        name = Dm.text("[] console", port.name);
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:35
    public virtual object linkShuttle(object new_id = null)
    {
        if (Dm.eq(shuttleId, ""))
        {
            shuttleId = Dm.str(new_id);
            possible_destinations = Dm.text("whiteship_home;shuttle[]_custom;", new_id);
            return TRUE;
        }
        return FALSE;
    }
}

//docking cam
// tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:43
public partial class obj_machinery_computer_camera_advanced_shuttle_docker_custom : obj_machinery_computer_camera_advanced_shuttle_docker
{
    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:49  (var/static/list, rules 10.6)
    private static ref DmList connections => ref TgState.Current.obj_machinery_computer_camera_advanced_shuttle_docker_custom__connections;

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:51
    public override async DmTask on_construction(mob user = null, params object[] __extra)
    {
        circuit_value.configure_machine(this);
        if (!Dm.truthy(shuttleId))
            await AddElement(typeof(datum_element_connect_loc), connections);
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:56
    [SignalHandler]
    public virtual void on_loc_added_to_shuttle(turf source = null, obj_docking_port_mobile_custom port = null)
    {
        if (port == null)
            Waiting.NoSleep(say(I18n.T("Cannot link to this kind of shuttle!")));
        else
        {
            if (Dm.truthy(Waiting.NoSleep(connect_to_shuttle(TRUE, port))))
                RemoveElement(typeof(datum_element_connect_loc), connections);
        }
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:63
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        GLOB.jam_on_wardec.Add(this);
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:67
    public override object Destroy(float? force = null)
    {
        GLOB.jam_on_wardec.Remove(this);
        return base.Destroy(force);
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:71
    public override async DmTask<object> connect_to_shuttle(object mapload = null, obj_docking_port_mobile port = null, obj_docking_port_stationary dock = null)
    {
        if (Dm.truthy(shuttleId)) //We normally should only be connecting unlinked consoles to shuttles, but just in case...
        {
            obj_docking_port_mobile old_shuttle = SSshuttle.getShuttle(shuttleId) as obj_docking_port_mobile;
            if (old_shuttle != null)
                UnregisterSignal(old_shuttle, COMSIG_SHUTTLE_EXPANDED);
        }
        obj_docking_port_mobile_custom custom_port = port as obj_docking_port_mobile_custom;
        if (custom_port != null)
        {
            if (Dm.truthy(custom_port.navigation_console?.resolve()))
            {
                await say(I18n.T("Navigation console already present!"));
                return FALSE;
            }
        }
        object dot = await base.connect_to_shuttle(mapload, port, dock);
        if (!Dm.truthy(dot))
            return dot;
        name = Dm.text("[] navigation computer", port.name);
        if (custom_port != null)
            custom_port.navigation_console = WEAKREF(this) as datum_weakref;
        RegisterSignal(port, COMSIG_SHUTTLE_EXPANDED, nameof(on_shuttle_expanded));
        recalculate_eye_view(port);
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:91
    [SignalHandler]
    public virtual void on_shuttle_expanded(obj_docking_port_mobile source = null, DmList turfs = null)
    {
        recalculate_eye_view(source);
        DmList bounds = shuttle_port.return_coords(eyeobj.x - x_offset, eyeobj.y - y_offset, eyeobj.dir);
        DmList overlappers = SSshuttle.get_dock_overlap(Dm.num(bounds[1]), Dm.num(bounds[2]), Dm.num(bounds[3]), Dm.num(bounds[4]), eyeobj.z);
        if (my_port != null)
        {
            float here_x = source.x;
            float here_y = source.y;
            float there_x = my_port.x;
            float there_y = my_port.y;
            float target_z = my_port.z;
            float rotation = angle2dir_cardinal(Dm.num(dir2angle(my_port.dir)) - Dm.num(dir2angle(source.dir)));
            bool docked = Dm.eq(my_port.get_docked(), source);
            foreach (turf turf in Dm.each<turf>(turfs))
            {
                turf checked_turf;
                if (docked)
                    checked_turf = turf;
                else
                {
                    float offset_x = turf.x - here_x;
                    float offset_y = turf.y - here_y;
                    float target_x = there_x;
                    float target_y = there_y;
                    if (rotation == NORTH)
                    {
                        target_x += offset_x;
                        target_y += offset_y;
                    }
                    else if (rotation == SOUTH)
                    {
                        target_x -= offset_x;
                        target_y -= offset_y;
                    }
                    else if (rotation == EAST)
                    {
                        target_x -= offset_y;
                        target_y += offset_x;
                    }
                    else if (rotation == WEST)
                    {
                        target_x += offset_y;
                        target_y -= offset_x;
                    }
                    checked_turf = locate(target_x, target_y, target_z) as turf;
                }
                if (!Dm.eq(checkLandingTurf(checked_turf, overlappers), SHUTTLE_DOCKER_LANDING_CLEAR))
                {
                    if (docked)
                    {
                        my_port.unregister();
                        my_port.delete_after = TRUE;
                        my_port.shuttle_id = null;
                        my_port.name = Dm.text("Old []", my_port.name);
                        my_port = null;
                    }
                    else
                        QDEL_NULL(ref my_port);
                    break;
                }
            }
        }
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:138
    public virtual void recalculate_eye_view(obj_docking_port_mobile shuttle = null)
    {
        float bigger_shuttle_dimension = Math.Max(shuttle.width, shuttle.height);
        DmList viewsize = getviewsize(world.view);
        float smaller_view_dimension = Math.Min(Dm.num(viewsize[1]), Dm.num(viewsize[2]));
        float new_view_range = Math.Max(bigger_shuttle_dimension - smaller_view_dimension, 0);
        if (new_view_range != view_range)
            view_range = new_view_range;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:145
    public override async DmTask<object> placeLandingSpot()
    {
        if (!Dm.truthy(shuttleId))
            return null; //Only way this would happen is if someone else delinks the console while in use somehow
        obj_docking_port_mobile M = SSshuttle.getShuttle(shuttleId) as obj_docking_port_mobile;
        if (!Dm.eq(M?.mode, SHUTTLE_IDLE))
        {
            to_chat(usr, span_warning(I18n.T("You cannot target locations while in transit.")));
            return null;
        }
        return await base.placeLandingSpot();
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:153
    public override object checkLandingTurf(turf T = null, DmList overlappers = null)
    {
        object dot = base.checkLandingTurf(T, overlappers);
        if (!Dm.eq(dot, SHUTTLE_DOCKER_LANDING_CLEAR))
            return dot;
        obj_docking_port_mobile M = SSshuttle.getShuttle(shuttleId) as obj_docking_port_mobile;
        area area = get_area(T) as area;
        if (Dm.truthy(M.shuttle_areas[area]))
            area = M.underlying_areas_by_turf[T] as area;
        if (!Dm.truthy(area.allow_shuttle_docking))
            return SHUTTLE_DOCKER_BLOCKED;
        return dot;
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:163
    public override async DmTask<object> attack_hand(mob user = null, DmList modifiers = null, params object[] __extra)
    {
        if (!Dm.truthy(shuttleId))
        {
            to_chat(user, span_warning(I18n.T("You must link the console to a shuttle first.")));
            return null;
        }
        return await base.attack_hand(user, modifiers, __extra);
    }

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:169
    public virtual object linkShuttle(object new_id = null)
    {
        if (Dm.eq(shuttleId, ""))
        {
            shuttleId = Dm.str(new_id);
            return TRUE;
        }
        return FALSE;
    }
}

public sealed partial class TgState
{
    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:9  var/static/list/connections = list(COMSIG_TURF_ADDED_TO_SHUTTLE = PROC_REF(on_loc_added_to_shuttle))
    internal DmList obj_machinery_computer_shuttle_custom_shuttle__connections = Dm.list(Dm.kv(COMSIG_TURF_ADDED_TO_SHUTTLE, "on_loc_added_to_shuttle"));

    // tg: code/modules/shuttle/mobile_port/variants/custom/custom_consoles.dm:49  var/static/list/connections = list(COMSIG_TURF_ADDED_TO_SHUTTLE = PROC_REF(on_loc_added_to_shuttle))
    internal DmList obj_machinery_computer_camera_advanced_shuttle_docker_custom__connections = Dm.list(Dm.kv(COMSIG_TURF_ADDED_TO_SHUTTLE, "on_loc_added_to_shuttle"));
}
