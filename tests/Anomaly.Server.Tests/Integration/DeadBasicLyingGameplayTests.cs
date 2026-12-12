using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Replication;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DEVIATION(DV1082): a dead basic mob (tg's <c>mob/living/basic</c>, such as a map's alien) is sent lying on its side. Through the real server,
/// the alien's body position and lying angle are checked as tg has them (no tg change), and a player's client sees it lying on a side while it is
/// dead, standing again once revived, standing while buckled upright to a chair, and gone when gibbed.
/// </summary>
public class DeadBasicLyingGameplayTests
{
    [Fact]
    public void A_dead_basic_alien_is_seen_lying_on_its_side_and_stands_again_when_revived()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 64, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(20);
        mob_living_basic_alien alien = In(w, () =>
        {
            turf at = get_turf(w.MobOf(alice));
            return Dm.@new<mob_living_basic_alien>(locate(at.x + 2, at.y, at.z));
        });
        w.Run(20);
        Assert.False(PostureBits.IsLying(Seen(alice, alien).State.Posture), "alive: it stands");

        In(w, () => { Waiting.NoSleep(alien.death()); return 0; });
        w.Run(40);

        Assert.Equal(DEAD, Dm.num(alien.stat));
        Assert.Equal(STANDING_UP, Dm.num(alien.body_position)); // tg's own state: a basic mob never lies down
        // tg's floored start turns a basic mob to east or west without laying its body position down
        float side = Dm.num(alien.lying_angle);
        Assert.True(side == LYING_ANGLE_EAST || side == LYING_ANGLE_WEST, "dead: tg turned it to a side");
        byte dead = Seen(alice, alien).State.Posture;
        Assert.True(PostureBits.IsLying(dead), "dead: the client sees it lying");
        Assert.True(PostureBits.IsLimp(dead));
        Assert.Equal((int)side, PostureBits.LyingAngle(dead));
        Assert.Equal(0, w.World.RuntimeErrorCount);

        In(w, () => { Waiting.NoSleep(alien.revive()); return 0; });
        w.Run(40);

