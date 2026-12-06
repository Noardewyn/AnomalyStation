using System.Linq;
using System.Numerics;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.World;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// How the blob carpet's tendrils move (DV916), all done by its shaders from these numbers, a clock and two small lists. Each strand bends
/// as one smooth curve, its root planted and its tip swaying most: a slow wave runs up it from root to tip (its own phase, speed and size),
/// and a slow field over the world leans neighbouring strands together, so the motion ripples across the blob; nothing in it is faster
/// than about half a second a sway. A new tile's strands rise out of the carpet, and the carpet itself ripples slowly. Near the eye the
/// strands by a hit bristle like raised hackles: they ease rigid and straight, splay out from the hit, pull taller, shiver and darken,
/// then relax into their sway; the strands near a living mob lean toward it, stretch and curl their tips toward it, never into it.
/// Distances in metres, angles in radians, times in seconds, frequencies in cycles a second. The methods are the C# twins of the shaders'
/// maths (blob_carpet.gdshaderinc, blob_strands.gdshaderinc), line for line.
/// </summary>
public readonly record struct CarpetMotion(
    float WaveSpeed, float WaveAmplitude, float WaveLag, float SwarmScale, float SwarmSpeed, float SwarmAmplitude,
    float HitRise, float HitCore, float HitRadius, float HitHold, float HitRelax, float HitSplay, float HitTense, float HitShiver, float HitShade,
    float SenseRadius, float SenseTilt, float SenseCurl, float SenseStretch, float Keep, float MaxTilt,
    float RiseSeconds, float Ripple, float DetailDistance, float DetailFade, float Contain)
{
    /// <summary>
    /// The game's motion: a wave of 0.45 a second (each strand 20% slower to 20% faster) whose tip sways 10% of the strand's height (each
    /// strand 0.7 to 1.3 times that), the tip 1.4 radians behind the root; a field of 2.5 m (a radian of it) turning at 0.15 a second that
    /// leans the tips up to 10% of their height; a hit bristling the strands within 2 m of it (fully within 1.2 m), eased in over 0.2 s:
    /// rigid and straight, splayed 23 degrees out from the hit, 18% taller (never past the ceiling), a shiver of about 17 a second and up to
    /// 6 cm at the tip, 22% darker, held 0.35 s and eased back over 0.6 s; a mob within 4 m (two tiles) drawing the nearest strands 40
    /// degrees toward it at the tip (26 of lean, 14 of curl), 50% taller, their axes kept 45 cm from its middle; no strand tilted past 80
    /// degrees; half a second to rise, a 2 cm idle ripple of the carpet; the hit and mob terms fade out between 15 and 20 m from the eye; a
    /// strand's surface stays 30 cm inside its tile's sides (inside the jelly's shell, which rounds down within 60 cm of a bare side).
    /// </summary>
    public static readonly CarpetMotion Default = new(
        WaveSpeed: 0.45f, WaveAmplitude: 0.1f, WaveLag: 1.4f, SwarmScale: 2.5f, SwarmSpeed: 0.15f, SwarmAmplitude: 0.1f,
        HitRise: 0.2f, HitCore: 1.2f, HitRadius: 2f, HitHold: 0.35f, HitRelax: 0.6f, HitSplay: 0.4f, HitTense: 0.18f, HitShiver: 0.04f, HitShade: 0.22f,
        SenseRadius: 4f, SenseTilt: 0.45f, SenseCurl: 0.25f, SenseStretch: 0.5f, Keep: 0.45f, MaxTilt: 1.4f,
        RiseSeconds: 0.5f, Ripple: 0.02f, DetailDistance: 20f, DetailFade: 5f, Contain: -0.3f);

    /// <summary>GLSL's fract.</summary>
    public static float Fract(float x) => x - MathF.Floor(x);

    /// <summary>
    /// The slow field over the world at <paramref name="root"/> (the floor's plane, x east and y the world's z) at <paramref name="now"/>
    /// (blob_strands.gdshaderinc, "the field"): two waves on each axis crossing the blob at different ways and speeds, about
    /// <see cref="SwarmSpeed"/> a second, each component within -1..1. Strands a hand apart lean almost as one; strands tiles apart lean
    /// their own ways.
    /// </summary>
    public Vector2 Field(Vector2 root, float now)
    {
        Vector2 cell = root / SwarmScale;
        float t = now * SwarmSpeed * MathF.Tau;
        return new Vector2(MathF.Sin(cell.X * 0.8f + cell.Y * 0.6f - t) + 0.5f * MathF.Sin(cell.Y * 1.3f - cell.X * 0.4f - t * 1.3f + 1.7f),
            MathF.Sin(cell.Y * 0.9f - cell.X * 0.5f - t * 0.9f + 0.6f) + 0.5f * MathF.Sin(cell.X * 1.1f + cell.Y * 0.7f - t * 1.2f + 2.9f)) / 1.5f;
    }

    /// <summary>
    /// Where the idle motion puts a strand's axis at the share <paramref name="up"/> of its height, from its root (metres on the floor's
    /// plane; blob_strands.gdshaderinc, "the idle sway"): the strand <paramref name="top"/> metres tall, rooted at <paramref name="root"/>,
    /// with phase <paramref name="phase"/> (0..63) and its lean (<paramref name="lean"/> metres at the tip the way <paramref name="leanAngle"/>),
    /// at <paramref name="now"/>. Its own wave (a way, speed and size from its phase) runs from root to tip, the tip
    /// <see cref="WaveLag"/> behind, sweeping an ellipse half as wide across its way; the field leans it with its neighbours. All of it
    /// grows with the square of the height, so the root stays put and the strand bends as one curve.
    /// </summary>
    public Vector2 Idle(Vector2 root, float up, float top, float phase, float lean, float leanAngle, float now)
    {
        float speed = 0.8f + 0.4f * Fract(phase * 0.618034f), size = 0.7f + 0.6f * Fract(phase * 0.414214f);
        float wave = now * WaveSpeed * MathF.Tau * speed - WaveLag * up + phase;
        var way = new Vector2(MathF.Cos(phase * 2.39996f), MathF.Sin(phase * 2.39996f));
        Vector2 sway = way * MathF.Sin(wave) + new Vector2(-way.Y, way.X) * (0.5f * MathF.Cos(wave));
        Vector2 offset = new Vector2(MathF.Cos(leanAngle), MathF.Sin(leanAngle)) * lean + (sway * (WaveAmplitude * size) + Field(root, now) * SwarmAmplitude) * top;
        return offset * (up * up);
    }

    /// <summary>GLSL's smoothstep.</summary>
    public static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// How stiff a hit leaves a strand <paramref name="age"/> seconds after it (blob_stiffen), 0..1: eased stiff over <see cref="HitRise"/>,
    /// held <see cref="HitHold"/>, eased back to slack over <see cref="HitRelax"/>, never past slack (no wobble), with no step anywhere.
    /// </summary>
    public float Stiffen(float age)
        => SmoothStep(0f, HitRise, age) * (1f - SmoothStep(HitRise + HitHold, HitRise + HitHold + HitRelax, age));

    /// <summary>How long a hit moves anything.</summary>
    public float ImpactSeconds => HitRise + HitHold + HitRelax;

    /// <summary>How much of the hit and mob terms a strand <paramref name="eye"/> metres from the eye keeps: all of it within <see cref="DetailDistance"/> less <see cref="DetailFade"/>, none past it.</summary>
    public float Detail(float eye) => 1f - SmoothStep(DetailDistance - DetailFade, DetailDistance, eye);

    /// <summary>
    /// What the hits and mobs do to a strand rooted at <paramref name="root"/> (the floor's plane, x east and y the world's z), the same for
    /// all its height (the first half of the strand shader's detail block), for a strand <paramref name="eye"/> metres from the eye
    /// (<see cref="Detail"/>): the mobs' tilt (way and angle at its tip) and curl of its tip, how stiff the hits leave it (the strongest hit
    /// counts, so hits in a row keep it stiff rather than adding up), its splay (the ways out from the hits, each weighed by how stiff it
    /// leaves the strand, at most a unit long, so it turns smoothly as one hit fades and another comes) and how much a mob stretches it (a
    /// share of <see cref="SenseStretch"/>). A mob slot whose w is under a half is empty.
    /// </summary>
    public StrandReaction React(Vector2 root, ReadOnlySpan<Vector4> impacts, ReadOnlySpan<Vector4> mobs, float now, float eye = 0f)
    {
        Vector2 tilt = Vector2.Zero, curl = Vector2.Zero, away = Vector2.Zero;
        float stiff = 0f, stretch = 0f;
        foreach (Vector4 hit in impacts)
        {
            float age = now - hit.W;
            if (age < 0f || age > ImpactSeconds)
                continue;
            Vector2 outward = root - new Vector2(hit.X, hit.Z);
            float d = outward.Length();
            if (d > HitRadius)
                continue;
            float s = Stiffen(age) * (1f - SmoothStep(HitCore, HitRadius, d));
            stiff = MathF.Max(stiff, s);
            away += outward / MathF.Max(d, 0.05f) * s;
        }
        away /= MathF.Max(away.Length(), 1f);
        foreach (Vector4 mob in mobs)
        {
            if (mob.W < 0.5f)
                continue;
            Vector2 toward = new Vector2(mob.X, mob.Z) - root;
            float d = toward.Length();
            if (d > SenseRadius || d < 0.05f)
                continue;
            float g = 1f - SmoothStep(0.25f * SenseRadius, SenseRadius, d);
            tilt += toward / d * g * SenseTilt;
            curl += toward / d * g * SenseCurl;
            stretch = MathF.Max(stretch, g);
        }
        float near = Detail(eye);
        return new StrandReaction(tilt * near, curl * near, stiff * near, away * near, stretch * near);
    }

    /// <summary>The shiver of a bristling strand with phase <paramref name="phase"/> at <paramref name="now"/>, before its size (about 17 a second).</summary>
    public static Vector2 Shiver(float now, float phase) => new(MathF.Sin(now * 107f + phase * 7f), MathF.Cos(now * 97f + phase * 5f));

    /// <summary>
    /// Where a strand's axis goes at the share <paramref name="up"/> of its height (the second half of the shader's detail block): a strand
    /// <paramref name="top"/> metres tall, <paramref name="radius"/> thick there, rooted at <paramref name="root"/>, with the idle sway
    /// <paramref name="idle"/> (metres at that height, <see cref="Idle"/>), the reaction <paramref name="r"/> and phase <paramref name="phase"/> at
    /// <paramref name="now"/>, risen <paramref name="rise"/> (0..1). Stiffness lets go of the idle sway and the mobs' pull alike and the splay
    /// tilts the whole strand, straight, up to <see cref="HitSplay"/> out from the hits; it pulls the strand up to <see cref="HitTense"/> taller and shivers its
    /// tip by up to <see cref="HitShiver"/> on each axis. The mobs' angle grows from root to tip and their curl bends the tip further; the
    /// angle turns the strand about its root, so it keeps its length as it tilts, and a mob lengthens it, never past
    /// <paramref name="ceiling"/> metres tall. The axis is then kept within <see cref="Contain"/> of its tile (<see cref="ContainAxis"/>) and
    /// <see cref="Keep"/> plus its radius from every mob's middle (<see cref="KeepOut"/>). Returns the axis on the floor's plane and the
    /// height above the floor.
    /// </summary>
    public (Vector2 Axis, float Height) Bend(Vector2 root, float up, float top, float radius, Vector2 idle, StrandReaction r, float phase,
        float now, float rise, float tile, float ceiling, ReadOnlySpan<Vector4> mobs)
    {
        float slack = 1f - r.Stiff;
        Vector2 tilt = r.Tilt * slack, curl = r.Curl * slack, splay = r.Away * HitSplay;
        Vector2 angle = tilt * (0.4f + 0.6f * up) + curl * (up * up * up) + splay;
        float theta = MathF.Min(angle.Length(), MaxTilt);
        Vector2 way = angle / MathF.Max(angle.Length(), 1e-4f);
        float tip = MathF.Min((tilt + curl + splay).Length(), MaxTilt);
        float grow = MathF.Min((1f + HitTense * r.Stiff) * (1f + SenseStretch * r.Stretch * slack), ceiling / (top * MathF.Cos(tip)));
        float h = up * top * grow * rise;
        Vector2 sway = idle * slack + Shiver(now, phase) * (HitShiver * r.Stiff * up);
        Vector2 axis = KeepOut(ContainAxis(root, sway + way * MathF.Sin(theta) * h, tile, radius), radius, mobs);
        return (axis, MathF.Cos(theta) * h);
    }

    /// <summary>
    /// The C# twin of the strand shader's keep-out: an axis closer than <see cref="Keep"/> plus <paramref name="radius"/> to a mob's middle
    /// is pushed straight out from it to that distance, so no strand passes through a mob it reaches for.
    /// </summary>
    public Vector2 KeepOut(Vector2 axis, float radius, ReadOnlySpan<Vector4> mobs)
    {
        foreach (Vector4 mob in mobs)
        {
            Vector2 from = axis - new Vector2(mob.X, mob.Z);
            float r = from.Length();
            if (mob.W > 0.5f && r < Keep + radius)
                axis = new Vector2(mob.X, mob.Z) + from / MathF.Max(r, 1e-4f) * (Keep + radius);
        }
        return axis;
    }

    /// <summary>
    /// The C# twin of the strand shader's clamp (blob_strands.gdshaderinc, "the strand's axis at this height"; keep the two the same): where
    /// a strand's axis goes when the motion shifts it by <paramref name="shift"/> from its root (metres, the floor's plane), at a height
    /// where the strand is <paramref name="radius"/> thick. The axis is kept within <see cref="Contain"/> less that radius of the root's tile
    /// (tiles <paramref name="tile"/> metres a side from multiples of it), so the strand's surface stays within <see cref="Contain"/> of its
    /// tile however the motion adds up and never reaches far over a free neighbour.
    /// </summary>
    public Vector2 ContainAxis(Vector2 root, Vector2 shift, float tile, float radius)
    {
        var min = new Vector2(MathF.Floor(root.X / tile), MathF.Floor(root.Y / tile)) * tile;
        float keep = Contain - radius;
        return Vector2.Clamp(root + shift, min - new Vector2(keep), min + new Vector2(tile + keep));
    }
}

