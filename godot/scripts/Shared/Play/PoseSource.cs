using Anomaly.Core.Motion;
using Anomaly.Protocol;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Client.Shared;

// Owner: M2 P8 (client play). Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// The poses the renderer draws (<see cref="IPoseSource"/>, M2 scope 2d, 1.6): the own capsule from the predictor, every other
/// capsule mob from its samples at the render time (<see cref="SampleInterpolator"/>: the newest sample held, a late Delta
/// bridged by at most a tick of extrapolation, the visible error of a catch-up bounded by <see cref="PoseSmoother"/>), and the
/// tile-driven movables (items, the singularity) by the own body's glide along their tiles (<see cref="TileDrift"/>, DV67). Each entity is evaluated once per frame (<see cref="BeginFrame"/>
/// starts a frame); P7's entity layer, the pick and the speed statistics all read the same answer.
/// </summary>
public sealed class PoseSource : IPoseSource
{
    private readonly ReplicaWorld _replica;
    private readonly OwnPrediction _own;
    private readonly InterpolationOptions _options = new();
    private readonly Dictionary<long, Track> _tracks = new();
    private readonly PoseSample[] _buffer;
    private long _frame;
    private double _renderTick;
    private double _dt;
    private double _clock; // the real time of the frames so far (seconds)
    private readonly Func<int, int, int, bool> _ladderAt;

    public PoseSource(ReplicaWorld replica, OwnPrediction own)
    {
        _replica = replica ?? throw new ArgumentNullException(nameof(replica));
        _own = own;
        _buffer = new PoseSample[replica.History];
        _ladderAt = replica.LadderAt;
    }

    /// <summary>Starts a frame: the render time (server ticks with a fraction) and the real time since the last frame.</summary>
    public void BeginFrame(double renderTick, double dtSeconds)
    {
        _frame++;
        _renderTick = renderTick;
        _dt = dtSeconds;
        _clock += Math.Max(0, dtSeconds);
        bool drawn = _own != null && _own.Active && !_own.TileDriven;
        if (drawn)
        {
            (float x, float y, _) = _own.RenderPosition();
            (_ownX, _ownY) = (x, y);
        }
        _ownDrawn = drawn;
    }

    /// <summary>
    /// DV533: what the own mob pulls as the server says (tg's <c>pulling</c>, protocol version 101), 0 for none: drawn trailing the own body.
    /// A thing the own body pushed off is left out until the server's word on it changes (tg's PushAM stops the pull a round trip later).
    /// </summary>
    public long PullTarget
    {
        get
        {
            long pulling = _replica.Own.Params.Pulling;
            if (pulling != _pushedOff)
                _pushedOff = 0;
            return pulling == _pushedOff ? 0 : pulling;
        }
    }

    private long _pushedOff;

    /// <summary>DV535: the cell of the thing the own body's drawn step presses on and is taken to push (<see cref="OwnPrediction.PushingAhead"/>).</summary>
    public (int X, int Y, int Z)? PushedCell => _own?.PushingAhead is var (x, y, z, _, _) ? (x, y, z) : null;

    /// <summary>DV533: how far behind its puller a pulled thing is drawn, along the puller's own way (tiles): tg's pulled thing stands in the next tile.</summary>
    public const float Rope = 1f;

    /// <summary>
    /// DV533: nearer its puller than this (tiles) the way between them is forgotten: the puller walked back to it, and it goes straight to him
    /// when he walks off again. A quarter turn brings the two no nearer than 0.7.
    /// </summary>
    public const float RopeSlack = 0.6f;

    /// <summary>DV533: the rope taken in per tile the puller walks (tiles) when the pull started farther apart than <see cref="Rope"/>.</summary>
    public const float RopeReel = 0.5f;

    /// <summary>DV533: a puller slower than this (tiles a second) stands, and what it pulls glides onto its own tile.</summary>
    public const float RestSpeed = 0.25f;

    /// <summary>DV533: how long the puller stands before the pulled thing starts to settle onto its tile's middle (seconds).</summary>
    public const double SettleDelaySeconds = 1.0;

    /// <summary>DV533: how the pulled thing settles onto its tile's middle (seconds: the time constant).</summary>
    public const double SettleSeconds = 0.25;

