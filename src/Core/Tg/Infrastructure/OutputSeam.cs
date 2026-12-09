using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tg;

// DEVIATION(DV1030): tg leaves a machine's output on the machine's own tile (drop_location() is its loc) and draws it over the machine; in 3D it would lie
// inside the model, unseen and out of reach. An item that ends up on a tile where a dense thing it cannot pass stands (a machine, a closed crate; not a
// table, a door, a thin window or a mob) is moved, a tick later if it is still there, to a free tile next to that thing: the one the thing's output
// faces, else its user's when the user stands next to it, else one at random; several leave one at a time (a stack or casings at once). It flies there
// from the thing's output point (the model catalog's "output", MachineOutput) with the output's sound, unless the thing itself just played one. With no
// free tile it stays; an anchored item (a wall's intercom) never moves. A thrown item is looked at once it comes to rest; a map placed one is moved at once and quietly when the map is made.

/// <summary>DV1030: moving items off the tiles of solid things, and the output flight (also the hydroponics payout's, DV935).</summary>
public sealed class OutputSeam
{
    /// <summary>The volume of an output's sound (the hydroponics payout's pop).</summary>
    public const float Volume = 25;

    /// <summary>The flight's shortest, longest and usual length, seconds.</summary>
    public const float MinFlightSeconds = 0.15f, MaxFlightSeconds = 1f, FlightSeconds = 0.35f;

    /// <summary>Where a flight with no output point starts: this far from the tile's middle toward the landing (tiles), this high (tile pixels).</summary>
    public const float DefaultReach = 0.45f, DefaultLiftPixels = 12f;

    /// <summary>The climb of a flight with no output point (degrees).</summary>
    public const float DefaultPitchDegrees = 30f;

    /// <summary>The ticks a sound a thing played counts as the output's own (tg's machine played it as it made the item).</summary>
    public const long SoundTicks = 3;

    /// <summary>The output of a thing (the model catalog's, by the server); null for none. Unset: none for all.</summary>
    public Func<atom, MachineOutput> Lookup { get; set; } = static _ => null;

    private readonly List<(long Tick, long Source, string File)> _recentSounds = new();
    private bool _playing;

    /// <summary>The world's seam.</summary>
    public static OutputSeam Of(World world) => world.GetExtension(static _ => new OutputSeam());

    /// <summary>
    /// <paramref name="thing"/> was made or moved: an item that is on a tile with a solid thing it cannot pass is looked at again a tick later (once a hand,
    /// a stack or a bag had its chance to take it) and moved off if it is still there.
    /// </summary>
    public static void NoteArrived(atom_movable thing)
    {
        if (thing is not obj_item item || item.loc is not turf here || Dm.truthy(item.throwing) || Dm.truthy(item.anchored) || World.Current == null)
            return; // an anchored item (a wall's intercom) stays where it is fixed
        bool solid = false;
        foreach (atom_movable a in Dm.each<atom_movable>(here))
        {
            if (MayBlock(a, item))
            {
                solid = true;
                break;
            }
        }
        if (!solid)
            return;
        mob user = usr;
        spawn(World.TickLag, async () => await Spill(item, here, user));
    }

    private readonly List<obj_item> _mapped = new();

    /// <summary>A map placed <paramref name="item"/>: once the map's atoms are all made (a closet took what lies in it), <see cref="SettleMapped"/> looks at it.</summary>
    public static void NoteMapped(obj_item item)
    {
        if (World.Current != null)
            Of(World.Current)._mapped.Add(item);
    }

    /// <summary>
    /// The map placed items that lie on a solid thing's tile are moved to a free tile next to it (the one it faces first), at once and quietly:
    /// the map put them there, nothing made them. One with no free tile around stays.
    /// </summary>
    public static void SettleMapped()
    {
        if (World.Current is not World world || Of(world)._mapped.Count == 0)
            return;
        List<obj_item> items = new(Of(world)._mapped);
        Of(world)._mapped.Clear();
        Waiting.WaitforFalse(Settle(items));
    }

    private static async DmTask Settle(List<obj_item> items)
    {
        foreach (obj_item item in items)
        {
            if (QDELETED(item) || item.loc is not turf here || Dm.truthy(item.anchored) || await BlockerOn(here, item) is not obj blocker)
                continue;
            if (await LandingFor(blocker, item, null) is turf landing)
                await item.forceMove(landing);
        }
    }

    /// <summary>A sound <paramref name="source"/> plays now: an output flight from it in the next ticks does not play its own (tg's machine just did).</summary>
    public static void NoteSound(atom source, object sound)
    {
        string file = sound as string ?? (sound as DmResource)?.Path;
        if (source == null || file == null || World.Current is not World world)
            return;
        OutputSeam seam = Of(world);
        if (seam._playing)
            return; // the flight's own: a payout's next pop is not the machine's
        seam._recentSounds.RemoveAll(s => world.Tick - s.Tick > SoundTicks);
        seam._recentSounds.Add((world.Tick, source.dm_id, file));
    }

