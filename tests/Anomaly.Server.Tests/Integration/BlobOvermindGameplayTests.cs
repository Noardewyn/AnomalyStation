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
/// The blob B3 (docs/ai/specs/blob.md section 4) through the real server on MetaStation. A ghost volunteers and the live "Blob" ruleset
/// makes him its overmind at a blobstart: his client gets the overmind's HUD and info window, and the server flies his eye (DV917: a
/// capsule at the ghost's speed, not predicted by his client, each crossing tg's Move). He places his core with the HUD's button, expands
/// the blob with a click, makes a strong blob with a Ctrl click and a node with the HUD's button on the eye's tile; once placed his eye
/// cannot stray more than a tile from the blob. A crewman in view sees the strong blob and the node, but not the overmind.
/// </summary>
public class BlobOvermindGameplayTests
{
    private const int Second = 20;

    private readonly ITestOutputHelper _output;

    public BlobOvermindGameplayTests(ITestOutputHelper output) => _output = output;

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

    // A free floor tile: no wall, nothing dense, no blob.
    private static bool Clear(turf t) => t is turf_open_floor && !Dm.truthy(t.density)
        && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) || a is obj_structure_blob);

    private static bool SeesType(ReplicaWorld replica, string typePath) => replica.Entities.Any(e => e.TypePath == typePath);

    [MetaServerFact]
    public void On_MetaStation_an_overmind_places_its_core_expands_builds_a_strong_blob_and_a_node_and_a_crewman_sees_them()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 917, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player crew = w.Join("Crew");
        RealHeadlessWorld.Player blob = w.Join("Blob");
        var crewman = (mob_living_carbon_human)w.MobOf(crew);
        mob_living body = w.MobOf(blob);
        var chat = new List<string>();
        blob.Client.ServerTextReceived += t => chat.Add(t.Html);
        w.Run(4 * Second);
        // Meta's boot reaches code of later milestones (strict: false); from here on every runtime is kept
        var runtimes = new List<Exception>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e); previous?.Invoke(e); };

        // The volunteer is a ghost; the ruleset makes its body (an overmind at a blobstart) and gives it his mind.
        Do(w, () => body.ghostize(Dm.FALSE));
        w.Run(Second);
        mob ghost = In(w, () => Dm.each<mob_dead_observer>(Dm.world).Single(g => g.client != null && g.ckey == "blob"));
        datum_dynamic_ruleset_midround_from_ghosts_blob ruleset = In(w, () => Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_blob>());
        Do(w, () => Waiting.Detach(ruleset.prepare_for_role(ruleset.get_candidate_mind(ghost) as datum_mind)));
        w.Run(2 * Second);
        mob_eye_blob om = In(w, () => Dm.each<mob_eye_blob>(GLOB.overminds).Single());
        Assert.True(In(w, () => Dm.@in(get_turf(om), GLOB.blobstart)), "the overmind starts at a blobstart");
        Assert.Equal(om.dm_id, blob.Session.Replica.OwnEntity);
        Assert.True(In(w, () => om.mind.has_antag_datum(typeof(datum_antagonist_blob)) != null));
        Assert.Contains(chat, t => t.Contains("You are the overmind!", StringComparison.Ordinal));

        // his client: the overmind's own mob, its info window, its HUD with the power readout
        ReplicaWorld sees = blob.Session.Replica;
        Assert.True(blob.Session.Overmind, "the client knows its mob is the overmind");
        Assert.NotNull(sees.UiWindows.Values.SingleOrDefault(v => v.Interface == "AntagInfoBlob"));
        long ScreenOf<T>() where T : atom_movable_screen => In(w, () => Dm.each<T>(om.client.screen).Single().dm_id);
        foreach (long id in new[] { ScreenOf<atom_movable_screen_blob_jump_to_core>(), ScreenOf<atom_movable_screen_blob_node_blob>(), ScreenOf<atom_movable_screen_blob_relocate_core>(),
            ScreenOf<atom_movable_screen_blob_readapt_strain>(), ScreenOf<atom_movable_screen_blob_blob_power>() })
            Assert.True(sees.Screen.ContainsKey(id), "the client has the HUD's screen object " + id);
        bool PowerShows(string number) => sees.Screen.TryGetValue(ScreenOf<atom_movable_screen_blob_blob_power>(), out ScreenEntry power)
            && sees.TryGetAppearance(power.Appearance, out AppearanceEntry look) && !look.Maptext.IsNone && sees.ResolveString(look.Maptext).Contains(">" + number + "<", StringComparison.Ordinal);
        Assert.True(PowerShows("60"), "the power readout shows 60");

        // DV917: the server flies his eye; its client does not predict it (the private block has no capsule)
        Assert.True(In(w, () => LocomotionSeam.IsRegistered(om)));
        Assert.True(LocomotionSeam.ServerFlown(w.World, om.dm_id));
        Assert.False(sees.Own.HasMotion);
        // from a blobstart with open floor around it, the way the floor runs on furthest (the unplaced eye keeps off space and the shuttles)
        turf start = In(w, () => (turf)Dm.each<turf>(GLOB.blobstart).Where(t => Clear(t) && Dm.each<turf>(range(1, t)).Count(Clear) >= 9).OrderBy(t => t.dm_id).First());
        Do(w, () => Waiting.NoSleep(om.forceMove(start)));
        w.Run(2);
        int Run(float dir) => In(w, () =>
        {
            int n = 0;
            for (turf t = get_step(start, dir) as turf; n < 10 && t is turf_open_floor; t = get_step(t, dir) as turf)
                n++;
            return n;
        });
        (float Dir, double Yaw)[] ways = { (Dm.NORTH, 0), (Dm.WEST, Math.PI / 2), (Dm.SOUTH, Math.PI), (Dm.EAST, -Math.PI / 2) }; // Godot's yaw: counter-clockwise from north
        (float _, double yaw) = ways.OrderByDescending(d => Run(d.Dir)).First();
        (float sx, float sy) = In(w, () => (om.x, om.y));
        blob.Yaw = yaw;
        blob.Keys = MoveKeys.Forward;
        var flown = new List<MotionState>();
        w.Run(Second, tick =>
        {
            Assert.True(LocomotionSeam.TryGetState(w.World, om.dm_id, out MotionState s, out _));
            flown.Add(s);
        });
        blob.Keys = MoveKeys.None;
        w.Run(3);
        (float fx, float fy) = In(w, () => (om.x, om.y));
        _output.WriteLine($"the eye flew from ({sx},{sy}) to ({fx},{fy})");
        Assert.True(Math.Abs(fx - sx) + Math.Abs(fy - sy) >= 3, "the eye flew several tiles in a second");
        Assert.Contains(flown, s => s.X % MotionMath.SubunitsPerTile != 0 || s.Y % MotionMath.SubunitsPerTile != 0); // between the tiles' centres

        // The core: the eye goes back to its blobstart, with no crewman near; after the first minute (the test lets it place at once)
        // the HUD's Place Blob Core button places the core under the eye.
        Do(w, () =>
        {
            Waiting.NoSleep(om.forceMove(start));
            om.manualplace_min_time = Dm.world.time - 1; // the test hook: tg's minute before manual placement
        });
        w.Run(2);
        Assert.True(blob.Session.Click(new ClickTarget(TargetKind.Screen, ScreenOf<atom_movable_screen_blob_jump_to_core>(), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        obj_structure_blob_special_core core = In(w, () => om.blob_core);
        Assert.True(core != null, "the button placed the core; chat: " + string.Join(" | ", chat.TakeLast(5)));
        Assert.Same(start, In(w, () => core.loc));
        (int cx, int cy, int cz) = In(w, () => ((int)core.x, (int)core.y, (int)core.z));

        // A left click on a free tile beside the core expands the blob there.
        turf Free(int fromX, int fromY, int awayX, int awayY) => In(w, () =>
        {
            turf from = locate(fromX, fromY, cz);
            foreach (float dir in new float[] { Dm.NORTH, Dm.EAST, Dm.SOUTH, Dm.WEST })
            {
                if (get_step(from, dir) is turf t && Clear(t) && get_dist(t, locate(awayX, awayY, cz)) > get_dist(from, locate(awayX, awayY, cz)))
                    return t;
            }
            return null;
        });
        obj_structure_blob Expand(turf target)
        {
            (int x, int y) = In(w, () => ((int)target.x, (int)target.y));
            Assert.True(blob.Session.Click(new ClickTarget(TargetKind.Turf, 0, x, y, cz), ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
            return In(w, () => Dm.locate<obj_structure_blob>(target));
        }
        turf first = Free(cx, cy, cx, cy);
        Assert.NotNull(first);
        float before = In(w, () => om.blob_points);
        obj_structure_blob grown = Expand(first);
        Assert.True(grown != null, "the click grew the blob; chat: " + string.Join(" | ", chat.TakeLast(5)));
        Assert.True(In(w, () => om.blob_points) < before, "the expansion cost power");
        // and once more, a tile further from the core (out of the core's reinforcing reach)
        (int gx, int gy) = In(w, () => ((int)first.x, (int)first.y));
        turf second = Free(gx, gy, cx, cy);
        Assert.NotNull(second);
        obj_structure_blob outer = Expand(second);
        Assert.IsType<obj_structure_blob_normal>(outer);
        (int ox, int oy) = In(w, () => ((int)second.x, (int)second.y));

        // A Ctrl click on it makes a strong blob.
        Assert.True(blob.Session.Click(new ClickTarget(TargetKind.Turf, 0, ox, oy, cz), ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(Second / 2);
        obj_structure_blob strong = In(w, () => Dm.locate<obj_structure_blob>(second));
        Assert.True(strong is obj_structure_blob_shield, "the Ctrl click made a strong blob; chat: " + string.Join(" | ", chat.TakeLast(5)));
        // the node below needs a normal blob two tiles or more from the core; the core's own growth is random, so grow one beside the blob if it has none
        if (In(w, () => !Dm.each<obj_structure_blob_normal>(om.all_blobs).Any(b => get_dist(b, core) >= 2)))
        {
            turf third = In(w, () => Dm.each<obj_structure_blob>(om.all_blobs)
                .SelectMany(b => new float[] { Dm.NORTH, Dm.EAST, Dm.SOUTH, Dm.WEST }.Select(dir => get_step(b, dir) as turf))
                .FirstOrDefault(t => t != null && Clear(t) && get_dist(t, core) >= 2));
            Assert.NotNull(third);
            Assert.IsType<obj_structure_blob_normal>(Expand(third));
        }

        // Placed, the eye stays within a tile of the blob: it flies off and stops at the blob's edge.
        Do(w, () => Waiting.NoSleep(om.forceMove(start)));
        w.Run(2);
        blob.Yaw = Math.Atan2(ox - cx, cy - oy); // away from the strong blob: east -sin(yaw), north cos(yaw)
        blob.Keys = MoveKeys.Forward;
        w.Run(2 * Second);
        (float ex, float ey) = In(w, () => (om.x, om.y));
        Assert.True(In(w, () => get_dist(om, start)) >= 1, $"the eye flew off the core's tile, at ({ex},{ey})");
        Assert.True(In(w, () => Dm.locate<obj_structure_blob>(range(OVERMIND_MAX_CAMERA_STRAY, om)) != null), "the eye stayed by the blob");
        // the wish keeps pushing past the edge for another second: the eye stays where it stopped
        w.Run(Second);
        Assert.Equal((ex, ey), In(w, () => (om.x, om.y)));
        blob.Keys = MoveKeys.None;
        w.Run(3);
        Assert.True(In(w, () => get_dist(om, core)) <= 6, "the eye did not fly off");

        // A node on the eye's tile with the HUD's button, once the core has given the power for it (BLOB_STRUCTURE_NODE_COST, 50).
        for (int i = 0; i < 90 && In(w, () => om.blob_points) < BLOB_STRUCTURE_NODE_COST + 1; i++)
            w.Run(Second);
        obj_structure_blob_normal site = In(w, () => Dm.each<obj_structure_blob_normal>(om.all_blobs).Where(b => get_dist(b, core) >= 2).OrderBy(b => get_dist(b, core)).ThenBy(b => b.dm_id).FirstOrDefault());
        Assert.NotNull(site);
        Do(w, () => Waiting.NoSleep(om.forceMove(site.loc as atom)));
        w.Run(2);
        turf nodeTurf = In(w, () => site.loc as turf);
        Assert.True(blob.Session.Click(new ClickTarget(TargetKind.Screen, ScreenOf<atom_movable_screen_blob_node_blob>(), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        obj_structure_blob node = In(w, () => Dm.locate<obj_structure_blob>(nodeTurf));
        Assert.True(node is obj_structure_blob_special_node, "the button built a node; chat: " + string.Join(" | ", chat.TakeLast(5)));

        // The crewman walks into view: he sees the strong blob and the node, never the overmind's eye.
        // (a free floor in view of both, the farthest from the core: beside the blob its growth would strike him down)
        turf watch = In(w, () => Dm.each<turf>(range(7, core)).Where(t => get_dist(t, core) >= 3 && Clear(t) && Dm.@in(second, view(7, t)) && Dm.@in(nodeTurf, view(7, t)))
            .OrderByDescending(t => get_dist(t, core)).ThenBy(t => t.dm_id).FirstOrDefault());
        Assert.NotNull(watch);
        Do(w, () => Waiting.NoSleep(crewman.forceMove(watch)));
        w.Run(2 * Second);
        ReplicaWorld crewSees = crew.Session.Replica;
        long strongId = In(w, () => Dm.locate<obj_structure_blob>(second)?.dm_id ?? 0);
        Assert.Contains(crewSees.Entities, e => e.Id == strongId && e.TypePath.StartsWith("/obj/structure/blob/shield", StringComparison.Ordinal));
        Assert.Contains(crewSees.Entities, e => e.Id == node.dm_id && e.TypePath == "/obj/structure/blob/special/node");
        Assert.False(SeesType(crewSees, "/mob/eye/blob"), "the crewman sees no overmind");
        Assert.True(SeesType(sees, "/mob/eye/blob"), "the overmind's client has its own eye");

        // tg's own runtime only: a blob that reaches a mob exposes it to its reagent, which has no holder (_reagent.cs reports it)
        foreach (Exception e in runtimes)
            _output.WriteLine("runtime: " + e);
        Assert.All(runtimes, e => Assert.True(e is NullReferenceException && e.StackTrace.Contains("datum_reagent.expose_mob", StringComparison.Ordinal), e.ToString()));
    }
}
