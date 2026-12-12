using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// D430 question 2: tg's minimap display (code/modules/minimap/hud) opens as a client window. The server keeps tg's screen objects in
// the mob's hud as tg makes them (the display, its toolbar, the floor indicator and buttons, the dimmer) but sends none of them as screen
// entries (InWindow); the window is drawn from what Display reads off them, and the window's mouse comes back through BYOND's paths
// (Input: MouseDown, MouseDrag, MouseUp and Click on the display, Click on its buttons), so tg's procs run as tg runs them.
// DEVIATION(DV1356)

/// <summary>One of the elements tg's display shows: its pixel offset on the scaled base map, its atom's tile (0, 0 for none), its sprite, tg's <c>large</c>, its name and layer.</summary>
public readonly record struct MinimapDisplayBlipView(int PixelW, int PixelZ, int X, int Y, string Icon, string State, bool Large, string Name, int Layer);

/// <summary>A label of tg's display: its pixel offset and its text.</summary>
public readonly record struct MinimapDisplayLabelView(int PixelW, int PixelZ, string Text);

/// <summary>
/// tg's open minimap display as plain values: its level, the floor its indicator shows, whether it draws, the active tool (tg's
/// <c>button_slot</c> + 1, 0 for none), the scaled base map's size in pixels, its blips and labels, and the drawing: its colours
/// (<c>0xRRGGBBAA</c>) and a colour index per pixel (1 + the index, 0 for none), the bottom row first, x fastest.
/// </summary>
public sealed record MinimapDisplayView(int Z, int Floor, bool CanDraw, int ActiveTool, int Width, int Height,
    List<MinimapDisplayBlipView> Blips, List<MinimapDisplayLabelView> Labels, List<uint> Colours, byte[] Drawing);

/// <summary>What the client's minimap window did (<see cref="MinimapSeam.Input"/>).</summary>
public enum MinimapInputKind : byte
{
    /// <summary>The left button went down on the map.</summary>
    Press = 1,
    /// <summary>The pointer moved on the map with the button held.</summary>
    Drag = 2,
    /// <summary>The button went up.</summary>
    Release = 3,
    /// <summary>A click on the map (right with the flag).</summary>
    Click = 4,
    /// <summary>The pointer left the map.</summary>
    Exit = 5,
    /// <summary>A click on a toolbar button: X is its slot (right with the flag).</summary>
    Tool = 6,
    /// <summary>A click on the floor buttons: X is 1 up, -1 down.</summary>
    Floor = 7,
    /// <summary>The window's close: the minimap action again, tg's toggle (or the reconnaissance platform's hide_minimap).</summary>
    Close = 8,
}

public static partial class MinimapSeam
{
    /// <summary>The number of toolbar slots (tg's seven buttons).</summary>
    public const int ToolSlots = 7;

    /// <summary>The open display of <paramref name="viewer"/>'s hud, or null. Read raw.</summary>
    public static atom_movable_screen_minimap_display DisplayOf(mob viewer)
        => viewer?.hud_used?.screen_objects?[HUD_TAC_MINIMAP] is atom_movable_screen_minimap_display display && display.gc_destroyed == null ? display : null;

    /// <summary>True for tg's minimap display and the screen objects that go with it: the window draws them, no screen entry does.</summary>
    public static bool InWindow(atom thing) => thing is atom_movable_screen_minimap_display or atom_movable_screen_minimap_toolbar_button
        or atom_movable_screen_minimap_z_indicator or atom_movable_screen_minimap_z_up or atom_movable_screen_minimap_z_down
        or atom_movable_screen_fullscreen_dimmer_minimap;