    // A thing that may keep an item off its tile: a dense object that is no item, no door (tg closes a door over what lies in it) and no thin border
    // object, whose own pass flags the item does not have (a table's PASSTABLE). tg's CanPass decides in the end.
    private static bool MayBlock(atom_movable a, obj_item item)
        => a is obj o && a is not obj_item && a is not obj_machinery_door && Dm.truthy(o.density)
           && !Dm.truthy(Dm.bitand(o.flags_1, ON_BORDER_1)) && !Dm.truthy(Dm.bitand(item.pass_flags, o.pass_flags_self));

    private static async DmTask<obj> BlockerOn(turf here, obj_item item)
    {
        foreach (atom_movable a in Dm.each<atom_movable>(here))
        {
            if (MayBlock(a, item) && !Dm.truthy(await a.CanPass(item, NONE)))
                return (obj)a;
        }
        return null;
    }

    private static async DmTask Spill(obj_item item, turf here, mob user, bool waited = false)
    {
        if (QDELETED(item) || item.loc != here || Dm.truthy(item.throwing) || Dm.truthy(item.anchored) || FlightSeam.Of(World.Current).IsFlying(item))
            return;
        if (await BlockerOn(here, item) is not obj blocker)
            return;
        // one at a time from a thing, OutGap apart; it waits on the thing's tile, so anything may still take it meanwhile
        if (!waited && Of(World.Current).WaitFor(blocker, item) is float wait and > 0)
        {
            spawn(wait, async () => await Spill(item, here, user, waited: true));
            return;
        }
        if (await LandingFor(blocker, item, user) is turf landing)
            await Launch(item, blocker, landing);
    }

    /// <summary>Deciseconds between two items that leave one thing, and the longest an item waits for its turn.</summary>
    public const float OutGap = 2, MaxOutWait = 25;

    private readonly Dictionary<long, float> _nextOut = new(); // a thing's id: the world time (deciseconds) its next item may leave

    // How long (deciseconds) item waits before it leaves the thing: 0 for the first and for a stack or an ammo casing (a pile, a handful: all at once),
    // else until OutGap after the one before it, at most MaxOutWait.
    private float WaitFor(obj blocker, obj_item item)
    {
        if (item is obj_item_stack or obj_item_ammo_casing)
            return 0;
        float now = World.Current.Time;
        foreach (long gone in _nextOut.Where(n => n.Value < now).Select(n => n.Key).ToList())
            _nextOut.Remove(gone);
        float start = Math.Max(now, _nextOut.GetValueOrDefault(blocker.dm_id, now));
        _nextOut[blocker.dm_id] = start + OutGap;
        return Math.Min(start - now, MaxOutWait);
    }

    // The free tile the thing's output faces; else its user's, when the user stands next to it; else a free neighbour at random; null for none.
    private static async DmTask<turf> LandingFor(obj blocker, obj_item item, mob user)
    {
        turf here = get_turf(blocker);
        (float east, float north) = Heading(blocker);
        float heading = MathF.Atan2(north, east);
        int front = 0;
        float best = float.MaxValue;
        var free = new List<turf>();
        foreach (int dir in new[] { NORTH, SOUTH, EAST, WEST, NORTHEAST, NORTHWEST, SOUTHEAST, SOUTHWEST })
        {
            (float de, float dn) = MachineOutput.Front(dir);
            float off = MathF.Abs(MathF.IEEERemainder(MathF.Atan2(dn, de) - heading, MathF.Tau));
            if (off < best)
                (best, front) = (off, dir);
            if (get_step(here, dir) is turf t && await Free(t, item))
                free.Add(t);
        }
        if (get_step(here, front) is turf ahead && free.Contains(ahead))
            return ahead;
        if (user is mob_living && user.loc is turf mine && free.Contains(mine))
            return mine;
        return free.Count == 0 ? null : free[(int)rand(1, free.Count) - 1];
    }

    // The way the thing's output faces on the floor: its output's dir turned to the world, else the way the thing faces.
    private static (float East, float North) Heading(atom thing)
    {
        int dir = (int)Dm.num(thing.dir);
        if (Of(World.Current).Lookup(thing) is { OwnPoint: true } output)
        {
            System.Numerics.Vector3 w = MachineOutput.ToWorld(output.Dir, dir);
            if (MathF.Abs(w.X) + MathF.Abs(w.Y) > 0.01f)
                return (w.X, w.Y);
        }
        return MachineOutput.Front(dir);
    }

    private static async DmTask<bool> Free(turf t, obj_item item)
    {
        if (Dm.truthy(t.density))
            return false;
        foreach (atom_movable a in Dm.each<atom_movable>(t))
        {
            if (MayBlock(a, item) && !Dm.truthy(await a.CanPass(item, NONE)))
                return false;
        }
        return true;
    }

