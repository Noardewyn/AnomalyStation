using Anomaly.Core.Motion;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 110: a growth MapGrid grows the map a client holds when the world grows in the round (tg's add_new_zlevel for an admin's
/// away mission, a map wider than the world): the held cells keep their state, the new ones come from the message, and nothing else the
/// replica holds is reset. MapGrown is raised with the next Delta, before its spawns.
/// </summary>
public class MapGrowthTests
{
    private const string Floor = "/turf/open/floor", Wall = "/turf/closed/wall", Rock = "/turf/open/indestructible", Space = "/turf/open/space";
    private static readonly LightState Cyan = new(3f, 1f, 0x7DE1E1FF, true, 360f, 0, 1f, 0f, 0f, 1);

    private static T RoundTrip<T>(T message, Func<T, byte[]> encode, ReplicaWorld into) where T : class
    {
        byte[] bytes = encode(message);
        Assert.True(into.TryApply(bytes, out _, out ProtocolError error), error.ToString());
        return message;
    }

    // 4 x 3 x 1: a wall at (1,1), floors elsewhere.
    private static MapGrid Station()
    {
        var grid = new MapGrid { Tick = 5, Width = 4, Height = 3, Levels = 1 };
        grid.TurfTypes.AddRange(new[] { Floor, Wall });
        grid.Runs.Add(new TurfRun(1, 1));
        grid.Runs.Add(new TurfRun(11, 0));
        grid.SolidBits = new byte[] { 1, 0 };
        grid.GasKinds.Add("plasma");
        return grid;
    }

    // The station's second level: rock, a wall at (2,2), plasma at (3,3), a lit tile at (4,1), a ceiling at (1,3).
    private static MapGrid SecondLevel(long tick)
    {
        var grid = new MapGrid { Tick = tick, Width = 4, Height = 3, Levels = 2, GrownFromWidth = 4, GrownFromHeight = 3, GrownFromLevels = 1 };
        grid.TurfTypes.AddRange(new[] { Floor, Wall, Rock });
        grid.Runs.Add(new TurfRun(5, 2));
        grid.Runs.Add(new TurfRun(1, 1));
        grid.Runs.Add(new TurfRun(6, 2));
        grid.SolidBits = new byte[] { 1 << 5, 0 };
        grid.AppearanceRuns.Add(new TurfRun(12, 3));
        grid.GasKinds.Add("plasma");
        grid.GasCells.Add(new CellGasChange(3, 3, 2, new[] { new GasLevel(1, 2) }));
        grid.TurfLights.Add(new TurfLightChange(4, 1, 2, false, Cyan));
        grid.Ceilings.Add(new CeilingChange(1, 3, 2, CeilingState.Of(CeilingState.Plating)));
        grid.NoParallaxLevels.Add(2);
        return grid;
    }

    [Fact]
    public void A_growth_MapGrid_round_trips_and_a_whole_map_has_no_grown_from_size()
    {
        MapGrid growth = SecondLevel(7);
        byte[] bytes = Codec.Encode(growth);
        Assert.True(Codec.TryDecode(bytes, out MapGrid decoded, out ProtocolError error), error.ToString());
        Assert.True(decoded.IsGrowth);
        Assert.Equal((4, 3, 1), (decoded.GrownFromWidth, decoded.GrownFromHeight, decoded.GrownFromLevels));
        Assert.Equal(12, decoded.SentCellCount);
        Assert.Equal(growth.Runs, decoded.Runs);
        Assert.Equal(growth.GasCells.Single().Gases, decoded.GasCells.Single().Gases);
        Assert.Equal(bytes, Codec.Encode(decoded));

        Assert.True(Codec.TryDecode(Codec.Encode(Station()), out MapGrid whole, out error), error.ToString());
        Assert.False(whole.IsGrowth);
        Assert.Equal(whole.CellCount, whole.SentCellCount);

        // a grown-from size that is not smaller than the map, or only partly set, is refused
        MapGrid bad = SecondLevel(7);
        bad.GrownFromLevels = 2;
        Assert.Throws<ProtocolException>(() => Codec.Encode(bad));
        bad = SecondLevel(7);
        bad.GrownFromWidth = 0;
        Assert.Throws<ProtocolException>(() => Codec.Encode(bad));
    }

    [Fact]
    public void A_new_level_reaches_the_replica_which_keeps_what_it_held_and_raises_the_growth_before_the_next_deltas_spawns()
    {
        var replica = new ReplicaWorld();
        RoundTrip(Station(), Codec.Encode, replica);
        var snapshot = new Snapshot { Tick = 5 };
        snapshot.Types.Add("/obj/item");
        RoundTrip(snapshot, Codec.Encode, replica);
        var held = new Delta { Tick = 6, FirstNewType = 1 };
        held.SolidChanged.Add(new CellSolidChange(2, 1, 1, true)); // a change the growth must not undo
        RoundTrip(held, Codec.Encode, replica);
        var order = new List<string>();
        MapGrowth? grown = null;
        replica.MapGrown += g => { grown = g; order.Add("grown"); };
        replica.Spawned += e => order.Add("spawned " + e.Id);

        RoundTrip(SecondLevel(7), Codec.Encode, replica);
        Assert.Empty(order); // raised with the Delta that follows
        Assert.Equal((4, 3, 2), (replica.Map.Width, replica.Map.Height, replica.Map.Levels));
        // the held level as it was, the Delta's change included
        Assert.Equal(Wall, replica.TurfTypeAt(1, 1, 1));
        Assert.Equal(Floor, replica.TurfTypeAt(4, 3, 1));
        Assert.True(replica.IsSolidServer(1, 1, 1));
        Assert.True(replica.IsSolidServer(2, 1, 1));
        Assert.False(replica.IsSolidServer(3, 1, 1));
        // the new level from the growth
        Assert.Equal(Rock, replica.TurfTypeAt(1, 1, 2));
        Assert.Equal(Wall, replica.TurfTypeAt(2, 2, 2));
        Assert.True(replica.IsSolidServer(2, 2, 2));
        Assert.False(replica.IsSolidServer(3, 2, 2));
        Assert.Equal(TableRef.Public(3), replica.TurfAppearance(1, 1, 2));
        Assert.Equal(new GasLevel(1, 2), Assert.Single(replica.GasAt(3, 3, 2)));
        Assert.Equal(Cyan, replica.TurfLightAt(4, 1, 2, false));
        Assert.True(replica.CeilingAt(1, 3, 2).Exists);
        Assert.True(replica.IsNoParallax(2));
        Assert.False(replica.IsNoParallax(1));
        Assert.Equal(new[] { Floor, Wall, Rock }, replica.TurfTypes);
        // the replica's map is the grown one, every cell as it holds it now
        Assert.Equal(24, replica.Map.ExpandCells().Length);
        Assert.True(replica.Map.IsSolid(2, 1, 1));

        // the tick's Delta: a thing on the new level and a cell change there
        var delta = new Delta { Tick = 7, FirstNewType = 1, FirstNewTurfType = 3 };
        delta.Spawned.Add(Msg.State(9, 0, 3, 2, 2));
        delta.TurfTypeChanged.Add(new CellTurfTypeChange(1, 1, 2, 0));
        RoundTrip(delta, Codec.Encode, replica);
        Assert.Equal(new[] { "grown", "spawned 9" }, order);
        Assert.Equal(new MapGrowth(4, 3, 1, 4, 3, 2), grown);
        Assert.Equal(Floor, replica.TurfTypeAt(1, 1, 2));
        Assert.True(replica.TryGet(9, out ReplicaEntity thing) && thing.State.Z == 2);
        Assert.Equal(1, replica.SnapshotsApplied); // no resynchronization
        Assert.False(replica.IsDesynced);
    }

    [Fact]
    public void A_wider_map_moves_the_held_cells_to_their_new_places()
    {
        var replica = new ReplicaWorld();
        var station = new MapGrid { Tick = 5, Width = 2, Height = 2, Levels = 1 };
        station.TurfTypes.AddRange(new[] { Floor, Wall });
        station.Runs.Add(new TurfRun(1, 1));
        station.Runs.Add(new TurfRun(3, 0));
        station.SolidBits = new byte[] { 1 };
        station.GasKinds.Add("plasma");
        station.GasCells.Add(new CellGasChange(2, 2, 1, new[] { new GasLevel(1, 3) }));
        RoundTrip(station, Codec.Encode, replica);
        RoundTrip(new Snapshot { Tick = 5 }, Codec.Encode, replica);

        // 2 x 2 x 1 to 3 x 2 x 2: the new column of level 1, then all of level 2 (8 cells), space
        var growth = new MapGrid { Tick = 6, Width = 3, Height = 2, Levels = 2, GrownFromWidth = 2, GrownFromHeight = 2, GrownFromLevels = 1 };
        growth.TurfTypes.AddRange(new[] { Floor, Wall, Space });
        growth.Runs.Add(new TurfRun(8, 2));
        growth.GasKinds.Add("plasma");
        RoundTrip(growth, Codec.Encode, replica);

        Assert.Equal(Wall, replica.TurfTypeAt(1, 1, 1));
        Assert.True(replica.IsSolidServer(1, 1, 1));
        Assert.Equal(Floor, replica.TurfTypeAt(2, 1, 1));
        Assert.Equal(Floor, replica.TurfTypeAt(2, 2, 1));
        Assert.Equal(Space, replica.TurfTypeAt(3, 1, 1));
        Assert.Equal(Space, replica.TurfTypeAt(3, 2, 1));
        Assert.Equal(Space, replica.TurfTypeAt(1, 1, 2));
        Assert.False(replica.IsSolidServer(3, 1, 1));
        Assert.Equal(new GasLevel(1, 3), Assert.Single(replica.GasAt(2, 2, 1)));
        Assert.Empty(replica.GasAt(3, 2, 1) ?? Array.Empty<GasLevel>());
    }

    [Fact]
    public void A_growth_of_a_size_the_replica_does_not_hold_or_naming_a_held_cell_is_a_desync()
    {
        var replica = new ReplicaWorld();
        RoundTrip(Station(), Codec.Encode, replica);
        RoundTrip(new Snapshot { Tick = 5 }, Codec.Encode, replica);
        MapGrid wrong = SecondLevel(6);
        wrong.Levels = 3;
        wrong.GrownFromLevels = 2;
        wrong.Runs.Clear();
        wrong.Runs.Add(new TurfRun(12, 2));
        wrong.SolidBits = Array.Empty<byte>();
        wrong.AppearanceRuns.Clear();
        wrong.GasCells.Clear();
        wrong.TurfLights.Clear();
        wrong.Ceilings.Clear();
        Assert.Throws<ProtocolException>(() => replica.Apply(wrong));

        MapGrid held = SecondLevel(6);
        held.GasCells.Add(new CellGasChange(1, 1, 1, new[] { new GasLevel(1, 1) }));
        Assert.Throws<ProtocolException>(() => replica.Apply(held));
        Assert.Equal(1, replica.Map.Levels); // a refused growth leaves the map as it was
    }

    [Fact]
    public void The_growth_helpers_lay_old_cells_out_for_the_new_size()
    {
        var growth = new MapGrowth(2, 2, 1, 3, 2, 2);
        Assert.True(growth.Relaid);
        Assert.Equal(new[] { 2, 5, 6, 7, 8, 9, 10, 11 }, growth.NewCells());
        Assert.Equal(new[] { 1, 2, -1, 3, 4, -1, -1, -1, -1, -1, -1, -1 }, growth.Relay(new[] { 1, 2, 3, 4 }, -1));
        Assert.Equal(4, growth.Relocate(3));
        byte[] bits = growth.RelayBits(new byte[] { 0b1001 });
        Assert.Equal(new byte[] { 0b10001, 0 }, bits);
        var keyed = new Dictionary<int, string> { [1] = "b", [2] = "c" };
        growth.Rekey(keyed);
        Assert.Equal("b", keyed[1]);
        Assert.Equal("c", keyed[3]);
        var levels = new MapGrowth(2, 2, 1, 2, 2, 3);
        Assert.False(levels.Relaid);
        Assert.Equal(new[] { 4, 5, 6, 7, 8, 9, 10, 11 }, levels.NewCells());
        Assert.True(levels.IsNew(1, 1, 2));
        Assert.False(levels.IsNew(2, 2, 1));
    }
}