/// <summary>
/// What the hits and mobs near the eye do to one strand (<see cref="CarpetMotion.React"/>): the mobs' tilt (way and angle at the tip,
/// radians) and curl of its tip, how stiff the hits leave it (0..1), its splay (the ways out from the hits weighed by their stiffness, at
/// most a unit long) and its stretch (share of <see cref="CarpetMotion.SenseStretch"/>).
/// </summary>
public readonly record struct StrandReaction(Vector2 Tilt, Vector2 Curl, float Stiff, Vector2 Away, float Stretch);

/// <summary>
/// The last hits on the blob (DV916), for the shader's stiffening: a ring of <see cref="Capacity"/> places and times, the newest replacing the
/// oldest. Fed by the sounds tg plays when a blob tile is hit (<c>play_attack_sound</c>, <c>_blob.dm:294</c>), which the client hears at
/// the tile: no wire change.
/// </summary>
public sealed class CarpetImpacts
{
    /// <summary>How many hits the shader reads.</summary>
    public const int Capacity = 8;

    /// <summary>A place no strand is near, for an empty or spent slot.</summary>
    public static readonly Vector4 None = new(0f, -10000f, 0f, -10000f);

    private readonly Vector4[] _slots = Enumerable.Repeat(None, Capacity).ToArray();
    private int _next;

