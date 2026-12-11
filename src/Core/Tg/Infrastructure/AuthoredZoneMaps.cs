using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Anomaly.Core.Tg;

// Package 6b (docs/ai/specs/ui-overhaul.md section 21): hand-painted body zones for pictures that tg draws as one image (a xenomorph's
// caste, a larva). One file, godot/assets/zone_maps.json, read by the client (aiming by look, the anatomical focus overlay, the zone
// painter) and embedded in this assembly (ShotGeometry: the shots). The zone of a pixel is the AimZone value (1 head, 2 chest, 3 left
// arm, 4 right arm, 5 left leg, 6 right leg, 7 eyes, 8 mouth, 9 groin); 0 is not a hit area (a clear pixel, or a painted-over tail).

/// <summary>One frame's zone map: the zone of each pixel of a picture's icon square in one direction.</summary>
public sealed class AuthoredZoneMap
{
    /// <summary>The icon file as the client names it (<c>icons/mob/nonhuman-player/alien.dmi</c>).</summary>
    public string Icon { get; }

    /// <summary>The icon state.</summary>
    public string State { get; }

    /// <summary>The BYOND direction of the frame (1 north, 2 south, 4 east, 8 west).</summary>
    public byte Dir { get; }

    /// <summary>The icon square's width and height in pixels (32, 48 or 64 here).</summary>
    public int Width { get; }

    /// <summary>See <see cref="Width"/>.</summary>
    public int Height { get; }

    /// <summary>
    /// The rows under the picture's lowest opaque row, cleared as the client's billboard floors the picture there (AtlasBuilder.TrimBounds).
    /// Stored, not derived from the rows: an opaque tail that is not painted still moves that floor, and the rows alone cannot say so.
    /// The server places a shot on the same floor, so both sides agree.
    /// </summary>
    public int Trim { get; }

    /// <summary>
    /// The direction count of the state (1 or 4; no xenomorph sheet has an eight-direction state): a one-direction state is drawn facing south whatever the viewer's side, so the shots pick the
    /// same frame (ShotGeometry.Cross). Every map of one state carries the same count.
    /// </summary>
    public int Dirs { get; }

    /// <summary>Whether the painter's author ticked "I checked this frame".</summary>
    public bool Checked { get; set; }

    // The zones, row-major from the top (row 0 the top row), values 0 to 9
    private readonly byte[] _cells;

    public AuthoredZoneMap(string icon, string state, byte dir, int width, int height, int trim, bool isChecked, byte[] topDownCells, int dirs = 4)
    {
        if (string.IsNullOrEmpty(icon) || state == null)
            throw new ArgumentException("a zone map names its icon and state");
        if (!AuthoredZoneMaps.IsDir(dir))
            throw new ArgumentException($"a zone map's dir is 1, 2, 4 or 8, not {dir}", nameof(dir));
        if (!AuthoredZoneMaps.IsDirCount(dirs))
            throw new ArgumentException($"a zone map's dirs is 1 or 4, not {dirs}", nameof(dirs));
        if (width < 1 || height < 1 || width > AuthoredZoneMaps.MaxSide || height > AuthoredZoneMaps.MaxSide)
            throw new ArgumentException($"a zone map's size is 1 to {AuthoredZoneMaps.MaxSide} pixels a side, not {width}x{height}", nameof(width));
        if (topDownCells.Length != width * height)
            throw new ArgumentException("a zone map has one cell per pixel");
        if (trim < 0 || trim > height)
            throw new ArgumentException("a zone map's trim is 0 to its height", nameof(trim));
        for (int i = 0; i < topDownCells.Length; i++)
            if (topDownCells[i] > 9)
                throw new ArgumentException("a zone is 0 to 9", nameof(topDownCells));
        (Icon, State, Dir, Width, Height, Trim, Dirs, Checked) = (icon, state, dir, width, height, trim, dirs, isChecked);
        _cells = (byte[])topDownCells.Clone();
    }

