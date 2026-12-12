// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/hud/minimap_display.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using System.Collections.Immutable;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// tg's minimap display: the base map of a level with its blips, the drawing and the labels shared by an annotation tag, and the
// toolbar. The client draws it as a window from what MinimapSeam.Display reads off it (DEVIATION(DV1356)); its clicks, drags and
// the mouse's release come back through BYOND's paths (ClientSeam), so the procs below run as tg runs them.

public partial class atom_movable_screen_minimap_display : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimap_display.dm:1  #define MINIMAP_LABEL_REMOVE_PIXEL_RANGE 5
    private const float MINIMAP_LABEL_REMOVE_PIXEL_RANGE = 5;

    // tg: code/modules/minimap/hud/minimap_display.dm:35  var/static/list/toolbar_button_types
    private static readonly ImmutableArray<(string Key, Type Button)> ToolbarButtons =
    [
        (HUD_TAC_MINIMAP_TOOL_RED, typeof(atom_movable_screen_minimap_toolbar_button_draw_red)),
        (HUD_TAC_MINIMAP_TOOL_YELLOW, typeof(atom_movable_screen_minimap_toolbar_button_draw_yellow)),
        (HUD_TAC_MINIMAP_TOOL_PURPLE, typeof(atom_movable_screen_minimap_toolbar_button_draw_purple)),
        (HUD_TAC_MINIMAP_TOOL_BLUE, typeof(atom_movable_screen_minimap_toolbar_button_draw_blue)),
        (HUD_TAC_MINIMAP_TOOL_ERASE, typeof(atom_movable_screen_minimap_toolbar_button_erase)),
        (HUD_TAC_MINIMAP_TOOL_LABEL, typeof(atom_movable_screen_minimap_toolbar_button_label)),
        (HUD_TAC_MINIMAP_TOOL_CLEAR, typeof(atom_movable_screen_minimap_toolbar_button_clear)),
    ];

    /// <summary>The toolbar's HUD keys in tg's order (the static <c>toolbar_button_types</c>).</summary>
    public static IEnumerable<string> ToolbarKeys => ToolbarButtons.Select(b => b.Key);

    // tg: code/modules/minimap/hud/minimap_display.dm:49
    [DmParams("mapload", "hud_owner", "minimap", "minimap_blip_tags", "initial_fixed_z_level", "annotation_share_tag", "can_draw")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        datum_hud hud_owner = Dm.arg<datum_hud>(__extra, 0);
        datum_minimap minimap = Dm.arg<datum_minimap>(__extra, 1);
        DmList minimap_blip_tags = Dm.arg<DmList>(__extra, 2);
        object initial_fixed_z_level = Dm.arg<object>(__extra, 3);
        object annotation_share_tag = Dm.arg<object>(__extra, 4);
        object can_draw = __extra.Length > 5 ? __extra[5] : TRUE;
        this.can_draw = Dm.num(can_draw);
        object dot = base.Initialize(mapload, __extra);
        if (minimap == null)
            throw CRASH(Dm.text("[] created without a minimap reference!", type), "code/modules/minimap/hud/minimap_display.dm", 53);
        this.annotation_share_tag = annotation_share_tag == null ? Dm.text("[]", type) : annotation_share_tag;
        // LAZYOR(GLOB.minimap_annotation_viewers[src.annotation_share_tag], src): the list element through a temp (rules 11.1)
        DmList viewers = GLOB.minimap_annotation_viewers[this.annotation_share_tag] as DmList;
        LAZYOR(ref viewers, this);
        GLOB.minimap_annotation_viewers[this.annotation_share_tag] = viewers;
        if (initial_fixed_z_level != null)
        {
            fixed_z_level = initial_fixed_z_level;
            Waiting.Detach(apply_fixed_z_minimap(initial_fixed_z_level)); // INVOKE_ASYNC(src, PROC_REF(apply_fixed_z_minimap), initial_fixed_z_level)
        }
        if (Dm.truthy(length(minimap_blip_tags)))
            valid_minimap_blip_tags = minimap_blip_tags.Copy();
        set_minimap(minimap);
        screentip = Dm.@new<atom_movable_screen_minimap_element_label>();
        show_minimap_element(screentip);
        if (Dm.truthy(length(valid_minimap_blip_tags)))
        {
            foreach (object blip_tag in Dm.each(valid_minimap_blip_tags))
            {
                RegisterSignal(SSdcs, COMSIG_MINIMAP_ADD(blip_tag), nameof(on_tagged_blip_add));
                RegisterSignal(SSdcs, COMSIG_MINIMAP_REMOVE(blip_tag), nameof(on_tagged_blip_remove));
            }
        }
        on_z_level_change(hud_owner.mymob);
        show_tagged_blips();
        return dot;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:71
    public virtual async DmTask apply_fixed_z_minimap(object target_z = null)
    {
        if (QDELETED(this) || target_z == null || !Dm.eq(fixed_z_level, target_z))
            return;
        datum_minimap fixed_minimap = await get_minimap_for_z(target_z);
        if (QDELETED(this) || fixed_minimap == null || !Dm.eq(fixed_z_level, target_z))
            return;
        set_minimap(fixed_minimap);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:79
    public override object Destroy(float? force = null)
    {
        set_cursor_icon(null);
        if (active_button != null)
        {
            active_button.on_deactivate();
            active_button = null;
        }
        mob owner = get_mob() as mob;
        if (hud != null)
        {
            foreach (string key in ToolbarKeys)
                Waiting.NoSleep(hud.remove_screen_object(key, update: FALSE));
            if (owner != null)
            {
                foreach (object signal in Dm.each(hud_signals))
                    UnregisterSignal(owner, signal);
            }
            if (owner?.client != null)
                UnregisterSignal(owner.client, COMSIG_CLIENT_MOUSEUP);
        }
        if (Dm.truthy(length(GLOB.minimap_annotation_viewers[annotation_share_tag])))
            Dm.remove(GLOB.minimap_annotation_viewers[annotation_share_tag] as DmList, this);
        minimap = null;
        drawing = null;
        visible_minimap_elements.Cut();
        annotation_share_tag = null;
        QDEL_NULL(ref screentip);
        if (Dm.truthy(length(valid_minimap_blip_tags)))
        {
            foreach (object blip_tag in Dm.each(valid_minimap_blip_tags))
            {
                UnregisterSignal(SSdcs, COMSIG_MINIMAP_ADD(blip_tag));
                UnregisterSignal(SSdcs, COMSIG_MINIMAP_REMOVE(blip_tag));
            }
        }
        remove_all_blips();

        return base.Destroy(force);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:108
    public override async DmTask set_new_hud(datum_hud hud_owner = null)
    {
        mob old_owner = get_mob() as mob;
        if (hud != null)
        {
            foreach (string key in ToolbarKeys)
                await hud.remove_screen_object(key, update: FALSE);
            if (old_owner != null)
            {
                foreach (object signal in Dm.each(hud_signals))
                    UnregisterSignal(old_owner, signal);
            }
            if (old_owner?.client != null)
                UnregisterSignal(old_owner.client, COMSIG_CLIENT_MOUSEUP);
        }
        await base.set_new_hud(hud_owner);
        // BYOND: with no new hud (its own deletion's on_hud_delete) the rest is null.add_screen_object() or null.show_hud(), a runtime
        // that ends the proc here
        if (hud_owner == null)
            return;
        mob new_owner = get_mob() as mob;
        if (new_owner != null)
        {
            foreach (object signal in Dm.each(hud_signals))
                RegisterSignal(new_owner, signal, hud_signals[signal] as string);
            if (new_owner?.client != null)
                RegisterSignal(new_owner.client, COMSIG_CLIENT_MOUSEUP, nameof(on_client_mouseup));
        }
        if (Dm.truthy(can_draw))
        {
            foreach ((string hud_key, Type hud_type) in ToolbarButtons)
            {
                var button = (atom_movable_screen_minimap_toolbar_button)Dm.@new(hud_type, null, hud_owner, this);
                button.tool_key = hud_key;
                await hud_owner.add_screen_object(button, hud_key, HUD_GROUP_STATIC, update_screen: FALSE);
            }
        }
        reposition_toolbar_buttons();
        await hud_owner.show_hud(hud_owner.hud_version);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:133
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (Dm.truthy(await base.Click(location, control, @params)) || usr != get_mob())
            return null;
        DmList modifiers = params2list(@params);
        object icon_x = text2num(LAZYACCESS(modifiers, ICON_X));
        object icon_y = text2num(LAZYACCESS(modifiers, ICON_Y));
        object right_click = LAZYACCESS(modifiers, RIGHT_CLICK);

        if (active_button != null && active_button.on_click(icon_x, icon_y, right_click))
            return null;
        return null;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:144
    public virtual void remove_nearest_label(object icon_x = null, object icon_y = null, mob user = null)
    {
        DmList labels_for_z = get_or_create_annotation_list(typeof(atom_movable_screen_minimap_element_label), minimap.z);
        if (!Dm.truthy(length(labels_for_z)))
            return;
        atom_movable_screen_minimap_element_label nearest = null;
        float? nearest_dist_sq = null;
        foreach (atom_movable_screen_minimap_element_label label in Dm.each_cast<atom_movable_screen_minimap_element_label>(labels_for_z))
        {
            float dx = label.pixel_w - Dm.num(icon_x);
            float dy = label.pixel_z - Dm.num(icon_y);
            float dist_sq = (dx * dx) + (dy * dy);
            if (dist_sq > (MINIMAP_LABEL_REMOVE_PIXEL_RANGE * MINIMAP_LABEL_REMOVE_PIXEL_RANGE))
                continue;
            if (nearest_dist_sq == null || dist_sq < nearest_dist_sq)
            {
                nearest_dist_sq = dist_sq;
                nearest = label;
            }
        }
        if (nearest == null)
            return;
        Dm.remove(labels_for_z, nearest);
        hide_minimap_element(nearest);
        qdel(nearest);
        sync_visible_objects(minimap?.z);
        log_minimap_drawing(Dm.text("[] removed a minimap label", key_name(user)));
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:167
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        MouseMove(location, control, @params);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:170
    public override async DmTask MouseDrag(atom over_object = null, object src_location = null, object over_location = null, object src_control = null, object over_control = null, object @params = null)
    {
        if (usr != get_mob())
            return;
        if (active_button == null)
            return;
        DmList modifiers = params2list(@params);
        DmList mouse_px = params2screenpixel(LAZYACCESS(modifiers, SCREEN_LOC));
        if (length(mouse_px) != 2)
            return;
        float x = Dm.num(mouse_px[1]) - Dm.num(origin_px[1]) + 1;
        float y = Dm.num(mouse_px[2]) - Dm.num(origin_px[2]) + 1;
        active_button.on_mouse_drag(x, y);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:183
    [SignalHandler]
    public virtual void on_client_mouseup(client source = null)
    {
        active_button?.on_mouse_up();
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:188
    // BYOND's builtin /atom/MouseMove has no C# root yet (the zone selector declares its own the same way)
    public virtual void MouseMove(object location = null, object control = null, object @params = null)
    {
        if (usr != get_mob())
            return;
        DmList modifiers = params2list(@params);
        float icon_x = Dm.num(text2num(LAZYACCESS(modifiers, ICON_X)));
        float icon_y = Dm.num(text2num(LAZYACCESS(modifiers, ICON_Y)));

        float x = clamp(MINIMAP_ICON_TO_WORLD(icon_x, Dm.num(minimap.min_x)), 1, world.maxx);
        float y = clamp(MINIMAP_ICON_TO_WORLD(icon_y, Dm.num(minimap.min_y)), 1, world.maxy);
        string hover_text = get_hover_text(x, y);
        screentip.maptext = MAPTEXT_TINY_UNICODE(Dm.text("<span style='text-align: left'>[]</span>", hover_text));
        screentip.pixel_w = icon_x;
        screentip.pixel_z = icon_y;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:202
    public virtual string get_hover_text(float x, float y)
    {
        string closest_blip_name = null;
        float? closest_blip_distance = null;
        foreach (atom_movable_screen_minimap_element_blip blip in Dm.each<atom_movable_screen_minimap_element_blip>(visible_minimap_elements))
        {
            if (blip.track_target == null || !Dm.eq(blip.track_target.z, minimap.z))
                continue;
            if (!Dm.truthy(length(blip.name)))
                continue;
            float hover_range = Dm.truthy(blip.large) ? 2 : 1;
            float x_distance = Math.Abs(blip.track_target.x - x);
            float y_distance = Math.Abs(blip.track_target.y - y);
            if (x_distance > hover_range || y_distance > hover_range)
                continue;
            float distance = x_distance + y_distance;
            if (closest_blip_distance == null || distance < closest_blip_distance)
            {
                closest_blip_distance = distance;
                closest_blip_name = blip.name;
            }
        }

        if (closest_blip_name != null)
            return closest_blip_name;

        return AreaNameAt(minimap, x, y);
    }

    // tg's area name of a tile, cached on the minimap (minimap_display.dm:221-225 and :441-445, the same lines in both)
    private static string AreaNameAt(datum_minimap minimap, float x, float y)
    {
        string key = Dm.text("[]:[]", x, y);
        if (minimap.map_position_to_name[key] is string area_name)
            return area_name;
        turf hovered_loc = locate(x, y, Dm.num(minimap.z)) as turf;
        area_name = Dm.text("[]", (hovered_loc?.loc as atom)?.name);
        minimap.map_position_to_name[key] = area_name;
        return area_name;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:230
    public override void MouseExited(object location = null, object control = null, object @params = null)
    {
        if (usr != get_mob())
            return;
        screentip.maptext = "";
        active_button?.on_mouse_up();
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:237
    [SignalHandler]
    public virtual void on_z_level_change(mob source = null, params object[] __extra)
    {
        turf mob_loc = get_turf(source);
        if (mob_loc == null || !Dm.eq(mob_loc.z, minimap.z))
        {
            if (fixed_z_level == null)
            {
                Waiting.Detach(resolve_and_change_z_level(mob_loc?.z)); // INVOKE_ASYNC(src, PROC_REF(resolve_and_change_z_level), mob_loc.z)
                return;
            }
            remove_blip(locator_blip_tag);
            return;
        }
        add_blip(locator_blip_tag, "locator", mob_loc.x, mob_loc.y, layer: 15);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:249
    public virtual async DmTask resolve_and_change_z_level(object new_z = null)
    {
        if (new_z == null)
            return;
        datum_minimap new_minimap = await get_minimap_for_z(new_z);
        if (QDELETED(this) || new_minimap == null)
            return;
        change_z_level(new_z, new_minimap);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:257
    public virtual void change_z_level(object new_z = null, datum_minimap new_minimap = null)
    {
        if (new_minimap == null)
            return;
        if (fixed_z_level != null)
            fixed_z_level = new_z;
        set_minimap(new_minimap);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:264
    public virtual void set_fixed_z_level(object new_fixed_z = null, object apply_immediately = null)
    {
        fixed_z_level = new_fixed_z;
        if (Dm.truthy(apply_immediately))
            Waiting.Detach(resolve_and_change_z_level(new_fixed_z)); // INVOKE_ASYNC(src, PROC_REF(resolve_and_change_z_level), new_fixed_z)
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:269
    public virtual void show_tagged_blips()
    {
        if (!Dm.truthy(length(valid_minimap_blip_tags)))
            return;
        foreach (object blip_flag in Dm.each(valid_minimap_blip_tags))
        {
            DmList blip_list = GLOB.minimap_blip_tags[blip_flag] as DmList;
            if (blip_list == null)
                continue;
            foreach (atom_movable_screen_minimap_element_blip blip in Dm.each_cast<atom_movable_screen_minimap_element_blip>(blip_list))
                on_tagged_blip_add(null, blip);
        }
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:279
    [SignalHandler]
    public virtual void on_tagged_blip_add(datum source = null, atom_movable_screen_minimap_element_blip blip = null)
    {
        if (blip == null || QDELETED(blip) || minimap == null)
            return;
        if (!Dm.@in(blip.blip_tag, valid_minimap_blip_tags))
            return;
        if (blip.track_target == null)
            return;
        turf blip_turf = get_turf(blip.track_target);
        if (!Dm.eq(blip_turf?.z, minimap.z))
            return;
        blip.start_tracking_target();
        show_minimap_element(blip);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:293
    [SignalHandler]
    public virtual void on_tagged_blip_remove(datum source = null, atom_movable_screen_minimap_element_blip blip = null)
    {
        if (blip == null)
            return;
        hide_minimap_element(blip);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:299
    public virtual void set_minimap(datum_minimap minimap = null)
    {
        if (minimap == null)
            return;
        icon = minimap.base_map;
        float map_w = minimap.base_map.Width();
        float map_h = minimap.base_map.Height();
        float screen_size = get_screen_pixel_size();
        float map_offset_y = 32;
        screen_loc = Dm.text("1:[],1:[]", screen_size / 2 - map_w / 2, screen_size / 2 - map_h / 2 - map_offset_y);
        origin_px = params2screenpixel(screen_loc);
        this.minimap = minimap;
        refresh_visible_annotations();
        if (screentip != null)
            screentip.maptext = "";
        clear_tagged_blips();
        show_tagged_blips();
        reposition_toolbar_buttons();
    }

    /// adds a local blip that's not added to the global list
    // tg: code/modules/minimap/hud/minimap_display.dm:317
    public virtual void add_blip(object name = null, object icon_state = null, object x = null, object y = null, object large = null, object layer = null)
    {
        large ??= FALSE;
        layer ??= 12;
        if (Dm.truthy(blips[name]))
            return;
        // tg passes `large` where the blip takes its icon (the icon stays map_blips.dmi) and no large: kept
        var new_blip = Dm.@new<atom_movable_screen_minimap_element_blip>(null, null, get_mob(), icon_state, large);
        new_blip.layer = Dm.num(layer);
        new_blip.start_tracking_target();
        blips[name] = new_blip;
        show_minimap_element(new_blip);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:326
    public virtual void update_blip(object name = null, object x = null, object y = null)
    {
        if (blips[name] is not atom_movable_screen_minimap_element_blip blip)
            return;
        float half_size = Dm.truthy(blip.large) ? 5 : 3;
        blip.pixel_w = MINIMAP_WORLD_TO_PIXEL(Dm.num(x), Dm.num(minimap.min_x), half_size);
        blip.pixel_z = MINIMAP_WORLD_TO_PIXEL(Dm.num(y), Dm.num(minimap.min_y), half_size);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:334
    public virtual void remove_blip(object name = null)
    {
        if (blips[name] is not atom_movable_screen_minimap_element_blip blip)
            return;
        Dm.remove(blips, name);
        hide_minimap_element(blip);
        qdel(blip);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:342
    public virtual void remove_all_blips()
    {
        foreach (object blip_name in Dm.each(blips))
        {
            var blip = blips[blip_name] as atom_movable_screen_minimap_element_blip;
            hide_minimap_element(blip);
            qdel(blip);
        }
        blips.Cut();
        hide_visible_elements_by_type(typeof(atom_movable_screen_minimap_element_blip));
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:350
    [SignalHandler]
    public virtual void z_change_request(mob hud_owner = null, object new_z_change = null)
    {
        object current_z = get_viewed_z_level();
        object new_z = get_clamped_connected_z(Dm.num(current_z) + Dm.num(new_z_change), current_z);
        Waiting.Detach(resolve_and_change_z_level(new_z)); // INVOKE_ASYNC(src, PROC_REF(resolve_and_change_z_level), new_z)
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:356
    public virtual object get_viewed_z_level()
    {
        if (fixed_z_level != null)
            return fixed_z_level;
        return minimap?.z;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:361
    public virtual object get_clamped_connected_z(object requested_z = null, object source_z = null)
    {
        if (source_z == null)
            return requested_z;
        DmList connected_levels = SSmapping.get_connected_levels(source_z);
        if (!Dm.truthy(length(connected_levels)))
            return requested_z;
        if (Dm.@in(requested_z, connected_levels))
            return requested_z;
        object closest_z = connected_levels[1];
        float closest_distance = Math.Abs(Dm.num(closest_z) - Dm.num(requested_z));
        foreach (object connected_z in Dm.each(connected_levels))
        {
            float current_distance = Math.Abs(Dm.num(connected_z) - Dm.num(requested_z));
            if (current_distance < closest_distance)
            {
                closest_z = connected_z;
                closest_distance = current_distance;
            }
        }
        return closest_z;
    }

    /// Activates a toolbar button as the active tool.
    // tg: code/modules/minimap/hud/minimap_display.dm:379
    public virtual void activate_button(atom_movable_screen_minimap_toolbar_button button = null)
    {
        if (button == null)
            return;

        // Deselect if clicking the same button
        if (active_button == button)
        {
            deactivate_button();
            return;
        }

        deactivate_button();

        active_button = button;
        button.on_activate();
        update_toolbar_button_states();
    }

    /// Deactivates the current tool button.
    // tg: code/modules/minimap/hud/minimap_display.dm:395
    public virtual void deactivate_button()
    {
        if (active_button != null)
        {
            active_button.on_deactivate();
            active_button = null;
        }
        update_toolbar_button_states();
    }

    /// Sets the mouse cursor icon for the HUD client. Pass null to reset to default.
    // tg: code/modules/minimap/hud/minimap_display.dm:402
    public virtual void set_cursor_icon(object cursor_icon = null)
    {
        mob owner = get_mob() as mob;
        if (owner?.client != null)
            owner.client.mouse_pointer_icon = cursor_icon;
    }

    /// Calculates the actual screen pixel size based on the client's view
    // tg: code/modules/minimap/hud/minimap_display.dm:408
    public virtual float get_screen_pixel_size()
    {
        // tg: max of view_to_pixels(owner.client.view_size.getView()) with a client, SCREEN_PIXEL_SIZE without. The port's client has no
        // view_data (BYOND's 2D view, datums/view.dm, is not translated): the size without a client. It only places the display and its
        // toolbar on a 2D screen; the client's window lays them out itself (DEVIATION(DV1356)).
        return SCREEN_PIXEL_SIZE;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:416
    public virtual void update_toolbar_button_states()
    {
        if (hud == null)
            return;
        foreach (string hud_key in ToolbarKeys)
        {
            if (hud.screen_objects[hud_key] is atom_movable_screen_minimap_toolbar_button button)
                button.update_active_state();
        }
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:424
    public virtual void reposition_toolbar_buttons()
    {
        if (hud == null || minimap == null)
            return;
        // origin_px[1] is the minimap's left edge; place toolbar one icon-width to its left.
        float btn_x = Dm.num(origin_px[1]) - ICON_SIZE_X - 4;
        if (btn_x < 0)
            btn_x = Dm.num(origin_px[1]) + minimap.base_map.Width() + 4; // fall back to right side
        // Toolbar is vertically centered relative to the minimap's current position.
        float screen_size = get_screen_pixel_size();
        float toolbar_h = ToolbarButtons.Length * ICON_SIZE_Y;
        float map_center_y = Dm.num(origin_px[2]) + minimap.base_map.Height() / 2;
        float btn_top_y = clamp(map_center_y + toolbar_h / 2, toolbar_h, screen_size);
        foreach (string key in ToolbarKeys)
        {
            if (hud.screen_objects[key] is atom_movable_screen_minimap_toolbar_button button)
                button.screen_loc = Dm.text("1:[],1:[]", btn_x, btn_top_y - ICON_SIZE_Y - button.button_slot * ICON_SIZE_Y);
        }
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:441
    public virtual void clear_canvas(mob user = null)
    {
        if (!Dm.truthy(can_draw))
            return;
        drawing.clear_canvas(minimap?.base_map);
        log_minimap_drawing(Dm.text("[] cleared the minimap canvas on z-level []", key_name(user), minimap?.z));
        to_chat(user, span_warning(I18n.T("Cleared all minimap drawings.")));
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:448
    public virtual void clear_all_annotations(mob user = null, object annotation_type = null, object annotation_type_name = null)
    {
        annotation_type ??= typeof(atom_movable_screen_minimap_element_label);
        annotation_type_name ??= "label";
        DmList annotation_store = GLOB.minimap_annotations[annotation_share_tag] as DmList;
        DmList items_by_z = annotation_store?[annotation_type] as DmList;
        if (items_by_z == null)
            return;
        object current_z = get_viewed_z_level();
        DmList items = items_by_z[current_z] as DmList;
        if (!Dm.truthy(length(items)))
            return;
        QDEL_LIST(items);
        items_by_z[current_z] = Dm.list();
        refresh_visible_annotations();
        sync_visible_objects(current_z);
        object user_name = user != null ? key_name(user) : "System";
        to_chat(user, span_warning(I18n.T("Cleared all [] annotations on z-level [].", annotation_type_name, current_z)));
        log_minimap_drawing(Dm.text("[] has cleared all [] annotations on z-level []", user_name, annotation_type_name, current_z));
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:465
    public virtual async DmTask async_place_label(mob user = null, object icon_x = null, object icon_y = null)
    {
        float x = clamp(MINIMAP_ICON_TO_WORLD(Dm.num(icon_x), Dm.num(minimap.min_x)), 1, world.maxx);
        float y = clamp(MINIMAP_ICON_TO_WORLD(Dm.num(icon_y), Dm.num(minimap.min_y)), 1, world.maxy);
        string area_name = AreaNameAt(minimap, x, y);
        object label_text = await tgui_input_text(user, I18n.T("What would you like the label at [] to say?", area_name), I18n.T("Add Label"), max_length: 25);
        if (!Dm.truthy(label_text) || QDELETED(this))
            return;
        DmList filter_result = is_ic_filtered(label_text);
        if (filter_result != null)
        {
            to_chat(user, span_warning(I18n.T("That label contained a word prohibited in IC chat! Consider reviewing the server rules.\n<span replaceRegex='show_filtered_ic_chat'>\"[]\"</span>", label_text)));
            SSblackbox.record_feedback("tally", "ic_blocked_words", 1, LOWER_TEXT(datum_controller_configuration.ic_filter_regex.match));
            REPORT_CHAT_FILTER_TO_USER(this, filter_result); // tg reports to the display itself, which has no chat: kept
            log_filter("IC", label_text, filter_result);
            return;
        }
        var new_label = Dm.@new<atom_movable_screen_minimap_element_label>();
        new_label.icon = Dm.resource("icons/ui_icons/minimap/map_blips.dmi");
        new_label.icon_state = "label";
        new_label.maptext_x = 5;
        new_label.maptext_y = 5;
        new_label.maptext_width = 64;
        new_label.maptext = MAPTEXT_TINY_UNICODE(Dm.text("<span style='text-align: left'>[]</span>", label_text));
        // icon(new_label.icon, new_label.icon_state).Width(): the file's frame size (IconSizes, the server reads no tg icon)
        (int label_width, int label_height) = IconSizes.Of(new_label.icon);
        float half_width = round(label_width / 2f);
        float half_height = round(label_height / 2f);
        new_label.pixel_w = MINIMAP_WORLD_TO_PIXEL(x, Dm.num(minimap.min_x), half_width);
        new_label.pixel_z = MINIMAP_WORLD_TO_PIXEL(y, Dm.num(minimap.min_y), half_height);
        DmList labels_for_z = get_or_create_annotation_list(typeof(atom_movable_screen_minimap_element_label), minimap.z);
        Dm.append(labels_for_z, new_label);
        sync_visible_objects(minimap?.z);
        log_minimap_drawing(Dm.text("[] placed label '[]' at []", key_name(user), label_text, area_name));
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:500
    public virtual DmList get_or_create_annotation_list(object annotation_type = null, object z_level = null)
    {
        DmList annotation_store = GLOB.minimap_annotations[annotation_share_tag] as DmList;
        if (annotation_store == null)
        {
            annotation_store = Dm.alist();
            GLOB.minimap_annotations[annotation_share_tag] = annotation_store;
        }
        DmList by_z = annotation_store[annotation_type] as DmList;
        if (by_z == null)
        {
            by_z = Dm.alist();
            annotation_store[annotation_type] = by_z;
        }
        DmList items = by_z[z_level] as DmList;
        if (items == null)
        {
            items = Dm.list();
            by_z[z_level] = items;
        }
        return items;
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:515
    public virtual void refresh_visible_annotations()
    {
        if (minimap == null)
            return;
        DmList drawings = get_or_create_annotation_list(typeof(atom_movable_screen_minimap_element_drawing), minimap.z);
        var target_drawing = Dm.truthy(length(drawings)) ? drawings[1] as atom_movable_screen_minimap_element_drawing : null;
        if (target_drawing == null)
        {
            target_drawing = Dm.@new<atom_movable_screen_minimap_element_drawing>();
            target_drawing.clear_canvas(minimap.base_map);
            Dm.append(drawings, target_drawing);
        }
        if (drawing != target_drawing)
        {
            if (drawing != null)
                hide_minimap_element(drawing);
            drawing = target_drawing;
        }
        show_minimap_element(drawing);

        hide_visible_elements_by_type(typeof(atom_movable_screen_minimap_element_label));
        DmList labels_for_z = get_or_create_annotation_list(typeof(atom_movable_screen_minimap_element_label), minimap.z);
        if (Dm.truthy(length(labels_for_z)))
            show_minimap_elements(labels_for_z);
        show_minimap_element(screentip);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:536
    public virtual void sync_visible_objects(object z_level = null)
    {
        if (z_level == null)
            return;
        DmList displays_for_tag = GLOB.minimap_annotation_viewers[annotation_share_tag] as DmList;
        if (!Dm.truthy(length(displays_for_tag)))
            return;
        foreach (atom_movable_screen_minimap_display display in Dm.each_cast<atom_movable_screen_minimap_display>(displays_for_tag))
        {
            if (QDELETED(display) || !Dm.eq(display.minimap?.z, z_level))
                continue;
            display.refresh_visible_annotations();
        }
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:547
    public virtual void show_minimap_element(atom_movable_screen_minimap_element element = null)
    {
        if (element == null)
            return;
        if (!Dm.@in(element, visible_minimap_elements))
            Dm.append(visible_minimap_elements, element);
        if (!Dm.@in(element, vis_contents)) // vis_contents |= element
            Dm.append(vis_contents, element);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:554
    public virtual void hide_minimap_element(atom_movable_screen_minimap_element element = null)
    {
        if (element == null)
            return;
        Dm.remove(visible_minimap_elements, element);
        Dm.remove(vis_contents, element);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:560
    public virtual void show_minimap_elements(DmList elements = null)
    {
        foreach (atom_movable_screen_minimap_element element in Dm.each_cast<atom_movable_screen_minimap_element>(elements))
            show_minimap_element(element);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:564
    public virtual void hide_minimap_elements(DmList elements = null)
    {
        foreach (atom_movable_screen_minimap_element element in Dm.each_cast<atom_movable_screen_minimap_element>(elements))
            hide_minimap_element(element);
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:568
    public virtual void hide_visible_elements_by_type(Type element_type = null)
    {
        if (element_type == null)
            return;
        foreach (atom_movable_screen_minimap_element element in Dm.each_cast<atom_movable_screen_minimap_element>(visible_minimap_elements.Copy()))
        {
            if (istype(element, element_type))
                hide_minimap_element(element);
        }
    }

    // tg: code/modules/minimap/hud/minimap_display.dm:575
    public virtual void clear_tagged_blips()
    {
        // tg types the loop's variable as a blip and does not filter (`as anything`): the drawing, the labels and the screentip have an
        // empty blip_tag and are skipped
        foreach (atom_movable_screen_minimap_element blip in Dm.each_cast<atom_movable_screen_minimap_element>(visible_minimap_elements.Copy()))
        {
            if (!Dm.truthy(length(blip.blip_tag)))
                continue;
            hide_minimap_element(blip);
        }
    }
}
