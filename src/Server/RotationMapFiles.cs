using System.IO;
using System.Linq;
using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;

namespace Anomaly.Server;

/// <summary>
/// Every converted map of the maps folder at tg's paths, for the map rotation (tg's <c>config.maplist</c>, read by <c>loadmaplist</c> from
/// <c>maps.txt</c>) and Change Map: a map's json at <c>_maps/map_jsons/&lt;name&gt;.json</c> and its map files at
/// <c>_maps/&lt;map_path&gt;/&lt;map_file&gt;</c>, where tg's <c>load_map_config</c> looks for them. The jsons are read when the world is
/// made; a map file is only checked to exist (the round's own station is mounted whole by <see cref="MapSeam"/>, which the world's
/// files hold first), and read from the disk if something asks for its text.
/// </summary>
public sealed class RotationMapFiles : IDmFileSystem
{
    private readonly IDmFileSystem _inner;
    private readonly Dictionary<string, string> _jsons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _mapFiles = new(StringComparer.Ordinal);

    /// <summary>The world's files <paramref name="inner"/> with the converted maps of <paramref name="mapsFolder"/> beside them.</summary>
    public RotationMapFiles(IDmFileSystem inner, string mapsFolder)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        string jsons = Path.Combine(mapsFolder ?? "", "map_jsons");
        if (!Directory.Exists(jsons))
            return;
        foreach (string jsonPath in Directory.GetFiles(jsons, "*.json").Order(StringComparer.Ordinal))
        {
            string text = File.ReadAllText(jsonPath);
            _jsons[Defines.MAP_DIRECTORY_MAPS + "/" + Path.GetFileName(jsonPath)] = text;
            foreach ((string tgPath, string converted) in MapFilesOf(text, mapsFolder))
            {
                if (File.Exists(converted))
                    _mapFiles[tgPath] = converted;
            }
        }
    }

    // a map json's map files: tg's _maps/<map_path>/<map_file> and the converted file it stands for
    private static IEnumerable<(string TgPath, string Converted)> MapFilesOf(string json, string mapsFolder)
    {
        var found = new List<(string, string)>();
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!doc.RootElement.TryGetProperty("map_path", out JsonElement path) || path.ValueKind != JsonValueKind.String
                || !doc.RootElement.TryGetProperty("map_file", out JsonElement files))
                return found;
            string mapPath = path.GetString();
            IEnumerable<JsonElement> names = files.ValueKind == JsonValueKind.Array ? files.EnumerateArray() : [files];
            foreach (JsonElement name in names)
            {
                if (name.ValueKind != JsonValueKind.String)
                    continue;
                string file = name.GetString();
                found.Add(("_maps/" + mapPath + "/" + file, Path.Combine(mapsFolder, mapPath, Path.GetFileNameWithoutExtension(file) + MapText.Extension)));
            }
        }
        catch (JsonException)
        {
        }
        return found;
    }

    private static string Key(string path)
    {
        if (string.IsNullOrEmpty(path))
            return "";
        string p = path.Replace('\\', '/');
        while (p.StartsWith("./", StringComparison.Ordinal))
            p = p.Substring(2);
        return p;
    }

    private string OwnText(string path)
    {
        string key = Key(path);
        if (_jsons.TryGetValue(key, out string json))
            return json;
        return _mapFiles.TryGetValue(key, out string converted) && File.Exists(converted) ? File.ReadAllText(converted) : null;
    }

    /// <inheritdoc/>
    public bool Exists(string path) => _inner.Exists(path) || _jsons.ContainsKey(Key(path)) || _mapFiles.ContainsKey(Key(path));

    /// <inheritdoc/>
    public string ReadText(string path) => _inner.Exists(path) ? _inner.ReadText(path) : OwnText(path);

    /// <inheritdoc/>
    public byte[] ReadBytes(string path) => _inner.Exists(path) ? _inner.ReadBytes(path) : OwnText(path) is string text ? System.Text.Encoding.Latin1.GetBytes(text) : null;

    /// <inheritdoc/>
    public void WriteText(string path, string text) => _inner.WriteText(path, text);

    /// <inheritdoc/>
    public void WriteBytes(string path, byte[] bytes) => _inner.WriteBytes(path, bytes);

    /// <inheritdoc/>
    public float? OggSeconds(string path) => _inner.OggSeconds(path);

    /// <inheritdoc/>
    public void AppendText(string path, string text) => _inner.AppendText(path, text);

    /// <inheritdoc/>
    public bool Delete(string path) => _inner.Delete(path);

    /// <inheritdoc/>
    public bool Copy(string source, string destination)
    {
        if (_inner.Exists(source) || OwnText(source) is not string text)
            return _inner.Copy(source, destination);
        // a converted map's json copied as tg's MakeNextMap does (data/next_map.json)
        _inner.WriteText(destination, text);
        return true;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string path) => _inner.List(path);
}
