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
        var burnt = MapWear.Worn(map, Row, WearKind.Burnt, 1, new Random(1)); // one of them a tile: burnt takes broken's place
        Assert.All(burnt, t => Assert.DoesNotContain(t.Model.Members, m => m.Path == MapWear.BrokenHelper));

        MapDocument fresh = Map();
        var torn = MapWear.Worn(fresh, Row, WearKind.Plating, 1, new Random(1));
        Assert.Single(torn); // the plating is plating already
        Assert.Equal(MapEdits.Plating, MapEdits.TurfOf(torn[0].Model));
        Assert.Contains(torn[0].Model.Members, m => m.Path.StartsWith("/obj/structure/broken_flooring/", StringComparison.Ordinal));
    }

    [Fact]
    public void WearingAWornTileAgainGivesItsNextLookAndRepairTakesTheWearAway()
    {
        MapDocument map = Map();
        static double Pick(MapModel tile) => tile.Members.First(m => m.Path == MapWear.BrokenHelper).Overrides.First(o => o.Var == "damage_pick").Value.Number;
        map.Edit("broken", MapWear.Worn(map, Row, WearKind.Broken, 1, new Random(1)));
        double first = Pick(map[4, 1, 1]);
        Assert.Empty(MapWear.Worn(map, Row, WearKind.Broken, 1, new Random(1), reroll: false)); // a worn tile is left as it is
        map.Edit("again", MapWear.Worn(map, Row, WearKind.Broken, 1, new Random(1)));
        Assert.NotEqual(first, Pick(map[4, 1, 1])); // another look, by chance
        Assert.Single(map[4, 1, 1].Members, m => m.Path == MapWear.BrokenHelper);
        double second = Pick(map[4, 1, 1]);
        map.Edit("next", MapWear.Worn(map, Row, WearKind.NextLook, 1, new Random(1)));
        Assert.Equal(second % 5 + 1, Pick(map[4, 1, 1])); // the next look, in order

        map.Edit("rust", MapWear.Worn(map, Row, WearKind.Rust, 1, new Random(1)));
        map.Edit("repair", MapWear.Worn(map, Row, WearKind.Repair, 1, new Random(1)));
        Assert.Equal("/turf/closed/wall", MapEdits.TurfOf(map[1, 1, 1]));
        Assert.Equal("/turf/closed/wall/r_wall", MapEdits.TurfOf(map[2, 1, 1]));
        Assert.Equal(new[] { "/obj/machinery/light", "/turf/open/floor/iron", "/area/station/hallway" }, map[4, 1, 1].Members.Select(m => m.Path));

        MapDocument torn = Map();
        torn.Edit("plating", MapWear.Worn(torn, Row, WearKind.Plating, 1, new Random(1)));
        MapMember piece = torn[4, 1, 1].Members.First(m => m.Path.StartsWith("/obj/structure/broken_flooring/", StringComparison.Ordinal));
        torn.Edit("again", MapWear.Worn(torn, Row, WearKind.Plating, 1, new Random(1)));
        Assert.NotEqual(MapDocument.TextOf(new[] { piece }), MapDocument.TextOf(new[] { torn[4, 1, 1].Members.First(m => m.Path.StartsWith("/obj/structure/broken_flooring/", StringComparison.Ordinal)) }));
        torn.Edit("repair", MapWear.Worn(torn, Row, WearKind.Repair, 1, new Random(1)));
        Assert.Equal("/turf/open/floor/iron", MapEdits.TurfOf(torn[4, 1, 1])); // tg's crowbar gives an iron tile back
        Assert.Equal(MapEdits.Plating, MapEdits.TurfOf(torn[5, 1, 1])); // plating with nothing on it stays
    }

    [Fact]
    public void NextLookFixesAGrimesLookAndCleanTakesTheGrimeAway()
    {
        MapDocument map = Map();
        map.Edit("glass", new[] { (4, 1, 1, map.Model("/obj/effect/decal/cleanable/blood/old | /turf/open/floor/iron" + Area)) });
        var cell = new[] { (4, 1, 1) };
        map.Edit("look", MapWear.Worn(map, cell, WearKind.NextLook, 1, new Random(1)));
        MapMember blood = map[4, 1, 1].Members[0];
        Assert.Contains(blood.Overrides, o => o.Var == "random_icon_states" && o.Value.Kind == MapValueKind.Null);
        string first = blood.Overrides.First(o => o.Var == "icon_state").Value.Text;
        map.Edit("look", MapWear.Worn(map, cell, WearKind.NextLook, 1, new Random(1)));
        Assert.NotEqual(first, map[4, 1, 1].Members[0].Overrides.First(o => o.Var == "icon_state").Value.Text);

        map.Edit("clean", MapWear.Worn(map, cell, WearKind.Clean, 1, new Random(1)));
        Assert.Equal(new[] { "/turf/open/floor/iron", "/area/station/hallway" }, map[4, 1, 1].Members.Select(m => m.Path));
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