    /// <summary>Whether any pixel is painted (a zone other than 0).</summary>
    public bool IsPainted
    {
        get
        {
            foreach (byte cell in _cells)
                if (cell != 0)
                    return true;
            return false;
        }
    }

    /// <summary>The zone of the pixel at column <paramref name="x"/> (0 from the left) and row <paramref name="yFromBottom"/> (0 from the bottom): tg's icon coordinates minus one.</summary>
    public byte Zone(int x, int yFromBottom) => _cells[(Height - 1 - yFromBottom) * Width + x];

    /// <summary>The zone at a pixel of a top-down grid (<paramref name="col"/>, <paramref name="row"/> from the top, 0 based).</summary>
    public byte TopDown(int col, int row) => _cells[row * Width + col];

    /// <summary>Sets the zone at a top-down grid pixel (0 to 9).</summary>
    public void SetTopDown(int col, int row, byte zone)
    {
        if (zone > 9)
            throw new ArgumentOutOfRangeException(nameof(zone), "a zone is 0 to 9");
        _cells[row * Width + col] = zone;
    }

    /// <summary>A copy of the zones, row-major from the top (the painter's working copy).</summary>
    public byte[] TopDownCells() => (byte[])_cells.Clone();

    /// <summary>A copy of this frame (its own cells).</summary>
    public AuthoredZoneMap Clone() => new(Icon, State, Dir, Width, Height, Trim, Checked, _cells, Dirs);

    /// <summary>
    /// The body zone tg's rules see at a pixel (0 based from the left and from the bottom): the limb (<c>BODY_ZONE_*</c>) an eye, a mouth or a
    /// groin belongs to is its head or chest (tg's <c>deprecise_zone</c>, as the server's shots read them). Null for a clear pixel.
    /// </summary>
    public string LimbAt(int x, int yFromBottom)
    {
        if (x < 0 || x >= Width || yFromBottom < 0 || yFromBottom >= Height)
            return null;
        return Zone(x, yFromBottom) switch
        {
            1 or 7 or 8 => Defines.BODY_ZONE_HEAD,
            2 or 9 => Defines.BODY_ZONE_CHEST,
            3 => Defines.BODY_ZONE_L_ARM,
            4 => Defines.BODY_ZONE_R_ARM,
            5 => Defines.BODY_ZONE_L_LEG,
            6 => Defines.BODY_ZONE_R_LEG,
            _ => null,
        };
    }
}

/// <summary>
/// The authored zone maps of every frame that has one, read from and written to godot/assets/zone_maps.json. The client's copy is
/// <see cref="Current"/> (replaced at start, edited live by the zone painter); the server reads the copy embedded at build time.
/// </summary>
public sealed class AuthoredZoneMaps
{
    /// <summary>The file's format number.</summary>
    public const int Format = 1;

    /// <summary>The largest side of a frame (a queen's picture is 64).</summary>
    public const int MaxSide = 256;

    /// <summary>The embedded copy's resource name (src/Core/Tg, the file linked from godot/assets).</summary>
    public const string EmbeddedName = "Anomaly.Core.Tg.zone_maps.json";

    private static readonly byte[] Dirs = { 1, 2, 4, 8 };

    // A change of any map bumps this: the client's caches of a picture's zones are made again (EntityLayer).
    private static long _revision;
    private static readonly AsyncLocal<AuthoredZoneMaps> Scoped = new();
    private static AuthoredZoneMaps _global;

    private readonly List<AuthoredZoneMap> _maps = new();
    private readonly Dictionary<(string Icon, string State, byte Dir), AuthoredZoneMap> _index = new();

    /// <summary>Changes of any <see cref="AuthoredZoneMaps"/> (a set, a removal, a replaced copy); equal values mean nothing changed.</summary>
    public static long Revision => Interlocked.Read(ref _revision);

