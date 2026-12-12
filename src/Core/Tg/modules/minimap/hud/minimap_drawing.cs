// Translated from tgstation (snapshot 1d99bd7f): code/modules/minimap/hud/minimap_drawing.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// The minimap's drawing canvas: an icon of the base map's size whose DrawBox operations are the strokes (the server draws no pixel,
// D104; MinimapSeam.Display replays them for the client's window).

public partial class atom_movable_screen_minimap_element_drawing : atom_movable_screen_minimap_element
{
    // tg: code/modules/minimap/hud/minimap_drawing.dm:5
    public virtual void clear_canvas(DmShim.icon base_map = null)
    {
        DmShim.icon new_icon = Dm.icon(Dm.resource("icons/ui_icons/minimap/minimap.dmi"));
        if (base_map != null)
            new_icon.Scale(base_map.Width(), base_map.Height());
        icon = new_icon;
    }

    // tg: code/modules/minimap/hud/minimap_drawing.dm:11
    public virtual void draw_box(object box_color = null, float start_x = 0, float start_y = 0, float end_x = 0, float end_y = 0, float erase_pixel_range = 0, float erase_padding_multiplier = 0)
    {
        DmShim.icon new_icon = Dm.icon(icon);
        if (box_color != null || !Dm.truthy(erase_padding_multiplier))
        {
            new_icon.DrawBox(box_color, start_x, start_y, end_x, end_y);
        }
        else
        {
            float padding = erase_pixel_range * erase_padding_multiplier;
            new_icon.DrawBox(box_color, start_x - padding, start_y - padding, end_x + padding, end_y + padding);
        }
        icon = new_icon;
    }

    // Unapologetically yoinked from /proc/get_line()
    // tg: code/modules/minimap/hud/minimap_drawing.dm:21
    public virtual void draw_line(object line_color = null, float x0 = 0, float y0 = 0, float x1 = 0, float y1 = 0, float erase_pixel_range = 0, float erase_padding_multiplier = 0)
    {
        DmShim.icon canvas = Dm.icon(icon);
        float current_x = x0;
        float current_y = y0;

        float x_distance = x1 - current_x;
        float y_distance = y1 - current_y;

        float abs_x_distance = Math.Abs(x_distance);
        float abs_y_distance = Math.Abs(y_distance);

        float x_distance_sign = Math.Sign(x_distance);
        float y_distance_sign = Math.Sign(y_distance);

        float cx = (int)abs_x_distance >> 1;
        float cy = (int)abs_y_distance >> 1;

        // draw the start pixel
        float padding = line_color == null && Dm.truthy(erase_padding_multiplier) ? erase_pixel_range * erase_padding_multiplier : 0;
        canvas.DrawBox(line_color, current_x - padding, current_y - padding, current_x + 1 + padding, current_y + 1 + padding);

        if (abs_x_distance >= abs_y_distance)
        {
            for (float i = 0; i <= abs_x_distance - 1; i++)
            {
                cy += abs_y_distance;
                if (cy >= abs_x_distance)
                {
                    cy -= abs_x_distance;
                    current_y += y_distance_sign;
                }
                current_x += x_distance_sign;
                canvas.DrawBox(line_color, current_x - padding, current_y - padding, current_x + 1 + padding, current_y + 1 + padding);
            }
        }
        else
        {
            for (float i = 0; i <= abs_y_distance - 1; i++)
            {
                cx += abs_x_distance;
                if (cx >= abs_y_distance)
                {
                    cx -= abs_y_distance;
                    current_x += x_distance_sign;
                }
                current_y += y_distance_sign;
                canvas.DrawBox(line_color, current_x - padding, current_y - padding, current_x + 1 + padding, current_y + 1 + padding);
            }
        }

        icon = canvas;
    }
}
