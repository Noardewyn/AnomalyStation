// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/minimap_action.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The minimap action opens tg's minimap display: its screen objects are made and kept in the hud as tg makes them, and the client
// draws them as one window (MinimapSeam.Display, DEVIATION(DV1356)).

public partial class datum_action_minimap : datum_action
{
    // tg: code/modules/minimap/minimap_action.dm:25
    public override async DmTask<object> Trigger(mob clicker = null, object trigger_flags = null, params object[] __extra)
    {
        object dot = await base.Trigger(clicker, trigger_flags, __extra);
        datum_hud hud = clicker.hud_used;
        // Toggle off if already visible.
        if (has_minimap_huds(hud))
        {
            await remove_huds(hud);
            to_chat(clicker, span_notice(I18n.T("Minimap hidden.")));
            return dot;
        }

        if (Dm.truthy(Dm.bitand(clicker.SEND_SIGNAL(COMSIG_MINIMAP_ACTION_TRIGGER, Dm.list(clicker)), COMSIG_MINIMAP_ACTION_TRIGGER_CANCEL)))
            return dot;

        object anchor_z = get_anchor_z_level(clicker?.z);
        if (is_forbidden_minimap_z(anchor_z))
        {
            to_chat(clicker, span_warning(I18n.T("The minimap cannot be used on this z-level.")));
            clicker.balloon_alert(clicker, I18n.T("invalid z-level!"));
            return dot;
        }
        object display_z = get_opening_display_z_level(anchor_z, clicker?.z);

        datum_minimap minimap = await get_minimap_for_z(display_z);
        if (minimap == null)
        {
            clicker.balloon_alert(clicker, I18n.T("no minimap generated"));
            return dot;
        }
        await add_huds(hud, minimap, fixed_z_level == null ? null : display_z);
        to_chat(clicker, span_notice(I18n.T("Minimap shown.")));
        return dot;
    }

    // tg: code/modules/minimap/minimap_action.dm:51
    public override async DmTask<object> Grant(mob grant_to = null, params object[] __extra)
    {
        object dot = await base.Grant(grant_to, __extra);
        set_tracked_owner(grant_to);
        return dot;
    }

    // tg: code/modules/minimap/minimap_action.dm:55
    public override async DmTask Remove(mob remove_from = null)
    {
        set_tracked_owner(null);
        await base.Remove(remove_from);
    }

    // tg: code/modules/minimap/minimap_action.dm:59
    public virtual bool has_minimap_huds(datum_hud hud = null)
    {
        foreach (object element in Dm.each(huds))
        {
            if (Dm.truthy(hud.screen_objects[element]))
                return true;
        }
        return false;
    }

    // tg: code/modules/minimap/minimap_action.dm:65
    public virtual atom_movable_screen_minimap_display get_open_minimap_display(datum_hud hud = null)
    {
        if (hud == null || !has_minimap_huds(hud))
            return null;
        return hud.screen_objects[HUD_TAC_MINIMAP] as atom_movable_screen_minimap_display;
    }

    // tg: code/modules/minimap/minimap_action.dm:70
    public virtual async DmTask add_huds(datum_hud hud = null, datum_minimap minimap = null, object initial_display_z_level = null)
    {
        foreach (object element in Dm.each(huds))
        {
            Type hud_element_type = huds[element] as Type;
            object instanced = Dm.@new(hud_element_type, null, hud, minimap, minimap_blip_tags, initial_display_z_level, annotation_share_tag, can_draw);
            await hud.add_screen_object(instanced, element, HUD_GROUP_STATIC, update_screen: TRUE);
        }
    }

    // tg: code/modules/minimap/minimap_action.dm:76
    public virtual void set_tracked_owner(mob new_owner = null)
    {
        if (tracked_owner == new_owner)
            return;
        if (tracked_owner != null)
            UnregisterSignal(tracked_owner, COMSIG_MOVABLE_Z_CHANGED);
        tracked_owner = new_owner;
        if (tracked_owner != null)
            RegisterSignal(tracked_owner, COMSIG_MOVABLE_Z_CHANGED, nameof(on_owner_z_changed));
    }

    // tg: code/modules/minimap/minimap_action.dm:85
    public virtual object get_anchor_z_level(object current_z_level = null)
    {
        return fixed_z_level == null ? current_z_level : fixed_z_level;
    }

    // tg: code/modules/minimap/minimap_action.dm:89
    public virtual object get_opening_display_z_level(object anchor_z_level = null, object current_z_level = null)
    {
        DmList connected_levels = SSmapping.get_connected_levels(anchor_z_level);
        if (Dm.truthy(length(connected_levels)) && Dm.truthy(connected_levels.Find(current_z_level)))
            return current_z_level;
        return Dm.truthy(length(connected_levels)) ? connected_levels[1] : anchor_z_level;
    }

    // tg: code/modules/minimap/minimap_action.dm:95
    public virtual bool is_forbidden_minimap_z(object z_level = null)
    {
        if (z_level == null)
            return false;
        return Dm.truthy(is_centcom_level(z_level)) || Dm.truthy(is_reserved_level(z_level));
    }

    // tg: code/modules/minimap/minimap_action.dm:100
    [SignalHandler]
    public virtual void on_owner_z_changed(atom_movable source = null, turf old_turf = null, turf new_turf = null, object same_z_layer = null)
    {
        Waiting.Detach(handle_owner_z_changed(source as mob, new_turf?.z)); // INVOKE_ASYNC(src, PROC_REF(handle_owner_z_changed), source, new_turf?.z)
    }

    // tg: code/modules/minimap/minimap_action.dm:104
    public virtual async DmTask handle_owner_z_changed(mob owner_mob = null, object new_z_level = null)
    {
        datum_hud owner_hud = owner_mob?.hud_used;
        if (get_open_minimap_display(owner_hud) == null)
            return;

        object anchor_z = get_anchor_z_level(new_z_level);
        if (is_forbidden_minimap_z(anchor_z))
        {
            await remove_huds(owner_hud);
            to_chat(owner_mob, span_warning(I18n.T("The minimap closes on this z-level.")));
            return;
        }
        if (fixed_z_level == null)
            return;

        object display_z = get_opening_display_z_level(anchor_z, new_z_level);
        atom_movable_screen_minimap_display display = get_open_minimap_display(owner_hud);
        if (display == null || Dm.eq(display.get_viewed_z_level(), display_z))
            return;
        datum_minimap minimap = await get_minimap_for_z(display_z);
        if (QDELETED(this) || minimap == null)
            return;
        display = get_open_minimap_display(owner_hud);
        if (display == null || Dm.eq(display.get_viewed_z_level(), display_z))
            return;
        display.change_z_level(display_z, minimap);
    }

    // tg: code/modules/minimap/minimap_action.dm:139
    public virtual async DmTask remove_huds(datum_hud hud = null)
    {
        foreach (object element in Dm.each(huds))
            await hud.remove_screen_object(element);
    }
}
