// Translated from tgstation (snapshot 1d99bd7f): code/datums/components/monitored_area.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The whole file: a motion-monitored area (the AI's chambers, the vault, the armoury) hands every living mob that walks in to its
// motion cameras, which raise the motion alarm. The var blocks are generated.

/// Area component that makes all movement inside get tracked by motion sensitive cameras
// tg: code/datums/components/monitored_area.dm:2
public partial class datum_component_monitored_area : datum_component
{
    // tg: code/datums/components/monitored_area.dm:8
    public override async DmTask<object> Initialize(params object[] __extra)
    {
        // By the way, this component should be added in LateInitialize().
        if (!isarea(parent))
            return COMPONENT_INCOMPATIBLE;
        motion_group = Dm.@new<datum_motion_group>();
        return null;
    }

    // tg: code/datums/components/monitored_area.dm:14
    public override async DmTask RegisterWithParent()
    {
        RegisterSignal(parent, COMSIG_AREA_ENTERED, nameof(on_entered));
        RegisterSignal(parent, COMSIG_AREA_EXITED, nameof(on_exited));
        // FIXME: cameras will never be updated after registration
        // for(var/obj/machinery/camera/camera in parent): an area's contents are its turfs here (Builtin/area.builtin.cs), so the
        // cameras are looked for on the area's turfs, as BYOND lists them (as areas.dm's burglaralert)
        foreach (DmList zlevel_turfs in Dm.each_cast<DmList>(((area)parent).get_zlevel_turf_lists()))
        {
            foreach (turf area_turf in Dm.each_cast<turf>(zlevel_turfs))
            {
                foreach (obj_machinery_camera camera in Dm.each<obj_machinery_camera>(area_turf.contents))
                    motion_group.track_camera(camera);
            }
        }
    }

    // tg: code/datums/components/monitored_area.dm:21
    public override async DmTask UnregisterFromParent(params object[] __extra)
    {
        UnregisterSignal(parent, Dm.list(COMSIG_AREA_ENTERED, COMSIG_AREA_EXITED));
        foreach (obj_machinery_camera camera in Dm.each_cast<obj_machinery_camera>(motion_group.motion_cameras?.Copy()))
            motion_group.untrack_camera(camera);
    }

    // tg: code/datums/components/monitored_area.dm:26
    [SignalHandler]
    public virtual void on_entered(area _source = null, atom_movable gain = null, area _old_area = null)
    {
        motion_group.track_mob(gain as mob);
    }

    // tg: code/datums/components/monitored_area.dm:30
    [SignalHandler]
    public virtual void on_exited(area _source = null, atom_movable lost = null, object _direction = null)
    {
        motion_group.untrack_mob(lost as mob);
    }
}

/// Handler for motion groups. Motion-sensitive cameras can optionally associate with one of these groups.
/// This doesn't do anything by itself. Something needs to drive it (like a [component][/datum/component/monitored_area]).
// tg: code/datums/components/monitored_area.dm:36
public partial class datum_motion_group : datum
{
    // tg: code/datums/components/monitored_area.dm:42
    public virtual void track_camera(obj_machinery_camera gain_camera = null)
    {
        if (!Dm.truthy(gain_camera.isMotion()))
            return;

        RegisterSignal(gain_camera, COMSIG_QDELETING, nameof(untrack_camera));
        gain_camera.set_area_motion(this);
        LAZYOR(ref motion_cameras, gain_camera);
    }

    // tg: code/datums/components/monitored_area.dm:50
    [SignalHandler]
    public virtual void untrack_camera(obj_machinery_camera lost_camera = null)
    {
        LAZYREMOVE(ref motion_cameras, lost_camera);
        UnregisterSignal(lost_camera, COMSIG_QDELETING);
        if (!Dm.truthy(LAZYLEN(motion_cameras)))
        {
            // clear targets if we don't have any cameras so we don't have hanging references
            // (they're weakrefs but still we should be doing this)
            LAZYNULL(ref motion_targets);
        }
    }

    // tg: code/datums/components/monitored_area.dm:60
    public virtual void track_mob(mob gain_mob = null)
    {
        if (!isliving(gain_mob) || !Dm.truthy(LAZYLEN(motion_cameras)))
            return;

        foreach (obj_machinery_camera camera in Dm.each_cast<obj_machinery_camera>(motion_cameras))
        {
            camera.new_target(gain_mob);
            return; //?? (tg hands the mob to the first camera only)
        }
    }

    // tg: code/datums/components/monitored_area.dm:68
    public virtual void untrack_mob(mob lost_mob = null)
    {
        if (!isliving(lost_mob) || !Dm.truthy(LAZYLEN(motion_cameras)))
            return;

        foreach (obj_machinery_camera camera in Dm.each_cast<obj_machinery_camera>(motion_cameras))
        {
            camera.lost_target(lost_mob);
            return; //??
        }
    }
}
