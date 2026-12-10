using Anomaly.Client.Shared.Editor;
using Anomaly.Core.Tg;

namespace Anomaly.Server.Tests.Client.Editor;

/// <summary>The map editor's wear tool (docs/ai/specs/map-editor.md 5.28): tg's own worn types and helpers, each on the tiles it fits.</summary>
public sealed class MapWearTests
{
    private const string Area = " | /area/station/hallway";

    private static MapDocument Map()
    {
        MapDocument map = MapDocument.Create(5, 1, 1, "/turf/open/space/basic | /area/space");
        map.Edit("tiles", new[]
        {
            (1, 1, 1, map.Model("/turf/closed/wall" + Area)),
            (2, 1, 1, map.Model("/turf/closed/wall/r_wall" + Area)),
            (3, 1, 1, map.Model("/turf/closed/wall/mineral/gold" + Area)),
            (4, 1, 1, map.Model("/obj/machinery/light | /turf/open/floor/iron" + Area)),
            (5, 1, 1, map.Model(MapEdits.Plating + Area)),
        });
        return map;
    }

    private static readonly (int, int, int)[] Row = { (1, 1, 1), (2, 1, 1), (3, 1, 1), (4, 1, 1), (5, 1, 1) };

    [Fact]
    public void RustTakesThePlainAndTheReinforcedWallsAlone()
    {
        MapDocument map = Map();
        var worn = MapWear.Worn(map, Row, WearKind.Rust, 1, new Random(1));
        Assert.Equal(new[] { (1, "/turf/closed/wall/rust"), (2, "/turf/closed/wall/r_wall/rust") }, worn.Select(t => (t.X, MapEdits.TurfOf(t.Model))));
        Assert.Equal("/area/station/hallway", worn[0].Model.Members[^1].Path); // the area stays
    }

    [Fact]
    public void BrokenAndBurntPutTgsHelpersOnTheFloorsOnceAndDamagedPlatingTearsUpATiledFloor()
    {
        MapDocument map = Map();
        var broken = MapWear.Worn(map, Row, WearKind.Broken, 1, new Random(1));
        Assert.Equal(new[] { 4, 5 }, broken.Select(t => t.X));
        Assert.Contains(broken[0].Model.Members, m => m.Path == MapWear.BrokenHelper);
        Assert.Contains(broken[0].Model.Members, m => m.Path == "/obj/machinery/light"); // what stood there stays
        map.Edit("broken", broken);
        Assert.Empty(MapWear.Worn(map, Row, WearKind.Burnt, 1, new Random(1))); // (worn already)

        MapDocument fresh = Map();
        var torn = MapWear.Worn(fresh, Row, WearKind.Plating, 1, new Random(1));
        Assert.Single(torn); // the plating is plating already
        Assert.Equal(MapEdits.Plating, MapEdits.TurfOf(torn[0].Model));
        Assert.Contains(torn[0].Model.Members, m => m.Path.StartsWith("/obj/structure/broken_flooring/", StringComparison.Ordinal));
    }

    [Fact]
    public void TheShareIsTheChanceOfEachTile()
    {
        MapDocument map = MapDocument.Create(100, 100, 1, "/turf/closed/wall" + Area);
        var cells = from x in Enumerable.Range(1, 100) from y in Enumerable.Range(1, 100) select (x, y, 1);
        int worn = MapWear.Worn(map, cells, WearKind.Rust, 0.3, new Random(7)).Count;
        Assert.InRange(worn, 2700, 3300);
    }
}
