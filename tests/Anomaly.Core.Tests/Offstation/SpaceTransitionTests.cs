using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The space levels' linkages (`space_management/space_transition.dm`): a maze of crosslinked levels where every level has a
/// neighbour on each side and the links go both ways, a grid of gridlinked levels, and the transition turfs at a level's edge that
/// carry a mob to the neighbouring level's far side.
/// </summary>
public class SpaceTransitionTests
{
    private const int Side = 30;

    private static readonly string[] Dirs = { TEXT_NORTH, TEXT_SOUTH, TEXT_EAST, TEXT_WEST };

    private static string Opposite(string dir) => dir switch
    {
        TEXT_NORTH => TEXT_SOUTH,
        TEXT_SOUTH => TEXT_NORTH,
        TEXT_EAST => TEXT_WEST,
        _ => TEXT_EAST,
    };

    private static List<datum_space_level> Levels(AudioRoom r, params string[] linkages) => r.In(() =>
    {
        var levels = new List<datum_space_level>();
        SSmapping.z_list = Dm.list();
        for (int z = 1; z <= linkages.Length; z++)
        {
            DmList traits = linkages[z - 1] == null ? Dm.list() : Dm.list(Dm.kv(ZTRAIT_LINKAGE, linkages[z - 1]));
            var level = Dm.@new<datum_space_level>(z, "Level " + z, traits);
            SSmapping.z_list.Add(level);
            levels.Add(level);
        }
        Waiting.NoSleep(SSmapping.setup_map_transitions());
        return levels;
    });

    private static void AssertLinkedBothWays(AudioRoom r, List<datum_space_level> linked)
    {
        foreach (datum_space_level level in linked)
        {
            foreach (string dir in Dirs)
            {
                var neighbour = r.In(() => level.neigbours[dir] as datum_space_level);
                Assert.NotNull(neighbour);
                Assert.Contains(neighbour, linked);
                Assert.Same(level, r.In(() => neighbour.neigbours[Opposite(dir)]));
            }
        }
    }

    [Fact]
    public void Crosslinked_levels_each_get_a_neighbour_on_every_side_and_an_unlinked_level_none()
    {
        var r = new AudioRoom(Side, Side, seed: 81, levels: 5);
        var levels = Levels(r, CROSSLINKED, CROSSLINKED, CROSSLINKED, CROSSLINKED, null);
        AssertLinkedBothWays(r, levels.Take(4).ToList());
        Assert.Equal(0f, r.In(() => (float)levels[4].neigbours.len));

        // every crosslinked level is reachable from the first
        var seen = new HashSet<datum_space_level> { levels[0] };
        var queue = new Queue<datum_space_level>(seen);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            foreach (string dir in Dirs)
            {
                var next = r.In(() => (datum_space_level)at.neigbours[dir]);
                if (seen.Add(next))
                    queue.Enqueue(next);
            }
        }
        Assert.Equal(4, seen.Count);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Gridlinked_levels_make_a_grid_that_wraps_around()
    {
        var r = new AudioRoom(Side, Side, seed: 82, levels: 4);
        var levels = Levels(r, GRIDLINKED, GRIDLINKED, GRIDLINKED, GRIDLINKED);
        AssertLinkedBothWays(r, levels);
        // tg's 2 x 2 grid fills its 1-D index x first: level 2 at (2,1) is east of level 1, level 3 at (1,2) north of it
        Assert.Same(levels[2], r.In(() => levels[0].neigbours[TEXT_NORTH]));
        Assert.Same(levels[1], r.In(() => levels[0].neigbours[TEXT_EAST]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Walking_into_the_west_edge_comes_out_on_the_neighbours_east_side()
    {
        var r = new AudioRoom(Side, Side, seed: 83, levels: 2);
        var levels = Levels(r, CROSSLINKED, CROSSLINKED);
        var west = r.In(() => (datum_space_level)levels[0].neigbours[TEXT_WEST]);
        var edge = r.In(() => (turf_open)locate(3, 15, 1));
        Assert.Equal(Side - TRANSITIONEDGE - 1, Dm.num(edge.destination_x));
        Assert.Equal(15f, Dm.num(edge.destination_y));
        Assert.Equal(west.z_value, Dm.num(edge.destination_z));
        // the inner part of the level carries nothing
        Assert.Null(r.In(() => ((turf_open)locate(15, 15, 1)).destination_z));

        var item = r.In(() => Dm.@new<obj_item_wrench>(locate(12, 15, 1)));
        r.In(() => Waiting.NoSleep(item.forceMove(locate(3, 15, 1))));
        r.Step(2);
        Assert.Equal(west.z_value, (float)item.z);
        Assert.Equal(15f, (float)item.y);
        Assert.Equal((float)(Side - TRANSITIONEDGE - 1), (float)item.x);
        r.AssertNoRuntimes();
    }
}
