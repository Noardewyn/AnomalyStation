using Anomaly.Client.Shared.Icons;
using Anomaly.Core.Tg;

namespace Anomaly.Client.Shared.Editor;

/// <summary>
/// The member of a floor a click takes in the map editor (D440). tg makes a turf decal part of its floor at init
/// (decal.dm:82, the decal element on the turf), so a ray hits the floor and never the decal: a decal is taken where its
/// own picture covers the clicked pixel of the tile.
/// </summary>
public static class DecalPick
{
    /// <summary>tg's turf decals.</summary>
    public const string Root = "/obj/effect/turf_decal";

    public static bool IsDecal(string path) => path.StartsWith(Root, StringComparison.Ordinal);

    /// <summary>Whether a decal's picture has a drawn pixel at tg's icon pixel of the tile (1 to 32 from the west and from the south).</summary>
    public static bool Covers(Raster picture, int iconX, int iconY)
    {
        if (picture == null)
            return false;
        int column = iconX - 1, row = picture.Height - iconY;
        if (column < 0 || row < 0 || column >= picture.Width || row >= picture.Height)
            return false;
        return picture.Pixels[(row * picture.Width + column) * 4 + 3] > 0;
    }

    /// <summary>
    /// The member a click on a floor takes, or -1 with neither a turf nor a decal. The order is: the decals that cover the
    /// point (the one drawn on top first: a later member is drawn over an earlier one), the top turf, then the tile's other
    /// decals and turfs. A click again on the same point goes to the next of that order: <paramref name="selected"/> is one
    /// of the decals that cover it, or the turf where none does (the turf of a bare point goes on to the decals hidden or
    /// too small to hit). A turf selected elsewhere on the tile does not count: a click on a decal takes the decal.
    /// </summary>
    /// <param name="pictureOf">A decal's picture as the floor draws it (its icon state in its dir), null while it is not loaded.</param>
    public static int Pick(IReadOnlyList<MapMember> members, Func<MapMember, Raster> pictureOf, int iconX, int iconY, int? selected)
    {
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(pictureOf);
        var order = new List<int>();
        // shortcut: the decals are ordered by their place on the tile, not by their layer; tg's decals share one layer but for a few
        for (int i = members.Count - 1; i >= 0; i--)
        {
            if (IsDecal(members[i].Path) && Covers(pictureOf(members[i]), iconX, iconY))
                order.Add(i);
        }
        int topTurf = -1;
        for (int i = members.Count - 1; i >= 0 && topTurf < 0; i--)
        {
            if (MapEdits.IsTurf(members[i].Path))
                topTurf = i;
        }
        int under = order.Count == 0 && topTurf >= 0 ? 1 : order.Count;
        if (topTurf >= 0)
            order.Add(topTurf);
        for (int i = 0; i < members.Count; i++)
        {
            if (IsDecal(members[i].Path) && !order.Contains(i))
                order.Add(i);
        }
        for (int i = 0; i < members.Count; i++)
        {
            if (MapEdits.IsTurf(members[i].Path) && !order.Contains(i))
                order.Add(i);
        }
        if (order.Count == 0)
            return -1;
        int at = selected is { } now ? order.IndexOf(now) : -1;
        return at >= 0 && at < under ? order[(at + 1) % order.Count] : order[0];
    }
}
