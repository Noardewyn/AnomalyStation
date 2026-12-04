using Anomaly.Core.DmShim;

namespace Anomaly.Core.Tg;

// DEVIATION(DV395): the levels of a multi-z stack around a turf, for the blasts and pulls the port makes three-dimensional.

public static class LinkedLevels
{
    /// <summary>
    /// The level offsets (non-zero) of the levels linked to <paramref name="center"/>'s within <paramref name="range"/> of it, nearest first, up before down
    /// (tg's <c>GET_TURF_ABOVE</c> / <c>GET_TURF_BELOW</c>: a level not linked, or another map's, ends the walk).
    /// </summary>
    public static List<int> Around(turf center, int range)
    {
        var offsets = new List<int>();
        if (center == null || range <= 0)
            return offsets;
        turf up = center, down = center;
        for (int d = 1; d <= range; d++)
        {
            up = up == null ? null : GlobalProcs.GET_TURF_ABOVE(up) as turf;
            down = down == null ? null : GlobalProcs.GET_TURF_BELOW(down) as turf;
            if (up != null)
                offsets.Add(d);
            if (down != null)
                offsets.Add(-d);
            if (up == null && down == null)
                break;
        }
        return offsets;
    }

    // DEVIATION(DV925): a search that tg runs on its own level reaches the levels a tall room's open space joins to it.
    /// <summary>
    /// <paramref name="search"/> (tg's <c>view</c>, <c>range</c>, <c>urange</c>) from <paramref name="center"/>'s turf, then from the turfs of the same
    /// column joined to it by see-through open space (<c>istransparentturf</c>): down while the turf searched from is open space, up while the turf
    /// over it is. Its own level's results come first, each thing once.
    /// </summary>
    // shortcut: searches only from the center's own column, which covers a tall room whose whole upper level is open space; a level joined
    // through a single hole elsewhere is missed. Upgrade to a search from every joined turf in sight if a map needs that.
    public static DmList Through(atom center, Func<atom, DmList> search)
    {
        DmList found = search(center);
        turf here = GlobalProcs.get_turf(center);
        for (turf at = here; at != null && GlobalProcs.istransparentturf(at); )
            Add(found, at = GlobalProcs.GET_TURF_BELOW(at) as turf, search);
        for (turf at = GlobalProcs.GET_TURF_ABOVE(here) as turf; at != null && GlobalProcs.istransparentturf(at); at = GlobalProcs.GET_TURF_ABOVE(at) as turf)
            Add(found, at, search);
        return found;
    }

    private static void Add(DmList found, turf from, Func<atom, DmList> search)
    {
        if (from == null)
            return;
        foreach (object thing in Dm.each<object>(search(from)))
        {
            if (!Dm.@in(thing, found))
                found.Add(thing);
        }
    }
}
