using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Through the real server, frame by frame as a client draws: what a player pulls follows him along the way he went (round a corner, not
/// across it), settles on its own tile when he stands, and is drawn the same by a player who only watches; a click that moves the pulled
/// thing a tile glides it there; a patient on a pulled bed, a wheelchair's rider and a pulled player are drawn with what carries them,
/// in their own view too.
/// </summary>
public class DragGroupTests
{
    private const int Fps = 60;
    private readonly ITestOutputHelper _output;

    public DragGroupTests(ITestOutputHelper output) => _output = output;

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

    // The test room's hall: x 5 to 48, y 13 to 18.
    private static RealHeadlessWorld Hall()
        => new(new LoopbackOptions { Seed = 11, TimeoutSteps = 6000 },
            new ServerConfig { Seed = 11, RoomWidth = 48, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 0.5f }, framesPerTick: Fps / 20);

    private static void Place(RealHeadlessWorld w, atom_movable thing, int x, int y, int z)
        => Do(w, () => Waiting.NoSleep(thing.forceMove(Builtins.locate(x, y, z))));

    private static (float X, float Y)? Drawn(RealHeadlessWorld.Player viewer, long id)
        => viewer.Session.Replica.TryGet(id, out ReplicaEntity e) && viewer.Session.Poses.TryGetPose(e, out RenderPose pose) ? (pose.X, pose.Y) : null;

    private static float Apart((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // Steers the player to `to` from its own predicted position, as a player would.
    private static void Walk(RealHeadlessWorld w, RealHeadlessWorld.Player p, (double X, double Y) to)
    {
        for (int t = 0; t < 400; t++)
        {
            MotionState predicted = p.Session.Prediction.Predicted;
            double dx = to.X - predicted.X / 256.0, dy = to.Y - predicted.Y / 256.0;
            if (Math.Sqrt(dx * dx + dy * dy) < 0.15)
                break;
            p.Keys = MoveKeys.Forward;
            p.Yaw = Math.Atan2(-dx, dy); // Godot's yaw: 0 faces north, +90 degrees west
            w.Run(1);
        }
        p.Keys = MoveKeys.None;
    }

    // The drawn points of `thing` and of `leader` in `viewer`'s view, every frame while `act` runs.
    private static List<((float X, float Y) Thing, (float X, float Y) Leader)> Watch(RealHeadlessWorld w, RealHeadlessWorld.Player viewer, long thing, long leader, Action act)
    {
        var frames = new List<((float X, float Y), (float X, float Y))>();
        w.AfterFrame = () =>
        {
            if (Drawn(viewer, thing) is { } a && Drawn(viewer, leader) is { } b)
                frames.Add((a, b));
        };
        act();
        w.AfterFrame = null;
        return frames;
    }

    // The frames in which the leader walks, less the first half second of them.
    private static List<((float X, float Y) Thing, (float X, float Y) Leader)> Steady(List<((float X, float Y) Thing, (float X, float Y) Leader)> frames)
    {
        var walking = new List<((float X, float Y), (float X, float Y))>();
        for (int i = 1; i < frames.Count; i++)
            if (Apart(frames[i].Leader, frames[i - 1].Leader) * Fps > 1f)
                walking.Add(frames[i]);
        return walking.Skip(Fps / 2).ToList();
    }

    [Fact]
    public void A_pulled_crate_goes_where_its_puller_went_settles_on_its_tile_and_a_watcher_sees_the_same()
    {
        using RealHeadlessWorld w = Hall();
        RealHeadlessWorld.Player p = w.Join("Puller"), o = w.Join("Watcher");
        var me = w.MobOf(p);
        var watcher = w.MobOf(o);
        w.Run(20);
        int z = In(w, () => (int)Dm.num(me.z));
        Place(w, me, 8, 13, z);
        Place(w, watcher, 12, 16, z);
        var crate = In(w, () => Dm.@new<obj_structure_closet_crate>(Builtins.locate(7, 13, z)));
        w.Run(10);
        Assert.True(p.Session.Click(crate.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(5);
        Assert.Same(crate, In(w, () => me.pulling));

        // east along the hall, then north: a corner
        var seen = new List<((float X, float Y) Thing, (float X, float Y) Leader)>();
        ((float X, float Y) Own, (float X, float Y) Seen) stopped = default; // where the crate is drawn half a second after he stops
        var own = Watch(w, p, crate.dm_id, me.dm_id, () =>
        {
            w.AfterFrame += () =>
            {
                if (Drawn(o, crate.dm_id) is { } a && Drawn(o, me.dm_id) is { } b)
                    seen.Add((a, b));
            };
            Walk(w, p, (16, 13));
            Walk(w, p, (16, 17.4));
            w.Run(10);
            stopped = (Drawn(p, crate.dm_id).Value, Drawn(o, crate.dm_id).Value);
            w.Run(60);
        });
        foreach ((string who, var frames) in new[] { ("the puller", own), ("the watcher", seen) })
        {
            var steady = Steady(frames);
            float nearest = steady.Min(f => Apart(f.Thing, f.Leader)), farthest = steady.Max(f => Apart(f.Thing, f.Leader));
            // how far the crate is drawn from the way the puller went (his drawn points, a twentieth of a tile apart)
            float off = steady.Max(f => frames.Min(g => Apart(f.Thing, g.Leader)));
            _output.WriteLine($"{who}: the crate {nearest:0.00} to {farthest:0.00} tiles from the puller, {off:0.00} off his way");
            Assert.InRange(nearest, 0.65f, 1.05f); // a quarter turn brings the two to 0.7
            Assert.InRange(farthest, 0.95f, 1.1f);
            Assert.True(off < 0.12f, $"{who} saw the crate {off:0.00} tiles off the puller's way: it cut the corner");
            // he stands: the crate stays where it stopped for a while, then settles onto its own tile
            (float X, float Y) half = who == "the puller" ? stopped.Own : stopped.Seen;
            (float X, float Y) atStop = frames[^(Fps / 20 * 65)].Thing; // a quarter second after he stops
            Assert.True(Apart(half, atStop) < 0.02f, $"{who} saw the crate move {Apart(half, atStop):0.00} tiles within half a second of the stop: centred at once");
            (float X, float Y) rest = frames[^1].Thing;
            (int x, int y) = In(w, () => ((int)Dm.num(crate.x), (int)Dm.num(crate.y)));
            Assert.Equal(x, rest.X, 2);
            Assert.Equal(y, rest.Y, 2);
        }

        // a click on the floor beside him moves the crate a tile (tg's Move_Pulled): it glides there, neither staying behind nor jumping
        (int cx, int cy) = In(w, () => ((int)Dm.num(crate.x), (int)Dm.num(crate.y)));
        (int mx, int my) = In(w, () => ((int)Dm.num(me.x), (int)Dm.num(me.y)));
        (int tx, int ty) = (from dx in new[] { 1, -1, 0 } from dy in new[] { 0, 1, -1 } select (X: cx + dx, Y: cy + dy))
            .First(t => t != (cx, cy) && t != (mx, my) && Math.Max(Math.Abs(t.X - mx), Math.Abs(t.Y - my)) <= 1 && t.Y is >= 13 and <= 18); // a tile next to both
        var moved = Watch(w, p, crate.dm_id, me.dm_id, () =>
        {
            Assert.True(p.Session.Click(new ClickTarget(TargetKind.Turf, 0, tx, ty, z, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(30);
        });
        Assert.Equal((tx, ty), In(w, () => ((int)Dm.num(crate.x), (int)Dm.num(crate.y))));
        Assert.Equal(tx, moved[^1].Thing.X, 2);
        Assert.Equal(ty, moved[^1].Thing.Y, 2);
        float jump = 0;
        int gliding = 0;
        for (int i = 1; i < moved.Count; i++)
        {
            float step = Apart(moved[i].Thing, moved[i - 1].Thing);
            jump = Math.Max(jump, step);
            if (step > 1e-4f)
                gliding++;
        }
        _output.WriteLine($"the click's move: {gliding} frames, the longest {jump:0.000} tiles");
        Assert.True(gliding >= 6, $"the crate went to its tile in {gliding} frames: at once");
        Assert.True(jump < 0.25f, $"the crate jumped {jump:0.00} tiles in a frame");

        // he lets go of the crate and pulls the watcher: the watcher's own view follows him as evenly
        p.Session.Keybinding(KeybindingCode.StopPulling);
        Place(w, watcher, mx - 1, my, z);
        w.Run(20);
        Assert.True(p.Session.Click(watcher.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(5);
        Assert.Same(watcher, In(w, () => me.pulling));
        var pulled = Steady(Watch(w, o, watcher.dm_id, me.dm_id, () => Walk(w, p, (mx + 8, my))));
        float least = pulled.Min(f => Apart(f.Thing, f.Leader)), most = pulled.Max(f => Apart(f.Thing, f.Leader));
        _output.WriteLine($"the pulled player's own view: {least:0.00} to {most:0.00} tiles from the puller");
        Assert.InRange(least, 0.8f, 1.1f);
        Assert.InRange(most, 0.8f, 1.1f);
    }

    [Fact]
    public void A_patient_on_a_pulled_bed_is_drawn_on_it_in_every_view_whichever_of_the_two_is_pulled()
    {
        using RealHeadlessWorld w = Hall();
        RealHeadlessWorld.Player p = w.Join("Medic"), o = w.Join("Patient");
        var me = w.MobOf(p);
        var patient = w.MobOf(o);
        w.Run(20);
        int z = In(w, () => (int)Dm.num(me.z));
        Place(w, me, 8, 14, z);
        Place(w, patient, 7, 14, z);
        var bed = In(w, () => Dm.@new<obj_structure_bed_medical_emergency>(Builtins.locate(7, 14, z)));
        Do(w, () => Waiting.NoSleep(bed.buckle_mob(patient, Dm.TRUE)));
        w.Run(20);
        Assert.Same(bed, In(w, () => patient.buckled));

        foreach ((atom_movable grabbed, double to) in new (atom_movable, double)[] { (bed, 16), (patient, 25) })
        {
            Assert.True(p.Session.Click(grabbed.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
            w.Run(5);
            Assert.Same(grabbed, In(w, () => me.pulling));
            float apart = 0, ownApart = 0;
            var frames = Steady(Watch(w, p, bed.dm_id, me.dm_id, () =>
            {
                w.AfterFrame += () =>
                {
                    if (Drawn(p, bed.dm_id) is { } b && Drawn(p, patient.dm_id) is { } a)
                        apart = Math.Max(apart, Apart(a, b));
                    if (Drawn(o, bed.dm_id) is { } ob && Drawn(o, patient.dm_id) is { } oa)
                        ownApart = Math.Max(ownApart, Apart(oa, ob));
                };
                Walk(w, p, (to, 14));
                w.Run(20);
            }));
            float least = frames.Min(f => Apart(f.Thing, f.Leader)), most = frames.Max(f => Apart(f.Thing, f.Leader));
            _output.WriteLine($"pulling the {(grabbed == bed ? "bed" : "patient")}: the bed {least:0.00} to {most:0.00} tiles from the medic; the patient {apart:0.000} off the bed, {ownApart:0.000} in his own view");
            Assert.Same(bed, In(w, () => patient.buckled));
            Assert.InRange(least, 0.8f, 1.1f);
            Assert.InRange(most, 0.8f, 1.1f);
            Assert.True(apart < 0.001f, $"the patient was drawn {apart:0.00} tiles off the bed");
            Assert.True(ownApart < 0.001f, $"the patient saw himself {ownApart:0.00} tiles off the bed");
            p.Session.Keybinding(KeybindingCode.StopPulling);
            w.Run(10);
        }
    }

    // A crate pushed along and then pulled was held by its old push: drawn creeping far behind its puller, or carried ahead of him.
    [Fact]
    public void A_crate_pushed_and_then_pulled_follows_its_puller_from_either_side()
    {
        using RealHeadlessWorld w = Hall();
        RealHeadlessWorld.Player p = w.Join("Puller");
        var me = w.MobOf(p);
        w.Run(20);
        int z = In(w, () => (int)Dm.num(me.z));
        Place(w, me, 8, 15, z);
        var crate = In(w, () => Dm.@new<obj_structure_closet_crate>(Builtins.locate(10, 15, z)));
        w.Run(10);
        w.AfterFrame = () => Drawn(p, crate.dm_id); // drawn every frame, as the client draws a moving thing
        Walk(w, p, (11.2, 15)); // into it: pushed east
        w.Run(10);
        int pushedTo = In(w, () => (int)Dm.num(crate.x));
        Assert.True(pushedTo > 10, "the crate was not pushed");

        // pulled straight back from behind it
        Assert.True(p.Session.Click(crate.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(5);
        Assert.Same(crate, In(w, () => me.pulling));
        var back = Steady(Watch(w, p, crate.dm_id, me.dm_id, () => Walk(w, p, (7, 15))));
        float least = back.Min(f => Apart(f.Thing, f.Leader)), most = back.Max(f => Apart(f.Thing, f.Leader));
        _output.WriteLine($"pulled back: {least:0.00} to {most:0.00} tiles from the puller");
        Assert.InRange(least, 0.85f, 1.05f);
        Assert.InRange(most, 0.85f, 1.05f);

        // pushed east again, then pulled on east from its far side: it stays behind him, never ahead
        p.Session.Keybinding(KeybindingCode.StopPulling);
        w.AfterFrame = () => Drawn(p, crate.dm_id);
        Walk(w, p, (In(w, () => (float)Dm.num(crate.x)) + 1.2, 15));
        w.Run(10);
        float cx = In(w, () => (float)Dm.num(crate.x));
        Walk(w, p, (cx - 1, 16.6));
        Walk(w, p, (cx + 1, 16.6));
        Walk(w, p, (cx + 1, 15));
        w.Run(10);
        Assert.True(p.Session.Click(crate.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
        w.Run(5);
        Assert.Same(crate, In(w, () => me.pulling));
        var on = Steady(Watch(w, p, crate.dm_id, me.dm_id, () => Walk(w, p, (cx + 9, 15))));
        least = on.Min(f => Apart(f.Thing, f.Leader));
        most = on.Max(f => Apart(f.Thing, f.Leader));
        float ahead = on.Max(f => f.Thing.X - f.Leader.X);
        _output.WriteLine($"pulled on: {least:0.00} to {most:0.00} tiles from the puller, {ahead:0.00} east of him at most");
        Assert.True(ahead < -0.8f, $"the crate was drawn {ahead:0.00} tiles east of its puller: carried before him");
        Assert.InRange(least, 0.85f, 1.05f);
        Assert.InRange(most, 0.85f, 1.05f);
    }
}
