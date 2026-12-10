using Anomaly.Client.Shared;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV1435, DV1436 through the real server with headless clients: what Bob's state does to his own first-person view and walk, and to
/// nobody else's: cannabis lifts the colours, a stimulant streaks the view's edges in a pulse, poisoning tints and pulses it, being
/// drunk doubles the picture in a turning circle and makes the walk weave, dizziness sways the view, jitter trembles it.
/// </summary>
public class ImpairedViewGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static IReadOnlyList<FilterEntry> Now(RealHeadlessWorld.Player p, int ticksAhead = 0)
        => ViewBlur.Playing(p.Session.Replica, p.Session.Replica.Tick + ticksAhead);

    [Fact]
    public void Drugs_poison_and_drink_each_change_only_Bobs_view()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 10435, TimeoutSteps = 40000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        Assert.Empty(bob.Session.Replica.GamePlaneFilters);

        // cannabis: a richer, brighter picture and nothing else
        alice.Session.DevCommand("reagent Bob /datum/reagent/drug/cannabis 5");
        w.Run(8 * Second);
        (float r, float g, float b) = ViewBlur.ApplySteps(ViewBlur.ColorSteps(Now(bob)), 0.6f, 0.4f, 0.4f);
        output.WriteLine($"dull red through cannabis: {r}, {g}, {b}");
        Assert.True(r - g > 0.24f, "the colours are richer");
        Assert.Empty(ViewBlur.Waves(Now(bob), 1080));
        Assert.Empty(alice.Session.Replica.GamePlaneFilters);
        Do(w, () => Waiting.NoSleep(((datum_reagents)bobMob.reagents).clear_reagents()));
        Do(w, () => bobMob.remove_status_effect(typeof(datum_status_effect_stoned)));
        w.Run(4 * Second);
        Assert.Empty(bob.Session.Replica.GamePlaneFilters);

        // methamphetamine: the edges streak outward in a pulse, the middle stays sharp
        alice.Session.DevCommand("reagent Bob /datum/reagent/drug/methamphetamine 5");
        w.Run(4 * Second);
        float least = float.MaxValue, most = 0f;
        for (int t = 0; t < Second; t++)
        {
            (float size, _, _, float sharp) = ViewBlur.Radial(Now(bob, t), 1080);
            Assert.True(sharp > 0f, "the middle of the view is left sharp");
            least = MathF.Min(least, size);
            most = MathF.Max(most, size);
        }
        output.WriteLine($"the tunnel's size: {least} to {most}");
        Assert.True(least > 0f && most > least * 1.5f, "the streaks pulse");
        Assert.NotNull(ViewBlur.ColorMatrix(Now(bob)));
        Do(w, () => Waiting.NoSleep(((datum_reagents)bobMob.reagents).clear_reagents()));
        w.Run(4 * Second);
        Assert.Empty(bob.Session.Replica.GamePlaneFilters);

        // poison: a washed-out yellow-green that breathes, with a wave from the second level
        Do(w, () => Waiting.NoSleep(bobMob.adjust_tox_loss(45, forced: 1f)));
        w.Run(4 * Second);
        Assert.Equal(2, ViewEffects.ToxicLevel(bobMob));
        (r, g, b) = ViewBlur.ApplySteps(ViewBlur.ColorSteps(Now(bob)), 0.5f, 0.5f, 0.5f);
        output.WriteLine($"grey through poison: {r}, {g}, {b}");
        Assert.True(g > r && r > b, "grey turns yellow-green");
        Assert.Single(ViewBlur.Waves(Now(bob), 1080));
        Do(w, () => Waiting.NoSleep(bobMob.adjust_tox_loss(-45, forced: 1f)));
        w.Run(4 * Second);
        Assert.Empty(bob.Session.Replica.GamePlaneFilters);

        // drunk: the picture doubles in a turning circle, wider the drunker, and the walk weaves
        Do(w, () => Waiting.NoSleep(bobMob.set_drunk_effect(45)));
        w.Run(4 * Second);
        (float x1, float y1) = ViewBlur.Ghost(Now(bob), 1080);
        (float x2, float y2) = ViewBlur.Ghost(Now(bob, Second), 1080);
        float mild = MathF.Sqrt(x1 * x1 + y1 * y1);
        output.WriteLine($"double vision at 45: ({x1}, {y1}) then ({x2}, {y2})");
        Assert.True(mild > 3f, "the picture is doubled");
        Assert.True(MathF.Abs(x1 - x2) + MathF.Abs(y1 - y2) > 1f, "the copies turn");
        byte weave = bob.Session.Replica.Own.Params.Stagger;
        Assert.True(weave > 0, "Bob's walk weaves");
        Assert.Equal(0, alice.Session.Replica.Own.Params.Stagger);
        Assert.Empty(alice.Session.Replica.GamePlaneFilters);
        Do(w, () => Waiting.NoSleep(bobMob.set_drunk_effect(85)));
        w.Run(4 * Second);
        (x1, y1) = ViewBlur.Ghost(Now(bob), 1080);
        Assert.True(MathF.Sqrt(x1 * x1 + y1 * y1) > mild * 1.5f, "drunker: the copies stand further apart");
        Assert.True(bob.Session.Replica.Own.Params.Stagger > weave, "drunker: the walk weaves more");
        Do(w, () => Waiting.NoSleep(bobMob.set_drunk_effect(0)));
        Do(w, () => bobMob.remove_status_effect(typeof(datum_status_effect_dizziness)));
        Do(w, () => bobMob.remove_status_effect(typeof(datum_status_effect_confusion)));
        Do(w, () => Waiting.NoSleep(bobMob.set_eye_blur(0)));
        w.Run(4 * Second);
        Assert.Equal((0f, 0f), ViewBlur.Ghost(Now(bob), 1080));
        Assert.Equal(0, bob.Session.Replica.Own.Params.Stagger);

        // jitter trembles the own view; confusion makes the walk weave
        Do(w, () => Waiting.NoSleep(bobMob.set_jitter(60 * SECONDS)));
        Do(w, () => Waiting.NoSleep(bobMob.set_confusion(20 * SECONDS)));
        w.Run(2 * Second);
        Assert.True(bob.Session.Replica.Own.Params.Tremor > 0, "Bob's view trembles");
        Assert.True(bob.Session.Replica.Own.Params.Stagger > 60, "confused: the walk weaves");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void An_unsteady_walk_weaves_and_drags_the_same_for_the_same_frame()
    {
        var straight = new MotionInput(1, 0, 127, 0, MotionInputFlags.None);
        Assert.Equal(straight, MotionStep.Staggered(in straight, 0));
        int left = 0, right = 0, shortest = int.MaxValue, longest = 0;
        for (uint seq = 0; seq < 600; seq++)
        {
            MotionInput frame = straight with { Seq = seq };
            MotionInput walked = MotionStep.Staggered(in frame, 255);
            Assert.Equal(walked, MotionStep.Staggered(in frame, 255)); // the frame's number alone decides it
            Assert.Equal(frame.Yaw, walked.Yaw);
            Assert.True(walked.MoveY > 0, "the walk still goes forward");
            if (walked.MoveX < -20) left++;
            if (walked.MoveX > 20) right++;
            int length = (int)MathF.Sqrt(walked.MoveX * walked.MoveX + walked.MoveY * walked.MoveY);
            shortest = Math.Min(shortest, length);
            longest = Math.Max(longest, length);
        }
        output.WriteLine($"left {left}, right {right}, speed {shortest} to {longest}");
        Assert.True(left > 60 && right > 60, "it swings to both sides");
        Assert.True(shortest < 90 && longest > 115, "it slows and recovers");
        MotionInput faint = MotionStep.Staggered(straight with { Seq = 40 }, 30);
        Assert.True(Math.Abs((int)faint.MoveX) < 20, "a little unsteady: a little swing");
    }

    [Fact]
    public void A_dizzy_view_sways_and_comes_to_rest()
    {
        var camera = new CameraLayer();
        camera.Reset(false);
        camera.Sway = 1f;
        float widest = 0f;
        for (int i = 0; i < 600; i++)
            widest = MathF.Max(widest, MathF.Abs(camera.Update(1 / 60.0, false, 0, false).YawRadians));
        Assert.True(camera.Wobbling);
        Assert.InRange(widest, CameraLayer.SwayYawRadians * 0.5f, CameraLayer.SwayYawRadians * 1.01f);
        camera.Sway = 0f;
        for (int i = 0; i < 600; i++)
            camera.Update(1 / 60.0, false, 0, false);
        Assert.False(camera.Wobbling);
        Assert.Equal(0f, camera.Update(1 / 60.0, false, 0, false).YawRadians);
    }
}
