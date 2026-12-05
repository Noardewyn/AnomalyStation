using System.IO;
using System.Linq;
using System.Text;
using Anomaly.Core.DmShim;

namespace Anomaly.Server;

/// <summary>
/// The round logs' host folder (<see cref="ServerConfig.LogsFolder"/>), mounted at the world's <c>data/logs/</c>.
/// <list type="bullet">
/// <item>A write the disk refuses (full, no rights, a file another program holds open) is dropped, and the first refusal of the round
/// is reported. tg logs a line before it speaks it, and its log entry checks that its file exists after a write and crashes when it
/// cannot recover one (log_entry.dm:98-120), so a file the round wrote counts as there while its last write was refused or its folder is
/// gone, and the line is still spoken. With its folder there and only the file removed, tg's own recovery rebuilds it.</item>
/// <item>The readable logs (<c>.log</c>, not their <c>.log.json</c> twins) get their control characters written as escapes.</item>
/// </list>
/// </summary>
public sealed class RoundLogFiles(IDmFileSystem inner, Action<Exception> reportFirst) : IDmFileSystem
{
    private readonly HashSet<string> _written = new(StringComparer.Ordinal);
    private readonly HashSet<string> _refused = new(StringComparer.Ordinal);
    private bool _reported;

    private static string Key(string path) => path.Replace('\\', '/');

    private T Try<T>(Func<T> op, T failed)
    {
        try
        {
            return op();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!_reported)
            {
                _reported = true;
                reportFirst(e);
            }
            return failed;
        }
    }

    private void Write(string path, Action op)
    {
        string key = Key(path);
        _written.Add(key);
        if (Try(() => { op(); return true; }, false))
            _refused.Remove(key);
        else
            _refused.Add(key);
    }

    // A file the round wrote whose last write was refused, or whose folder is gone (made unwritable from outside)
    private bool Lost(string key)
    {
        if (_refused.Contains(key))
            return true;
        int slash = key.LastIndexOf('/');
        return _written.Contains(key) && slash > 0 && !Try(() => inner.Exists(key.Substring(0, slash + 1)), false);
    }

    // DEVIATION(DV705): the readable log escapes control and bidirectional characters, where rust-g writes them as they are
    private static string Readable(string path, string text)
    {
        if (text == null || !path.EndsWith(".log", StringComparison.Ordinal) || !text.Any(Escaped))
            return text;
        var sb = new StringBuilder(text.Length + 16);
        foreach (char c in text)
        {
            if (Escaped(c))
                sb.Append("\\u").Append(((int)c).ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
            else
                sb.Append(c);
        }
        return sb.ToString();
    }

    // C0 and C1 controls but the line break rust-g already splits at, the line and paragraph separators, and the bidirectional
    // embeddings, overrides and isolates (U+202A-U+202E, U+2066-U+2069); the other format characters, such as the joiners emoji need, pass
    private static bool Escaped(char c) => (c < 0x20 && c != '\n') || c is >= (char)0x7F and <= (char)0x9F or (char)0x2028 or (char)0x2029
        or >= (char)0x202A and <= (char)0x202E or >= (char)0x2066 and <= (char)0x2069;

    /// <inheritdoc/>
    public bool Exists(string path) => Try(() => inner.Exists(path), false) || Lost(Key(path));

    /// <inheritdoc/>
    public string ReadText(string path) => Try(() => inner.ReadText(path), null);

    /// <inheritdoc/>
    public void WriteText(string path, string text) => Write(path, () => inner.WriteText(path, Readable(path, text)));

    /// <inheritdoc/>
    public void AppendText(string path, string text) => Write(path, () => inner.AppendText(path, Readable(path, text)));

    /// <inheritdoc/>
    public bool Delete(string path)
    {
        string key = Key(path);
        Predicate<string> under = p => p == key || p.StartsWith(key.TrimEnd('/') + "/", StringComparison.Ordinal);
        _written.RemoveWhere(under);
        _refused.RemoveWhere(under);
        return Try(() => inner.Delete(path), false);
    }

    /// <inheritdoc/>
    public bool Copy(string source, string destination) => Try(() => inner.Copy(source, destination), false);

    /// <inheritdoc/>
    public IReadOnlyList<string> List(string path) => Try(() => inner.List(path), Array.Empty<string>());

    /// <inheritdoc/>
    public byte[] ReadBytes(string path) => Try(() => inner.ReadBytes(path), null);

    /// <inheritdoc/>
    public void WriteBytes(string path, byte[] bytes) => Write(path, () => inner.WriteBytes(path, bytes));
}
