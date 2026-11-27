using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The radial's Turn around through the real server (DV703): a player hovers a body next to him, the entry is a pick, not a click (an
/// empty hand's click on a body in crit is CPR), and after three seconds a standing body faces him (or turns its back to him if it faced
/// him): one no player steers is turned by the server, a player's own view is asked to turn (protocol version 101); a lying body is turned
/// over, face up to face down and back.
/// </summary>
public class TurnAroundGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    private (RealHeadlessWorld W, RealHeadlessWorld.Player Alice, mob_living_carbon_human Me, List<ContextHintsMessage> Hints) Start(ulong seed)
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        w.Run(10);
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        return (w, alice, (mob_living_carbon_human)w.MobOf(alice), hints);
    }

    // The body on a free tile beside her, its back to her.
    private static void PutBeside(RealHeadlessWorld w, mob_living_carbon_human me, mob_living body)
    {
        using (w.World.Enter())
        {
            float d = new[] { EAST, WEST, NORTH, SOUTH }.First(d => get_step(me, d) is turf_open t && !Dm.truthy(t.density)
                && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) && a != body));
            Waiting.NoSleep(body.forceMove(get_step(me, d)));
            Waiting.NoSleep(body.setDir(d));
        }
    }

    private static ContextHintsMessage Hover(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom target, List<ContextHintsMessage> hints)
    {
        hints.Clear();
        p.Session.Rehover();
        p.Session.Hover(Entity(target.dm_id), w.Now);
        w.Run(4);
        ContextHintsMessage answer = hints.LastOrDefault(h => h.Target == target.dm_id);
        Assert.NotNull(answer);
        return answer;
    }

    // Picks Turn around (a pick, not a click), checks nothing turned before the three seconds are up, and waits them out.
    private void TurnAround(RealHeadlessWorld w, RealHeadlessWorld.Player alice, atom body, List<ContextHintsMessage> hints, Func<float> facing)
    {
        ContextHintsMessage answer = Hover(w, alice, body, hints);
        output.WriteLine(string.Join(", ", answer.Hints.Select(h => h.Label + " " + h.Action)));
        RadialEntry entry = RadialModel.Build(answer, 0, true).Single(r => r.Label == "Turn around");
        Assert.Equal(RadialKind.Extra, entry.Kind);
        float before = facing();
        Assert.True(alice.Session.ContextPick(Entity(body.dm_id), entry.Label));
        w.Run(2 * Second);
        Assert.Equal(before, facing()); // the do_after is still running
        w.Run(2 * Second);
    }

    // A lying body is offered the radial's Turn over (DV690), not Turn around (DV703: standing bodies only): one in crit, whose empty-hand click
    // would be CPR, and one buckled to an operating table.
    [Fact]
    public void A_lying_body_is_offered_turn_over_not_turn_around()
    {
        var (w, alice, me, hints) = Start(13761);
        using (w)
        {
            RealHeadlessWorld.Player bob = w.Join("Bob");
            var body = (mob_living_carbon_human)w.MobOf(bob);
            w.Run(10);
            PutBeside(w, me, body);
            using (w.World.Enter())
                Waiting.NoSleep(body.adjust_oxy_loss(150));
            w.Run(Second);
            Assert.Equal(Defines.HARD_CRIT, (int)Dm.num(body.stat));
            byte Seen() => alice.Session.Replica.Entities.Single(e => e.Id == body.dm_id).State.Posture;
            Assert.True(PostureBits.IsLying(Seen()));
            AssertLyingOffers(w, alice, body, hints);

            using (w.World.Enter())
            {
                Waiting.NoSleep(body.adjust_oxy_loss(-150));
                var table = Dm.@new<obj_structure_table_optable>(body.loc);
                Assert.True(Dm.truthy(Waiting.NoSleep(table.buckle_mob(body))));
            }
            w.Run(Second);
            Assert.True(PostureBits.IsLying(Seen()));
            AssertLyingOffers(w, alice, body, hints);
        }
    }

    private void AssertLyingOffers(RealHeadlessWorld w, RealHeadlessWorld.Player alice, atom body, List<ContextHintsMessage> hints)
    {
        ContextHintsMessage answer = Hover(w, alice, body, hints);
        output.WriteLine(string.Join(", ", answer.Hints.Select(h => h.Label + " " + h.Action)));
        Assert.Contains(answer.Hints, h => h.Label == "Turn over");
        Assert.DoesNotContain(answer.Hints, h => h.Label == "Turn around");
    }

    [Fact]
    public void A_standing_body_with_no_player_is_turned_to_face_the_player_and_then_away()
    {
        var (w, alice, me, hints) = Start(13762);
        using (w)
        {
            mob_living_carbon_human body;
            using (w.World.Enter())
                body = Dm.@new<mob_living_carbon_human>(me.loc);
            w.Run(Second);
            PutBeside(w, me, body);
            w.Run(Second);
            TurnAround(w, alice, body, hints, () => Dm.num(body.dir));
            w.Run(Second);
            using (w.World.Enter())
                Assert.Equal(Dm.num(get_dir(body, me)), Dm.num(body.dir)); // and it stays so
            AssertSeenFacing(w, alice, me, body, toward: true);
            // facing her, it turns its back to her
            TurnAround(w, alice, body, hints, () => Dm.num(body.dir));
            using (w.World.Enter())
                Assert.Equal(REVERSE_DIR(Dm.num(get_dir(body, me))), Dm.num(body.dir));
            AssertSeenFacing(w, alice, me, body, toward: false);
        }
    }

    [Fact]
    public void A_standing_body_its_player_left_is_seen_to_turn()
    {
        var (w, alice, me, hints) = Start(13765);
        using (w)
        {
            RealHeadlessWorld.Player bob = w.Join("Bob");
            var body = (mob_living_carbon_human)w.MobOf(bob);
            w.Run(10);
            PutBeside(w, me, body);
            w.Run(Second);
            w.Leave(bob);
            w.Run(Second);
            TurnAround(w, alice, body, hints, () => Dm.num(body.dir));
            w.Run(Second);
            AssertSeenFacing(w, alice, me, body, toward: true);
        }
    }

    // What she sees: the body's replicated yaw points at her (or away from her).
    private static void AssertSeenFacing(RealHeadlessWorld w, RealHeadlessWorld.Player alice, mob me, mob body, bool toward)
    {
        byte want;
        using (w.World.Enter())
            want = (byte)Dm.num(get_dir(body, me));
        if (!toward)
            want = (byte)REVERSE_DIR(want);
        bool capsule;
        using (w.World.Enter())
            capsule = LocomotionSeam.IsRegistered(body);
        EntityState seen = alice.Session.Replica.Entities.Single(e => e.Id == body.dm_id).State;
        Assert.Equal(want, capsule ? MotionFacing.Nearest((ushort)(seen.Yaw << 8)) : seen.Dir); // a capsule is drawn by its yaw, the rest by dir
    }

    [Fact]
    public void A_standing_players_own_view_is_asked_to_turn_to_face_the_player()
    {
        var (w, alice, me, hints) = Start(13763);
        using (w)
        {
            RealHeadlessWorld.Player bob = w.Join("Bob");
            var body = (mob_living_carbon_human)w.MobOf(bob);
            w.Run(10);
            PutBeside(w, me, body);
            w.Run(Second);
            byte asked = bob.Session.Replica.Own.Params.TurnSeq;
            TurnAround(w, alice, body, hints, () => bob.Session.Replica.Own.Params.TurnSeq);
            MotionParams p = bob.Session.Replica.Own.Params;
            Assert.NotEqual(asked, p.TurnSeq);
            byte toward;
            using (w.World.Enter())
                toward = (byte)Dm.num(get_dir(body, me));
            Assert.Equal(toward, MotionFacing.Nearest(p.TurnYaw));
        }
    }
}