    /// <summary>
    /// DV533: a step of the pulled thing this long after its puller stopped (seconds) is still the pull's own last step, on its way over the
    /// network; a later one is tg moving it while he stands (a click that moves the pulled thing a tile), drawn as tg's glide at once.
    /// </summary>
    public const double LandSeconds = 0.35;

    /// <summary>DV533: the time the drawing takes to stop following, eased (seconds); it starts following where it is drawn, at once.</summary>
    public const double FollowBlendSeconds = 0.5;

    /// <summary>DV535: the nearest a pushed thing is drawn to the own body's centre along the push (tiles): the capsule's edge on the thing's side.</summary>
    public const float PushContact = 0.5f + MotionMath.DefaultRadius;

    /// <summary>DV535: how a pushed thing too slow to slide eases onto its tile (seconds: the time constant).</summary>
    public const double PushEaseSeconds = 0.1;

    /// <summary>DV535: the speed below which a pushed thing creeps onto its tile instead of sliding (tiles a second).</summary>
    public const float PushCreep = 0.5f;

    private bool _ownDrawn;
    private float _ownX, _ownY;

    /// <summary>D325: the stairs' rise under a point (DV370), so a climb up the flight is no level jump for <see cref="LevelRise"/>.</summary>
    public RampHeight RampOn { get; set; }

    /// <summary>Frees what is kept for an entity that despawned.</summary>
    public void Forget(long id) => _tracks.Remove(id);

    public bool TryGetPose(ReplicaEntity entity, out RenderPose pose)
    {
        if (!_tracks.TryGetValue(entity.Id, out Track track))
        {
            track = new Track();
            _tracks[entity.Id] = track;
        }
        if (track.Frame == _frame)
        {
            pose = track.Pose;
            return track.Has;
        }
        // not drawn last frame (a model at rest in the map's batch is drawn by its pose only while it moves): what it followed then is stale
        if (track.Frame != _frame - 1)
        {
            track.FollowBlend = 0;
            track.Way?.Clear();
        }
        track.Frame = _frame;
        track.Has = Evaluate(entity, track, out track.Pose);
        if (track.Has)
            track.Pose = Carry(entity, track, track.Pose);
        // DEVIATION(DV573): a mob buckled to an object is drawn where that object is drawn (a dragged bed and its patient, a wheelchair and its
        // rider move as one; the mob's own glide and the object's differ), the own one too, so the own eye rides with the seat
        // DEVIATION(DV890): a mob riding a mob (a carried body, a piggyback rider) is drawn where its carrier is drawn
        track.MountId = 0;
        if (track.Has && MountOf(entity) is ReplicaEntity mount && TryGetPose(mount, out RenderPose carrier) && carrier.Z == track.Pose.Z)
        {
            track.Pose = track.Pose with { X = carrier.X, Y = carrier.Y };
            track.MountId = mount.Id;
        }
        if (track.Has)
        {
            // DV371: no level change is a jump (an announced ride crosses the level over its ticks, a fall eases down)
            RenderPose p = track.Pose;
            float ramp = RampOn != null && RampOn(p.X, p.Y, p.Z, out float h) ? h : 0f;
            // DV397: a ladder's climber is drawn on the ladder
            (float px, float py) = track.Pull.Pull(p.X, p.Y, p.Z, entity.State.Ride, _renderTick, _replica.Tick, _dt, _ladderAt);
            // DV416: a free motion's height above its level's floor counts as the drawn height, so its fall to the level below is no jump to ease
            track.Pose = p with { X = px, Y = py, Rise = track.Rise.Rise(p.X, p.Y, p.Z, ramp + track.Lift, entity.State.Ride, _renderTick, _replica.Tick, _clock) + track.Lift };
        }
        pose = track.Pose;
        return track.Has;
    }

    /// <summary>
    /// DV890: the mob <paramref name="entity"/> is drawn riding this frame (its mount, version 103, drawn on its level), null when it rides none;
    /// asked after its pose (<see cref="TryGetPose"/>).
    /// </summary>
    public ReplicaEntity DrawnMount(ReplicaEntity entity)
        => entity != null && _tracks.TryGetValue(entity.Id, out Track track) && track.Frame == _frame && track.MountId != 0
            && _replica.TryGet(track.MountId, out ReplicaEntity mount) ? mount : null;

