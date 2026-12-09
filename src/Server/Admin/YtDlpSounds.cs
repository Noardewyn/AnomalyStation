using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Admin;

/// <summary>
/// The server's yt-dlp for tg's Play Internet Sound (DV1070): it asks the configured program for a track's metadata and downloads its audio as Ogg
/// Vorbis, off the world's thread. The program runs with an argument list and no shell, the URL is one argument after <c>--</c> and only an http(s)
/// address is taken; the time, the size and the length of what it fetches are capped; a job's files live in a folder of their own that is deleted when it
/// ends. The finished tracks stay in memory (the latest few) for the host to send.
/// </summary>
public sealed class YtDlpSounds : IInternetSounds
{
    /// <summary>The format tg asks yt-dlp for (playsound.dm:94), as one argument.</summary>
    public const string TgFormat = "bestaudio[ext=mp3]/best[ext=mp4][height <= 360]/bestaudio[ext=m4a]/bestaudio[ext=aac]";

    /// <summary>The longest address taken.</summary>
    public const int MaxUrlLength = 2048;

    /// <summary>How long yt-dlp may run for one job.</summary>
    public static readonly TimeSpan JobTime = TimeSpan.FromSeconds(120);

    /// <summary>The most bytes of yt-dlp's answer to a lookup that are read (a track's description makes up most of it).</summary>
    public const int MaxLookupBytes = 4 * 1024 * 1024;

    /// <summary>The most bytes of yt-dlp's error text that are kept.</summary>
    public const int MaxErrorBytes = 2048;

    /// <summary>The most tracks kept in memory for sending.</summary>
    public const int KeptTracks = 3;

    private const string AudioBitrate = "96K";
    private const string SizeLimit = "24M"; // the source file before the conversion; the Ogg is held to MaxInternetSoundBytes

    private readonly string _program;
    private readonly string _ffmpeg;
    private readonly SemaphoreSlim _running = new(2);
    private readonly ConcurrentDictionary<long, Job> _jobs = new();
    private readonly object _tracksLock = new();
    private readonly Queue<(uint Id, byte[] Bytes)> _tracks = new();
    private long _lastJob;
    private uint _lastTrack;

    private sealed class Job
    {
        internal volatile InternetSoundResult Result;
        internal CancellationTokenSource Cancel = new();
    }

    /// <summary>A fetcher that runs <paramref name="program"/>; <paramref name="ffmpeg"/> is ffmpeg's folder or program, or null for the one on the path.</summary>
    public YtDlpSounds(string program, string ffmpeg = null)
    {
        _program = program;
        _ffmpeg = string.IsNullOrWhiteSpace(ffmpeg) ? null : ffmpeg;
    }

