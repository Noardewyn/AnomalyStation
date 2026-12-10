using System.Linq;
using Anomaly.Core.Tg;

namespace Anomaly.Client.Shared.Editor;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>What the map editor's wear tool does to a tile (docs/ai/specs/map-editor.md 5.28).</summary>
public enum WearKind
{
    /// <summary>tg's rusted walls in a plain or reinforced wall's place.</summary>
    Rust,

    /// <summary>tg's <c>broken_floor</c> helper on a floor: it breaks the floor when the map loads.</summary>
    Broken,

    /// <summary>tg's <c>burnt_floor</c> helper on a floor: it scorches the floor when the map loads.</summary>
    Burnt,

    /// <summary>A floor torn up to its plating, with a piece of tg's broken tiling left on it.</summary>
    Plating,
}

/// <summary>
/// The wear tool's tiles: each tile of what it is used on is worn by chance, with tg's own worn types and mapping helpers, so a station looks
/// lived in without a mapper placing every rusted wall and broken tile by hand.
/// </summary>
public static class MapWear
{
    public const string BrokenHelper = "/obj/effect/mapping_helpers/broken_floor";
    public const string BurntHelper = "/obj/effect/mapping_helpers/burnt_floor";

    // tg's walls that have a rusted type of their own (misc_walls.dm)
    private static readonly (string Wall, string Rusted)[] Rusting =
    {
        ("/turf/closed/wall", "/turf/closed/wall/rust"),
        ("/turf/closed/wall/r_wall", "/turf/closed/wall/r_wall/rust"),
    };

    // tg's pieces of broken tiling (broken_flooring.dm), one is left on a floor torn up to its plating
    private static readonly string[] Pieces =
    {
        "/obj/structure/broken_flooring/singular", "/obj/structure/broken_flooring/pile", "/obj/structure/broken_flooring/side",
        "/obj/structure/broken_flooring/corner", "/obj/structure/broken_flooring/plating",
    };

    private static readonly byte[] Sides = { 1, 2, 4, 8 };

    /// <summary>The names the tool bar gives the kinds, in their order.</summary>
    public static readonly string[] Names = { "Rust", "Broken floor", "Burnt floor", "Damaged plating" };

    /// <summary>
    /// The tiles of <paramref name="cells"/> worn: each is worn with the chance <paramref name="share"/> (0 to 1) when the kind fits it (rust on a
    /// plain or reinforced wall, the rest on a floor that is not worn so already); the others are left out. One rng draw a tile, in order.
    /// </summary>
    public static List<(int X, int Y, int Z, MapModel Model)> Worn(MapDocument map, IEnumerable<(int X, int Y, int Z)> cells, WearKind kind, double share, Random rng)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(rng);
        var worn = new List<(int, int, int, MapModel)>();
        foreach ((int x, int y, int z) in cells)
        {
            if (!map.Contains(x, y, z) || rng.NextDouble() >= share)
                continue;
            MapModel tile = map[x, y, z];
            MapModel after = Wear(map, tile, kind, rng);
            if (!ReferenceEquals(after, tile))
                worn.Add((x, y, z, after));
        }
        return worn;
    }

    /// <summary>A tile worn by the kind; the tile itself when the kind does not fit it.</summary>
    public static MapModel Wear(MapDocument map, MapModel tile, WearKind kind, Random rng)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(tile);
        string turf = MapEdits.TurfOf(tile);
        if (turf == null)
            return tile;
        if (kind == WearKind.Rust)
        {
            int at = Array.FindIndex(Rusting, r => r.Wall == turf);
            return at < 0 ? tile : MapEdits.Replace(map, tile, tile.Members.Last(m => m.Path == turf), new MapMember(Rusting[at].Rusted, null));
        }
        if (!turf.StartsWith("/turf/open/floor/", StringComparison.Ordinal))
            return tile;
        bool plating = turf == MapEdits.Plating || turf.StartsWith(MapEdits.Plating + "/", StringComparison.Ordinal);
        if (tile.Members.Any(m => m.Path is BrokenHelper or BurntHelper || m.Path.StartsWith("/obj/structure/broken_flooring", StringComparison.Ordinal)))
            return tile; // (worn already)
        switch (kind)
        {
            case WearKind.Broken:
                return MapEdits.Place(map, tile, new MapMember(BrokenHelper, null));
            case WearKind.Burnt:
                return MapEdits.Place(map, tile, new MapMember(BurntHelper, null));
            default:
                if (plating)
                    return tile;
                MapModel torn = MapEdits.Replace(map, tile, tile.Members.Last(m => m.Path == turf), new MapMember(MapEdits.Plating, null));
                byte dir = Sides[rng.Next(Sides.Length)];
                // (a member is read by the format's own reader inside a whole tile; south is tg's own dir)
                string text = Pieces[rng.Next(Pieces.Length)] + (dir == 2 ? string.Empty : "{dir = " + dir + "}");
                return MapEdits.Place(map, torn, map.Model(text + " | " + MapEdits.Plating + " | /area/space").Members[0]);
        }
    }
}