    // What a mob is buckled to by the server's word (its mount while its posture says buckled: version 103 a mob, 111 an object too), when the
    // replica has it and it is not buckled itself (no loop of two riders)
    private ReplicaEntity MountOf(ReplicaEntity rider)
    {
        long id = RiderPose.MountId(rider.State);
        return id != 0 && _replica.TryGet(id, out ReplicaEntity mount) && !mount.IsVisual && !PostureBits.IsBuckled(mount.State.Posture) ? mount : null;
    }

    // The mob that pulls a thing by the server's word (its mount while it is not buckled, version 111): tg's pulledby, or the puller of a mob
    // buckled to it. None for two mobs pulling each other (each walks on its own), nor for what the own body just pushed off.
    private ReplicaEntity PullerOf(ReplicaEntity thing)
    {
        EntityState s = thing.State;
        long id = s.Mount;
        if (id == 0 || id == thing.Id || PostureBits.IsBuckled(s.Posture) || thing.Id == _pushedOff && PullTarget == 0)
            return null;
        return _replica.TryGet(id, out ReplicaEntity puller) && !puller.IsVisual
            && (puller.State.Mount != thing.Id || PostureBits.IsBuckled(puller.State.Posture)) ? puller : null;
    }

    private bool Evaluate(ReplicaEntity entity, Track track, out RenderPose pose)
    {
        EntityState state = entity.State;
        // DEVIATION(DV416) stage 2: the own body thrown is drawn on the server's arc, the camera with it (its capsule takes no wish in the air)
        track.Lift = 0f;
        FlightArc arc = entity.FlightAt(_renderTick);
        if (!arc.IsNone && (arc.IsMoving || !entity.IsOwn))
            return ArcPose(entity, track, arc, out pose);
        // D151: a ghost (tile-driven, no capsule) is drawn as any entity, by tg's glide from its replicated tiles.
        if (entity.IsOwn && _own != null && _own.Active && !_own.TileDriven)
        {
            (float x, float y, int z) = _own.RenderPosition();
            MotionState predicted = _own.Predicted;
            bool lying = predicted.Posture == Posture.Lying;
            int angle = PostureBits.IsLying(state.Posture) ? PostureBits.LyingAngle(state.Posture) : 90;
            byte posture = PostureBits.Encode(lying, lying ? angle : 0, PostureBits.IsLimp(state.Posture));
            pose = new RenderPose(x, y, z, state.Dir, MoveWish.YawByte(_own.Yaw), posture);
            return true;
        }
        // DEVIATION(DV403): a thing on a moving tram is drawn in the tram's frame: where it stands on the car, the car where it is at the own
        // prediction's time (the own capsule rides it there), moving evenly
        bool onTram = _replica.TryTramAt(state.HasPos ? MotionMath.TileOf(state.PosX) : state.X, state.HasPos ? MotionMath.TileOf(state.PosY) : state.Y, state.Z, _replica.Tick, out TramRide tram);
        if (entity.HasPos)
        {
            track.HadFlight = false;
            int count = entity.SampleCount;
            (int ux, int uy) = tram.Unit;
            for (int age = 0; age < count; age++)
            {
                EntitySample s = entity.Sample(age);
                int px = s.PosX, py = s.PosY;
                if (onTram && s.Z == state.Z && tram.Covers(MotionMath.TileOf(px), MotionMath.TileOf(py), tram.StepsBy(s.Tick)))
                {
                    int carried = tram.StepsBy(s.Tick) * MotionMath.SubunitsPerTile; // the sample on the car, as at the trip's start
                    px -= carried * ux;
                    py -= carried * uy;
                }
                _buffer[age] = new PoseSample(s.Tick, px, py, s.Z, s.Yaw, s.Posture);
            }
            if (!SampleInterpolator.TryEvaluate(_buffer.AsSpan(0, count), _renderTick, _replica.Tick, _options, out SampledPose sampled))
            {
                pose = default;
                return false;
            }
            (float dx, float dy) = track.Smoother.Follow(sampled.X, sampled.Y, sampled.Z, _dt);
            if (onTram)
            {
                float steps = (float)tram.StepsAt(DrawTick());
                dx += steps * ux;
                dy += steps * uy;
            }
            pose = new RenderPose(dx, dy, sampled.Z, state.Dir, (byte)((int)MathF.Round(sampled.Yaw) & 255), sampled.Posture);
            return true;
        }
        if (onTram)
        {
            (float tx, float ty) = _replica.TramDrawShift(state.X, state.Y, state.Z, _replica.Tick, DrawTick());
            pose = new RenderPose(state.X + tx, state.Y + ty, state.Z, state.Dir, BillboardMath.YawOfDir(state.Dir), 0);
            return true;
        }
        if (entity.SampleCount > 0)
        {
            // DV67: a tile-driven thing (an item pulled or thrown, the singularity, a ghost) is drawn by the own body's glide along its tiles
            // (by the time since it was last drawn: a thing out of sight for a while is not evaluated every frame)
            double since = track.Drift == null ? 0 : _clock - track.DriftClock;
            track.DriftClock = _clock;
            if (track.Drift == null && track.HadFlight)
            {
                // DV416: from where its free motion left it to its tile
                track.Drift = TileDrift.NewGlide(entity.TypePath);
                track.Drift.Start(track.FlightEnd.X, track.FlightEnd.Y, track.FlightEnd.Z);
            }
            track.HadFlight = false;
            (float gx, float gy, int gz) = TileDrift.Step(track.Drift ??= TileDrift.NewGlide(entity.TypePath), state.X, state.Y, state.Z, since, state.GlideSize);
            pose = new RenderPose(gx, gy, gz, state.Dir, BillboardMath.YawOfDir(state.Dir), 0); // a mob with an AI turns by its dir
            return true;
        }
        pose = default;
        return false;
    }

