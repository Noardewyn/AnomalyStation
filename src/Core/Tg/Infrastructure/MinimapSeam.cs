using System.Collections.Concurrent;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

// D315 (the owner, 2026-11-03): every player's client can show a minimap of the level its mob is on. A host seam, not tg code: it runs
// tg's load_z (minimap.dm) for one z-level on a datum that is never registered (no id, no New, so the world's state is untouched) and
// reads the picture tg's icon would hold: its DrawBox calls and its Crop. With it, each drawn cell's area (the name tg's hover reads,
// map_position_to_name) and the area's department, the code of its tacmap_color (DEVIATION(DV266)).

/// <summary>One of tg's minimap blips as the client draws it: its atom's tile, its sprite, tg's <c>large</c> and its name.</summary>
public readonly record struct MinimapBlipView(int X, int Y, string Icon, string State, bool Large, string Name);

/// <summary>A z-level's minimap, tg's <c>/datum/minimap</c> picture as plain values.</summary>
/// <param name="Z">The z-level.</param>
/// <param name="MinX">The world x of the picture's first column (tg's <c>min_x</c>).</param>
/// <param name="MinY">The world y of its first row (tg's <c>min_y</c>).</param>
/// <param name="Width">Columns.</param>
/// <param name="Height">Rows.</param>
/// <param name="Pixels">Each cell's colour as <c>0xRRGGBBAA</c>, x fastest, then y; 0 where nothing is drawn.</param>
/// <param name="Areas">Each cell's area, 1 + its index in <paramref name="AreaNames"/>; 0 where nothing is drawn.</param>
/// <param name="AreaNames">The areas' names.</param>
/// <param name="AreaCodes">The areas' departments ("CMD", "SEC", ...; "" for an area of no department colour).</param>
public sealed record MinimapPicture(int Z, int MinX, int MinY, int Width, int Height, uint[] Pixels, int[] Areas, List<string> AreaNames, List<string> AreaCodes);

/// <summary>Makes a z-level's minimap with tg's <c>load_z</c>.</summary>
public static partial class MinimapSeam
{
    /// <summary>The minimap of <paramref name="z"/>, or null for a level with nothing tg draws (space, reserved levels).</summary>
    public static MinimapPicture Build(World world, int z)
    {
        ArgumentNullException.ThrowIfNull(world);
        using (world.Enter())
        {
            var minimap = new datum_minimap();
            minimap.dm_init_vars();
            minimap.load_z(z);
            (int x1, int y1, int x2, int y2) = (1, 1, 0, 0);
            foreach ((int function, object with, int x, int y) in minimap.base_map.dm_ops)
                if (function == icon.CropFunction && with is ValueTuple<int, int> corner)
                    (x1, y1, x2, y2) = (x, y, corner.Item1, corner.Item2);
            int width = x2 - x1 + 1, height = y2 - y1 + 1;
            if (width < 1 || height < 1)
                return null;

            var pixels = new uint[width * height];
            var areas = new int[width * height];
            var names = new List<string>();
            var codes = new List<string>();
            var index = new Dictionary<area, int>(ReferenceEqualityComparer.Instance);
            foreach ((int function, object with, int x, int y) in minimap.base_map.dm_ops)
            {
                // load_z draws one cell per box
                if (function != icon.DrawBoxFunction || with is not ValueTuple<string, int, int> box)
                    continue;
                int cell = (y - y1) * width + (x - x1);
                pixels[cell] = Rgba(box.Item1);
                if (locate(x, y, z)?.loc is not area place)
                    continue;
                if (!index.TryGetValue(place, out int a))
                {
                    names.Add(place.name ?? "");
                    codes.Add(Department(place.tacmap_color));
                    index[place] = a = names.Count;
                }
                areas[cell] = a;
            }
            return new MinimapPicture(z, x1, y1, width, height, pixels, areas, names, codes);
        }
    }

    /// <summary>
    /// The blip tags <paramref name="viewer"/> is shown (D430 question 2: tg's blips on the client's minimap for those tg shows them to):
    /// those of the displays its minimap actions open, each the action's own <c>minimap_blip_tags</c> when it has any, else its display
    /// type's <c>valid_minimap_blip_tags</c> (minimap_display.dm:59-60); and while it views a reconnaissance platform's display, that
    /// display type's tags (the table passes none of its own, minimap_table.dm:168). Read raw, outside the step.
    /// </summary>
    // DEVIATION(DV1355): tg shows these only in an open display; the client's minimap shows them whenever the mob has such an action
    public static List<string> BlipTagsOf(World world, mob viewer)
    {
        ArgumentNullException.ThrowIfNull(world);
        var tags = new List<string>();
        if (viewer == null)
            return tags;
        foreach (datum_action_minimap action in Dm.each<datum_action_minimap>(viewer.actions))
        {
            IEnumerable<string> own = action.minimap_blip_tags is { Count: > 0 } listed ? Dm.each<string>(listed)
                : action.huds?[HUD_TAC_MINIMAP] is Type display ? DisplayTags(world, display) : [];
            Merge(tags, own);
        }
        foreach (obj_machinery_minimap_table table in TablesViewedBy(world, viewer))
            if (table.table_huds?[HUD_TAC_MINIMAP] is Type display)
                Merge(tags, DisplayTags(world, display));
        return tags;
    }

