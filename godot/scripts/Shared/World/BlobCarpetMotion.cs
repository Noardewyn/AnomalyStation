using System.Linq;
using System.Numerics;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.World;

// Engine-free: no Godot API here (it is compiled into tests/Anomaly.Server.Tests too).

/// <summary>
/// How the blob carpet's tendrils move (DV916), all done by its shader from these numbers, a clock and two small lists: each strand writhes
/// with waves running up it (its own phase and speed), a slow field over the world moves neighbours together like a swarm, the strands near
/// a hit recoil and ripple back, the strands near a living mob lean toward it, a new tile's strands rise out of the carpet, and the carpet
/// itself ripples slowly. Distances in metres, times in seconds.
/// </summary>
public readonly record struct CarpetMotion(
    float WaveSpeed, float WaveAmplitude, float SwarmScale, float SwarmSpeed, float SwarmAmplitude,
    float HitRadius, float HitStrength, float HitSeconds,
    float SenseRadius, float SenseLean,
    float RiseSeconds, float Ripple, float DetailDistance, float Contain)
{
    /// <summary>
    /// The game's motion: waves of 9 cm at the tips, a swarm field of 2.5 m cells, a hit's recoil within 1.25 tiles over a second, a lean of
    /// 40 cm toward a mob within 2 tiles, half a second to rise, a 2 cm ripple of the carpet; past 20 m no hit or mob terms are reckoned;
    /// a tip leans at most 25 cm past its tile's sides.
    /// </summary>
    public static readonly CarpetMotion Default = new(
        WaveSpeed: 2.2f, WaveAmplitude: 0.09f, SwarmScale: 2.5f, SwarmSpeed: 0.6f, SwarmAmplitude: 0.12f,
        HitRadius: 2.5f, HitStrength: 0.45f, HitSeconds: 1f,
        SenseRadius: 4f, SenseLean: 0.4f,
        RiseSeconds: 0.5f, Ripple: 0.02f, DetailDistance: 20f, Contain: 0.25f);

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
/// The last hits on the blob (DV916), for the shader's recoil: a ring of <see cref="Capacity"/> places and times, the newest replacing the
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
    public static List<Vector3> Pick(IEnumerable<(Vector3 Place, bool Own)> mobs, Vector3 eye, Func<Vector3, bool> nearBlob)
        => mobs.Where(m => nearBlob(m.Place)).OrderByDescending(m => m.Own).ThenBy(m => Vector3.DistanceSquared(m.Place, eye))
            .Take(Capacity).Select(m => m.Place).ToList();
}