    /// <summary>
    /// The maps the game reads: a scope's (<see cref="Scope"/>), else the copy set for the process (the embedded one until the client replaces it
    /// with the file). Setting it replaces the process copy.
    /// </summary>
    public static AuthoredZoneMaps Current
    {
        get => Scoped.Value ?? (_global ??= LoadEmbedded());
        set
        {
            _global = value;
            Bump();
        }
    }

    /// <summary>Makes <paramref name="maps"/> the <see cref="Current"/> maps of this flow until the returned scope is disposed (tests, a fixture).</summary>
    public static IDisposable Scope(AuthoredZoneMaps maps)
    {
        AuthoredZoneMaps before = Scoped.Value;
        Scoped.Value = maps;
        Bump();
        return new Restore(before);
    }

    private sealed class Restore(AuthoredZoneMaps before) : IDisposable
    {
        public void Dispose()
        {
            Scoped.Value = before;
            Bump();
        }
    }

    /// <summary>The maps in the order they were set (the file's order).</summary>
    public IReadOnlyList<AuthoredZoneMap> Maps => _maps;

    /// <summary>Whether <paramref name="dir"/> is one of the four directions a map is made for.</summary>
    public static bool IsDir(byte dir) => Array.IndexOf(Dirs, dir) >= 0;

    /// <summary>Whether <paramref name="count"/> is a direction count a xenomorph state has (1 or 4).</summary>
    public static bool IsDirCount(int count) => count is 1 or 4;

    /// <summary>The direction count of a state from its maps (any of them), 0 when the state has no map.</summary>
    public int DirsOf(string icon, string state)
    {
        foreach (byte dir in Dirs)
            if (Find(icon, state, dir) is AuthoredZoneMap map)
                return map.Dirs;
        return 0;
    }

    /// <summary>The map of a frame, null when there is none.</summary>
    public AuthoredZoneMap Find(string icon, string state, byte dir)
        => icon != null && state != null && _index.TryGetValue((icon, state, dir), out AuthoredZoneMap map) ? map : null;

    /// <summary>Whether any direction of a state has a map.</summary>
    public bool HasState(string icon, string state)
    {
        foreach (byte dir in Dirs)
            if (Find(icon, state, dir) != null)
                return true;
        return false;
    }

    /// <summary>Sets a frame's map: replaces the one of the same frame in place, else appends it.</summary>
    public void Set(AuthoredZoneMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        int known = DirsOf(map.Icon, map.State);
        if (known != 0 && known != map.Dirs)
            throw new ArgumentException($"the maps of {map.Icon}:{map.State} agree on their dirs: {known}, not {map.Dirs}", nameof(map));
        var key = (map.Icon, map.State, map.Dir);
        if (_index.TryGetValue(key, out AuthoredZoneMap old))
            _maps[_maps.IndexOf(old)] = map;
        else
            _maps.Add(map);
        _index[key] = map;
        Bump();
    }

    /// <summary>Removes a frame's map; false when it had none.</summary>
    public bool Remove(string icon, string state, byte dir)
    {
        var key = (icon, state, dir);
        if (!_index.TryGetValue(key, out AuthoredZoneMap old))
            return false;
        _index.Remove(key);
        _maps.Remove(old);
        Bump();
        return true;
    }

