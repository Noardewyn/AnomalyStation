using Anomaly.Core.DmShim;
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
/// Protocol version 9 (M4v slice 1, D143): BYOND's animate() chains reach the clients as the entity's Animation field, with the
/// vars' values before the call as the chain's start (docs/ai/specs/protocol.md section 18).
/// </summary>
public class AnimateReplicationTests(ITestOutputHelper output)
{
    [Fact]
    public void A_dropped_item_glides_down_from_the_hand_on_the_replica()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        mob_living aliceMob = w.MobOf(alice);
        w.Run(10);
        obj_item_crowbar crowbar;
        using (w.World.Enter())
        {
            crowbar = Dm.@new<obj_item_crowbar>(aliceMob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.put_in_hands(crowbar))));
        }
        w.Run(5);
        Assert.DoesNotContain(alice.Session.Replica.Entities, e => e.Id == crowbar.dm_id); // in the hand: no entity
        long droppedAt;
        using (w.World.Enter())
        {
            // tg's dropItemToGround (inventory.dm) ends in do_drop_animation (items.dm:1563): from the mob's tile it starts 10 pixels up,
            // 6 to a side, transparent, turned 30 degrees and shrunk to 0.7, and animates back over 3 ds with CUBIC_EASING
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.dropItemToGround(crowbar))));
            droppedAt = w.World.Tick;
        }
        EntityAnimation seen = null;
        w.Run(3, _ => seen ??= alice.Session.Replica.Entities.SingleOrDefault(e => e.Id == crowbar.dm_id)?.Animation);
        Assert.NotNull(seen);
        AnimationTrack track = Assert.Single(seen.Tracks);
        output.WriteLine($"dropped at {droppedAt}, track from {track.StartTick}: start {track.Start}, step {track.Steps[0]}");
        Assert.False(track.Parallel);
        Assert.Equal(1, track.Loop);
        Assert.True(track.StartTick >= droppedAt && track.StartTick <= droppedAt + 1);
        AnimationStep step = Assert.Single(track.Steps);
        Assert.Equal(3f, step.Time);
        Assert.Equal(AnimationEasing.Cubic, step.Easing);
        Assert.Equal(AnimatedVar.PixelX | AnimatedVar.PixelY | AnimatedVar.Alpha | AnimatedVar.Transform, step.Vars.Mask);
        Assert.Equal(step.Vars.Mask, track.Start.Mask);
        Assert.Equal(0f, track.Start.Alpha);
        Assert.Equal(255f, step.Vars.Alpha);
        Assert.Equal(10f, track.Start.PixelY);
        Assert.Equal(6f, Math.Abs(track.Start.PixelX));
        Assert.Equal(0.7f, MathF.Sqrt(track.Start.A * track.Start.A + track.Start.D * track.Start.D), 3);
        Assert.Equal(1f, step.Vars.A, 3);

        // The animation ends: the field goes back to none, and a late joiner gets none.
        w.Run(MotionMath.TicksPerSecond);
        Assert.Null(alice.Session.Replica.Entities.Single(e => e.Id == crowbar.dm_id).Animation);
    }

    [Fact]
    public void A_parallel_later_step_fades_out_beside_the_move_before_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        mob_living aliceMob = w.MobOf(alice);
        w.Run(10);
        obj_item_crowbar crowbar;
        using (w.World.Enter())
            crowbar = Dm.@new<obj_item_crowbar>(aliceMob.loc);
        w.Run(5);
        using (w.World.Enter())
        {
            // tg's animate_ui_element (_tutorial.dm:144): fade in, wait, move, and a fade out marked ANIMATION_PARALLEL that runs beside the move
            crowbar.alpha = 0;
            Dm.animate(crowbar, Dm.named("time", 5), Dm.named("alpha", 255), Dm.named("easing", Dm.CUBIC_EASING));
            Dm.animate(Dm.named("time", 14));
            Dm.animate(Dm.named("transform", Dm.matrix(1, 0, -48, 0, 1, -100)), Dm.named("time", 20), Dm.named("easing", Dm.bitor(Dm.SINE_EASING, Dm.EASE_IN)));
            Dm.animate(Dm.named("alpha", 0), Dm.named("time", 24), Dm.named("easing", Dm.bitor(Dm.CUBIC_EASING, Dm.EASE_IN)), Dm.named("flags", Dm.ANIMATION_PARALLEL));
        }
        EntityAnimation seen = null;
        w.Run(3, _ => seen ??= alice.Session.Replica.Entities.SingleOrDefault(e => e.Id == crowbar.dm_id)?.Animation);
        Assert.NotNull(seen);
        Assert.Equal(2, seen.Tracks.Length);
        AnimationTrack main = seen.Tracks[0], fade = seen.Tracks[1];
        Assert.False(main.Parallel);
        Assert.Equal(new[] { 5f, 14f, 20f }, main.Steps.Select(s => s.Time));
        Assert.True(fade.Parallel);
        Assert.Equal(main.StartTick, fade.StartTick);
        // the sub-sequence waits until the move starts (5 + 14 ds), then fades over 2.4 s: transparent at 4.3 s, while the move ends at 3.9 s
        Assert.Equal(new[] { 19f, 24f }, fade.Steps.Select(s => s.Time));
        Assert.Equal(AnimatedVar.None, fade.Steps[0].Vars.Mask);
        Assert.Equal(255f, fade.Start.Alpha);
        Assert.False(main.Steps[2].Vars.Has(AnimatedVar.Alpha));

        // The client's playback over the appearance (which holds the chain's end: alpha 0): opaque while it waits, transparent by 4.3 s.
        var appearance = new Anomaly.Client.Shared.Icons.AnimatedBase(0, 0, 0, 0, 0, 0xFFFFFFFFu, Anomaly.Client.Shared.Icons.Affine.FromMatrix(new[] { 1f, 0f, -48f, 0f, 1f, -100f }));
        double TicksAt(double seconds) => main.StartTick + seconds * MotionMath.TicksPerSecond;
        Assert.True(Anomaly.Client.Shared.Icons.AnimationPlayback.TryEvaluate(seen, TicksAt(1.8), MotionMath.TicksPerSecond, appearance, out var waiting, composedAlpha: 255));
        Assert.Equal(1.0, waiting.Alpha, 3);
        Assert.True(Anomaly.Client.Shared.Icons.AnimationPlayback.TryEvaluate(seen, TicksAt(4.25), MotionMath.TicksPerSecond, appearance, out var late, composedAlpha: 255));
        Assert.True(late.Alpha < 0.1, $"alpha {late.Alpha} at 4.25 s");
        Assert.False(Anomaly.Client.Shared.Icons.AnimationPlayback.TryEvaluate(seen, TicksAt(4.4), MotionMath.TicksPerSecond, appearance, out _, composedAlpha: 255));
    }

    [Fact]
    public void A_staggered_mob_sways_on_the_replica()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7, TimeoutSteps = 400 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        mob_living aliceMob = w.MobOf(alice);
        w.Run(10);
        using (w.World.Enter())
            Waiting.NoSleep(aliceMob.adjust_staggered(5 * SECONDS));
        AnimationTrack sway = null;
        w.Run(60, _ =>
        {
            EntityAnimation a = bob.Session.Replica.Entities.SingleOrDefault(e => e.Id == aliceMob.dm_id)?.Animation;
            sway ??= a?.Tracks.FirstOrDefault(t => t.Steps.Length == 3 && t.Steps[0].Vars.Has(AnimatedVar.PixelW));
        });
        Assert.NotNull(sway);
        output.WriteLine($"sway from {sway.StartTick}: {string.Join(", ", sway.Steps.Select(s => s.Vars.PixelW + " over " + s.Time))}");
        // tg's do_stagger_animation (staggered.dm:45): pixel_w +3, -6, +3 relative, a parallel chain over 0.8 s
        Assert.True(sway.Parallel);
        Assert.Equal(new[] { 3f, -6f, 3f }, sway.Steps.Select(s => s.Vars.PixelW));
        Assert.Equal(new[] { 2f, 4f, 2f }, sway.Steps.Select(s => s.Time));
        Assert.All(sway.Steps, s => Assert.Equal(AnimationStepFlags.Relative, s.Flags));
        Assert.True(sway.Start.Has(AnimatedVar.PixelW));
    }
}