        Assert.Equal(0f, Dm.num(alien.stat)); // 0 is conscious (tg has no define for it)
        Assert.False(PostureBits.IsLying(Seen(alice, alien).State.Posture), "revived: it stands again");
    }

    [Fact]
    public void A_gibbed_dead_basic_alien_is_gone_from_the_client()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 65, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(20);
        mob_living_basic_alien alien = In(w, () =>
        {
            turf at = get_turf(w.MobOf(alice));
            return Dm.@new<mob_living_basic_alien>(locate(at.x + 2, at.y, at.z));
        });
        w.Run(20);
        In(w, () => { Waiting.NoSleep(alien.death()); return 0; });
        w.Run(40);
        Assert.True(PostureBits.IsLying(Seen(alice, alien).State.Posture));

        In(w, () => { Waiting.NoSleep(alien.gib()); return 0; });
        w.Run(40);

        Assert.False(alice.Session.Replica.TryGet(alien.dm_id, out _), "the gibbed body is no longer replicated");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_dead_basic_alien_buckled_upright_to_a_chair_is_seen_standing_and_lies_on_a_side_once_unbuckled()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 66, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(20);
        (mob_living_basic_alien alien, obj_structure_chair chair) = In(w, () =>
        {
            turf at = get_turf(w.MobOf(alice));
            return (Dm.@new<mob_living_basic_alien>(locate(at.x + 2, at.y, at.z)), Dm.@new<obj_structure_chair>(locate(at.x + 2, at.y, at.z)));
        });
        w.Run(20);
        In(w, () => { Waiting.NoSleep(alien.death()); return 0; });
        w.Run(40);
        Assert.True(PostureBits.IsLying(Seen(alice, alien).State.Posture), "dead: lying on a side");

        In(w, () => { Waiting.NoSleep(chair.buckle_mob(alien, force: Dm.TRUE)); return 0; }); // a chair forces its buckled mob upright (buckle_lying 0)
        w.Run(40);
        Assert.Equal(0f, Dm.num(alien.lying_angle)); // tg's own state
        Assert.False(PostureBits.IsLying(Seen(alice, alien).State.Posture), "buckled upright to the chair: seen standing");

        In(w, () => { Waiting.NoSleep(chair.unbuckle_mob(alien, force: Dm.TRUE)); return 0; });
        w.Run(40);
        byte fallen = Seen(alice, alien).State.Posture;
        Assert.True(PostureBits.IsLying(fallen), "unbuckled while dead: lies again");
        Assert.True(PostureBits.IsLimp(fallen));
        Assert.Contains(PostureBits.LyingAngle(fallen), new[] { LYING_ANGLE_EAST, LYING_ANGLE_WEST }); // no tg angle left, so the side by its id
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_player_walks_over_a_dead_player_controlled_basic_mob_as_the_client_predicts()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7001, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(20);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var aliceHuman = (mob_living_carbon_human)w.MobOf(alice);
        (int cx, int cy, int z) = In(w, () => ((int)Dm.num(bobMob.x), (int)Dm.num(bobMob.y), (int)Dm.num(bobMob.z)));
        // the alien stands one tile north of Bob (Yaw 0 is north); the tile two north is a wall, so Bob's reach ends in the alien's tile
        mob_living_basic_alien alien = In(w, () => Dm.@new<mob_living_basic_alien>(locate(cx, cy + 1, z)));
        In(w, () => { Waiting.Detach(aliceHuman.mind.transfer_to(alien)); return 0; });
        w.Run(20);
        Assert.Equal(alien.dm_id, alice.Client.OwnEntity);

        // while alive the alien blocks Bob
        bob.Yaw = 0;
        bob.Keys = MoveKeys.Forward;
        w.Run(40);
        bob.Keys = MoveKeys.None;
        w.Run(20);
        Assert.True(w.ServerState(bob).Y / 256.0 < cy + 1, "a living basic mob blocks the walk");

        // it dies and Alice ghosts off it: tg makes a dead basic mob undense, so the corpse does not block
        In(w, () => { Waiting.NoSleep(alien.death()); return 0; });
        w.Run(20);
        In(w, () => { alien.ghostize(Dm.TRUE); return 0; });
        w.Run(40);

        // Bob's client sees the corpse lying, and the server's capsule is prone: the one rule both use, as tg's undense corpse
        Assert.True(PostureBits.IsLying(Seen(bob, alien).State.Posture), "Bob's client sees the corpse lying");
        Assert.True(In(w, () => LocomotionSeam.TryGetState(w.World, alien.dm_id, out MotionState state, out _) && state.Posture == Posture.Lying),
            "the server's capsule of the corpse is prone, so not solid");

        In(w, () => { Waiting.NoSleep(bobMob.forceMove(locate(cx, cy, z))); return 0; });
        w.Run(40);
        long correctionsBefore = bob.Counters.Corrections;
        bob.Yaw = 0;
        bob.Keys = MoveKeys.Forward;
        w.Run(40);
        bob.Keys = MoveKeys.None;
        w.Run(30);
        long walkCorrections = bob.Counters.Corrections - correctionsBefore;
        // the server walks Bob into the corpse's tile (a solid corpse would stop him short of cy + 1)
        Assert.True(w.ServerState(bob).Y / 256.0 > cy + 1, "the server walked Bob into the corpse's tile");
        // a client that kept the corpse solid would be corrected back on each step; the free walk takes about one correction
        Assert.True(walkCorrections <= 3, $"Bob's client was corrected {walkCorrections} times walking over the corpse");
        double settledGap = Math.Abs(bob.Session.Prediction.Predicted.Y - w.ServerState(bob).Y) / 256.0;
        Assert.True(settledGap < 0.1, $"the client predicted Bob {settledGap:0.00} tiles away from the server once he stopped");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_dead_basic_mob_that_remains_dense_stays_standing_solid_and_is_not_turned()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 67, TimeoutSteps = 4000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(20);
        mob_living_basic_alien alien = In(w, () =>
        {
            turf at = get_turf(w.MobOf(alice));
            return Dm.@new<mob_living_basic_alien>(locate(at.x + 2, at.y, at.z));
        });
        w.Run(20);
        // a player's mind in it gives the alien a capsule (the server's locomotion only holds the mobs a player controls), as in the walk test
        var aliceHuman = (mob_living_carbon_human)w.MobOf(alice);
        In(w, () => { Waiting.Detach(aliceHuman.mind.transfer_to(alien)); return 0; });
        w.Run(20);
        Assert.Equal(alien.dm_id, alice.Client.OwnEntity);
        // a basic mob that keeps REMAIN_DENSE_WHILE_DEAD (a map helper can set it): tg does not make its corpse undense
        In(w, () => { alien.basic_mob_flags = Dm.bitor(alien.basic_mob_flags, REMAIN_DENSE_WHILE_DEAD); return 0; });
        In(w, () => { Waiting.NoSleep(alien.death()); return 0; });
        w.Run(40);
        In(w, () => { alien.ghostize(Dm.TRUE); return 0; }); // Alice ghosts off the corpse, as in the walk test
        w.Run(40);

        Assert.Equal(DEAD, Dm.num(alien.stat));
        Assert.False(PostureBits.IsLying(Seen(alice, alien).State.Posture), "dead, remains dense: the client sees it standing");
        Assert.False(DeadBasicLying.Lies(alien), "the shared rule keeps it standing");
        Assert.True(In(w, () => LocomotionSeam.TryGetState(w.World, alien.dm_id, out MotionState state, out _) && state.Posture == Posture.Standing),
            "the server's capsule of the corpse is registered and stays solid");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ReplicaEntity Seen(RealHeadlessWorld.Player p, mob_living_basic_alien alien)
        => p.Session.Replica.Entities.Single(e => e.Id == alien.dm_id);
}