    /// <summary>The sounds of a blob tile being hit: brute (<c>attackblob</c>), a blow that did nothing (<c>tap</c>) and burn (<c>welder</c>).</summary>
    public static bool IsHitSound(string file)
        => file != null && (file.EndsWith("effects/blob/attackblob.ogg", StringComparison.Ordinal) || file.EndsWith("weapons/tap.ogg", StringComparison.Ordinal)
            || file.EndsWith("tools/welder.ogg", StringComparison.Ordinal));

    /// <summary>
    /// True when <paramref name="sound"/> is a blob tile being hit: one of those sounds played at a cell (tg plays it at the tile) where
    /// <paramref name="isBlob"/> says the carpet draws a blob tile.
    /// </summary>
    public static bool IsHit(SoundEvent sound, Func<int, int, int, bool> isBlob)
        => sound.Kind == SoundKind.Play && sound.Positional && IsHitSound(sound.File) && isBlob(sound.X, sound.Y, sound.Z);

    /// <summary>
    /// True when an entity of <paramref name="typePath"/> appearing at a cell where <paramref name="isBlob"/> says the carpet draws a blob
    /// tile is a shot striking it. A projectile's hit plays no hit sound at the tile (tg's <c>/obj/bullet_act</c> takes the damage with
    /// sound_effect FALSE, obj_defense.dm:37, and the projectile plays its own hitsound where it stopped, beside the tile, or nowhere), but
    /// tg makes the shot's impact effect on the struck tile's turf (<c>on_hit</c>, projectile.dm:384: a bullet's <c>impact_effect</c>, a
    /// laser's <c>impact_effect/red_laser</c>; a hitscan beam's <c>/obj/effect/projectile/impact</c> tracer end).
    /// </summary>
    public static bool IsShot(string typePath, int x, int y, int z, Func<int, int, int, bool> isBlob)
        => typePath != null && (typePath.StartsWith("/obj/effect/temp_visual/impact_effect", StringComparison.Ordinal)
            || typePath.StartsWith("/obj/effect/projectile/impact", StringComparison.Ordinal)) && isBlob(x, y, z);

