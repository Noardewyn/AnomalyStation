using Anomaly.Core.DmShim;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Core.Tg;

/// <summary>
/// DEVIATION(DV1082): a dead basic mob (tg's <c>mob/living/basic</c>, stat DEAD) is drawn lying on its side and is not solid there. tg's
/// <c>look_dead</c> makes it undense (TRAIT_UNDENSE, basic.dm), so a walker goes over it, as over a lying body. The one rule that the server's capsule
/// posture (<c>LocomotionSeam</c>) and the posture byte sent to the clients (<c>ReplicatedFields.WirePosture</c>) both use, so the client's prediction
/// and the server agree about the corpse.
/// </summary>
public static class DeadBasicLying
{
    /// <summary>
    /// A dead basic mob that tg makes undense (tg's <c>mob/living/basic</c>, stat DEAD, without <c>REMAIN_DENSE_WHILE_DEAD</c>: <c>look_dead</c> skips
    /// the undense trait for a mob that keeps it). Such a mob stays standing and solid.
    /// </summary>
    public static bool IsDeadBasicMob(mob_living mob)
        => mob is mob_living_basic basic && Dm.num(mob.stat) == DEAD && !Dm.truthy(Dm.bitand(basic.basic_mob_flags, REMAIN_DENSE_WHILE_DEAD));

    /// <summary>Buckled to something that forces its buckled mob standing (tg's <c>buckle_lying</c> 0, a chair).</summary>
    public static bool SeatsUpright(mob_living mob) => mob.buckled is atom_movable seat && seat.buckle_lying == 0f;

    /// <summary>A dead basic mob that lies on its side: dead, and not seated upright.</summary>
    public static bool IsDeadBasicLying(mob_living mob) => IsDeadBasicMob(mob) && !SeatsUpright(mob);

    /// <summary>The body lies, for the wire and for the capsule: tg's LYING_DOWN body position, or a dead basic mob lying on its side.</summary>
    public static bool Lies(mob_living mob) => Dm.num(mob.body_position) == LYING_DOWN || IsDeadBasicLying(mob);
}
