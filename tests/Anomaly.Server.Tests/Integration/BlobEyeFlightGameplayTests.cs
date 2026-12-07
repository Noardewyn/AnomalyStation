using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV917: the blob overmind's eye flown through the real server from its player's movement frames. Only tg's own Move rule
/// (overmind.dm:382) stops it: unplaced it flies through closed airlocks, windows and walls and is kept off the shuttles and groundless
/// turfs; placed it stays within a tile of a blob. Where Move refuses a crossing the eye is held at that border, without a step back, and
/// slides along it (the toy room's tests); on MetaStation it crosses the station's own airlocks, windows and walls.
/// </summary>
public class BlobEyeFlightGameplayTests
{
    private const int Second = 20;

    private readonly ITestOutputHelper _output;

    public BlobEyeFlightGameplayTests(ITestOutputHelper output) => _output = output;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action f)
    {
        using (w.World.Enter())
            f();
    }

    // Godot's yaw for a way (east, north): east is -sin(yaw), north cos(yaw)
    private static double YawOf(double east, double north) => Math.Atan2(-east, north);

    // The player's body becomes an overmind on (x, y) (the ruleset's mind transfer), whose eye the server flies.
    private static mob_eye_blob Overmind(RealHeadlessWorld w, RealHeadlessWorld.Player p, int x, int y)
    {
        mob_living body = w.MobOf(p);
        mob_eye_blob om = In(w, () => Dm.@new<mob_eye_blob>(locate(x, y, 1), 60f));
        Do(w, () => Waiting.Detach(body.mind.transfer_to(om)));
        w.Run(Second / 2);
        Assert.Equal(om.dm_id, p.Session.Replica.OwnEntity);
        Assert.True(LocomotionSeam.ServerFlown(w.World, om.dm_id), "the server flies the overmind's eye");
        return om;
    }

    // Flies the eye with the keys held along the way for the ticks given: each tick's capsule state and the eye's tile.
    private static List<(MotionState State, int X, int Y)> Fly(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob_eye_blob om, double east, double north, int ticks)
    {
        var flown = new List<(MotionState, int, int)>();
        p.Yaw = YawOf(east, north);
        p.Keys = MoveKeys.Forward;
        w.Run(ticks, tick =>
        {
            Assert.True(LocomotionSeam.TryGetState(w.World, om.dm_id, out MotionState s, out _));
            flown.Add((s, In(w, () => (int)om.x), In(w, () => (int)om.y)));
        });
        p.Keys = MoveKeys.None;
        w.Run(3);
        return flown;
    }

    [Fact]
    public void An_unplaced_eye_pushed_into_a_shuttle_is_held_at_its_border_without_a_step_back_and_slides_along_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9171, TimeoutSteps = 4000 }, strict: false);
        RealHeadlessWorld.Player p = w.Join("Blob");
        w.Run(Second);
        // a shuttle's deck from x 14 on: tg's Move keeps an unplaced eye off it (overmind.dm:390)
        Do(w, () =>
        {
            var shuttle = Dm.@new<area_shuttle_supply>();
            for (int x = 14; x <= 18; x++)
                for (int y = 2; y <= 21; y++)
                    if (locate(x, y, 1) is turf deck)
                        deck.change_area((area)deck.loc, shuttle);
        });
        mob_eye_blob om = Overmind(w, p, 11, 5);
        // mostly into the deck (east), a little along it (north): 60 degrees from the border
        List<(MotionState State, int X, int Y)> flown = Fly(w, p, om, Math.Sin(Math.PI / 3), Math.Cos(Math.PI / 3), 2 * Second);
        _output.WriteLine("the eye's tiles: " + string.Join(" ", flown.Select(f => $"({f.X},{f.Y})")));
        Assert.All(flown, f => Assert.True(f.X <= 13, $"the eye got onto the shuttle at ({f.X},{f.Y})"));
        Assert.Equal(13, In(w, () => (int)om.x));
        // along the border it went on: 2 s at the ghost's speed is 14 tiles, half of them along it
        Assert.True(In(w, () => (int)om.y) >= 5 + 5, $"the eye slid along the border to y {In(w, () => om.y)}");
        // held at the border, never stepped back from it while pushed into it
        int border = 13 * MotionMath.SubunitsPerTile + MotionMath.SubunitsPerTile / 2 - 1;
        for (int i = 1; i < flown.Count; i++)
            Assert.True(flown[i].State.X >= flown[i - 1].State.X, $"tick {i}: the capsule stepped back from {flown[i - 1].State.X} to {flown[i].State.X}");
        Assert.Equal(border, flown[^1].State.X);
    }

    [Fact]
    public void A_placed_eye_slides_along_the_blob_to_the_last_tile_tgs_rule_allows_and_stays_there()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9172, TimeoutSteps = 4000 }, strict: false);
        RealHeadlessWorld.Player p = w.Join("Blob");
        w.Run(Second);
        mob_eye_blob om = Overmind(w, p, 4, 11);
        // a row of blob from (4, 10) to (10, 10); placed, the eye keeps within a tile of a blob (OVERMIND_MAX_CAMERA_STRAY, 3x3)
        Do(w, () =>
        {
            for (int x = 4; x <= 10; x++)
                Dm.@new<obj_structure_blob_normal>(locate(x, 10, 1), om);
            om.placed = Dm.TRUE;
        });
        w.Run(2);
        bool ByABlob(int x, int y) => In(w, () => Dm.locate<obj_structure_blob>(range(OVERMIND_MAX_CAMERA_STRAY, locate(x, y, 1))) != null);
        // mostly away from the row (north), a little along it (east): 60 degrees from the edge
        List<(MotionState State, int X, int Y)> flown = Fly(w, p, om, Math.Cos(Math.PI / 3), Math.Sin(Math.PI / 3), 3 * Second);
        _output.WriteLine("the eye's tiles: " + string.Join(" ", flown.Select(f => $"({f.X},{f.Y})")));
        Assert.All(flown, f => Assert.True(ByABlob(f.X, f.Y), $"the eye strayed from the blob to ({f.X},{f.Y})"));
        // it slid along the row's edge to its far corner, the last tile tg's Move allows that way
        Assert.Equal((11, 11), In(w, () => ((int)om.x, (int)om.y)));
        for (int i = 1; i < flown.Count; i++)
            Assert.True(flown[i].State.Y >= flown[i - 1].State.Y, $"tick {i}: the capsule stepped back from {flown[i - 1].State.Y} to {flown[i].State.Y}");
        // pushed on, it stays where tg's rule holds it, still
        List<(MotionState State, int X, int Y)> pushed = Fly(w, p, om, Math.Cos(Math.PI / 3), Math.Sin(Math.PI / 3), Second);
        Assert.All(pushed, f => Assert.Equal((11, 11), (f.X, f.Y)));
        Assert.Single(pushed.Select(f => (f.State.X, f.State.Y)).Distinct());
        // and back along the row it flies to its other end
        Fly(w, p, om, -1, 0, 2 * Second);
        Assert.Equal((3, 11), In(w, () => ((int)om.x, (int)om.y)));
    }

    // The capsule is on its mob's tile at every tick's end.
    private static void AssertOnItsTile(List<(MotionState State, int X, int Y)> flown)
        => Assert.All(flown, f => Assert.True((MotionMath.TileOf(f.State.X), MotionMath.TileOf(f.State.Y)) == (f.X, f.Y),
            $"the capsule at ({f.State.X},{f.State.Y}) is off its mob's tile ({f.X},{f.Y})"));

    [Fact]
    public void A_placed_eye_crosses_a_diagonal_pinch_between_two_blobs_as_tgs_diagonal_move_does()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9173, TimeoutSteps = 4000 }, strict: false);
        RealHeadlessWorld.Player p = w.Join("Blob");
        w.Run(Second);
        mob_eye_blob om = Overmind(w, p, 5, 11);
        // two blobs touching at a corner only: from (5, 11) north (5, 12) and east (6, 11) are two tiles from both, the corner (6, 12) one
        Do(w, () =>
        {
            Dm.@new<obj_structure_blob_normal>(locate(4, 10, 1), om);
            Dm.@new<obj_structure_blob_normal>(locate(7, 13, 1), om);
            om.placed = Dm.TRUE;
        });
        w.Run(2);
        bool ByABlob(int x, int y) => In(w, () => Dm.locate<obj_structure_blob>(range(OVERMIND_MAX_CAMERA_STRAY, locate(x, y, 1))) != null);
        Assert.False(ByABlob(5, 12) || ByABlob(6, 11));
        List<(MotionState State, int X, int Y)> flown = Fly(w, p, om, Math.Sqrt(0.5), Math.Sqrt(0.5), Second);
        _output.WriteLine("the eye's tiles: " + string.Join(" ", flown.Select(f => $"({f.X},{f.Y})")));
        Assert.Contains(flown, f => (f.X, f.Y) == (6, 12));
        Assert.All(flown, f => Assert.True(ByABlob(f.X, f.Y), $"the eye strayed from the blob to ({f.X},{f.Y})"));
        AssertOnItsTile(flown);
        Assert.True(In(w, () => (int)om.x) >= 7, $"the eye went on past the pinch, at ({In(w, () => om.x)},{In(w, () => om.y)})");
    }

    [Fact]
    public void An_unplaced_eye_crosses_a_diagonal_gap_between_two_shuttle_tiles_as_tgs_diagonal_move_does()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9174, TimeoutSteps = 4000 }, strict: false);
        RealHeadlessWorld.Player p = w.Join("Blob");
        w.Run(Second);
        Do(w, () =>
        {
            var shuttle = Dm.@new<area_shuttle_supply>();
            foreach ((int x, int y) in new[] { (14, 9), (13, 10) })
                locate(x, y, 1).change_area((area)locate(x, y, 1).loc, shuttle);
        });
        mob_eye_blob om = Overmind(w, p, 13, 9);
        List<(MotionState State, int X, int Y)> flown = Fly(w, p, om, Math.Sqrt(0.5), Math.Sqrt(0.5), Second);
        _output.WriteLine("the eye's tiles: " + string.Join(" ", flown.Select(f => $"({f.X},{f.Y})")));
        Assert.Contains(flown, f => (f.X, f.Y) == (14, 10));
        Assert.DoesNotContain(flown, f => (f.X, f.Y) == (14, 9) || (f.X, f.Y) == (13, 10));
        AssertOnItsTile(flown);
        Assert.True(In(w, () => (int)om.x) >= 15, $"the eye went on past the gap, at ({In(w, () => om.x)},{In(w, () => om.y)})");
    }

    // A free floor tile off the shuttles: no wall, nothing dense, no blob.
    private static bool Clear(turf t) => t is turf_open_floor && !Dm.truthy(t.density) && get_area(t) is not area_shuttle
        && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) || a is obj_structure_blob);

    [MetaServerFact]
    public void On_MetaStation_an_unplaced_eye_flies_through_a_closed_airlock_a_window_and_a_wall_and_a_placed_one_only_tgs_rule_holds()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 917, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player blob = w.Join("Blob");
        mob_living body = w.MobOf(blob);
        w.Run(4 * Second);
        Do(w, () => body.ghostize(Dm.FALSE));
        w.Run(Second);
        mob ghost = In(w, () => Dm.each<mob_dead_observer>(Dm.world).Single(g => g.client != null && g.ckey == "blob"));
        datum_dynamic_ruleset_midround_from_ghosts_blob ruleset = In(w, () => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_blob>());
        Do(w, () => Waiting.Detach(ruleset.prepare_for_role(ruleset.get_candidate_mind(ghost) as datum_mind)));
        w.Run(2 * Second);
        mob_eye_blob om = In(w, () => Dm.each<mob_eye_blob>(GLOB.overminds).Single());
        Assert.True(LocomotionSeam.ServerFlown(w.World, om.dm_id));

        (float Dir, double East, double North)[] ways = { (Dm.NORTH, 0, 1), (Dm.SOUTH, 0, -1), (Dm.EAST, 1, 0), (Dm.WEST, -1, 0) };
        (string Name, Func<turf, bool> Is)[] kinds =
        {
            ("a closed airlock", t => Dm.each<obj_machinery_door_airlock>(t.contents).Any(d => Dm.truthy(d.density))),
            ("a window", t => Dm.each<obj_structure_window>(t.contents).Any(d => Dm.truthy(d.density))),
            ("a wall", t => t is turf_closed_wall),
        };
        foreach ((string name, Func<turf, bool> isKind) in kinds)
        {
            // a clear tile, the thing, then two clear tiles beyond it on a line
            (turf From, turf Thing, (float Dir, double East, double North) Way) pick = In(w, () =>
            {
                foreach (turf thing in Dm.each<turf>(Dm.world).Where(isKind).OrderBy(t => t.dm_id))
                    foreach (var way in ways)
                        if (get_step(thing, Dm.turn(way.Dir, 180)) is turf a && Clear(a) && get_step(thing, way.Dir) is turf c && Clear(c) && get_step(c, way.Dir) is turf d && Clear(d))
                            return (a, thing, way);
                return default;
            });
            Assert.True(pick.From != null, "MetaStation has " + name + " between floors");
            Do(w, () => Waiting.NoSleep(om.forceMove(pick.From)));
            w.Run(2);
            (int tx, int ty) = In(w, () => ((int)pick.Thing.x, (int)pick.Thing.y));
            List<(MotionState State, int X, int Y)> flown = Fly(w, blob, om, pick.Way.East, pick.Way.North, 9);
            _output.WriteLine($"through {name} at ({tx},{ty}): " + string.Join(" ", flown.Select(f => $"({f.X},{f.Y})")));
            Assert.Contains(flown, f => (f.X, f.Y) == (tx, ty));
            turf beyond = In(w, () => get_step(get_step(pick.Thing, pick.Way.Dir), pick.Way.Dir) as turf);
            Assert.True(In(w, () => get_dist(om, pick.From)) >= 3, $"the eye flew through {name}, at ({In(w, () => om.x)},{In(w, () => om.y)})");
            Assert.True(In(w, () => get_dist(om, beyond)) <= 1);
        }

        // Placed (its core on a free floor), the eye goes as far as tg's rule lets it each way, and no further. The core is kept from pulsing,
        // so the blob does not grow while the eye flies.
        turf site = In(w, () => Dm.each<turf>(Dm.world).Where(t => (int)t.z == (int)om.z && Clear(t) && Dm.each<turf>(range(2, t)).Count(Clear) >= 25)
            .OrderBy(t => t.dm_id).First());
        Do(w, () =>
        {
            Waiting.NoSleep(om.forceMove(site));
            Waiting.NoSleep(om.place_blob_core(BLOB_FORCE_PLACEMENT, Dm.TRUE));
            STOP_PROCESSING(SSobj, om.blob_core);
        });
        w.Run(2);
        obj_structure_blob_special_core core = In(w, () => om.blob_core);
        Assert.NotNull(core);
        int cz = In(w, () => (int)core.z);
        bool ByABlob(int x, int y) => In(w, () => Dm.locate<obj_structure_blob>(range(OVERMIND_MAX_CAMERA_STRAY, locate(x, y, cz))) != null);
        foreach ((double east, double north) in ways.Select(v => (v.East, v.North)).Concat(new[] { (0.5, Math.Sqrt(3) / 2), (-Math.Sqrt(3) / 2, -0.5) }))
        {
            Do(w, () => Waiting.NoSleep(om.forceMove(core.loc as atom)));
            w.Run(2);
            List<(MotionState State, int X, int Y)> flown = Fly(w, blob, om, east, north, Second);
            Assert.All(flown, f => Assert.True(ByABlob(f.X, f.Y), $"the eye strayed from the blob to ({f.X},{f.Y})"));
            // where it stopped, each way it was going leaves the blob's reach: only tg's rule held it
            (int ex, int ey) = In(w, () => ((int)om.x, (int)om.y));
            int sx = Math.Sign(Math.Round(east, 3)), sy = Math.Sign(Math.Round(north, 3));
            Assert.True(In(w, () => Math.Max(Math.Abs(ex - (int)core.x), Math.Abs(ey - (int)core.y))) >= 1, $"the eye left the core's tile going ({east:0.00},{north:0.00})");
            if (sx != 0)
                Assert.False(ByABlob(ex + sx, ey), $"the eye stopped at ({ex},{ey}) going ({east:0.00},{north:0.00}), short of what tg's rule allows");
            if (sy != 0)
                Assert.False(ByABlob(ex, ey + sy), $"the eye stopped at ({ex},{ey}) going ({east:0.00},{north:0.00}), short of what tg's rule allows");
        }
    }
}