    // DEVIATION(DV416): a thing in free motion (a throw's arc, a fall, a slide) or resting where one left it is drawn on the server's own
    // segment at the render time; when it ends the tile glide starts from the point last drawn
    private bool ArcPose(ReplicaEntity entity, Track track, FlightArc arc, out RenderPose pose)
    {
        EntityState state = entity.State;
        (double fx, double fy, double fl) = arc.At(_renderTick);
        track.Drift = null;
        track.FlightEnd = ((float)fx, (float)fy, arc.Z);
        track.HadFlight = true;
        track.Lift = (float)(fl * TileSpace.LevelHeight / FlightArc.PixelsPerTile);
        byte yaw = entity.HasPos ? state.Yaw : BillboardMath.YawOfDir(state.Dir);
        pose = new RenderPose((float)fx, (float)fy, arc.Z, state.Dir, yaw, state.Posture);
        return true;
    }

    // DEVIATION(DV533): a pulled thing is drawn following its puller's drawn body along the way that body went, tg's one tile behind it: a
    // capsule walking at an angle makes tg step the pulled thing along a staircase at uneven times (into each tile the puller leaves), which its
    // own glide or slide drew in jerks about a step behind that tile, two tiles from the puller. It goes where the puller went, so it turns a
    // corner as he did instead of cutting it. It starts following where it is drawn (a pull that starts farther apart is taken in as the puller
    // walks) and eases out of it; while the puller stands it glides onto its own tile at tg's glide size, as tg draws a step of its own (a
    // click that moves the pulled thing a tile, Move_Pulled).
    // DEVIATION(DV535): what the own body pushes is drawn no nearer it than the capsule's edge: its glide trails the server's tile, which tg
    // steps a tile ahead of the pusher, so it was drawn inside the body.
    private RenderPose Carry(ReplicaEntity entity, Track track, RenderPose pose)
    {
        EntityState s = entity.State;
        if (!entity.IsOwn && (s.X, s.Y, s.Z) != track.TrailTile)
        {
            (int ax, int ay, int az) = track.TrailTile;
            int sx = s.X - ax, sy = s.Y - ay;
            track.TrailTile = (s.X, s.Y, s.Z);
            if (az == s.Z && Math.Abs(sx) + Math.Abs(sy) == 1 && !entity.HasPos && (entity.ServerState.Flags & EntityFlags.Pushable) != 0 && _ownDrawn)
            {
                // a step away from the own body right behind it (as the prediction has it) is tg's PushAM, which stops a pull of the thing
                MotionState me = _own.Predicted;
                if (me.Z == s.Z && ((me.TileX, me.TileY) == (ax - sx, ay - sy) || (me.TileX, me.TileY) == (ax, ay)))
                {
                    if (track.PushDir != (sx, sy))
                        (track.PushAlong, track.PushSpeed) = (float.NaN, 0f); // a new push starts where it is drawn
                    track.PushDir = (sx, sy);
                    if (entity.Id == PullTarget)
                        _pushedOff = entity.Id;
                }
            }
            // it stepped another way than the own body pushed it: that push is over (it is pulled back, or someone else moves it)
            if (track.PushDir != (0, 0) && track.PushDir != (sx, sy))
                track.PushDir = (0, 0);
        }
        // the drawn body walks on through its cell in the tick in progress: the push starts there, before the frame that makes it
        if (!entity.IsOwn && track.PushDir == (0, 0) && _own?.PushingAhead is var (px, py, pz, pdx, pdy) && (s.X, s.Y, s.Z) == (px, py, pz)
            && !entity.HasPos && (entity.ServerState.Flags & EntityFlags.Pushable) != 0)
            (track.PushDir, track.PushAlong, track.PushSpeed) = ((pdx, pdy), float.NaN, 0f);
        ReplicaEntity puller = PullerOf(entity);
        // pulled with the own body no longer behind it: an old push must not hold it (it was drawn creeping after its puller, or ahead of him)
        if (puller != null && track.PushDir != (0, 0) && !OwnBehind(s, track.PushDir))
            track.PushDir = (0, 0);
        if (puller != null || track.FollowBlend > 0)
            pose = Follow(entity, track, pose, puller);
        if (track.PushDir != (0, 0))
            pose = PushedOut(track, s, pose);
        return pose;
    }

