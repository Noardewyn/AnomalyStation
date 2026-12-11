using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// How bodies reach the clients through the real server: a bar stool's sitter carries tg's sitting offset (chair.dm:376, pixel_z 7) in the
/// look the clients draw him raised by, gone when he gets up; and the radial tightens the grip on a pulled body outside combat mode, where
/// the ctrl-click lets go, with tg's own word for that click.
/// </summary>
public class BodyPresentationGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static turf Beside(mob me) => Dm.each(range(1, me)).OfType<turf>()
        .Where(t => t is turf_open && !Dm.truthy(t.density) && t != me.loc && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density)))
        .First();

    private static ClickTarget On(atom target) => new(TargetKind.Entity, target.dm_id, 0, 0, 0, 16, 16, AimZone.None);

    private static int PixelZSeen(ReplicaWorld replica, atom who)
    {
        Assert.True(replica.TryGet(who.dm_id, out ReplicaEntity seen));
        Assert.True(replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry look));
        return look.PixelZ;
    }

    [Fact]
    public void A_bar_stools_sitter_is_seen_with_tgs_sitting_offset()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19165, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Sitter");
        RealHeadlessWorld.Player q = w.Join("Barman");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.Run(10);
        var stool = In(w, () => Dm.@new<obj_structure_chair_stool_bar>(me.loc));
        w.Run(Second);
        Do(w, () => Assert.True(Dm.truthy(Waiting.NoSleep(stool.buckle_mob(me, force: Dm.TRUE)))));
        w.Run(Second);
        Assert.Equal(7, PixelZSeen(q.Session.Replica, me));
        Assert.Equal(7, PixelZSeen(p.Session.Replica, me));

        Do(w, () => Waiting.NoSleep(stool.unbuckle_mob(me, force: Dm.TRUE)));
        w.Run(Second);
        Assert.Equal(0, PixelZSeen(q.Session.Replica, me));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_radial_grips_a_pulled_body_tighter_outside_combat_mode()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19166, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        Do(w, () => Waiting.NoSleep(bobMob.forceMove(Beside(aliceMob))));
        w.Run(Second);
        Do(w, () => Waiting.NoSleep(aliceMob.start_pulling(bobMob)));
        w.Run(Second);
        Assert.Same(bobMob, In(w, () => aliceMob.pulling));
        Assert.False(In(w, () => Dm.truthy(aliceMob.combat_mode)));

        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Session.Rehover();
        Assert.True(alice.Session.Hover(On(bobMob), w.Now), "the hover went out");
        w.Run(6);
        ContextHintsMessage last = hints.LastOrDefault(h => h.Target == bobMob.dm_id);
        Assert.NotNull(last);
        // tg's ctrl-click entry would let go here: the radial's own Grip tightens instead, and Stop pulling stays
        Assert.Contains(last.Hints, h => h.Label == "Grip" && h.Action == ContextHintAction.Extra);
        Assert.DoesNotContain(last.Hints, h => h.Action == ContextHintAction.Click && h.Modifiers == ClickModifiers.Ctrl);
        Assert.Contains(last.Hints, h => h.Label == "Stop pulling");

        Assert.True(alice.Session.ContextPick(On(bobMob), "Grip"));
        w.Run(Second);
        Assert.Equal(GRAB_AGGRESSIVE, In(w, () => aliceMob.grab_state));
        Assert.Same(bobMob, In(w, () => aliceMob.pulling));
        // the next grip is tg's next word, and the list never offers it in combat mode, where the ctrl-click itself tightens it
        Assert.Contains((RadialExtra.Grip, "Choke"), In(w, () => RadialExtras.Of(aliceMob, bobMob)));
        alice.Session.ToggleCombatMode();
        w.Run(5);
        Assert.DoesNotContain(In(w, () => RadialExtras.Of(aliceMob, bobMob)), e => e.Kind == RadialExtra.Grip);
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
