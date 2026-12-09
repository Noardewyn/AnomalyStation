using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Anomaly.Core.Motion;

// DEVIATION(DV1030): where a machine's output leaves it in 3D, read from the model catalog's "output" (godot/assets/models/models.json) by the
// server, which flies the item from there (OutputSeam), and by the client's dev menu, which shows and edits it. Shared so both turn it the same way.

/// <summary>
/// The place and way a machine's output comes out of it, and the sound it makes. <see cref="At"/> is metres from the floor's middle of the machine's
/// tile in the machine's own frame: x to its right as you face it (east when it faces south), y up, z toward its front. <see cref="Dir"/> is the
/// way out in the same frame (a unit vector); both are used only when <see cref="OwnPoint"/> (else the flight starts at the default point).
/// <see cref="Sound"/>: null for <see cref="DefaultSound"/>, empty for none.
/// </summary>
public sealed record MachineOutput(Vector3 At, Vector3 Dir, string Sound, bool OwnPoint = true)
{
    /// <summary>The sound of an output with none set: the hydroponics payout's pop.</summary>
    public const string DefaultSound = "sound/effects/pop.ogg";

    /// <summary>The catalog property's name.</summary>
    public const string Key = "output";

    /// <summary>Metres to a tile (a tile is 2 m) and tile pixels to a metre (32 pixels to a tile).</summary>
    public const float MetresPerTile = 2f, PixelsPerMetre = 16f;

    /// <summary>The sound to play: <see cref="DefaultSound"/> when none is set, null for silence.</summary>
    public string SoundToPlay => Sound == null ? DefaultSound : Sound.Length == 0 ? null : Sound;

    /// <summary>An entry's output (its <c>"output": { "at": [x, y, z], "dir": [x, y, z], "sound": "..." }</c>, each part optional: no <c>at</c>, no own
    /// point); null when it has none.</summary>
    public static MachineOutput Read(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty(Key, out JsonElement o) || o.ValueKind != JsonValueKind.Object)
            return null;
        Vector3 at = o.TryGetProperty("at", out JsonElement a) ? V3(a) : Vector3.Zero;
        Vector3 dir = o.TryGetProperty("dir", out JsonElement d) ? V3(d) : Vector3.UnitZ;
        string sound = o.TryGetProperty("sound", out JsonElement s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
        return new MachineOutput(at, dir == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(dir), sound, o.TryGetProperty("at", out _));
    }

    /// <summary>The JSON text of this output, as the catalog holds it.</summary>
    public string ToJson()
    {
        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string A(Vector3 v) => $"[ {F(v.X)}, {F(v.Y)}, {F(v.Z)} ]";
        var parts = new List<string>();
        if (OwnPoint)
            parts.AddRange(new[] { "\"at\": " + A(At), "\"dir\": " + A(Dir) });
        if (Sound != null)
            parts.Add("\"sound\": " + JsonSerializer.Serialize(Sound));
        return parts.Count == 0 ? "{ }" : "{ " + string.Join(", ", parts) + " }";
    }

    /// <summary>The way a thing facing BYOND <paramref name="dir"/> looks, east and north (a unit vector; south for none).</summary>
    public static (float East, float North) Front(int dir)
    {
        float east = (dir & 4) != 0 ? 1 : (dir & 8) != 0 ? -1 : 0;
        float north = (dir & 1) != 0 ? 1 : (dir & 2) != 0 ? -1 : 0;
        if (east == 0 && north == 0)
            return (0, -1);
        float length = MathF.Sqrt(east * east + north * north);
        return (east / length, north / length);
    }

    /// <summary>A vector of the machine's frame (x right, y up, z front) turned to the world for a machine facing <paramref name="dir"/>: east, north, up.</summary>
    public static Vector3 ToWorld(Vector3 local, int dir)
    {
        (float fe, float fn) = Front(dir);
        // its right as you face it: east for a machine facing south
        float re = -fn, rn = fe;
        return new Vector3(local.X * re + local.Z * fe, local.X * rn + local.Z * fn, local.Y);
    }

    private static Vector3 V3(JsonElement v) => new(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());
}