    // Whether the own body stands where it pushes a thing on (s) along (ux, uy) from: the tile behind it, or the one before.
    private bool OwnBehind(EntityState s, (int X, int Y) push)
    {
        if (!_ownDrawn)
            return false;
        MotionState me = _own.Predicted;
        (int ux, int uy) = push;
        return me.Z == s.Z && ((me.TileX, me.TileY) == (s.X - ux, s.Y - uy) || (me.TileX, me.TileY) == (s.X - 2 * ux, s.Y - 2 * uy));
    }

    // The share of a follow's drawing left at `blend` of its way out, eased at both ends.
    private static float Eased(double blend) => (float)(blend * blend * (3 - 2 * blend));

    private static float Apart(float ax, float ay, float bx, float by) => MathF.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    private RenderPose Follow(ReplicaEntity entity, Track track, RenderPose pose, ReplicaEntity puller)
    {
        EntityState s = entity.State;
        RenderPose p = default;
        // tg keeps it in the next tile or the puller's own; two while the replica has one of their steps and not the other
        bool follows = puller != null && !track.HadFlight && s.Z == puller.State.Z
            && Math.Max(Math.Abs(s.X - puller.State.X), Math.Abs(s.Y - puller.State.Y)) <= 2
            && TryGetPose(puller, out p) && p.Z == pose.Z;
        if (!follows)
        {
            track.FollowBlend = Math.Max(0, track.FollowBlend - _dt / FollowBlendSeconds);
            float left = Eased(track.FollowBlend);
            return pose with { X = pose.X + (track.FollowX - pose.X) * left, Y = pose.Y + (track.FollowY - pose.Y) * left };
        }
        List<(float X, float Y)> way = track.Way ??= new();
        if (track.FollowBlend < 1 || track.FollowPuller != puller.Id || way.Count < 2)
        {
            // it starts where it is drawn, the rope as long as it is there
            float w = Eased(track.FollowBlend);
            (float x0, float y0) = (pose.X + (track.FollowX - pose.X) * w, pose.Y + (track.FollowY - pose.Y) * w);
            way.Clear();
            way.Add((x0, y0));
            way.Add((p.X, p.Y));
            (track.FollowBlend, track.FollowPuller, track.Stood, track.RopeLength) = (1, puller.Id, 0, Math.Max(Rope, Apart(x0, y0, p.X, p.Y)));
            track.LandTile = (s.X, s.Y);
        }
        float moved = Apart(way[^1].X, way[^1].Y, p.X, p.Y);
        bool walks = _dt > 0 && moved > RestSpeed * _dt;
        track.Stood = walks ? 0 : track.Stood + _dt;
        if (walks)
            way.Add((p.X, p.Y));
        (float hx, float hy) = way[0];
        if (track.Stood <= LandSeconds)
            track.LandTile = (s.X, s.Y);
        bool stepped = track.LandTile != (s.X, s.Y); // tg moved it while its puller stands
        if (stepped || track.Stood > SettleDelaySeconds || Apart(hx, hy, p.X, p.Y) < RopeSlack)
        {
            float gx = s.X - hx, gy = s.Y - hy, g = MathF.Sqrt(gx * gx + gy * gy);
            if (stepped && g > 1e-4f)
            {
                // onto the tile tg moved it to, at tg's glide size
                float step = MathF.Min(g, (s.GlideSize > 0 ? s.GlideSize : 8f) / 32f * MotionMath.TicksPerSecond * (float)_dt);
                (hx, hy) = (hx + gx / g * step, hy + gy / g * step);
            }
            else if (track.Stood > SettleDelaySeconds)
            {
                // the puller has stood a while: it settles onto its tile's middle
                float share = g < 0.002f ? 1f : (float)(1 - Math.Exp(-_dt / SettleSeconds));
                (hx, hy) = (hx + gx * share, hy + gy * share);
            }
            // the way between them is forgotten: a rope from here
            way.Clear();
            way.Add((hx, hy));
            way.Add((p.X, p.Y));
            track.RopeLength = Math.Max(Rope, Apart(hx, hy, p.X, p.Y));
        }
        else
        {
            // the way is taken in from its far end until it is as long as the rope
            track.RopeLength = Math.Max(Rope, track.RopeLength - RopeReel * moved);
            float excess = -track.RopeLength;
            for (int i = 1; i < way.Count; i++)
                excess += Apart(way[i - 1].X, way[i - 1].Y, way[i].X, way[i].Y);
            while (excess > 0)
            {
                (float ax, float ay) = way[0];
                (float bx, float by) = way[1];
                float part = Apart(ax, ay, bx, by);
                if (part <= excess && way.Count > 2)
                {
                    way.RemoveAt(0);
                    excess -= part;
                    continue;
                }
                float k = part > 1e-6f ? MathF.Min(1f, excess / part) : 1f;
                way[0] = (ax + (bx - ax) * k, ay + (by - ay) * k);
                break;
            }
        }
        (track.FollowX, track.FollowY) = way[0];
        return pose with { X = track.FollowX, Y = track.FollowY };
    }

