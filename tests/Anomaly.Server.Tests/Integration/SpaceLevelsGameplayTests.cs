using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The space levels through the real server on MetaStation with a headless client: the round makes tg's seven space ruin levels and
/// the empty one, links them with the station level and seeds the ruins; Mina, thrown off the station's west edge, drifts across the
/// edge and comes out on the neighbouring level, and her client follows her there.
/// </summary>
public class SpaceLevelsGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [MetaServerFact]
    public void Thrown_off_the_west_edge_a_player_comes_out_on_the_neighbouring_space_level()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 13671, TimeoutSteps = 20000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder(), noInterest: true), strict: false);
        RealHeadlessWorld.Player mina = w.Join("Mina");
        var me = (mob_living_carbon_human)w.MobOf(mina);
        w.Run(2 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;

        // tg's levels: seven ruin levels and one empty one, crosslinked with the station
        (int ruinLevels, int spaceRuins, int west) = In(w, () =>
        {
            DmList ruins = SSmapping.levels_by_trait(ZTRAIT_SPACE_RUINS) as DmList;
            int seeded = Dm.each<obj_effect_landmark_ruin>(GLOB.ruin_landmarks).Count(l => l.ruin_template is datum_map_template_ruin_space);
            var station = (datum_space_level)SSmapping.z_list[1];
            return ((int)ruins.len, seeded, (int)((datum_space_level)station.neigbours[TEXT_WEST]).z_value);
        });
        output.WriteLine($"ruin levels {ruinLevels}, space ruins {spaceRuins}, west of the station: level {west}");
        Assert.Equal(7, ruinLevels);
        Assert.True(spaceRuins > 0, "the round seeds space ruins");
        Assert.NotEqual(1, west);

        // into space just inside the station level's west transition strip, then thrown west across it
        const int y = 128;
        In(w, () =>
        {
            Assert.IsAssignableFrom<turf_open_space>(locate(TRANSITIONEDGE + 4, y, 1));
            Waiting.NoSleep(me.forceMove(locate(TRANSITIONEDGE + 4, y, 1)));
            return 0;
        });
        w.Run(2 * Second);
        In(w, () =>
        {
            Waiting.Detach(me.throw_at(locate(1, y, 1), 10, 1));
            return 0;
        });
        // she comes out at tg's arrival column on the far side of the neighbouring level, and the throw goes on west there (tg's
        // thrownthing keeps its way across the level change)
        int arrivedX = 0;
        for (int t = 0; t < 4 * Second && arrivedX == 0; t++)
        {
            w.Run(1);
            arrivedX = In(w, () => (int)me.z == west ? (int)me.x : 0);
        }
        output.WriteLine("came out at x " + arrivedX);
        int arrival = In(w, () => (int)Dm.world.maxx - TRANSITIONEDGE - 1); // tg's x_pos_transition for the west side
        Assert.InRange(arrivedX, arrival - 2, arrival);
        w.Run(Second);
        (int x, int z) = In(w, () => ((int)me.x, (int)me.z));
        output.WriteLine($"Mina at {x},{z}");
        Assert.Equal(west, z);
        Assert.True(x < arrivedX, "the throw goes on west on the new level");

        // the client follows to the new level and has its turfs
        w.Run(Second);
        Assert.Equal(west, mina.Session.Prediction.Predicted.Z);
        Assert.NotNull(mina.Session.Replica.TurfTypeAt(x, y, west));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    // A player drifting west off the tall MetaStation's lower deck crosses the edge to the neighbouring level and keeps drifting there
    // (tg's smooth_move counts the level change as a move), and the client follows.
    [MetaServerFact]
    public void Drifting_off_the_west_edge_a_player_keeps_drifting_on_the_neighbouring_space_level()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 13671, TimeoutSteps = 20000 },
            MapJoinTests.MapConfig("metastation_tall", MetaServer.Folder(), noInterest: true), strict: false);
        RealHeadlessWorld.Player mina = w.Join("Mina");
        var me = (mob_living_carbon_human)w.MobOf(mina);
        w.Run(2 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;
        int west = In(w, () => (int)((datum_space_level)((datum_space_level)SSmapping.z_list[1]).neigbours[TEXT_WEST]).z_value);

        const int y = 128;
        In(w, () =>
        {
            Waiting.NoSleep(me.forceMove(locate(TRANSITIONEDGE + 6, y, 1)));
            return 0;
        });
        w.Run(Second);
        In(w, () =>
        {
            Waiting.Detach(me.newtonian_move(270));
            return 0;
        });
        int arrivedX = 0;
        for (int t = 0; t < 4 * Second && arrivedX == 0; t++)
        {
            w.Run(1);
            arrivedX = In(w, () => (int)me.z == west ? (int)me.x : 0);
        }
        output.WriteLine("came out at x " + arrivedX);
        Assert.NotEqual(0, arrivedX);
        w.Run(2 * Second);
        (int x, int z, bool drifting) = In(w, () => ((int)me.x, (int)me.z, me.drift_handler != null));
        output.WriteLine($"Mina at {x},{z}, drifting {drifting}");
        Assert.Equal(west, z);
        Assert.True(drifting && x < arrivedX, "the drift goes on west on the new level");
        Assert.Equal(west, mina.Session.Prediction.Predicted.Z);
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
