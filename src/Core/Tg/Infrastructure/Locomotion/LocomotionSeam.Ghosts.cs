using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// Owner: the ghost's free flight (the owner, 2026-10-19). The capsules of ghosts (tg's observers): continuous, through walls,
// their crossings tg's own client/Move gate for a mob that is not living and the observer's Move.
// DEVIATION(DV917): the blob's overmind (/mob/eye/blob) flies the same capsule at the ghost's speed, its crossings the same gate and the
// overmind's own Move (overmind.dm:382: anywhere off shuttles and groundless turfs before its core is placed, then within a tile of a
// blob). tg steps it a tile at a time by the same gate. Unlike a ghost it is not predicted: the server flies it from the player's frames
// (ServerFlown), as the AI's eye is flown (DV423), so a crossing its Move refuses never moves the client's view first.

public static partial class LocomotionSeam
{
    /// <summary>The share of DV54's ghost speed a ghost flies at: the owner asked for 30 per cent less (2026-10-19).</summary>
    public const float GhostSpeedShare = 0.7f;

    /// <summary>
    /// DEVIATION(DV68): a ghost's speed, tiles a tick: DV54's tile every <see cref="client.GhostMoveDelay"/> deciseconds (10 tiles a second;
    /// tg's client/Move moves an observer every tick) times <see cref="GhostSpeedShare"/>: 7 tiles a second.
    /// </summary>
    public static float GhostTilesPerTick => MotionMath.TickDeciseconds / client.GhostMoveDelay * GhostSpeedShare;

    // One ghost's capsule (or an overmind's, DV917): as a living mob's, but it collides with nothing but the map's edge and touches no one.
    internal sealed class GhostCapsule
    {
        internal mob Mob; // a /mob/dead/observer or a /mob/eye/blob
        internal long Id;
        internal MotionState State;
        internal MotionInput Frame;
        internal bool Framed;
        internal MotionParams NextParams;
        internal bool Busy;

        internal static GhostCapsule Create(mob ghost)
        {
            var g = new GhostCapsule { Mob = ghost, Id = ghost.dm_id };
            ushort yaw = MotionFacing.YawOf((byte)Dm.num(ghost.dir));
            turf where = get_turf(ghost) as turf;
            g.State = where != null ? MotionState.AtTile((int)where.x, (int)where.y, (int)where.z, yaw) : new MotionState { Yaw = yaw };
            g.Frame = MotionInput.Idle(0, yaw);
            g.NextParams = ParamsOf(ghost);
            return g;
        }

        internal void Hash(ref StateHasher h)
        {
            h.Add(0x47484F53); // "GHOS": a ghost's capsule
            h.Add(Id);
            h.Add(State.X);
            h.Add(State.Y);
            h.Add(State.Z);
            h.Add((int)State.Yaw);
            h.Add(State.Slide.TargetX);
            h.Add(State.Slide.TargetY);
            h.Add((int)State.Slide.TicksLeft);
            h.Add((long)Frame.Seq);
            h.Add((int)Frame.MoveX);
            h.Add((int)Frame.MoveY);
            h.Add((int)Frame.Yaw);
            h.Add(Framed);
            h.Add(NextParams.CanMove);
            h.Add(Busy);
        }

        internal (int X, int Y, int Z) Tile => State.Slide.Active
            ? (MotionMath.TileOf(State.Slide.TargetX), MotionMath.TileOf(State.Slide.TargetY), State.Z)
            : (State.TileX, State.TileY, State.Z);
    }

    /// <summary>From now on the bridge flies <paramref name="ghost"/> (inside the world: the player became it, or joined back into it).</summary>
    public static void RegisterGhost(mob_dead_observer ghost) => RegisterFlyer(ghost, nameof(RegisterGhost));

    /// <summary>DV917: from now on the bridge flies the blob's overmind <paramref name="eye"/> (inside the world: the player became it, or joined back into it).</summary>
    public static void RegisterBlobEye(mob_eye_blob eye) => RegisterFlyer(eye, nameof(RegisterBlobEye));

