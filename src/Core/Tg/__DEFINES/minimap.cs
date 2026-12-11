// Translated from tgstation (snapshot 1d99bd7f): code/__DEFINES/minimap.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;

namespace Anomaly.Core.Tg;

// The function-like macros of minimap.dm; its constants are generated (Generated/Defines/__DEFINES/minimap.g.cs).

public static partial class GlobalProcs
{
    ///Converts the overworld x and y to minimap x and y values
    // tg: code/__DEFINES/minimap.dm:2
    public static float MINIMAP_PIXEL_FROM_WORLD(float val) => val * 2 - 3;

    /// Converts an icon pixel coordinate (from ICON_X/ICON_Y modifiers) to a world tile coordinate.
    // tg: code/__DEFINES/minimap.dm:43
    public static float MINIMAP_ICON_TO_WORLD(float icon_coord, float minimap_min)
        => minimap_min + Dm.floor((icon_coord - 1) / Defines.MINIMAP_PIXEL_MULTIPLIER);

    /// Converts a world tile coordinate to a pixel_w/pixel_z offset for placing a blip on the minimap display.
    // tg: code/__DEFINES/minimap.dm:45
    public static float MINIMAP_WORLD_TO_PIXEL(float world_coord, float minimap_min, float half_size)
        => (world_coord - minimap_min) * Defines.MINIMAP_PIXEL_MULTIPLIER + 1 - half_size;

    // tg: code/__DEFINES/minimap.dm:46
    public static string COMSIG_MINIMAP_ADD(object blip_tag) => "minimap_add_" + Dm.text("[]", blip_tag);

    // tg: code/__DEFINES/minimap.dm:47
    public static string COMSIG_MINIMAP_REMOVE(object blip_tag) => "minimap_remove_" + Dm.text("[]", blip_tag);
}