    // DV535: along the push it is kept off the body while the body is in its row, and slides on by its own speed, slowed evenly to stop on its
    // tile (tg's step puts it up to a tile ahead of the body's touch, so it goes on a little when the body stops); across the push it is drawn as its glide has it. It is let go once it and its glide
    // are on the tile and the body no longer stands behind it (in the tile it pushes from or the one before).
    private RenderPose PushedOut(Track track, EntityState s, RenderPose pose)
    {
        (int ux, int uy) = track.PushDir;
        bool alongX = ux != 0;
        int dir = ux + uy;
        float glide = alongX ? pose.X : pose.Y, tile = alongX ? s.X : s.Y;
        // a new push starts where it is drawn this frame, which already has this frame's move: it slides on from the next
        bool starts = float.IsNaN(track.PushAlong);
        if (starts)
            track.PushAlong = glide;
        float before = track.PushAlong, left = (tile - before) * dir;
        float glideSpeed = (s.GlideSize > 0 ? s.GlideSize : 8f) / 32f * MotionMath.TicksPerSecond;
        if (!starts && left > 0.001f && _dt > 0)
        {
            // it slides on by its own speed (at most its glide's), slowed evenly to stop on its tile; one too slow for that creeps there
            float speed = MathF.Min(track.PushSpeed, glideSpeed);
            if (speed > PushCreep)
            {
                speed = MathF.Max(0f, speed - speed * speed / (2f * left) * (float)_dt);
                track.PushAlong += dir * MathF.Min(left, speed * (float)_dt);
            }
            else
                track.PushAlong += dir * MathF.Min(PushCreep * (float)_dt, left * (float)(1 - Math.Exp(-_dt / PushEaseSeconds)));
        }
        else if (!starts && left < -0.001f && _dt > 0)
            track.PushAlong += dir * MathF.Max(left, -PushCreep * (float)_dt); // drawn past its tile for a push that did not come: back to it
        // (only from behind it: a body ahead of it in its row does not push it, and it was drawn carried before that body)
        if (_ownDrawn && (alongX ? MathF.Abs(pose.Y - _ownY) : MathF.Abs(pose.X - _ownX)) < PushContact && (tile - (alongX ? _ownX : _ownY)) * dir > 0)
        {
            float off = (alongX ? _ownX : _ownY) + dir * PushContact;
            track.PushAlong = dir > 0 ? MathF.Max(track.PushAlong, off) : MathF.Min(track.PushAlong, off);
        }
        if (_dt > 0)
            track.PushSpeed = Math.Clamp((track.PushAlong - before) * dir / (float)_dt, 0f, glideSpeed);
        bool behind = OwnBehind(s, track.PushDir);
        if (!behind && MathF.Abs(glide - tile) < 0.01f && MathF.Abs(track.PushAlong - tile) < 0.01f)
        {
            track.PushDir = (0, 0);
            return pose;
        }
        return alongX ? pose with { X = track.PushAlong } : pose with { Y = track.PushAlong };
    }

