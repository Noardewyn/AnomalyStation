// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/hud/minimap_tracking_blip.dm, code/modules/minimap/hud/minimap_element.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

public partial class atom_movable_screen_minimap_element : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimap_element.dm:9
    public override object Destroy(float? force = null)
    {
        if (Dm.truthy(blip_tag))
        {
            DmList tagged = GLOB.minimap_blip_tags[blip_tag] as DmList;
            LAZYREMOVE(ref tagged, this);
            GLOB.minimap_blip_tags[blip_tag] = tagged;
        }
        return base.Destroy(force);
    }
}

public partial class atom_movable_screen_minimap_element_blip : atom_movable_screen_minimap_element
{
    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:14
    [DmParams("mapload", "hud_owner", "track_target", "icon_state", "icon", "large", "blip_tag")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        atom track_target = Dm.arg<atom>(__extra, 1);
        object icon_state = Dm.arg<object>(__extra, 2);
        object icon = Dm.arg<object>(__extra, 3);
        object large = Dm.arg<object>(__extra, 4) ?? FALSE;
        object blip_tag = Dm.arg<object>(__extra, 5);
        object dot = base.Initialize(mapload, __extra);
        this.icon_state = icon_state as string;
        this.large = Dm.num(large);
        if (Dm.truthy(icon))
            this.icon = icon;
        if (track_target != null)
            register_target(track_target);
        if (Dm.truthy(blip_tag))
            this.blip_tag = blip_tag as string;
        return dot;
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:26
    public override object Destroy(float? force = null)
    {
        clear_tracking_signals();
        return base.Destroy(force);
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:30
    public virtual void register_target(atom target = null)
    {
        if (track_target != null)
            throw CRASH(Dm.text("[] attempted to register [] while already tracking [].", GetType(), target, track_target), "code/modules/minimap/hud/minimap_tracking_blip.dm", 32);
        if (target == null)
            throw CRASH(Dm.text("[] attempted to register a null track target.", GetType()), "code/modules/minimap/hud/minimap_tracking_blip.dm", 34);
        RegisterSignal(target, COMSIG_QDELETING, nameof(datum.selfdelete), @override: TRUE);
        track_target = target;
        name = target.name;
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:39
    public virtual void clear_tracking_signals()
    {
        tracking = FALSE;
        if (track_target != null)
        {
            UnregisterSignal(track_target, Dm.list(COMSIG_QDELETING, COMSIG_MOVABLE_Z_CHANGED, COMSIG_MOVABLE_MOVED));
            track_target.maptext = null;
            track_target = null;
        }
        QDEL_NULL(ref connect_ref);
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:48
    public virtual void start_tracking_target()
    {
        if (Dm.truthy(tracking))
            return;
        if (track_target == null)
            throw CRASH(Dm.text("[] cannot start tracking without a registered target.", GetType()), "code/modules/minimap/hud/minimap_tracking_blip.dm", 52);
        RegisterSignal(track_target, COMSIG_MOVABLE_Z_CHANGED, nameof(on_target_z_changed));
        RegisterSignal(track_target, COMSIG_MOVABLE_MOVED, nameof(on_tracked_or_container_moved));
        if (ismovable(track_target))
        {
            // tg's var/static/list/container_connections: the same two entries, made here per call (nothing compares the list itself)
            DmList container_connections = Dm.list(
                Dm.kv(COMSIG_MOVABLE_MOVED, nameof(on_tracked_or_container_moved)),
                Dm.kv(COMSIG_MOVABLE_Z_CHANGED, nameof(on_target_z_changed)));
            connect_ref = WEAKREF(Waiting.NoSleep(AddComponent(typeof(datum_component_connect_containers), track_target, container_connections)) as datum) as datum_weakref;
        }
        tracking = TRUE;
        Waiting.Detach(update_minimap()); // INVOKE_ASYNC(src, PROC_REF(update_minimap))
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:65
    public virtual async DmTask update_minimap()
    {
        turf target_turf = get_turf(track_target);
        minimap = await get_minimap_for_z(target_turf.z);
        update_blip();
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:70
    [SignalHandler]
    public virtual void on_target_z_changed(atom_movable source = null, turf old_turf = null, turf new_turf = null, object same_z_layer = null)
    {
        if (track_target == null)
            return;
        turf target_turf = get_turf(track_target);
        if (minimap == null || !Dm.eq(minimap.z, target_turf?.z))
            Waiting.Detach(update_minimap()); // INVOKE_ASYNC(src, PROC_REF(update_minimap))
        else
            update_blip();
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:79
    [SignalHandler]
    public virtual void on_tracked_or_container_moved(atom_movable source = null, atom old_loc = null)
    {
        update_blip();
    }

    // tg: code/modules/minimap/hud/minimap_tracking_blip.dm:83
    [SignalHandler]
    public virtual void update_blip()
    {
        if (track_target == null || minimap == null)
            return;
        name = track_target.name;
        turf target_turf = get_turf(track_target);
        float half_size = Dm.truthy(large) ? 5 : 3;
        pixel_w = MINIMAP_WORLD_TO_PIXEL(target_turf.x, minimap.min_x, half_size);
        pixel_z = MINIMAP_WORLD_TO_PIXEL(target_turf.y, minimap.min_y, half_size);
    }
}
