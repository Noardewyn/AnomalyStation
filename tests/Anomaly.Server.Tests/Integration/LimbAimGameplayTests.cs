using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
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
/// #65 (a lost limb can be aimed at, for surgery) through the real server and two real clients. A patient has lost his right arm; the surgeon's
/// client finds the zone of the arm's area on the patient's picture the way its pick does, the click carries that zone to the server, and the server
/// selects the arm for tg's limb operation: its availability check passes for the arm and fails for the chest the click used to fall back to. The
/// full surgery (the incision, the do-after, the attach) is not driven here; the availability check is the step the aim decides.
/// </summary>
public class LimbAimGameplayTests(ITestOutputHelper output)
{
    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static string IconRoot()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            string candidate = Path.Combine(dir, "godot", "assets", "tg");
            if (Directory.Exists(Path.Combine(candidate, "icons"))) return candidate;
        }
        return null;
    }

    [Fact]
    public void A_surgeon_aims_at_a_patients_missing_arm_and_the_server_selects_it_for_the_limb_operation()
    {
        string root = IconRoot();
        Assert.NotNull(root); // the client's picture of the patient needs tg's icons (godot/assets/tg, a junction to the main checkout's assets)
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 41, TimeoutSteps = 2000 });
        RealHeadlessWorld.Player alice = w.Join("Alice"); // the surgeon
        RealHeadlessWorld.Player bob = w.Join("Bob"); // the patient
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        bob.Yaw = Math.PI / 2; // Bob faces west, toward Alice (Godot's yaw turns left)
        In(w, () =>
        {
            turf start = get_turf(aliceMob);
            Waiting.NoSleep(bobMob.forceMove(locate(Dm.num(start.x) + 1, Dm.num(start.y), Dm.num(start.z))));
        });
        w.Run(10);

        // tg's dismember(): Bob's right arm comes off and lies on his tile, the arm a surgeon can attach back
        obj_item_bodypart arm = In(w, () => (obj_item_bodypart)bobMob.get_bodypart(BODY_ZONE_R_ARM));
        Assert.NotNull(arm);
        In(w, () => Waiting.NoSleep(arm.dismember()));
        Assert.Null(In(w, () => bobMob.get_bodypart(BODY_ZONE_R_ARM)));
        w.Run(10);

        // The surgeon's client: the zone of the arm's area on Bob's composed picture, as its pick finds it (the appearance the server sent, the
        // compositor's zone map). The arm is gone from the picture, so the area is where a present limb of the same kind would stand.
        ReplicaEntity seen = alice.Session.Replica.Entities.Single(e => e.Id == bobMob.dm_id);
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        var tables = new Tables(alice.Session.Replica);
        (byte dir, int x, int y, bool found) = (0, 0, 0, false);
        foreach (byte d in new byte[] { 1, 2, 4, 8 })
        {
            for (int py = 1; py <= 32 && !found; py++)
                for (int px = 1; px <= 32 && !found; px++)
                    if (BodyZoneAim.ZoneAt(tables, compositor, seen.State.Appearance, d, (byte)px, (byte)py) == AimZone.RightArm)
                        (dir, x, y, found) = (d, px, py, true);
            if (found)
                break;
        }
        Assert.True(found, "the client's pick finds no right arm where the missing arm was (the zone is none, and the click keeps the chest)");
        output.WriteLine($"the missing right arm's area: dir {dir} at {x},{y}");

        // the click: Alice aims at that pixel of Bob's picture; her client sends the zone it found, with the aim from her eye
        (double bx, double by) = In(w, () => LocomotionSeam.TryGetState(w.World, bobMob.dm_id, out Anomaly.Core.Motion.MotionState s, out _)
            ? (s.X / 256.0, s.Y / 256.0) : (Dm.num(bobMob.x), Dm.num(bobMob.y)));
        ShotAim aim = AimAt(alice, bx, by, (32 - y) * 0.05);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, (byte)x, (byte)y, AimZone.RightArm), ClickButton.Left, ClickModifiers.None, aim));
        w.Run(10);
        Assert.Equal(BODY_ZONE_R_ARM, In(w, () => aliceMob.zone_selected));

        // tg's limb operation for this zone: the surgeon holds the arm, and the availability check passes for the arm and not the chest
        In(w, () => Waiting.NoSleep(aliceMob.put_in_hands(arm)));
        var operation = In(w, () => Dm.@new<datum_surgery_operation_limb_prosthetic_replacement>());
        obj_item_bodypart chest = In(w, () => (obj_item_bodypart)bobMob.get_bodypart(BODY_ZONE_CHEST));
        Assert.True(In(w, () => Dm.truthy(operation.snowflake_check_availability(chest, aliceMob, arm, aliceMob.zone_selected))), "the arm is offered for the missing right arm");
        Assert.False(In(w, () => Dm.truthy(operation.snowflake_check_availability(chest, aliceMob, arm, BODY_ZONE_CHEST))), "the arm is not offered on the chest");
    }

    // Alice's camera ray from her eye to the point (east, north, up) in tile units and metres up, as the client's pick ray holds it.
    private static ShotAim AimAt(RealHeadlessWorld.Player p, double x, double y, double up)
    {
        (float ox, float oy, int z) = p.Session.Prediction.RenderPosition();
        double eastE = (ox - 0.5) * 2, northE = (oy - 0.5) * 2, upE = WorldScale.DefaultEyeHeight;
        double dx = (x - 0.5) * 2 - eastE, dy = (y - 0.5) * 2 - northE, dz = up - upE, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        return PlaySession.AimOf(new PickRay(eastE, northE, upE, z, dx / length, dy / length, dz / length, 10));
    }

    private sealed class Tables(ReplicaWorld replica) : IAppearanceSource
    {
        public bool TryGetAppearance(TableRef reference, out AppearanceEntry entry) => replica.TryGetAppearance(reference, out entry);
        public string ResolveString(TableRef reference) => replica.ResolveString(reference);
        public string ResolveResource(TableRef reference) => replica.ResolveResource(reference);
    }
}