    /// <summary>Parses the file's text. Null or blank text is no maps. A malformed file throws <see cref="FormatException"/> naming the entry and the row.</summary>
    public static AuthoredZoneMaps Parse(string json)
    {
        var maps = new AuthoredZoneMaps();
        // a UTF-8 byte order mark is not JSON; the file reader that keeps it out (LoadEmbedded) and the painter's read must agree
        if (json != null && json.Length > 0 && json[0] == '﻿')
            json = json.Substring(1);
        if (string.IsNullOrWhiteSpace(json))
            return maps;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new FormatException("zone_maps.json: the top level is an object");
            if (!root.TryGetProperty("format", out JsonElement format) || format.ValueKind != JsonValueKind.Number || !format.TryGetInt32(out int version) || version != Format)
                throw new FormatException($"zone_maps.json: \"format\" must be {Format}");
            if (!root.TryGetProperty("maps", out JsonElement list) || list.ValueKind != JsonValueKind.Array)
                throw new FormatException("zone_maps.json: \"maps\" must be an array");
            int index = 0;
            foreach (JsonElement entry in list.EnumerateArray())
            {
                AuthoredZoneMap map = ParseEntry(entry, index);
                if (maps.Find(map.Icon, map.State, map.Dir) != null)
                    throw new FormatException($"zone_maps.json: maps[{index}] ({map.Icon}:{map.State} dir {map.Dir}) is listed twice");
                int known = maps.DirsOf(map.Icon, map.State);
                if (known != 0 && known != map.Dirs)
                    throw new FormatException($"zone_maps.json: maps[{index}] ({map.Icon}:{map.State}) has dirs {map.Dirs}, its other maps {known}");
                maps.Set(map);
                index++;
            }
        }
        catch (JsonException error)
        {
            throw new FormatException("zone_maps.json is not JSON: " + error.Message, error);
        }
        catch (InvalidOperationException error) // a lone surrogate escape in a property name reads as this
        {
            throw new FormatException("zone_maps.json is not valid: " + error.Message, error);
        }
        catch (ArgumentException error) // a raw lone surrogate in the text: the reader cannot transcode it
        {
            throw new FormatException("zone_maps.json is not valid: " + error.Message, error);
        }
        return maps;
    }

    /// <summary>The file's text: one entry per frame in the order set, each row of the picture on its own line (diffable).</summary>
    public string ToJson()
    {
        var text = new StringBuilder();
        text.Append("{\n  \"format\": ").Append(Format).Append(",\n  \"maps\": ");
        if (_maps.Count == 0)
            return text.Append("[]\n}\n").ToString();
        text.Append("[\n");
        for (int i = 0; i < _maps.Count; i++)
        {
            AuthoredZoneMap map = _maps[i];
            text.Append("    {\n")
                .Append("      \"icon\": ").Append(JsonSerializer.Serialize(map.Icon)).Append(",\n")
                .Append("      \"state\": ").Append(JsonSerializer.Serialize(map.State)).Append(",\n")
                .Append("      \"dir\": ").Append(map.Dir).Append(",\n")
                .Append("      \"size\": [").Append(map.Width).Append(", ").Append(map.Height).Append("],\n")
                .Append("      \"trim\": ").Append(map.Trim).Append(",\n")
                .Append("      \"dirs\": ").Append(map.Dirs).Append(",\n")
                .Append("      \"checked\": ").Append(map.Checked ? "true" : "false").Append(",\n")
                .Append("      \"rows\": [\n");
            for (int row = 0; row < map.Height; row++)
            {
                text.Append("        \"");
                for (int col = 0; col < map.Width; col++)
                    text.Append((char)('0' + map.TopDown(col, row)));
                text.Append(row == map.Height - 1 ? "\"\n" : "\",\n");
            }
            text.Append("      ]\n    }").Append(i == _maps.Count - 1 ? "\n" : ",\n");
        }
        return text.Append("  ]\n}\n").ToString();
    }

    /// <summary>The copy embedded in this assembly (godot/assets/zone_maps.json at build time).</summary>
    public static AuthoredZoneMaps LoadEmbedded()
    {
        using Stream stream = typeof(AuthoredZoneMaps).Assembly.GetManifestResourceStream(EmbeddedName);
        if (stream == null)
            return new AuthoredZoneMaps();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader.ReadToEnd());
    }

    private static AuthoredZoneMap ParseEntry(JsonElement entry, int index)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            throw new FormatException($"zone_maps.json: maps[{index}] is an object");
        string icon = StringOf(entry, "icon", index), state = StringOf(entry, "state", index);
        string where = $"maps[{index}] ({icon}:{state})";
        int dir = IntOf(entry, "dir", where);
        if (dir < 0 || dir > 255 || !IsDir((byte)dir))
            throw new FormatException($"zone_maps.json: {where} \"dir\" is 1, 2, 4 or 8, not {dir}");
        if (!entry.TryGetProperty("size", out JsonElement size) || size.ValueKind != JsonValueKind.Array || size.GetArrayLength() != 2)
            throw new FormatException($"zone_maps.json: {where} \"size\" is [width, height]");
        int width = size[0].ValueKind == JsonValueKind.Number && size[0].TryGetInt32(out int w) ? w : 0;
        int height = size[1].ValueKind == JsonValueKind.Number && size[1].TryGetInt32(out int h) ? h : 0;
        if (width < 1 || height < 1 || width > MaxSide || height > MaxSide)
            throw new FormatException($"zone_maps.json: {where} \"size\" is 1 to {MaxSide} pixels a side, not {width}x{height}");
        int trim = IntOf(entry, "trim", where);
        if (trim < 0 || trim > height)
            throw new FormatException($"zone_maps.json: {where} \"trim\" is 0 to {height}, not {trim}");
        int dirs = IntOf(entry, "dirs", where);
        if (!IsDirCount(dirs))
            throw new FormatException($"zone_maps.json: {where} \"dirs\" is 1 or 4, not {dirs}");
        bool isChecked = false;
        if (entry.TryGetProperty("checked", out JsonElement check))
        {
            if (check.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new FormatException($"zone_maps.json: {where} \"checked\" is true or false");
            isChecked = check.GetBoolean();
        }
        if (!entry.TryGetProperty("rows", out JsonElement rows) || rows.ValueKind != JsonValueKind.Array)
            throw new FormatException($"zone_maps.json: {where} \"rows\" is an array of strings");
        if (rows.GetArrayLength() != height)
            throw new FormatException($"zone_maps.json: {where} has {rows.GetArrayLength()} rows for a height of {height}");
        var cells = new byte[width * height];
        int row = 0;
        foreach (JsonElement line in rows.EnumerateArray())
        {
            if (line.ValueKind != JsonValueKind.String)
                throw new FormatException($"zone_maps.json: {where} row {row} is a string");
            string text = TextOf(line, $"{where} row {row}");
            if (text.Length != width)
                throw new FormatException($"zone_maps.json: {where} row {row} has {text.Length} digits for a width of {width}");
            for (int col = 0; col < width; col++)
            {
                char digit = text[col];
                if (digit < '0' || digit > '9')
                    throw new FormatException($"zone_maps.json: {where} row {row} column {col} has '{digit}', not a zone digit 0 to 9");
                cells[row * width + col] = (byte)(digit - '0');
            }
            row++;
        }
        return new AuthoredZoneMap(icon, state, (byte)dir, width, height, trim, isChecked, cells, dirs);
    }

    private static string StringOf(JsonElement entry, string name, int index)
    {
        if (!entry.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
            throw new FormatException($"zone_maps.json: maps[{index}] \"{name}\" is a string");
        string text = TextOf(value, $"maps[{index}] \"{name}\"");
        if (name == "icon" && string.IsNullOrEmpty(text))
            throw new FormatException($"zone_maps.json: maps[{index}] \"icon\" is empty");
        return text;
    }

    // A string value's text: an escape of a lone surrogate (\uD800) is no UTF-16 text and makes GetString throw, which is a file error like the rest.
    private static string TextOf(JsonElement value, string what)
    {
        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            throw new FormatException($"zone_maps.json: {what} is not valid text");
        }
    }

    private static int IntOf(JsonElement entry, string name, string where)
    {
        if (!entry.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number))
            throw new FormatException($"zone_maps.json: {where} \"{name}\" is a whole number");
        return number;
    }

    private static void Bump() => Interlocked.Increment(ref _revision);
}