    private static readonly Regex FloorText = new(@"Floor<br/>(\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex Tags = new("<[^>]*>", RegexOptions.CultureInvariant);

    /// <summary>
    /// What <paramref name="viewer"/>'s open minimap display shows, or null when none is open (or its picture is not made yet). Read
    /// raw, outside the step; at most <paramref name="maxElements"/> blips and as many labels.
    /// </summary>
    public static MinimapDisplayView Display(World world, mob viewer, int maxElements)
    {
        ArgumentNullException.ThrowIfNull(world);
        atom_movable_screen_minimap_display display = DisplayOf(viewer);
        datum_minimap minimap = display?.minimap;
        if (minimap?.base_map == null || minimap.z is not float z)
            return null;
        int width = (int)minimap.base_map.Width(), height = (int)minimap.base_map.Height();
        int floor = 0;
        if (viewer.hud_used.screen_objects[HUD_TAC_MINIMAP_Z_INDICATOR] is atom_movable_screen_minimap_z_indicator indicator
            && indicator.maptext is string text && FloorText.Match(text) is { Success: true } found)
            floor = int.Parse(found.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        int tool = display.active_button is { } active ? (int)active.button_slot + 1 : 0;

        var blips = new List<MinimapDisplayBlipView>();
        var labels = new List<MinimapDisplayLabelView>();
        foreach (atom_movable_screen_minimap_element element in Dm.each<atom_movable_screen_minimap_element>(display.visible_minimap_elements))
        {
            if (element is atom_movable_screen_minimap_element_blip blip && blips.Count < maxElements)
            {
                (int x, int y) = TurfOf(blip.track_target) is turf at ? ((int)at.x, (int)at.y) : (0, 0);
                string icon = blip.icon is DmResource resource ? resource.Path : blip.icon as string;
                blips.Add(new MinimapDisplayBlipView((int)blip.pixel_w, (int)blip.pixel_z, x, y, icon ?? "", blip.icon_state ?? "", Dm.truthy(blip.large),
                    blip.name ?? "", (int)blip.layer));
            }
            else if (element is atom_movable_screen_minimap_element_label label && label != display.screentip && labels.Count < maxElements)
                labels.Add(new MinimapDisplayLabelView((int)label.pixel_w, (int)label.pixel_z, System.Net.WebUtility.HtmlDecode(Tags.Replace(label.maptext as string ?? "", ""))));
        }
        blips.Sort((a, b) => a.Layer.CompareTo(b.Layer)); // the stable order of a layer's blips is the list's

        var colours = new List<uint>();
        byte[] drawing = display.drawing?.icon is DmShim.icon canvas ? Canvas(display.drawing, canvas, width, height, colours) : new byte[width * height];
        return new MinimapDisplayView((int)z, floor, Dm.truthy(display.can_draw), tool, width, height, blips, labels, colours, drawing);
    }

    // A drawing's raster, kept with the icon it was made from and how many of its operations it applied: every stroke copies the icon
    // and adds its boxes (minimap_drawing.dm), so a newer icon whose operations start with the applied ones only needs the rest
    private sealed class Raster
    {
        public DmShim.icon Icon;
        public int Applied;
        public (int Function, object With, int X, int Y) Last;
        public int Width, Height;
        public byte[] Pixels;
        public readonly List<uint> Colours = new();
        public readonly Dictionary<string, byte> Index = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly ConditionalWeakTable<atom_movable_screen_minimap_element_drawing, Raster> _rasters = new();

    private static byte[] Canvas(atom_movable_screen_minimap_element_drawing drawing, DmShim.icon canvas, int width, int height, List<uint> colours)
    {
        Raster raster = _rasters.GetValue(drawing, _ => new Raster());
        lock (raster)
        {
            List<(int Function, object With, int X, int Y)> ops = canvas.dm_ops;
            bool continues = raster.Pixels != null && raster.Width == width && raster.Height == height && ops.Count >= raster.Applied
                && (raster.Applied == 0 || ops[raster.Applied - 1].Equals(raster.Last));
            if (!continues)
            {
                raster.Pixels = new byte[width * height];
                (raster.Width, raster.Height, raster.Applied) = (width, height, 0);
                raster.Colours.Clear();
                raster.Index.Clear();
            }
            for (int i = raster.Applied; i < ops.Count; i++)
            {
                (int function, object with, int left, int bottom) = ops[i];
                if (function != DmShim.icon.DrawBoxFunction || with is not ValueTuple<string, int, int> box)
                    continue;
                byte value = 0;
                if (box.Item1 != null && !raster.Index.TryGetValue(box.Item1, out value))
                {
                    if (raster.Colours.Count >= 255)
                        continue; // tg's four colours; a canvas never holds more
                    raster.Colours.Add(Rgba(box.Item1));
                    raster.Index[box.Item1] = value = (byte)raster.Colours.Count;
                }
                // BYOND's DrawBox: 1, 1 is the lower left pixel; the box's corners in either order, cut to the icon
                int x1 = Math.Max(1, Math.Min(left, box.Item2)), x2 = Math.Min(width, Math.Max(left, box.Item2));
                int y1 = Math.Max(1, Math.Min(bottom, box.Item3)), y2 = Math.Min(height, Math.Max(bottom, box.Item3));
                for (int y = y1; y <= y2; y++)
                    Array.Fill(raster.Pixels, value, (y - 1) * width + x1 - 1, Math.Max(0, x2 - x1 + 1));
            }
            (raster.Icon, raster.Applied) = (canvas, ops.Count);
            if (ops.Count > 0)
                raster.Last = ops[^1];
            colours.AddRange(raster.Colours);
            return (byte[])raster.Pixels.Clone();
        }
    }

    /// <summary>
    /// The client's minimap window did <paramref name="kind"/> at the display's pixel <paramref name="x"/>, <paramref name="y"/> (1, 1 the
    /// lower left of the scaled base map; for <see cref="MinimapInputKind.Tool"/> x is the slot, for <see cref="MinimapInputKind.Floor"/>
    /// the step): BYOND's mouse procs on tg's screen objects, with <c>usr</c> the client's mob. Nothing happens without an open display.
    /// </summary>
    public static void Input(client player, MinimapInputKind kind, int x, int y, bool right)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!player.dm_connected || player.gc_destroyed != null)
            return;
        mob viewer = player.mob;
        atom_movable_screen_minimap_display display = DisplayOf(viewer);
        if (display == null)
            return;
        string button = right ? RIGHT_CLICK : LEFT_CLICK;
        switch (kind)
        {
            case MinimapInputKind.Press:
                ClientSeam.MouseDown(player, display, MapParams(display, x, y, LEFT_CLICK));
                break;
            case MinimapInputKind.Drag:
                ClientSeam.MouseDrag(player, display, MapParams(display, x, y, LEFT_CLICK));
                break;
            case MinimapInputKind.Release:
                ClientSeam.MouseUp(player, display, MapParams(display, x, y, LEFT_CLICK));
                break;
            case MinimapInputKind.Click:
                ClientSeam.Click(player, display, MapParams(display, x, y, button));
                break;
            case MinimapInputKind.Exit:
                WithUsr(player, () => display.MouseExited(null, SKIN_MAPWINDOW_MAP, ""));
                break;
            case MinimapInputKind.Tool:
                foreach (string key in atom_movable_screen_minimap_display.ToolbarKeys)
                {
                    if (viewer.hud_used.screen_objects[key] is atom_movable_screen_minimap_toolbar_button tool && (int)tool.button_slot == x)
                    {
                        ClientSeam.Click(player, tool, ClientSeam.ClickParams(button) + ";" + SCREEN_LOC + "=" + tool.screen_loc);
                        break;
                    }
                }
                break;
            case MinimapInputKind.Floor:
                string floorKey = x > 0 ? HUD_TAC_MINIMAP_Z_INDICATOR_UP : HUD_TAC_MINIMAP_Z_INDICATOR_DOWN;
                if (viewer.hud_used.screen_objects[floorKey] is atom_movable_screen step)
                    ClientSeam.Click(player, step, ClientSeam.ClickParams(LEFT_CLICK));
                break;
            case MinimapInputKind.Close:
                // a reconnaissance platform's display: tg closes it with a touch of the table (interact's hide_minimap), which also takes
                // the viewer off the table's list (an operative's own minimap button would leave it there)
                foreach (obj_machinery_minimap_table table in TablesViewedBy(World.Current, viewer))
                {
                    WithUsr(player, () => Waiting.Detach(table.hide_minimap(viewer)));
                    return;
                }
                foreach (datum_action_minimap action in Dm.each<datum_action_minimap>(viewer.actions))
                {
                    if (action.get_open_minimap_display(viewer.hud_used) == null)
                        continue;
                    WithUsr(player, () => Waiting.Detach(action.Trigger(viewer))); // tg closes the display with its action's button
                    return;
                }
                break;
        }
    }

    // BYOND's params of the mouse at the display's pixel: the icon pixel and the screen pixel tg's MouseDrag reads (params2screenpixel of
    // the screen-loc, less the display's origin_px)
    private static string MapParams(atom_movable_screen_minimap_display display, int x, int y, string button)
    {
        int originX = display.origin_px is DmList origin ? (int)Dm.num(origin[1]) : 0, originY = display.origin_px is DmList o ? (int)Dm.num(o[2]) : 0;
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{ICON_X}={x};{ICON_Y}={y};{ClientSeam.ClickParams(button)};{SCREEN_LOC}=1:{originX + x - 1},1:{originY + y - 1}");
    }

    private static void WithUsr(client player, Action call)
    {
        World world = World.Current;
        object caller = world.usr;
        try
        {
            world.usr = player.mob;
            call();
        }
        finally
        {
            world.usr = caller;
        }
    }
}
