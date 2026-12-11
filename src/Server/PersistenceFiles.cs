using Anomaly.Core.DmShim;

namespace Anomaly.Server;

/// <summary>
/// The files tg keeps between rounds, on the host's persistence folder (<c>--persistence-saves</c>): each of tg's persistence paths
/// under the world's <c>data/</c> (the paintings, the photo frames and albums, the picture logs, the piggy banks, the trophy fish, the
/// message bottles, the engravings and tattoos, the trophies, the randomized recipes, the custom outfits, the recent maps and the map vote's tallies) is the file
/// of the same name in the folder, in tg's JSON format; tg's <c>data/persistence/</c> counters (DV220) are at the folder's root, as
/// before. Every other path of the world stays where it was, so the folder holds what persists and nothing else.
/// </summary>
public sealed class PersistenceFiles : IDmFileSystem
{
    /// <summary>The files directly under tg's <c>data/</c> that persistence writes (with a json_database's <c>.savebac</c> backup beside each).</summary>
    public static readonly IReadOnlyList<string> DataFiles = new[]
    {
        "paintings.json",            // persistent_paintings.dm:159
        "photo_frames.json",         // persistence/photo_albums.dm:25
        "photo_albums.json",         // persistence/photo_albums.dm:16
        "piggy_banks.json",          // persistence/piggy_banks.dm:4
        "trophy_fishes.json",        // persistence/trophy_fishes.dm:15
        "message_bottles.json",      // persistence/message_bottles.dm:4
        "trophy_items.json",         // persistence/trophies.dm:23
        "RandomizedChemRecipes.json", // persistence/recipes.dm:3
        "custom_outfits.json",       // persistence/custom_outfits.dm:3
        "RecentMaps.json",           // persistence/_persistence.dm:1
        "map_vote_cache.json",       // subsystem/map_vote.dm:1, the map vote's tallies
    };

    /// <summary>The folders under tg's <c>data/</c> that persistence writes.</summary>
    public static readonly IReadOnlyList<string> DataFolders = new[]
    {
        "paintings/",      // the paintings' PNGs (persistent_paintings.dm:95)
        "picture_logs/",   // the photos the frames and albums load back (_pictures.dm:148)
        "engravings/",     // the wall engravings and the prisoner tattoos (memory_defines.dm:4, :6)
    };

    /// <summary>The prefix of the paintings' migration backups (persistent_paintings.dm:250, :295).</summary>
    public const string PaintingsBackupPrefix = "paintings_migration_backup_";

    private readonly IDmFileSystem _inner;
    private readonly IDmFileSystem _folder;

    /// <summary>Puts tg's persistence paths of <paramref name="inner"/> on <paramref name="folder"/>.</summary>
    public PersistenceFiles(IDmFileSystem inner, IDmFileSystem folder)
    {
        _inner = inner;
        _folder = folder;
    }

    /// <summary>The path in the folder of a world path, or null when the path is not one persistence keeps there.</summary>
    public static string FolderPath(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        string p = path.Replace('\\', '/');
        if (p.StartsWith("./", StringComparison.Ordinal))
            p = p.Substring(2);
        if (!p.StartsWith("data/", StringComparison.Ordinal))
            return null;
        string rest = p.Substring("data/".Length);
        if (rest.StartsWith("persistence/", StringComparison.Ordinal) && rest.Length > "persistence/".Length)
            return rest.Substring("persistence/".Length);
        foreach (string folder in DataFolders)
        {
            if (rest.StartsWith(folder, StringComparison.Ordinal) && rest.Length > folder.Length)
                return rest;
        }
        string file = rest.EndsWith(".savebac", StringComparison.Ordinal) ? rest.Substring(0, rest.Length - ".savebac".Length) : rest;
        if (file.Contains('/'))
            return null;
        if (System.Linq.Enumerable.Contains(DataFiles, file) || file.StartsWith(PaintingsBackupPrefix, StringComparison.Ordinal))
            return rest;
        return null;
    }

    private (IDmFileSystem Files, string Path) Route(string path)
        => FolderPath(path) is string inFolder ? (_folder, inFolder) : (_inner, path);

    /// <inheritdoc/>
    public bool Exists(string path) { var (f, p) = Route(path); return f.Exists(p); }

    /// <inheritdoc/>
    public string ReadText(string path) { var (f, p) = Route(path); return f.ReadText(p); }

    /// <inheritdoc/>
    public void WriteText(string path, string text) { var (f, p) = Route(path); f.WriteText(p, text); }

    /// <inheritdoc/>
    public byte[] ReadBytes(string path) { var (f, p) = Route(path); return f.ReadBytes(p); }

    /// <inheritdoc/>
    public void WriteBytes(string path, byte[] bytes) { var (f, p) = Route(path); f.WriteBytes(p, bytes); }

    /// <inheritdoc/>
    public float? OggSeconds(string path) { var (f, p) = Route(path); return f.OggSeconds(p); }

    /// <inheritdoc/>
    public void AppendText(string path, string text) { var (f, p) = Route(path); f.AppendText(p, text); }

    /// <inheritdoc/>
    public bool Delete(string path) { var (f, p) = Route(path); return f.Delete(p); }

    /// <inheritdoc/>
    public bool Copy(string source, string destination)
    {
        var (from, s) = Route(source);
        var (to, d) = Route(destination);
        if (from == to)
            return from.Copy(s, d);
        // a copy across the folder's edge goes through the bytes (a file only)
        byte[] bytes = from.ReadBytes(s);
        if (bytes == null)
            return false;
        to.WriteBytes(d, bytes);
        return true;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string path) { var (f, p) = Route(path); return f.List(p); }
}