    // DV403: the time a tram's riders are drawn at: the own prediction's (its newest frame's tick and the share of the next one), so a rider
    // and the own capsule on one car keep their places; the render time without an own capsule
    private double DrawTick()
        => _own != null && _own.Active && !_own.TileDriven ? _replica.TickOfFrame(_own.NewestSeq) + _own.Phase : _renderTick;

    /// <summary>Adds to <paramref name="into"/> every mob that has a pose, as a candidate for the camera ray (the own mob included; the pick excludes it).</summary>
    public void GatherMobs(List<PickCandidate> into)
    {
        into.Clear();
        foreach (ReplicaEntity entity in _replica.Entities)
        {
            if (!entity.IsMob() || !TryGetPose(entity, out RenderPose pose))
                continue;
            into.Add(new PickCandidate(entity.Id, pose.X, pose.Y, pose.Z, PostureBits.IsLying(pose.Posture)));
        }
    }

    private sealed class Track
    {
        public long Frame = -1;
        public bool Has;
        public RenderPose Pose;
        public readonly PoseSmoother Smoother = new();
        public OwnGlide Drift;
        public double DriftClock;
        public readonly LevelRise Rise = new();
        public readonly LadderPull Pull = new();
        public float Lift; // DV416: the free motion's height above its level's floor this frame, metres
        public bool HadFlight; // DV416: it was in free motion when last drawn
        public (float X, float Y, int Z) FlightEnd; // DV416: where it was then
        public (int X, int Y, int Z) TrailTile; // DV535: its server tile when last drawn
        public List<(float X, float Y)> Way; // DV533: where its puller went, from where it is drawn to the puller
        public float FollowX, FollowY; // DV533: where it is drawn following
        public double FollowBlend; // DV533: how much of that is drawn (1: following)
        public long FollowPuller; // DV533: whom it follows
        public float RopeLength; // DV533: how far behind along the way it is drawn now
        public double Stood; // DV533: how long its puller has stood (seconds)
        public (int X, int Y) LandTile; // DV533: its server tile when its puller stopped
        public (int X, int Y) PushDir; // DV535: the own body's push of it, else (0, 0)
        public float PushAlong = float.NaN; // DV535: where it is drawn along the push
        public float PushSpeed; // DV535: its speed along the push, tiles a second
        public long MountId; // DV573, DV890: what it is drawn riding this frame, 0 for none
    }
}
