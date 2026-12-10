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

    /// <summary>The wear taken away: the helpers and the broken tiling gone, a rusted wall the plain one.</summary>
    Repair,

    /// <summary>tg's cleanables (dirt, blood, oil, vomit, glass, debris) taken away.</summary>
    Clean,

    /// <summary>
    /// The next look of what is on the tile: a cleanable's next random state (fixed so it no longer changes each load), a broken or burnt
    /// floor's next state, a piece of broken tiling's next piece or side.
    /// </summary>
    NextLook,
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
    public static readonly string[] Names = { "Rust", "Broken floor", "Burnt floor", "Damaged plating", "Repair", "Clean", "Next look" };

    /// <summary>
    /// The tiles of <paramref name="cells"/> worn: each is worn with the chance <paramref name="share"/> (0 to 1) when the kind fits it (rust on a
    /// plain or reinforced wall, the rest on a floor; a tile worn so already gets its next look); the others are left out. One rng draw a tile, in order.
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

    /// <summary>
    /// A tile worn by the kind; the tile itself when the kind does not fit it. A tile worn so already gets the next look: the floor's next
    /// broken or burnt state, the next piece of broken tiling or its next side. <see cref="WearKind.Repair"/> takes the wear away.
    /// </summary>
    public static MapModel Wear(MapDocument map, MapModel tile, WearKind kind, Random rng)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(tile);
        ArgumentNullException.ThrowIfNull(rng);
        string turf = MapEdits.TurfOf(tile);
        if (turf == null)
            return tile;
        if (kind == WearKind.Repair)
            return Repaired(map, tile, turf);
        if (kind == WearKind.Clean)
        {
            List<MapMember> kept = tile.Members.Where(m => !IsCleanable(m.Path)).ToList();
            return kept.Count == tile.Members.Count ? tile : map.Model(kept);
        }
        if (kind == WearKind.NextLook)
            return NextLook(map, tile, rng);
        if (kind == WearKind.Rust)
        {
            int at = Array.FindIndex(Rusting, r => r.Wall == turf);
            return at < 0 ? tile : MapEdits.Replace(map, tile, tile.Members.Last(m => m.Path == turf), new MapMember(Rusting[at].Rusted, null));
        }
        if (!turf.StartsWith("/turf/open/floor/", StringComparison.Ordinal))
            return tile;
        List<MapMember> members = tile.Members.ToList();
        if (kind is WearKind.Broken or WearKind.Burnt)
        {
            string helper = kind == WearKind.Broken ? BrokenHelper : BurntHelper;
            int looks = kind == WearKind.Broken ? BrokenLooks : BurntLooks;
            int had = members.FindIndex(m => m.Path == helper);
            int pick = had < 0 ? rng.Next(looks) + 1 : (int)PickOf(members[had]) % looks + 1;
            members.RemoveAll(m => m.Path is BrokenHelper or BurntHelper); // (tg draws the broken state over the burnt one: one of them a tile)
            return MapEdits.Place(map, map.Model(members), Member(map, helper + "{damage_pick = " + pick + "}"));
        }
        // damaged plating: 20 looks, five pieces each facing four ways
        int piece = members.FindIndex(m => IsPiece(m.Path));
        int look;
        if (piece >= 0)
        {
            int was = Array.IndexOf(Pieces, members[piece].Path) * Sides.Length + Array.IndexOf(Sides, (byte)DirOf(members[piece]));
            look = (Math.Max(was, -1) + 1) % (Pieces.Length * Sides.Length);
            members.RemoveAt(piece);
        }
        else if (IsPlating(turf))
            return tile;
        else
            look = rng.Next(Pieces.Length * Sides.Length);
        MapModel torn = MapEdits.Replace(map, map.Model(members), members.Last(m => m.Path == turf), new MapMember(MapEdits.Plating, null));
        byte dir = Sides[look % Sides.Length];
        return MapEdits.Place(map, torn, Member(map, Pieces[look / Sides.Length] + (dir == 2 ? string.Empty : "{dir = " + dir + "}")));
    }

    // shortcut: the looks cycled are iron's and plating's (5 broken states, 2 burnt); a wood floor's broken states 6 and 7 are not reached, the
    // world wraps a pick over a shorter list. Upgrade when the editor knows each floor's lists.
    private const int BrokenLooks = 5, BurntLooks = 2;

    // The wear taken away: no helpers, no broken tiling (its plating an iron floor again: tg's crowbar gives an iron tile back for it), a
    // rusted wall the plain one.
    private static MapModel Repaired(MapDocument map, MapModel tile, string turf)
    {
        List<MapMember> members = tile.Members.ToList();
        bool torn = members.Any(m => IsPiece(m.Path)) && IsPlating(turf);
        int removed = members.RemoveAll(m => m.Path is BrokenHelper or BurntHelper || IsPiece(m.Path));
        int rusted = Array.FindIndex(Rusting, r => r.Rusted == turf);
        if (removed == 0 && rusted < 0)
            return tile;
        MapModel left = map.Model(members);
        string to = rusted >= 0 ? Rusting[rusted].Wall : torn ? "/turf/open/floor/iron" : null;
        return to == null ? left : MapEdits.Replace(map, left, members.Last(m => m.Path == turf), new MapMember(to, null));
    }

    // The next look of each worn or dirty thing on the tile, by what it is; the tile itself when nothing on it has more than one look.
    private static MapModel NextLook(MapDocument map, MapModel tile, Random rng)
    {
        if (tile.Members.Any(m => m.Path == BrokenHelper))
            tile = Wear(map, tile, WearKind.Broken, rng);
        else if (tile.Members.Any(m => m.Path == BurntHelper))
            tile = Wear(map, tile, WearKind.Burnt, rng);
        if (tile.Members.Any(m => IsPiece(m.Path)))
            tile = Wear(map, tile, WearKind.Plating, rng);
        for (int i = 0; i < tile.Members.Count; i++)
        {
            MapMember member = tile.Members[i];
            string[] looks = IsCleanable(member.Path) ? LooksOf(member.Path) : Array.Empty<string>();
            if (looks.Length < 2)
                continue;
            // tg's cleanable picks one of random_icon_states at every Initialize; with the list null on the map the icon_state given stays
            bool fixedLook = member.Overrides?.Any(o => o.Var == "random_icon_states") == true;
            string now = fixedLook ? member.Overrides.FirstOrDefault(o => o.Var == "icon_state").Value?.Text : null;
            string next = looks[(Array.IndexOf(looks, now) + 1) % looks.Length];
            tile = MapEdits.SetVar(map, tile, i, "icon_state", "\"" + next + "\"");
            tile = MapEdits.SetVar(map, tile, i, "random_icon_states", "null");
        }
        return tile;
    }

    private static readonly Dictionary<string, string[]> Looks = new(StringComparer.Ordinal);

    // A cleanable type's random_icon_states, read from its class as TypeVars reads a type's values.
    private static string[] LooksOf(string path)
    {
        lock (Looks)
        {
            if (Looks.TryGetValue(path, out string[] known))
                return known;
            string[] looks = Array.Empty<string>();
            try
            {
                if (Anomaly.Core.DmShim.DmTypes.FromPath(path) is { IsAbstract: false } type)
                {
                    // the constructor gives a type's plain values; its list values come from dm_init_vars, which a new datum runs in a world
                    object instance = Activator.CreateInstance(type);
                    type.GetMethod("dm_init_vars", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                        ?.Invoke(instance, null);
                    if (type.GetField("random_icon_states")?.GetValue(instance) is Anomaly.Core.DmShim.DmList list)
                        looks = Enumerable.Range(1, (int)list.len).Select(i => list[i] as string).Where(s => s != null).Distinct().ToArray();
                }
            }
            catch (System.Reflection.TargetInvocationException)
            {
                // a class whose constructor needs a world: no looks known
            }
            return Looks[path] = looks;
        }
    }

    private static bool IsCleanable(string path) => path.StartsWith("/obj/effect/decal/cleanable/", StringComparison.Ordinal);

    private static bool IsPiece(string path) => path.StartsWith("/obj/structure/broken_flooring/", StringComparison.Ordinal);

    private static bool IsPlating(string turf) => turf == MapEdits.Plating || turf.StartsWith(MapEdits.Plating + "/", StringComparison.Ordinal);

    private static double PickOf(MapMember member) => member.Overrides?.FirstOrDefault(o => o.Var == "damage_pick").Value?.Number ?? 0;

    private static double DirOf(MapMember member) => member.Overrides?.FirstOrDefault(o => o.Var == "dir").Value?.Number ?? 2;

    // (a member is read by the format's own reader inside a whole tile)
    private static MapMember Member(MapDocument map, string text) => map.Model(text + " | " + MapEdits.Plating + " | /area/space").Members[0];
}