    /// <summary>A hit at <paramref name="place"/> (world metres) at time <paramref name="now"/>.</summary>
    public void Add(Vector3 place, float now)
    {
        _slots[_next] = new Vector4(place, now);
        _next = (_next + 1) % Capacity;
    }

    /// <summary>The slots for the shader at time <paramref name="now"/>: a hit older than <paramref name="seconds"/> is <see cref="None"/>.</summary>
    public Vector4[] Live(float now, float seconds)
    {
        var live = new Vector4[Capacity];
        for (int i = 0; i < Capacity; i++)
            live[i] = _slots[i].W > -9999f && now - _slots[i].W <= seconds ? _slots[i] : None;
        return live;
    }

    /// <summary>True while any hit is younger than <paramref name="seconds"/> (the shader's list needs updating only then).</summary>
    public bool AnyLive(float now, float seconds) => _slots.Any(s => s.W > -9999f && now - s.W <= seconds);
}

/// <summary>Which blob tiles rise out of the floor as they appear (DV916): only those the server says were just made.</summary>
public static class CarpetRise
{
    /// <summary>How long (server ticks) the layer remembers that a blob tile left a cell: past it a new tile there is no replacement.</summary>
    public const long LeftTicks = 40;

    /// <summary>
    /// When a blob tile that just appeared in the client's world grew, on the layer's clock (<paramref name="now"/>, seconds), or
    /// <see cref="CarpetCell.Grown"/> for a tile shown grown. A blob tile never moves, so its spawn record's <c>LastMoveTick</c>
    /// (<paramref name="lastMoveTick"/>: the tick its X, Y or Z last changed, or it appeared; replication.md) is the tick it was made, also
    /// when it reaches the client later (its interest range, a door opening, the join, the interest's spawn budget). <paramref name="serverTick"/>
    /// is the tick the client is at, <paramref name="tickRate"/> ticks a second. A tile made <paramref name="riseSeconds"/> or more ago is
    /// grown, and so is one that <paramref name="replaces"/> a blob tile that left its cell (<see cref="Replaces"/>).
    /// </summary>
    public static float BornOf(float now, long lastMoveTick, long serverTick, double tickRate, bool replaces, float riseSeconds)
    {
        if (replaces || tickRate <= 0)
            return CarpetCell.Grown;
        float age = (float)(Math.Max(0, serverTick - lastMoveTick) / tickRate);
        return age >= riseSeconds ? CarpetCell.Grown : now - age;
    }

