using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The fireman carry and the piggyback through the real server (tg's human.dm:870-958 and the human riding component, riding_mob.dm:217):
/// a carrier grabs a lying crewman aggressively (combat mode and two ctrl-clicks), picks Carry from the radial (tg's drag of the body onto
/// oneself), lifts him over the shoulders after tg's five seconds, walks slower by tg's carry slowdown and sets him down by dropping the
/// offhand; a grabbed crewman picks Piggyback on his grabber (tg's drag of oneself onto him), rides on his back and is shoved off with a right
/// click. While carried, the carried player's own drawn body (his eye) is where his client draws the carrier, every frame, and moves evenly.
/// </summary>
public class FiremanCarryGameplayTests(ITestOutputHelper output)
{
    private const int Fps = 60;
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    private RealHeadlessWorld NewWorld(ulong seed)
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 6000 },
            new ServerConfig { Seed = seed, RoomWidth = 48, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 0.5f }, framesPerTick: Fps / Second);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        return w;
    }

    private static void Put(RealHeadlessWorld w, mob who, int x, int y)
    {
        using (w.World.Enter())
            Waiting.NoSleep(who.forceMove(Builtins.locate(x, y, (int)Dm.num(who.z))));
    }

    // In combat mode (outside it a ctrl-click on the pulled mob lets go), the pull and then the aggressive grab: the first upgrade is instant.
    private static void GrabAggressively(RealHeadlessWorld w, RealHeadlessWorld.Player grabber, mob_living_carbon_human held)
    {
        grabber.Session.ToggleCombatMode();
        w.Run(5);
        for (int i = 0; i < 2; i++)
        {
            Assert.True(grabber.Session.Click(held.dm_id, ClickButton.Left, ClickModifiers.Ctrl));
            w.Run(Second);
        }
        Assert.Same(held, In(w, () => ((mob_living)w.MobOf(grabber)).pulling));
        Assert.Equal(GRAB_AGGRESSIVE, In(w, () => ((mob_living)w.MobOf(grabber)).grab_state));
    }

    // The radial the player's client builds for the hovered entity from the server's hints, and its entry labelled `label` (null when not offered).
    private RadialEntry? Offered(RealHeadlessWorld w, RealHeadlessWorld.Player p, long target, string label)
    {
        var hints = new List<ContextHintsMessage>();
        p.Client.ContextHintsReceived += hints.Add;
        p.Session.Rehover();
        p.Session.Hover(Entity(target), w.Now);
        w.Run(4);
        p.Client.ContextHintsReceived -= hints.Add;
        ContextHintsMessage answer = hints.LastOrDefault(h => h.Target == target);
        Assert.NotNull(answer);
        output.WriteLine("radial: " + string.Join(", ", answer.Hints.Select(h => h.Label + " " + h.Action)));
        return RadialModel.Build(answer, 0, true).Where(r => r.Label == label).Select(r => (RadialEntry?)r).FirstOrDefault();
    }

    [Fact]
    public void A_carrier_lifts_a_lying_crewman_walks_slower_and_sets_him_down()
    {
        using RealHeadlessWorld w = NewWorld(17409);
        RealHeadlessWorld.Player carrierPlayer = w.Join("Carrier");
        RealHeadlessWorld.Player bodyPlayer = w.Join("Body");
        var carrier = (mob_living_carbon_human)w.MobOf(carrierPlayer);
        var body = (mob_living_carbon_human)w.MobOf(bodyPlayer);
        var carrierChat = new List<ServerText>();
        carrierPlayer.Client.ServerTextReceived += carrierChat.Add;
        w.Run(Second);
        Put(w, carrier, 10, 15);
        Put(w, body, 18, 14); // north of where the free walk ends, off its path
        w.Run(Second);

        // the free walk, to compare
        float freeSlowdown = In(w, () => Dm.num(carrier.cached_multiplicative_slowdown));
        Trace free = Walk(w, carrierPlayer, null, (18, 15));
        float freeSpeed = free.SteadyMean(free.CarrierSpeeds);

        // the body lies down, the carrier grabs it, and the radial offers Carry: tg's drag of the body onto oneself
        Assert.Null(Offered(w, carrierPlayer, body.dm_id, "Carry"));
        bodyPlayer.Session.Rest();
        w.Run(Second);
        Assert.Equal(LYING_DOWN, In(w, () => body.body_position));
        GrabAggressively(w, carrierPlayer, body);
        RadialEntry carry = Offered(w, carrierPlayer, body.dm_id, "Carry") ?? throw new Xunit.Sdk.XunitException("no Carry on the radial");
        Assert.Equal(RadialKind.DropOntoSelf, carry.Kind);
        Assert.True(carry.Carries);
        Assert.True(carrierPlayer.Session.Drop(new DragRelease(Entity(body.dm_id), Entity(carrierPlayer.Client.OwnEntity), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(Second);
        Assert.Contains(carrierChat, t => t.Html.Contains("You start to lift ", StringComparison.Ordinal));
        Assert.Null(In(w, () => body.buckled));
        w.Run(5 * Second); // tg's carry delay
        Assert.Same(carrier, In(w, () => body.buckled));
        Assert.Equal(90f, In(w, () => Dm.num(carrier.buckle_lying)));
        float carrySlowdown = In(w, () => Dm.num(carrier.cached_multiplicative_slowdown));
        Assert.Equal(freeSlowdown + HUMAN_CARRY_SLOWDOWN, carrySlowdown, 3);

        // the carried body goes along, and the carried player's eye with it
        w.Run(Second);
        Trace carried = Walk(w, carrierPlayer, bodyPlayer, (26, 15));
        Assert.Equal(In(w, () => (carrier.x, carrier.y)), In(w, () => (body.x, body.y)));
        Assert.Same(carrier, In(w, () => body.buckled));
        float carrySpeed = carried.SteadyMean(carried.CarrierSpeeds);
        output.WriteLine($"free {freeSpeed:0.00} tiles a second (slowdown {freeSlowdown:0.00}), carrying {carrySpeed:0.00} ({carrySlowdown:0.00})");
        Assert.InRange(carrySpeed / freeSpeed, 0.9f * freeSlowdown / carrySlowdown, 1.1f * freeSlowdown / carrySlowdown);
        carried.AssertRiderFollows(output, "carried over the shoulders");

        // set down: the carrier drops the offhand that holds him (tg's DROPDEL riding offhand), and the slowdown goes
        Assert.IsType<obj_item_riding_offhand>(In(w, () => carrier.get_active_held_item()));
        carrierPlayer.Session.Keybinding(KeybindingCode.DropItem);
        w.Run(Second);
        Assert.Null(In(w, () => body.buckled));
        Assert.Equal(freeSlowdown, In(w, () => Dm.num(carrier.cached_multiplicative_slowdown)), 3);
        Assert.Null(In(w, () => carrier.GetComponent(typeof(datum_component_riding_creature_human))));
        Assert.True(bodyPlayer.Session.Replica.TryGet(bodyPlayer.Client.OwnEntity, out ReplicaEntity own));
        Assert.Equal(0, own.State.Mount);
        Assert.True(bodyPlayer.Session.Poses.TryGetPose(own, out _));
        Assert.Null(bodyPlayer.Session.Poses.DrawnMount(own));
    }

    [Fact]
    public void A_grabbed_crewman_rides_his_grabbers_back_and_is_shoved_off()
    {
        using RealHeadlessWorld w = NewWorld(17410);
        RealHeadlessWorld.Player carrierPlayer = w.Join("Carrier");
        RealHeadlessWorld.Player riderPlayer = w.Join("Rider");
        var carrier = (mob_living_carbon_human)w.MobOf(carrierPlayer);
        var rider = (mob_living_carbon_human)w.MobOf(riderPlayer);
        var riderChat = new List<ServerText>();
        riderPlayer.Client.ServerTextReceived += riderChat.Add;
        w.Run(Second);
        Put(w, carrier, 18, 15);
        Put(w, rider, 19, 15);
        w.Run(Second);

        // held in an aggressive grab, the rider's radial on his grabber offers Piggyback: tg's drag of oneself onto him
        Assert.Null(Offered(w, riderPlayer, carrier.dm_id, "Piggyback"));
        GrabAggressively(w, carrierPlayer, rider);
        RadialEntry piggyback = Offered(w, riderPlayer, carrier.dm_id, "Piggyback") ?? throw new Xunit.Sdk.XunitException("no Piggyback on the radial");
        Assert.Equal(RadialKind.DropSelf, piggyback.Kind);
        Assert.True(riderPlayer.Session.Drop(new DragRelease(Entity(riderPlayer.Client.OwnEntity), Entity(carrier.dm_id), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(Second);
        Assert.Contains(riderChat, t => t.Html.Contains(" starts to climb onto ", StringComparison.Ordinal));
        w.Run(2 * Second); // tg's piggyback delay, a second and a half
        Assert.Same(carrier, In(w, () => rider.buckled));
        Assert.Equal(0f, In(w, () => Dm.num(carrier.buckle_lying)));
        Assert.Null(In(w, () => carrier.pulling)); // the riding stops the carrier's pull
        Assert.Equal(2, In(w, () => Dm.each(rider.held_items).Count(i => i is obj_item_riding_offhand)));

        // the rider's own capsule does not stand in the carrier's way
        Trace ride = Walk(w, carrierPlayer, riderPlayer, (26, 15));
        Assert.Equal(In(w, () => (carrier.x, carrier.y)), In(w, () => (rider.x, rider.y)));
        ride.AssertRiderFollows(output, "on the back");

        // the carrier shoves him off with a right click (the riding component's unarmed attack on its rider)
        Assert.True(carrierPlayer.Session.Click(rider.dm_id, ClickButton.Right, ClickModifiers.None));
        w.Run(Second);
        Assert.Null(In(w, () => rider.buckled));
        Assert.Contains(riderChat, t => t.Html.Contains(" off of ", StringComparison.Ordinal));
        Assert.Equal(0, In(w, () => Dm.each(rider.held_items).Count(i => i is obj_item_riding_offhand)));
    }

    // Each frame: the carrier's own drawn pose, and (with a rider) the rider client's own drawn pose, the carrier as it draws him and the mount
    // it draws its own body on.
    private sealed class Trace
    {
        public readonly List<float> CarrierSpeeds = new();
        // one sample a frame, as Carrier: NaN where the rider's client had no pose
        public readonly List<(float X, float Y)> Carrier = new(), Rider = new(), CarrierSeenByRider = new();
        public readonly List<long> RiderMount = new();
        public long CarrierId;

        // the mean of the steady walk: from half a second after the carrier starts walking to a third of a second before he stops
        public float SteadyMean(List<float> speeds) => Steady(speeds).Average();

        public List<float> Steady(List<float> speeds)
        {
            int first = CarrierSpeeds.FindIndex(v => v > 1f) + Fps / 2, last = CarrierSpeeds.FindLastIndex(v => v > 1f) - Fps / 3;
            Assert.True(last > first, "the carrier walked");
            return speeds.GetRange(first, last - first + 1);
        }

        public void AssertRiderFollows(ITestOutputHelper output, string how)
        {
            Assert.NotEmpty(Rider);
            Assert.DoesNotContain(Rider, r => float.IsNaN(r.X));
            Assert.All(RiderMount, m => Assert.Equal(CarrierId, m));
            float apart = Rider.Zip(CarrierSeenByRider, (r, c) => MathF.Max(MathF.Abs(r.X - c.X), MathF.Abs(r.Y - c.Y))).Max();
            float moved = Rider[^1].X - Rider[0].X;
            // the rider's speed between the same frames as CarrierSpeeds
            List<float> riderSpeeds = Enumerable.Range(1, Rider.Count - 1)
                .Select(i => MathF.Sqrt((Rider[i].X - Rider[i - 1].X) * (Rider[i].X - Rider[i - 1].X) + (Rider[i].Y - Rider[i - 1].Y) * (Rider[i].Y - Rider[i - 1].Y)) * Fps).ToList();
            List<float> steady = Steady(riderSpeeds);
            (float min, float max, float mean) = (steady.Min(), steady.Max(), steady.Average());
            output.WriteLine($"{how}: the rider's own body drawn {moved:0.00} tiles along, at most {apart:0.000} tiles off the carrier, "
                + $"{min:0.00} to {max:0.00} tiles a second (mean {mean:0.00})");
            Assert.True(apart < 0.001f, $"{how}: the rider's own body was drawn {apart:0.000} tiles off where his client draws the carrier");
            Assert.True(moved > 6f, $"{how}: the rider's own body was drawn only {moved:0.00} tiles along");
            Assert.True(min > 0.6f * mean, $"{how}: the rider's own body slowed to {min:0.00} of a mean {mean:0.00}");
            Assert.True(max < 1.5f * mean, $"{how}: the rider's own body rushed at {max:0.00} of a mean {mean:0.00}");
        }
    }

    // Steers the carrier to `to` from his own predicted position, as a player would, then stands for a second; poses are sampled every frame.
    private static Trace Walk(RealHeadlessWorld w, RealHeadlessWorld.Player p, RealHeadlessWorld.Player rider, (double X, double Y) to)
    {
        var trace = new Trace { CarrierId = p.Client.OwnEntity };
        w.AfterFrame = () =>
        {
            if (!p.Session.Replica.TryGet(p.Client.OwnEntity, out ReplicaEntity me) || !p.Session.Poses.TryGetPose(me, out RenderPose own))
                return;
            if (trace.Carrier.Count > 0)
                trace.CarrierSpeeds.Add(Distance(own, trace.Carrier[^1]) * Fps);
            trace.Carrier.Add((own.X, own.Y));
            if (rider == null)
                return;
            ReplicaWorld seen = rider.Session.Replica;
            if (!seen.TryGet(rider.Client.OwnEntity, out ReplicaEntity self) || !rider.Session.Poses.TryGetPose(self, out RenderPose body)
                || !seen.TryGet(trace.CarrierId, out ReplicaEntity carrier) || !rider.Session.Poses.TryGetPose(carrier, out RenderPose under))
            {
                trace.Rider.Add((float.NaN, float.NaN));
                trace.CarrierSeenByRider.Add((float.NaN, float.NaN));
                trace.RiderMount.Add(0);
                return;
            }
            trace.Rider.Add((body.X, body.Y));
            trace.CarrierSeenByRider.Add((under.X, under.Y));
            trace.RiderMount.Add(rider.Session.Poses.DrawnMount(self)?.Id ?? 0);
        };
        for (int t = 0; t < 600; t++)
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
        w.Run(Second);
        w.AfterFrame = null;
        return trace;
    }

    private static float Distance(in RenderPose pose, (float X, float Y) last)
        => MathF.Sqrt((pose.X - last.X) * (pose.X - last.X) + (pose.Y - last.Y) * (pose.Y - last.Y));
}
