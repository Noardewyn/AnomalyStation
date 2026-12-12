// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/hud/minimap_toolbar.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The minimap display's toolbar: the four drawing colours, the eraser, the labels and the clear button.

public partial class atom_movable_screen_minimap_toolbar_button : atom_movable_screen
{
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:1  #define MINIMAP_TOOLBAR_ERASE_RANGE 5
    protected const float MINIMAP_TOOLBAR_ERASE_RANGE = 5;

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:21
    [DmParams("mapload", "hud_owner", "minimap_display")]
    public override object Initialize(object mapload = null, params object[] __extra)
    {
        object dot = base.Initialize(mapload, __extra);
        display = Dm.arg<atom_movable_screen_minimap_display>(__extra, 1);
        return dot;
    }

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:25
    public override object Destroy(float? force = null)
    {
        display = null;
        return base.Destroy(force);
    }

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:29
    public override async DmTask MouseEntered(object location = null, object control = null, object @params = null)
    {
        add_filter("mouseover", 1, outline_filter(1, COLOR_LIME) as DmList);
        if (Dm.truthy(desc))
            openToolTip(usr as mob, tip_src: (atom_movable)display ?? this, @params: @params, title: name, content: desc);
    }

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:34
    public override void MouseExited(object location = null, object control = null, object @params = null)
    {
        remove_filter("mouseover");
        if (Dm.truthy(desc))
            closeToolTip(usr as mob);
    }

    /// Returns TRUE if this button should be shown as active.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:40
    public virtual bool is_active()
    {
        return display != null && display.active_button == this;
    }

    /// Updates the button's visual state to show if it's active.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:44
    public virtual void update_active_state()
    {
        if (is_active())
            add_filter("active", 1, outline_filter(2, COLOR_YELLOW) as DmList);
        else
            remove_filter("active");
    }

    /// Called when this button is activated as the active tool.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:51
    public virtual void on_activate()
    {
        display?.set_cursor_icon(mouse_icon);
    }

    /// Called when this button is deactivated.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:55
    public virtual void on_deactivate()
    {
        display?.set_cursor_icon(null);
        last_drag_x = null;
        last_drag_y = null;
    }

    /// Called during mouse drag on the map. Override to implement tool behavior.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:61
    public virtual bool on_mouse_drag(float x, float y)
    {
        return false;
    }

    /// Called on mouse up. Override to clean up tool state.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:65
    public virtual void on_mouse_up()
    {
        last_drag_x = null;
        last_drag_y = null;
    }

    /// Called on click. Override to implement click behavior like label placement.
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:70
    public virtual bool on_click(object icon_x, object icon_y, object right_click)
    {
        return false;
    }

    // The draw and erase tools' drag (minimap_toolbar.dm:76-95 and :132-151, the same body but the colour and the erase range)
    protected bool DragStroke(object line_color, float erase_pixel_range, float x, float y)
    {
        if (display == null || display.drawing == null)
            return false;
        float? icon_width = display.minimap?.base_map?.Width();
        float? icon_height = display.minimap?.base_map?.Height();
        if (icon_width == null || icon_height == null)
            return false;
        if (!ISINRANGE(x, 1, icon_width.Value) || !ISINRANGE(y, 1, icon_height.Value))
        {
            last_drag_x = null;
            last_drag_y = null;
            return false;
        }

        if (Dm.truthy(last_drag_x) && Dm.truthy(last_drag_y))
        {
            display.drawing.draw_line(line_color, Dm.num(last_drag_x), Dm.num(last_drag_y) + display.draw_offset_y, x, y + display.draw_offset_y, erase_pixel_range, 1);
            last_drag_x = x;
            last_drag_y = y;
        }
        else
        {
            display.drawing.draw_box(line_color, x, y + display.draw_offset_y, x + 1, y + 1 + display.draw_offset_y, erase_pixel_range, 1);
            last_drag_x = x;
            last_drag_y = y;
        }
        return true;
    }
}

public partial class atom_movable_screen_minimap_toolbar_button_draw : atom_movable_screen_minimap_toolbar_button
{
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:76
    public override bool on_mouse_drag(float x, float y) => DragStroke(draw_color, 0, x, y);

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:98
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr == get_mob())
            display?.activate_button(this);
        return null;
    }
}

/// Erase tool — left-drag on the map to erase a line.
public partial class atom_movable_screen_minimap_toolbar_button_erase : atom_movable_screen_minimap_toolbar_button
{
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:133
    public override bool on_mouse_drag(float x, float y) => DragStroke(null, MINIMAP_TOOLBAR_ERASE_RANGE, x, y);

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:155
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr == get_mob())
            display?.activate_button(this);
        return null;
    }
}

/// Clear tool — removes all drawings and labels.
public partial class atom_movable_screen_minimap_toolbar_button_clear : atom_movable_screen_minimap_toolbar_button
{
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:165
    public override bool is_active()
    {
        return false;
    }

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:168
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr == get_mob())
            display?.clear_canvas(usr as mob);
        return null;
    }
}

/// Label tool — click the map to place labels, right-click a label to remove it, right-click this button to clear all labels.
public partial class atom_movable_screen_minimap_toolbar_button_label : atom_movable_screen_minimap_toolbar_button
{
    // tg: code/modules/minimap/hud/minimap_toolbar.dm:179
    public override bool on_click(object icon_x, object icon_y, object right_click)
    {
        if (display == null)
            return false;
        if (Dm.truthy(right_click))
        {
            display.remove_nearest_label(icon_x, icon_y, usr as mob);
            return true;
        }
        // Place label asynchronously
        Waiting.Detach(display.async_place_label(usr as mob, icon_x, icon_y)); // INVOKE_ASYNC(display, /atom/movable/screen/minimap_display/proc/async_place_label, usr, icon_x, icon_y)
        return true;
    }

    // tg: code/modules/minimap/hud/minimap_toolbar.dm:189
    public override async DmTask<object> Click(object location = null, object control = null, object @params = null)
    {
        if (usr != get_mob())
            return null;
        DmList modifiers = params2list(@params);
        if (Dm.truthy(LAZYACCESS(modifiers, RIGHT_CLICK)))
            display.clear_all_annotations(usr as mob, typeof(atom_movable_screen_minimap_element_label));
        else
            display?.activate_button(this);
        return null;
    }
}