    /// <summary>
    /// Whether an address is one the server fetches: an http or https address with a host that is not the server's own or an internal one (a literal
    /// loopback, private, link-local, unique-local or unspecified address, or <c>localhost</c>), no longer than <see cref="MaxUrlLength"/>, without control
    /// characters. A name that resolves to an internal address, or a redirect to one, is not caught here: the server's outbound traffic to internal
    /// ranges should be firewalled (docs/hosting.md).
    /// </summary>
    public static bool IsFetchable(string url)
    {
        if (string.IsNullOrEmpty(url) || url.Length > MaxUrlLength || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
            return false;
        if ((uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(uri.Host) || IsInternalHost(uri.IdnHost))
            return false;
        foreach (char c in url)
        {
            if (c <= ' ' || c == 127)
                return false;
        }

        return true;
    }

    /// <summary>Whether a host is <c>localhost</c> or a literal address of this machine or a private network (IPv4 or IPv6, an IPv4-mapped IPv6 one too).</summary>
    public static bool IsInternalHost(string host)
    {
        host = host.Trim('[', ']').TrimEnd('.');
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
            return true;
        int scope = host.IndexOf('%');
        if (!IPAddress.TryParse(scope < 0 ? host : host[..scope], out IPAddress ip))
            return false;
        byte[] b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            // ::ffff:a.b.c.d and the old ::a.b.c.d are the IPv4 address inside
            if (ip.IsIPv4MappedToIPv6 || b.Take(12).All(x => x == 0) && b.Skip(12).Any(x => x != 0))
                b = b[12..];
            else
                return ip.Equals(IPAddress.IPv6Any) || ip.Equals(IPAddress.IPv6Loopback) || (b[0] == 0xFE && (b[1] & 0xC0) is 0x80 or 0xC0) || (b[0] & 0xFE) == 0xFC;
        }

        return b[0] is 0 or 10 or 127 || (b[0] == 169 && b[1] == 254) || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] is >= 64 and <= 127);
    }

    /// <summary>The arguments of the metadata lookup: tg's (playsound.dm:94) with the URL as the last argument, after <c>--</c>. <c>--ignore-config</c> keeps yt-dlp's config files (which can add <c>--exec</c> or cookies) out of it.</summary>
    public static IReadOnlyList<string> LookupArguments(string url) => new[]
    {
        "--ignore-config", "--geo-bypass", "--format", TgFormat, "--dump-single-json", "--no-playlist", "--playlist-end", "1", "--no-warnings", "--socket-timeout", "20", "--", url,
    };

    /// <summary>The arguments of the download: the audio converted to Ogg Vorbis into <paramref name="folder"/>, the URL last after <c>--</c>.</summary>
    public IReadOnlyList<string> DownloadArguments(string url, string folder) => DownloadArguments(url, folder, _ffmpeg);

    /// <summary>The arguments of the download for an ffmpeg at <paramref name="ffmpeg"/> (null: on the path).</summary>
    public static IReadOnlyList<string> DownloadArguments(string url, string folder, string ffmpeg)
    {
        var arguments = new List<string>
        {
            "--ignore-config", "--geo-bypass", "--no-playlist", "--playlist-end", "1", "--no-warnings", "--socket-timeout", "20", "--max-filesize", SizeLimit,
            "--match-filter", "!is_live", "-x", "--audio-format", "vorbis", "--audio-quality", AudioBitrate, "--no-part", "--no-mtime",
            "-o", Path.Combine(folder, "track.%(ext)s"),
        };
        if (ffmpeg != null)
        {
            arguments.Add("--ffmpeg-location");
            arguments.Add(ffmpeg);
        }

        arguments.Add("--");
        arguments.Add(url);
        return arguments;
    }

    /// <inheritdoc/>
    public long Begin(bool download, string url)
    {
        long id = Interlocked.Increment(ref _lastJob);
        var job = new Job();
        _jobs[id] = job;
        if (!IsFetchable(url))
        {
            job.Result = Failed("the address is not an http or https address");
            return id;
        }

        Task.Run(async () =>
        {
            try
            {
                await _running.WaitAsync(job.Cancel.Token);
                try
                {
                    job.Result = download ? await DownloadAsync(url, job.Cancel.Token) : await LookupAsync(url, job.Cancel.Token);
                }
                finally
                {
                    _running.Release();
                }
            }
            catch (OperationCanceledException)
            {
                job.Result = Failed("the job was cancelled");
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                job.Result = Failed("yt-dlp could not run: " + e.Message);
            }
        });
        return id;
    }

    /// <inheritdoc/>
    public InternetSoundResult Poll(long job)
    {
        if (!_jobs.TryGetValue(job, out Job known))
            return Failed("the server does not know the job");
        InternetSoundResult result = known.Result;
        if (result == null)
            return InternetSoundResult.Running;
        _jobs.TryRemove(job, out _);
        return result;
    }

    /// <inheritdoc/>
    public void Cancel(long job)
    {
        if (_jobs.TryRemove(job, out Job known))
            known.Cancel.Cancel();
    }

    /// <inheritdoc/>
    public byte[] Track(uint soundId)
    {
        lock (_tracksLock)
            return _tracks.FirstOrDefault(t => t.Id == soundId).Bytes;
    }

    private static InternetSoundResult Failed(string why, bool badJson = false) => new(true, why, badJson, null, 0);

    private async Task<InternetSoundResult> LookupAsync(string url, CancellationToken token)
    {
        string folder = NewJobFolder();
        int exit;
        string output, error;
        bool timedOut;
        try
        {
            (exit, output, error, timedOut) = await RunAsync(LookupArguments(url), MaxLookupBytes, folder, token);
        }
        finally
        {
            DeleteJobFolder(folder);
        }

        if (timedOut)
            return Failed("yt-dlp took too long");
        if (exit != 0)
            return Failed(string.IsNullOrWhiteSpace(error) ? "yt-dlp failed with exit code " + exit.ToString(CultureInfo.InvariantCulture) : error);
        return ParseLookup(output);
    }

    /// <summary>yt-dlp's <c>--dump-single-json</c> as the fields tg's web_sound reads, or the failure a track with no length or a live stream is.</summary>
    public static InternetSoundResult ParseLookup(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Failed("yt-dlp's answer is not an object", badJson: true);
            if (root.TryGetProperty("is_live", out JsonElement live) && live.ValueKind == JsonValueKind.True)
                return Failed("a live stream has no end: the server does not fetch it");
            double seconds = root.TryGetProperty("duration", out JsonElement duration) && duration.ValueKind == JsonValueKind.Number && duration.TryGetDouble(out double d) && double.IsFinite(d) ? d : 0;
            var info = new InternetSoundInfo(Text(root, "title"), Text(root, "webpage_url"), Text(root, "artist"), Text(root, "upload_date"), Text(root, "album"), seconds);
            return new InternetSoundResult(true, null, false, info, 0);
        }
        catch (JsonException e)
        {
            return Failed(e.Message, badJson: true);
        }
    }

    private static string Text(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private async Task<InternetSoundResult> DownloadAsync(string url, CancellationToken token)
    {
        string folder = NewJobFolder();
        try
        {
            (int exit, _, string error, bool timedOut) = await RunAsync(DownloadArguments(url, folder), 64 * 1024, folder, token);
            if (timedOut)
                return Failed("yt-dlp took too long");
            if (exit != 0)
                return Failed(string.IsNullOrWhiteSpace(error) ? "yt-dlp failed with exit code " + exit.ToString(CultureInfo.InvariantCulture) : error);
            string file = Directory.EnumerateFiles(folder, "track.ogg").FirstOrDefault();
            if (file == null)
                return Failed("yt-dlp made no Ogg Vorbis file (is ffmpeg installed?)");
            var length = new FileInfo(file).Length;
            if (length > Limits.MaxInternetSoundBytes)
                return Failed("the sound is over " + (Limits.MaxInternetSoundBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MB");
            byte[] bytes = await File.ReadAllBytesAsync(file, token);
            return Keep(bytes);
        }
        finally
        {
            DeleteJobFolder(folder);
        }
    }

    // A job's own folder: yt-dlp runs in it, so a config file or a plugin in the server's working folder is not found.
    private static string NewJobFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "anomaly-yt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    // One retry: a process that was just killed can hold a file for a moment (Windows).
    private static void DeleteJobFolder(string folder)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>Keeps a finished track after checking it: an Ogg Vorbis file within the size and the length caps. The failure says what is wrong with it.</summary>
    public InternetSoundResult Keep(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0 || bytes.Length > Limits.MaxInternetSoundBytes)
            return Failed("the sound is empty or over " + (Limits.MaxInternetSoundBytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MB");
        if (!OggVorbis.TryRead(bytes, out OggVorbisInfo info, out string why))
            return Failed("yt-dlp's file is not an Ogg Vorbis file: " + why);
        if (info.Seconds > InternetSoundSeam.MaxSeconds * 1.1)
            return Failed("the sound is longer than the server fetches");
        uint id = Interlocked.Increment(ref _lastTrack);
        lock (_tracksLock)
        {
            _tracks.Enqueue((id, bytes));
            while (_tracks.Count > KeptTracks)
                _tracks.Dequeue();
        }

        return new InternetSoundResult(true, null, false, null, id);
    }

    private async Task<(int Exit, string Output, string Error, bool TimedOut)> RunAsync(IReadOnlyList<string> arguments, int maxOutput, string folder, CancellationToken token)
    {
        var start = new ProcessStartInfo(_program)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            WorkingDirectory = folder,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        process.Start();
        process.StandardInput.Close();
        using var time = CancellationTokenSource.CreateLinkedTokenSource(token);
        time.CancelAfter(JobTime);
        Task<string> output = ReadCappedAsync(process.StandardOutput, maxOutput);
        Task<string> error = ReadCappedAsync(process.StandardError, MaxErrorBytes);
        bool timedOut = false;
        try
        {
            await process.WaitForExitAsync(time.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            timedOut = true;
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000); // the files it held are free for the folder's deletion
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }

        token.ThrowIfCancellationRequested();
        string text = await output;
        string errors = await error;
        return (timedOut || !process.HasExited ? -1 : process.ExitCode, text, errors.Trim(), timedOut);
    }

    // Reads a stream to its end and keeps the first maxBytes characters, so a program that writes without end cannot fill the memory.
    private static async Task<string> ReadCappedAsync(StreamReader reader, int maxChars)
    {
        var text = new StringBuilder();
        var buffer = new char[4096];
        int read;
        try
        {
            while ((read = await reader.ReadAsync(buffer)) > 0)
            {
                if (text.Length < maxChars)
                    text.Append(buffer, 0, Math.Min(read, maxChars - text.Length));
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { }

        return text.ToString();
    }
}