    private static void Merge(List<string> tags, IEnumerable<string> more)
    {
        foreach (string tag in more)
            if (!tags.Contains(tag))
                tags.Add(tag);
    }

    /// <summary>The reconnaissance platforms (tg's <c>/obj/machinery/minimap_table</c>) whose <c>viewers</c> hold <paramref name="viewer"/>. Read raw.</summary>
    public static List<obj_machinery_minimap_table> TablesViewedBy(World world, mob viewer)
    {
        ArgumentNullException.ThrowIfNull(world);
        var tables = new List<obj_machinery_minimap_table>();
        if (viewer == null || TgState.Of(world).SSmachines?.machines_by_type?[typeof(obj_machinery_minimap_table)] is not DmList all)
            return tables;
        foreach (obj_machinery_minimap_table table in Dm.each<obj_machinery_minimap_table>(all))
            if (table.gc_destroyed == null && table.viewers != null && Dm.@in(viewer, table.viewers))
                tables.Add(table);
        return tables;
    }

    private static readonly ConcurrentDictionary<Type, string[]> _displayTags = new();

    // A display type's initial valid_minimap_blip_tags (a list var, which Dm.initial does not read): an instance that is never created in
    // the world (no id, no New), only its var defaults set
    private static string[] DisplayTags(World world, Type display) => _displayTags.GetOrAdd(display, type =>
    {
        if (!typeof(atom_movable_screen_minimap_display).IsAssignableFrom(type))
            return [];
        using (world.Enter())
        {
            var instance = (atom_movable_screen_minimap_display)Activator.CreateInstance(type);
            instance.dm_init_vars();
            return instance.valid_minimap_blip_tags == null ? [] : Dm.each<string>(instance.valid_minimap_blip_tags).ToArray();
        }
    });

    /// <summary>
    /// The blips of <paramref name="tags"/> whose atom is on level <paramref name="z"/>, in tg's order (tag by tag, each tag's oldest first),
    /// at most <paramref name="max"/>; read raw, outside the step. A blip's name is its atom's (tg's tracking blip renames itself to it on
    /// every move, minimap_tracking_blip.dm:88).
    /// </summary>
    public static List<MinimapBlipView> BlipsOn(World world, IReadOnlyList<string> tags, int z, int max)
    {
        ArgumentNullException.ThrowIfNull(world);
        var blips = new List<MinimapBlipView>();
        DmList all = TgState.Of(world).GLOB?.minimap_blip_tags;
        if (all == null)
            return blips;
        foreach (string tag in tags)
        {
            if (all[tag] is not DmList tagged)
                continue;
            foreach (atom_movable_screen_minimap_element_blip blip in Dm.each<atom_movable_screen_minimap_element_blip>(tagged))
            {
                if (blips.Count >= max)
                    return blips;
                if (blip.track_target is not atom target || TurfOf(target) is not turf at || (int)at.z != z)
                    continue;
                string icon = blip.icon is DmResource resource ? resource.Path : blip.icon as string;
                blips.Add(new MinimapBlipView((int)at.x, (int)at.y, icon ?? "", blip.icon_state ?? "", Dm.truthy(blip.large), target.name ?? ""));
            }
        }
        return blips;
    }

    // tg's get_turf, read raw outside the world
    private static turf TurfOf(object thing)
    {
        while (thing is atom_movable movable)
            thing = movable.loc;
        return thing as turf;
    }

    // The department of a tg area colour (minimap.dm's TACMAP_AREA_*, which tg's station areas set as their tacmap_color).
    private static string Department(string tacmapColor) => tacmapColor?.ToUpperInvariant() switch
    {
        TACMAP_AREA_COMMAND => "CMD",
        TACMAP_AREA_CARGO => "CRG",
        TACMAP_AREA_ENGINEERING => "ENG",
        TACMAP_AREA_MEDICAL => "MED",
        TACMAP_AREA_SCIENCE => "SCI",
        TACMAP_AREA_SECURITY => "SEC",
        TACMAP_AREA_SERVICE => "SRV",
        TACMAP_AREA_MAINTENANCE => "MNT",
        _ => "",
    };

    private static uint Rgba(string colour)
    {
        if (colour == null)
            return 0;
        DmList c = Dm.rgb2num(colour);
        float alpha = c.Count > 3 ? Dm.num(c[4]) : 255;
        return (uint)Dm.num(c[1]) << 24 | (uint)Dm.num(c[2]) << 16 | (uint)Dm.num(c[3]) << 8 | (uint)alpha;
    }
}