    private static void RegisterFlyer(mob flyer, string caller)
    {
        ArgumentNullException.ThrowIfNull(flyer);
        Seam seam = Seam.Of(World.Current);
        if (!seam.Installed)
            throw new InvalidOperationException("LocomotionSeam." + caller + ": install the locomotion phase first (LocomotionSeam.Install).");
        if (QDELETED(flyer) || seam.Ghosts.ContainsKey(flyer.dm_id))
            return;
        seam.Ghosts.Add(flyer.dm_id, GhostCapsule.Create(flyer));
    }

    /// <summary>
    /// DV917: whether the mob <paramref name="mobId"/> is a capsule the server flies without the client predicting it (the blob's overmind):
    /// its session's private block carries no capsule, so the client draws it where the server says. Read-only, outside the world after the step.
    /// </summary>
    public static bool ServerFlown(World world, long mobId)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Seam.Of(world).Ghosts.TryGetValue(mobId, out GhostCapsule g) && g.Mob is mob_eye_blob;
    }

    // The parameters of a ghost's capsule: client/Move's own checks for a mob that is not living (mob_movement.dm:55-61) that
    // can be read without sending its signal; the gate's signal is asked at each crossing. The lag switch's dead keyloop
    // measure takes ghosts out of SSinput's keyloop_list (lag_switch.dm:88-97); this path moves ghosts outside keyLoop, so
    // it reads the list itself for a ghost while the measure is on.
    private static MotionParams ParamsOf(mob ghost)
    {
        bool canMove = ghost.client != null && ghost.loc != null && !HAS_TRAIT(ghost, TRAIT_NO_TRANSFORM)
            && (ghost is not mob_dead_observer || !lag_switch_measure(DISABLE_DEAD_KEYLOOP) || Dm.@in(ghost, GLOB.keyloop_list));
        return new MotionParams(GhostTilesPerTick, MotionMath.DefaultRadius, canMove, 1, NoClip: true);
    }

    private static void RunGhosts(World world, Seam seam)
    {
        if (seam.Ghosts.Count == 0)
            return;
        var ids = new List<long>(seam.Ghosts.Keys);
        foreach (long id in ids)
        {
            if (!seam.Ghosts.TryGetValue(id, out GhostCapsule g))
                continue;
            if (QDELETED(g.Mob))
            {
                seam.Ghosts.Remove(id);
                continue;
            }
            if (g.Busy)
                continue;
            object caller_usr = world.usr;
            try
            {
                world.usr = g.Mob;
                Waiting.Detach(StepGhost(world, seam, g));
            }
            finally
            {
                world.usr = caller_usr;
            }
        }
    }

    private static void FollowGhosts(Seam seam)
    {
        if (seam.Ghosts.Count == 0)
            return;
        var ids = new List<long>(seam.Ghosts.Keys);
        foreach (long id in ids)
        {
            GhostCapsule g = seam.Ghosts[id];
            if (QDELETED(g.Mob))
            {
                seam.Ghosts.Remove(id);
                continue;
            }
            if (!g.Busy)
                FollowGhost(g);
        }
    }

    private static async DmTask StepGhost(World world, Seam seam, GhostCapsule g)
    {
        g.Busy = true;
        try
        {
            mob ghost = g.Mob;
            FollowGhost(g); // tg moved it: an orbit, a teleport, a jump
            MotionParams parameters = ParamsOf(ghost);
            var events = new MotionEvents();
            MotionStep.Step(ref g.State, in g.Frame, in parameters, seam.View, events, g.Id);
            int z = g.State.Z;
            for (int i = 0; i < events.Count; i++)
            {
                if (QDELETED(ghost))
                    return;
                MotionEvent e = events[i];
                if (e.Kind != MotionEventKind.Crossed)
                    continue;
                Crossing crossed = await GhostCross(ghost, e.FromX, e.FromY, e.ToX, e.ToY, z, e.Dir);
                if (crossed == Crossing.Elsewhere)
                    break; // tg put it elsewhere: it follows
                if (crossed == Crossing.Refused)
                {
                    // DV917: held at the border its Move refused (no step back: the capsule has no body), its way along the border goes
                    // on, as a ghost slides along nothing; at the ghost's speed (under a tile a tick) that is one crossing at most
                    MotionState stepped = g.State;
                    bool northSouth = e.ToY != e.FromY;
                    HoldAtBorder(ref g.State, e.FromX, e.FromY, northSouth);
                    int alongX = northSouth ? MotionMath.TileOf(g.State.X) : e.FromX, alongY = northSouth ? e.FromY : MotionMath.TileOf(g.State.Y);
                    if ((alongX != e.FromX || alongY != e.FromY) && !QDELETED(ghost))
                    {
                        byte along = northSouth ? (alongX > e.FromX ? MotionDir.East : MotionDir.West) : (alongY > e.FromY ? MotionDir.North : MotionDir.South);
                        if (await GhostCross(ghost, e.FromX, e.FromY, alongX, alongY, z, along) == Crossing.Refused)
                        {
                            HoldAtBorder(ref g.State, e.FromX, e.FromY, !northSouth);
                            // both sides of the corner refused: tg's client/Move takes a diagonal key as one Move to the corner tile
                            // (mob_movement.dm, get_step(mob, direct)), which the overmind's Move checks alone (a pinch between two blobs)
                            int cornerX = MotionMath.TileOf(stepped.X), cornerY = MotionMath.TileOf(stepped.Y);
                            if (cornerX != e.FromX && cornerY != e.FromY && !QDELETED(ghost)
                                && await GhostCross(ghost, e.FromX, e.FromY, cornerX, cornerY, z, (byte)(e.Dir | along)) == Crossing.Crossed)
                                g.State = stepped;
                        }
                    }
                    break;
                }
            }
            if (!QDELETED(ghost))
            {
                FollowGhost(g);
                g.NextParams = ParamsOf(ghost);
            }
        }
        finally
        {
            g.Busy = false;
        }
    }

    private enum Crossing { Crossed, Refused, Elsewhere }

    // One crossing of the capsule's tiles: tg's gate and Move from the tile (fromX, fromY) the ghost is on; Elsewhere when tg put it on another.
    private static async DmTask<Crossing> GhostCross(mob ghost, int fromX, int fromY, int toX, int toY, int z, byte dir)
    {
        if (ghost.loc is not turf from || (int)from.x != fromX || (int)from.y != fromY || (int)from.z != z)
            return Crossing.Elsewhere;
        turf to = locate(toX, toY, z);
        return to != null && await GhostMove(ghost, to, dir) ? Crossing.Crossed : Crossing.Refused;
    }

    // DV917: the centre back inside the tile (x, y) along one axis only, onto the border it crossed: the rest of its way stays.
    private static void HoldAtBorder(ref MotionState state, int x, int y, bool northSouth)
    {
        MotionState held = state;
        MotionStep.ClampToTile(ref held, x, y, 0f);
        if (northSouth)
            state.Y = held.Y;
        else
            state.X = held.X;
        state.Slide = default;
        state.Stop();
    }

    // tg's client/Move for a mob that is not living (mob_movement.dm:55-61): its pre-move signal may refuse, then the observer's
    // Move (observer.dm:328: abstract_move, its dir and glide; the overmind's, overmind.dm:382). True when the ghost is on that turf after it.
    private static async DmTask<bool> GhostMove(mob ghost, turf to, byte dir)
    {
        if (HAS_TRAIT(ghost, TRAIT_NO_TRANSFORM))
            return false;
        if (Dm.truthy(ghost._listen_lookup?[COMSIG_MOB_CLIENT_PRE_NON_LIVING_MOVE])
            && Dm.truthy(Dm.bitand(ghost._SendSignal(COMSIG_MOB_CLIENT_PRE_NON_LIVING_MOVE, Dm.list(ghost, to, (float)dir)), COMSIG_MOB_CLIENT_BLOCK_PRE_NON_LIVING_MOVE)))
            return false;
        await ghost.Move(to, (float)dir);
        return ReferenceEquals(ghost.loc, to);
    }

    // The ghost's capsule follows a loc change it did not make: it snaps (a ghost's moves are abstract_move, never glided by tg's delay).
    private static void FollowGhost(GhostCapsule g)
    {
        turf here = get_turf(g.Mob) as turf;
        if (here == null)
            return;
        (int tx, int ty, int tz) = g.Tile;
        if ((int)here.x == tx && (int)here.y == ty && (int)here.z == tz)
            return;
        MotionStep.Displace(ref g.State, (int)here.x, (int)here.y, (int)here.z, 0);
    }
}