    /// <summary>
    /// Moves <paramref name="item"/> to <paramref name="landing"/> (tg's forceMove: it is there at once) and flies it there on the clients from
    /// <paramref name="source"/>'s output point with its sound, landing a little off the tile's middle; with no source it is only moved, with the
    /// default sound; the default stays quiet after any sound the source just played unless <paramref name="quietAfterOwnSound"/> is false (a
    /// payout that pops with its own burst). Returns the flight's length in deciseconds.
    /// </summary>
    public static async DmTask<float> Launch(obj_item item, atom source, turf landing, bool quietAfterOwnSound = true)
    {
        World world = World.Current;
        OutputSeam seam = Of(world);
        MachineOutput output = source == null || QDELETED(source) ? null : seam.Lookup(source);
        await item.forceMove(landing);
        // the machine's own sound as it made the item is the output's: that file, or any with the default pop
        string sound = output == null ? MachineOutput.DefaultSound : output.SoundToPlay;
        bool heard = source != null && seam._recentSounds.Exists(s => s.Source == source.dm_id && world.Tick - s.Tick <= SoundTicks
                                                                     && (s.File == sound || quietAfterOwnSound && output?.Sound == null));
        if (sound != null && !heard)
        {
            seam._playing = true;
            try
            {
                playsound(source != null && !QDELETED(source) ? source : landing, sound, Volume, TRUE);
            }
            finally
            {
                seam._playing = false;
            }
        }
        if (source == null || QDELETED(source) || get_turf(source) is not turf from || from.z != landing.z)
            return 0;

        // a little spread, so the items do not land on one another (the payout's 6 pixels)
        float lx = (float)Dm.num(landing.x) + rand(-6, 6) / FlightArc.PixelsPerTile;
        float ly = (float)Dm.num(landing.y) + rand(-6, 6) / FlightArc.PixelsPerTile;
        float lLift = (float)FlightSeam.FloorLift(landing);
        (float sx, float sy, float sLift, float pitch) = StartOf(source, from, output, lx, ly);
        double g = FlightSeam.Gravity(world);
        double ticksPerSecond = 10.0 / World.TickLag;
        double ticks = FlightTicks(lx - sx, ly - sy, lLift - sLift, pitch, g, ticksPerSecond);
        var arc = new FlightArc(world.Tick, sx, sy, (int)Dm.num(landing.z), sLift, (float)((lx - sx) / ticks), (float)((ly - sy) / ticks),
            (float)((lLift - sLift + 0.5 * g * ticks * ticks) / ticks), (float)g);
        FlightSeam.Glide(item, arc);
        float flight = (float)(ticks * World.TickLag);
        spawn(flight, async () =>
        {
            if (!QDELETED(item) && item.dm_flight == arc)
                FlightSeam.Glide(item, FlightArc.Rest(World.Current.Tick, lx, ly, arc.Z, lLift));
            await DmTask.CompletedTask;
        });
        return flight;
    }

    // Where the flight starts (tiles east and north, tile pixels up) and its climb (radians): the output point, else the tile's edge toward the landing.
    private static (float X, float Y, float Lift, float Pitch) StartOf(atom source, turf from, MachineOutput output, float lx, float ly)
    {
        float x = (float)Dm.num(from.x), y = (float)Dm.num(from.y);
        if (output is { OwnPoint: true })
        {
            int dir = (int)Dm.num(source.dir);
            System.Numerics.Vector3 at = MachineOutput.ToWorld(output.At, dir), way = MachineOutput.ToWorld(output.Dir, dir);
            float pitch = MathF.Atan2(way.Z, MathF.Sqrt(way.X * way.X + way.Y * way.Y));
            return (x + at.X / MachineOutput.MetresPerTile, y + at.Y / MachineOutput.MetresPerTile, at.Z * MachineOutput.PixelsPerMetre, pitch);
        }
        float dx = lx - x, dy = ly - y, d = MathF.Sqrt(dx * dx + dy * dy);
        float reach = d > 0.01f ? DefaultReach / d : 0f;
        return (x + dx * reach, y + dy * reach, DefaultLiftPixels, DefaultPitchDegrees * MathF.PI / 180f);
    }

    /// <summary>
    /// The ticks a flight takes to cover (<paramref name="dx"/>, <paramref name="dy"/>) tiles and <paramref name="dz"/> pixels up, leaving at
    /// <paramref name="pitch"/> under gravity <paramref name="g"/> (pixels a tick squared); a climb that cannot get there (or takes too short or long)
    /// gets the usual length, the speed made to fit.
    /// </summary>
    public static double FlightTicks(double dx, double dy, double dz, double pitch, double g, double ticksPerSecond)
    {
        double min = MinFlightSeconds * ticksPerSecond, max = MaxFlightSeconds * ticksPerSecond;
        double clamped = Math.Clamp(pitch, -Math.PI / 3, Math.PI * 5 / 12);
        double reach = Math.Sqrt(dx * dx + dy * dy) * FlightArc.PixelsPerTile;
        double square = g > 0 ? 2 * (reach * Math.Tan(clamped) - dz) / g : -1;
        double ticks = square > 0 ? Math.Sqrt(square) : double.NaN;
        return double.IsNaN(ticks) || ticks < min || ticks > max ? FlightSeconds * ticksPerSecond : ticks;
    }
}
