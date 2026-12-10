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
/// second test drives the whole surgery on an operating table: the incision, the retraction, the clamping and the attach of a new arm.
/// </summary>
public class LimbAimGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20; // ticks per second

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

    /// <summary>
    /// The surgery itself on tg's operating table: Bob lies buckled to it with his right arm off, Alice aims at the arm's area through her client's
    /// pick and takes tg's steps for a missing limb one at a time, each with its real tool in hand: the scalpel cuts the stump's skin, the retractor
    /// pulls it back, the hemostat clamps the bleeders, then the arm itself is attached. A click whose step does not come is tried again, as a
    /// player would.
    /// </summary>
    [Fact]
    public void A_surgeon_attaches_a_new_right_arm_to_a_patient_on_an_operating_table_through_tgs_steps()
    {
        string root = IconRoot();
        Assert.NotNull(root); // the client's picture of the patient needs tg's icons (godot/assets/tg, a junction to the main checkout's assets)
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 41, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice"); // the surgeon
        RealHeadlessWorld.Player bob = w.Join("Bob"); // the patient
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var texts = new List<string>();
        alice.Client.ServerTextReceived += t => texts.Add(t.Html);
        w.Run(10);
        int runtimes = w.World.RuntimeErrorCount;

        // an operating table beside Alice; Bob is moved onto it, stripped so the incision is not blocked by his clothes, and buckled to it as tg does
        obj_structure_table_optable table = In(w, () => Dm.@new<obj_structure_table_optable>(get_step(aliceMob, Dm.EAST)));
        In(w, () =>
        {
            Waiting.NoSleep(bobMob.forceMove(table.loc));
            foreach (obj_item worn in Dm.each<obj_item>(bobMob.get_equipped_items(INCLUDE_HELD)))
                Waiting.NoSleep(bobMob.dropItemToGround(worn, force: Dm.TRUE));
            Waiting.NoSleep(table.buckle_mob(bobMob, force: Dm.TRUE));
        });
        w.Run(Second);
        Assert.True(In(w, () => HAS_TRAIT(bobMob, TRAIT_READY_TO_OPERATE)), "the table's patient is ready to operate on");

        // the arm comes off as in tg: dismember() leaves it on the table and a stump stays on Bob
        var arm = (obj_item_bodypart)In(w, () => bobMob.get_bodypart(BODY_ZONE_R_ARM));
        Assert.NotNull(arm);
        In(w, () => Waiting.NoSleep(arm.dismember()));
        Assert.Null(In(w, () => bobMob.get_bodypart(BODY_ZONE_R_ARM)));
        var stump = (obj_item_bodypart)In(w, () => bobMob.get_bodypart(BODY_ZONE_R_ARM, Dm.TRUE));
        Assert.NotNull(stump);
        w.Run(10);

        // the surgeon's client: the zone of the arm's area on Bob's picture, face up on the table from her side (the frame the client draws)
        ReplicaEntity seen = alice.Session.Replica.Entities.Single(e => e.Id == bobMob.dm_id);
        byte frame = BillboardMath.ChooseLyingDir(seen.State.Yaw, 10, 10, 7, 10, 4, PostureBits.IsLimp(seen.State.Posture), PostureBits.IsBuckled(seen.State.Posture), PostureBits.TurnedFaceUp(seen.State.Posture));
        Assert.True(ByondDir.South == frame, $"a buckled conscious patient is drawn face up, frame {frame}");
        var tables = new Tables(alice.Session.Replica);
        var compositor = new AppearanceCompositor(new IconLibrary(new DirectoryIconFiles(root)));
        (int x, int y, bool found) = (0, 0, false);
        for (int py = 1; py <= 32 && !found; py++)
            for (int px = 1; px <= 32 && !found; px++)
                if (BodyZoneAim.ZoneAt(tables, compositor, seen.State.Appearance, frame, (byte)px, (byte)py) == AimZone.RightArm)
                    (x, y, found) = (px, py, true);
        Assert.True(found, "the client's pick finds no right arm where the missing arm was");
        output.WriteLine($"the missing right arm's area: frame {frame} at {x},{y}");

        // every click carries that pixel and zone, and the aim from Alice's eye to it, as her client's pick sends them
        (double bx, double by) = In(w, () => LocomotionSeam.TryGetState(w.World, bobMob.dm_id, out Anomaly.Core.Motion.MotionState s, out _)
            ? (s.X / 256.0, s.Y / 256.0) : (Dm.num(bobMob.x), Dm.num(bobMob.y)));
        ShotAim aim = AimAt(alice, bx, by, (32 - y) * 0.05);
        bool Pick() => alice.Session.Click(new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, (byte)x, (byte)y, AimZone.RightArm), ClickButton.Left, ClickModifiers.None, aim);

        // the surgeon's next tool: the one in hand is dropped, a new one of type T is put in hand
        void Hold<T>() where T : obj_item => In(w, () =>
        {
            if (aliceMob.get_active_held_item() is obj_item old)
                Waiting.NoSleep(aliceMob.dropItemToGround(old));
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.put_in_hands(Dm.@new<T>(aliceMob.loc)))));
        });
        bool Has(float state) => In(w, () => LIMB_HAS_SURGERY_STATE(stump, state));
        // one tg step: a click with the tool in hand, the do-after run to its end; a step whose state does not come is clicked again
        void Step(float seconds, float state)
        {
            for (int attempt = 0; attempt < 3 && !Has(state); attempt++)
            {
                Assert.True(Pick());
                w.Run((int)(seconds * Second) + Second);
            }
            Assert.True(Has(state), "the stump's state did not come; chat: " + string.Join(" | ", texts.TakeLast(4)));
        }

        // 1. the scalpel: the incision cuts the stump's skin and its vessels
        Hold<obj_item_scalpel>();
        Step(1.6f, SURGERY_SKIN_CUT);
        Assert.True(Has(SURGERY_VESSELS_UNCLAMPED));

        // 2. the retractor: the skin is pulled back, the cut is gone
        Hold<obj_item_retractor>();
        Step(2.4f, SURGERY_SKIN_OPEN);
        Assert.False(Has(SURGERY_SKIN_CUT));

        // 3. the hemostat: the bleeders are clamped
        Hold<obj_item_hemostat>();
        Step(2.4f, SURGERY_VESSELS_CLAMPED);
        Assert.False(Has(SURGERY_VESSELS_UNCLAMPED));

        // 4. the arm: a new right arm, made for the surgeon, is in hand; the dismembered one stays where it lies, and the click replaces the stump
        obj_item_bodypart_arm_right spare = null;
        In(w, () =>
        {
            if (aliceMob.get_active_held_item() is obj_item old)
                Waiting.NoSleep(aliceMob.dropItemToGround(old));
            spare = Dm.@new<obj_item_bodypart_arm_right>(aliceMob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.put_in_hands(spare))));
        });
        obj_item_bodypart attached = null;
        for (int attempt = 0; attempt < 3 && attached == null; attempt++)
        {
            Assert.True(Pick());
            w.Run((int)(3.2f * Second) + Second);
            attached = (obj_item_bodypart)In(w, () => bobMob.get_bodypart(BODY_ZONE_R_ARM));
        }

        Assert.NotNull(attached);
        Assert.Same(spare, attached);
        Assert.NotSame(arm, attached);
        Assert.NotSame(bobMob, In(w, () => arm.owner));
        Assert.Same(bobMob, In(w, () => attached.owner));
        Assert.Equal(BODY_ZONE_R_ARM, In(w, () => aliceMob.zone_selected));
        Assert.Contains(texts, t => t.Contains("succeed in replacing", StringComparison.Ordinal) && t.Contains("right arm", StringComparison.Ordinal));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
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
