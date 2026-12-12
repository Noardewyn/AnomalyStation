using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV95 with a real gun: Alice holds tg's laser gun and clicks Bob four tiles east of her, aimed through her camera at his head, an arm or a leg.
/// Each shot burns the aimed body part and no other (no distance roll of tg's ran_zone), and every line the client gets for the shot (the beam,
/// its impact) passes through the aimed point at the aimed height.
/// </summary>
public class LaserGunAimGameplayTests(ITestOutputHelper output)
{
    private const byte Front = 2; // Bob faces Alice, who sees his front (tg's south frame)

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // Alice's camera ray from her eye to (x, y) in tiles and `up` metres, as AimedShotGameplayTests.AimAt
    private static ShotAim AimAt(RealHeadlessWorld.Player p, double x, double y, double up)
    {
        (float ox, float oy, int z) = p.Session.Prediction.RenderPosition();
        double eastE = (ox - 0.5) * 2, northE = (oy - 0.5) * 2, upE = WorldScale.DefaultEyeHeight;
        double dx = (x - 0.5) * 2 - eastE, dy = (y - 0.5) * 2 - northE, dz = up - upE, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        return PlaySession.AimOf(new PickRay(eastE, northE, upE, z, dx / length, dy / length, dz / length, 10));
    }

    // The middle of a zone on Bob's front frame, as the shot's crossing reads it: icon pixels right of his centre (the viewer's right) and up.
    private static (double Right, double Up) MiddleOf(RealHeadlessWorld w, mob_living_carbon_human bob, string zone)
    {
        var points = new List<(double, double)>();
        In(w, () =>
        {
            for (double up = 0.5; up < 32; up++)
                for (double right = -15.5; right < 16; right++)
                    if (ShotGeometry.ZoneAtPoint(bob, Front, right, up) == zone)
                        points.Add((right, up));
            return 0;
        });
        Assert.NotEmpty(points);
        // the zone's own pixel nearest its centroid, so a thin arm still has its point inside it
        double cr = points.Average(p => p.Item1), cu = points.Average(p => p.Item2);
        return points.MinBy(p => (p.Item1 - cr) * (p.Item1 - cr) + (p.Item2 - cu) * (p.Item2 - cu));
    }

    private static float Burn(RealHeadlessWorld w, mob_living_carbon_human mob, string zone)
        => In(w, () => Dm.num(((obj_item_bodypart)mob.get_bodypart(zone)).burn_dam));

    [Theory]
    [InlineData(BODY_ZONE_HEAD, AimZone.Head)]
    [InlineData(BODY_ZONE_CHEST, AimZone.Chest)]
    [InlineData(BODY_ZONE_R_ARM, AimZone.RightArm)]
    [InlineData(BODY_ZONE_L_ARM, AimZone.LeftArm)]
    [InlineData(BODY_ZONE_R_LEG, AimZone.RightLeg)]
    [InlineData(BODY_ZONE_L_LEG, AimZone.LeftLeg)]
    public void A_laser_gun_shot_hits_the_aimed_body_part_and_its_beam_flies_through_the_aimed_point(string zone, AimZone clicked)
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 41, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        bob.Yaw = Math.PI / 2; // west, toward Alice
        In(w, () =>
        {
            turf start = get_turf(aliceMob);
            Waiting.NoSleep(bobMob.forceMove(locate(Dm.num(start.x) + 4, Dm.num(start.y), Dm.num(start.z))));
            var gun = Dm.@new<obj_item_gun_energy_laser>(start);
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.put_in_active_hand(gun))));
            return 0;
        });
        w.Run(10);
        (double bx, double by) = In(w, () => LocomotionSeam.TryGetState(w.World, bobMob.dm_id, out Anomaly.Core.Motion.MotionState s, out _)
            ? (s.X / 256.0, s.Y / 256.0) : (Dm.num(bobMob.x), Dm.num(bobMob.y)));
        (double right, double up) = MiddleOf(w, bobMob, zone);
        // Alice looks east: the viewer's right is south; a picture pixel is MobScale tile pixels, a tile 32 of them and 2 m
        double scale = ShotGeometry.MobScale;
        double aimY = by - right * scale / ShotGeometry.PixelsPerTile, aimUpPx = up * scale;
        output.WriteLine($"{zone}: picture point right {right}, up {up}; aimed at {bx:0.000},{aimY:0.000}, {aimUpPx:0.00} px up");

        // the click carries the picture pixel under the crosshair, as the client's pick gives it (tg's icon-x and icon-y, 1 to 32)
        byte iconX = (byte)Math.Clamp((int)Math.Floor(right + 16) + 1, 1, 32), iconY = (byte)Math.Clamp((int)Math.Floor(up) + 1, 1, 32);
        const int shots = 3;
        var lines = new Dictionary<long, (string Type, ShotState Shot)>();
        for (int i = 0; i < shots; i++)
        {
            ShotAim aim = AimAt(alice, bx, aimY, aimUpPx / 16.0);
            Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, iconX, iconY, clicked), ClickButton.Left, ClickModifiers.None, aim));
            w.Run(12, _ =>
            {
                foreach (ReplicaEntity e in alice.Session.Replica.Entities)
                    if (e.Shot is ShotState shot)
                        lines[e.Id] = (e.TypePath ?? "", shot);
            });
        }

        foreach (string other in new[] { BODY_ZONE_HEAD, BODY_ZONE_CHEST, BODY_ZONE_L_ARM, BODY_ZONE_R_ARM, BODY_ZONE_L_LEG, BODY_ZONE_R_LEG })
            output.WriteLine($"  {other}: burn {Burn(w, bobMob, other)}");
        Assert.True(Burn(w, bobMob, zone) > 0, $"the {zone} burns");
        foreach (string other in new[] { BODY_ZONE_HEAD, BODY_ZONE_CHEST, BODY_ZONE_L_ARM, BODY_ZONE_R_ARM, BODY_ZONE_L_LEG, BODY_ZONE_R_LEG })
            if (other != zone)
                Assert.True(Burn(w, bobMob, other) == 0, $"aimed at the {zone}, the {other} burns too");

        // every line drawn for the shots passes through the aimed point: within a picture pixel and a half (the impact mark stands on a whole pixel)
        double px = bx * ShotGeometry.PixelsPerTile, py = aimY * ShotGeometry.PixelsPerTile;
        Assert.NotEmpty(lines);
        foreach ((string type, ShotState line) in lines.Values)
        {
            (double nx, double ny) = line.Project(px, py);
            double beside = Math.Sqrt((nx - px) * (nx - px) + (ny - py) * (ny - py)), height = line.HeightAt(nx, ny);
            output.WriteLine($"  {type}: from {line.OriginX},{line.OriginY} h {line.HeightPixels:0.00} slope {line.SlopeValue:0.0000} angle {line.AngleDegrees:0.0}; at Bob {beside:0.00} px beside, {height:0.00} px up");
            Assert.True(beside < 1.5 * scale, $"{type} passes {beside:0.00} px beside the aimed point");
            Assert.InRange(height, aimUpPx - scale, aimUpPx + scale);
        }
    }
}
