// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/_minimap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The minimap's blips: tracked atoms grouped by tag. tg draws a tag's blips on the minimap displays that list the tag; here the
// server also sends them to the clients whose mob holds such a display's action, drawn on the client's own minimap (MinimapBlips).

public partial class datum_controller_global_vars : datum_controller
{
    // tg: code/modules/minimap/_minimap.dm:1  GLOBAL_ALIST_EMPTY(minimap_blip_tags)
    public DmList minimap_blip_tags;

    // tg: code/modules/minimap/_minimap.dm:1
    public virtual void InitGlobalminimap_blip_tags()
    {
        minimap_blip_tags = Dm.alist();
        Dm.append(ref gvars_datum_init_order, "minimap_blip_tags");
    }

    // tg: code/modules/minimap/_minimap.dm:2  GLOBAL_ALIST_EMPTY(minimap_annotations)
    public DmList minimap_annotations;

    // tg: code/modules/minimap/_minimap.dm:2
    public virtual void InitGlobalminimap_annotations()
    {
        minimap_annotations = Dm.alist();
        Dm.append(ref gvars_datum_init_order, "minimap_annotations");
    }

    // tg: code/modules/minimap/_minimap.dm:3  GLOBAL_LIST_EMPTY(minimap_annotation_viewers)
    public DmList minimap_annotation_viewers;

    // tg: code/modules/minimap/_minimap.dm:3
    public virtual void InitGlobalminimap_annotation_viewers()
    {
        minimap_annotation_viewers = Dm.list();
        Dm.append(ref gvars_datum_init_order, "minimap_annotation_viewers");
    }

    // tg: code/modules/minimap/minimap.dm:2  GLOBAL_ALIST_EMPTY(minimaps)
    public DmList minimaps;

    // tg: code/modules/minimap/minimap.dm:2
    public virtual void InitGlobalminimaps()
    {
        minimaps = Dm.alist();
        Dm.append(ref gvars_datum_init_order, "minimaps");
    }
}

public static partial class GlobalProcs
{
    /// Create a minimap blip on the z-level in question, object is optional, and will tie the blip to the object in question, and will clean up itself if the object in question is deleted
    // tg: code/modules/minimap/_minimap.dm:6
    public static void add_minimap_blip(atom @object = null, object tag = null, object icon_state = null, object icon = null, object large = null, object layer = null)
    {
        icon ??= Dm.resource("icons/ui_icons/minimap/map_blips.dmi");
        large ??= FALSE;
        layer ??= 12;
        if (!istype(@object, typeof(atom)) || !Dm.truthy(tag) || !Dm.truthy(icon_state))
            throw CRASH("Invalid params passed in to add_minimap_blip", "code/modules/minimap/_minimap.dm", 8);
        var new_blip = Dm.@new<atom_movable_screen_minimap_element_blip>(null, null, @object, icon_state, icon, large, tag);
        new_blip.layer = Dm.num(layer);
        DmList tagged = GLOB.minimap_blip_tags[tag] as DmList;
        LAZYADD(ref tagged, new_blip);
        GLOB.minimap_blip_tags[tag] = tagged;
        // SEND_GLOBAL_SIGNAL(COMSIG_MINIMAP_ADD(tag), new_blip) (__DEFINES/dcs/helpers.dm:7), expanded inline (rules 11.1 (e))
        string signal = COMSIG_MINIMAP_ADD(tag);
        if (Dm.truthy(SSdcs._listen_lookup?[signal]))
            SSdcs._SendSignal(signal, Dm.list(SSdcs, new_blip));
    }

    // tg: code/modules/minimap/_minimap.dm:13
    public static atom_movable_screen_minimap_element_blip get_minimap_blip(object tag = null, atom @object = null)
    {
        if (!Dm.truthy(tag) || !istype(@object, typeof(atom)))
            return null;
        foreach (atom_movable_screen_minimap_element_blip blip in Dm.each_cast<atom_movable_screen_minimap_element_blip>(GLOB.minimap_blip_tags[tag]))
        {
            if (blip.track_target == @object)
                return blip;
        }
        return null;
    }

    // tg: code/modules/minimap/_minimap.dm:20
    public static void remove_minimap_blip(object tag = null, atom @object = null)
    {
        atom_movable_screen_minimap_element_blip blip = get_minimap_blip(tag, @object);
        if (blip == null)
            return;
        // SEND_GLOBAL_SIGNAL(COMSIG_MINIMAP_REMOVE(tag), blip), expanded inline (rules 11.1 (e))
        string signal = COMSIG_MINIMAP_REMOVE(tag);
        if (Dm.truthy(SSdcs._listen_lookup?[signal]))
            SSdcs._SendSignal(signal, Dm.list(SSdcs, blip));
        DmList tagged = GLOB.minimap_blip_tags[tag] as DmList;
        LAZYREMOVE(ref tagged, blip);
        GLOB.minimap_blip_tags[tag] = tagged;
        qdel(blip);
    }

    /// Returns minimap blips matching a tag that are within `distance` tiles of `target_turf` on the same z-level.
    // tg: code/modules/minimap/_minimap.dm:29
    public static DmList get_minimap_blips_in_area(object tag = null, turf target_turf = null, object distance = null)
    {
        if (!Dm.truthy(tag) || target_turf == null || !isnum(distance) || !islist(GLOB.minimap_blip_tags[tag]))
            return Dm.list();

        DmList nearby_blips = Dm.list();
        foreach (atom_movable_screen_minimap_element_blip blip in Dm.each_cast<atom_movable_screen_minimap_element_blip>(GLOB.minimap_blip_tags[tag]))
        {
            turf blip_turf = get_turf(blip.track_target);
            if (blip_turf == null)
                continue;
            if (blip_turf.z != target_turf.z)
                continue;
            if (Dm.num(get_dist(blip_turf, target_turf)) > Dm.num(distance))
                continue;
            Dm.append(nearby_blips, blip);
        }

        return nearby_blips;
    }
}
