using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Through the real server: a joined player drags himself onto a wheelchair, sits in it, and drives it east with his movement
/// keys (tg's hand-pushed wheelchair: the move reaches the chair through relaymove and its riding component); the chair and he roll
/// along together, his client sees the chair under him with its armrest overlay, and the chair's wheels roll audibly as it moves.
/// </summary>
public class WheelchairGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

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

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    [Fact]
    public void A_player_sits_in_a_wheelchair_and_pushes_it_along_with_his_keys()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16811, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player p = w.Join("Rider");
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e.Message.Split('\n')[0]);
        w.Run(Second);
        var me = (mob_living_carbon_human)w.MobOf(p);

        // a clear row of floor east of him, and the wheelchair at his feet
        var chair = In(w, () =>
        {
            for (int dx = 0; dx <= 4; dx++)
            {
                var t = locate(me.x + dx, me.y, me.z) as turf;
                if (t is not turf_open_floor)
                    Waiting.NoSleep(t.ChangeTurf(typeof(turf_open_floor_iron)));
                foreach (atom_movable thing in Dm.each<atom_movable>(t).ToList())
                    if (thing != me && Dm.truthy(thing.density))
                        qdel(thing);
            }
            return Dm.@new<obj_vehicle_ridden_wheelchair>(me.loc);
        });
        float startX = In(w, () => me.x);
        w.Run(Second / 2);

        // he drags himself onto the chair: he sits in it
        Assert.True(p.Session.Drop(new DragRelease(Entity(me.dm_id), Entity(chair.dm_id), ClickButton.Left, ClickModifiers.None, 4)));
        w.Run(Second);
        Assert.Same(chair, In(w, () => me.buckled));
        Assert.Contains(p.Session.Replica.Entities, e => e.Id == chair.dm_id);
        Assert.True(In(w, () => Dm.each(chair.overlays).Any(o => (o is IDmAppearance x ? x.icon_state : Dm.str(o)) == "wheelchair_overlay")),
            "the armrests are not drawn over the rider");

        // he holds forward facing east: his hands push the wheels and the chair rolls him along
        var heard = new List<SoundEvent>();
        p.Session.Replica.SoundsReceived += events => heard.AddRange(events);
        p.Yaw = -Math.PI / 2; // Godot's yaw: 0 faces north, +90 degrees west
        // his own view rides with the chair: he is drawn where it is drawn, every frame
        float off = 0;
        w.AfterFrame = () =>
        {
            if (p.Session.Replica.TryGet(chair.dm_id, out ReplicaEntity seat) && p.Session.Poses.TryGetPose(seat, out RenderPose seatPose)
                && p.Session.Replica.TryGet(me.dm_id, out ReplicaEntity self) && p.Session.Poses.TryGetPose(self, out RenderPose selfPose))
                off = Math.Max(off, Math.Max(Math.Abs(seatPose.X - selfPose.X), Math.Abs(seatPose.Y - selfPose.Y)));
        };
        p.Keys = MoveKeys.Forward;
        w.Run(Second);
        p.Keys = MoveKeys.None;
        w.Run(Second / 2);
        w.AfterFrame = null;
        Assert.True(off < 0.001f, $"the rider was drawn {off:0.00} tiles off his chair");
        float chairX = In(w, () => chair.x);
        output.WriteLine($"start {startX}, chair {chairX}, rider {In(w, () => me.x)}");
        Assert.True(chairX >= startX + 2, $"the chair did not roll east: {startX} -> {chairX}\n" + w.Err);
        Assert.Equal(chairX, In(w, () => me.x));
        Assert.Same(chair, In(w, () => me.buckled));
        Assert.Contains(heard, h => (h.File ?? "").StartsWith("sound/effects/roll", StringComparison.Ordinal)); // noisy_movement's roll
    }
}