    /// <summary>
    /// True when a blob tile made in <paramref name="lastMoveTick"/> takes the place of one that left its cell in <paramref name="leftTick"/>
    /// (the tick the client was at when it went): tg's <c>change_to</c> (a normal blob made strong) makes the new tile and deletes the old one in
    /// one tick, so the client hears the old one go in that tick or, with the interest's budgets, later; a tile that grows again where one
    /// was destroyed is made in a later tick than the old one went, and rises.
    /// </summary>
    public static bool Replaces(long leftTick, long lastMoveTick) => leftTick >= lastMoveTick - 1;
}

/// <summary>Which living mobs the blob's strands lean toward (DV916).</summary>
public static class CarpetSenses
{
    /// <summary>How many mobs the shader reads.</summary>
    public const int Capacity = 4;

    /// <summary>
    /// The places of at most <see cref="Capacity"/> mobs the shader is given: only those <paramref name="nearBlob"/> says stand near a blob tile
    /// (nothing else moves a strand), the nearest to the eye first (what the player can see react), the own mob always among them when it counts.
    /// </summary>
    public static List<(Vector3 Place, long Id)> Pick(IEnumerable<(Vector3 Place, bool Own, long Id)> mobs, Vector3 eye, Func<Vector3, bool> nearBlob)
        => mobs.Where(m => nearBlob(m.Place)).OrderByDescending(m => m.Own).ThenBy(m => Vector3.DistanceSquared(m.Place, eye))
            .Take(Capacity).Select(m => (m.Place, m.Id)).ToList();

    /// <summary>How fast (a share a second) the strands' idea of a mob's place eases toward its tile: a tile step in about a quarter second.</summary>
    public const float FollowRate = 10f;

    /// <summary>A mob farther than this (metres) from where the strands had it jumped (a teleport, a new level): they take its new place at once.</summary>
    public const float SnapDistance = 4f;

    /// <summary>
    /// Where the strands see a mob <paramref name="seconds"/> after they saw it at <paramref name="drawn"/>, when the server has it at
    /// <paramref name="target"/>: tg moves a mob a whole tile at a time, so the strands ease after it, as smoothly as it is drawn gliding.
    /// </summary>
    public static Vector3 Follow(Vector3 drawn, Vector3 target, float seconds)
        => Vector3.Distance(drawn, target) > SnapDistance ? target : drawn + (target - drawn) * (1f - MathF.Exp(-FollowRate * MathF.Max(seconds, 0f)));
}
