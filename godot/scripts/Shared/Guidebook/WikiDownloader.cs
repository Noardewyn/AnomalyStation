using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>What a download is doing: reading the page list, the pages, the pictures' addresses, the pictures, or writing the guidebook.</summary>
public enum WikiDownloadStage { Starting, Pages, PictureList, Pictures, Writing }

/// <summary>A download's progress, written by the download's threads and read by the window each frame.</summary>
public sealed class WikiDownloadProgress
{
    private int _stage, _done, _total;
    public WikiDownloadStage Stage => (WikiDownloadStage)Volatile.Read(ref _stage);
    public int Done => Volatile.Read(ref _done);
    public int Total => Volatile.Read(ref _total);

    /// <summary>Called on the download's thread when a stage starts (the tests cancel at a given stage with it).</summary>
    internal Action<WikiDownloadStage> OnStage { get; set; }

    internal void Set(WikiDownloadStage stage, int total)
    {
        Volatile.Write(ref _done, 0);
        Volatile.Write(ref _total, total);
        Volatile.Write(ref _stage, (int)stage);
        OnStage?.Invoke(stage);
    }

    internal void Step() => Interlocked.Increment(ref _done);

    /// <summary>The panel's progress line ("Downloading 120 of 324 pages") and the bar's fill, 0 to 1.</summary>
    public (string Text, float Done) Describe()
    {
        int done = Done, total = Total;
        float fill = Math.Clamp(done / (float)Math.Max(1, total), 0, 1);
        static string N(int v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        return Stage switch
        {
            WikiDownloadStage.Pages => ($"Downloading {N(done)} of {N(total)} pages", fill),
            WikiDownloadStage.PictureList => ($"Finding {N(done)} of {N(total)} pictures", fill),
            WikiDownloadStage.Pictures => ($"Downloading {N(done)} of {N(total)} pictures", fill),
            WikiDownloadStage.Writing => ("Writing the guidebook…", 1),
            _ => ("Asking the wiki for the page list…", 0),
        };
    }
}

/// <summary>A finished download: the pages and pictures written, and the pages that could not be read (each "Title: why").</summary>
public sealed record WikiDownloadResult(int Pages, int Pictures, IReadOnlyList<string> SkippedPages, int SkippedPictures);

/// <summary>
/// Downloads the guidebook's wiki pages on the player's machine, when the player asks (docs/ai/specs/guidebook.md, "Downloading"): the
/// pages' last edits and redirects (<c>action=query</c>, 50 titles a request), each page's HTML and categories (<c>action=parse</c>), the
/// pictures' thumbnails at most 1,024 on a side (<c>prop=imageinfo</c> with <c>iiurlwidth</c>/<c>iiurlheight</c>, so originals are never
/// fetched), then converts them (<see cref="GuidebookBuilder"/>) into the files <see cref="GuidebookData.Load"/> reads. Everything
/// downloaded is untrusted: every response is capped (<see cref="WikiClient"/>), the JSON and HTML are parsed defensively, a page that
/// fails is skipped and reported, a picture that fails is skipped, and every file name is made from <see cref="GuidebookBuilder.SafeName"/>
/// inside the cache folder. The pages are written to a folder of their own and take the place of the earlier download only once all
/// of it is written, so a cancelled or failed download leaves the earlier one as it was. Runs on the thread pool.
/// </summary>
public sealed class WikiDownloader
{
    public const int MaxQueryBytes = 1024 * 1024;
    public const int MaxPageBytes = 4 * 1024 * 1024;
    public const int MaxPictureBytes = 8 * 1024 * 1024;
    /// <summary>The most pictures one download fetches (the kept pages show about 4,500).</summary>
    public const int MaxPictures = 8000;
    private const int Batch = 50; // titles in one action=query request, MediaWiki's limit
    private const int MaxContinues = 10;
    private const int MaxTitleLength = 255; // MediaWiki's own

    public const string WikiFolderName = "wiki", StagingFolderName = "download", OldFolderName = "wiki-old";

    private readonly WikiClient _client;
    private readonly Func<byte[], WikiPicture> _picture;
    private readonly IReadOnlyList<string> _titles;

    /// <param name="picture">A downloaded picture's bytes to the file to keep (decoded, scaled to at most 1,024, encoded again); null when it is not a picture.</param>
    /// <param name="titles">The pages to download; null: <see cref="GuidebookWikiPages.Titles"/>.</param>
    public WikiDownloader(WikiClient client, Func<byte[], WikiPicture> picture, IReadOnlyList<string> titles = null)
    {
        _client = client;
        _picture = picture;
        _titles = titles ?? GuidebookWikiPages.Titles;
    }

    public WikiDownloadProgress Progress { get; } = new();

    /// <summary>The folder a finished download is in, under the guidebook's cache folder <paramref name="root"/>.</summary>
    public static string WikiFolder(string root) => Path.Combine(root, WikiFolderName);

    /// <param name="root">The guidebook's cache folder (the client's user data folder).</param>
    /// <param name="downloaded">Today, yyyy-MM-dd (the pages name the day they were downloaded).</param>
    public async Task<WikiDownloadResult> RunAsync(string root, string downloaded, CancellationToken cancel)
    {
        string staging = Path.Combine(root, StagingFolderName);
        DeleteFolder(staging);
        Directory.CreateDirectory(Path.Combine(staging, "pages"));
        Directory.CreateDirectory(Path.Combine(staging, "images"));
        try
        {
            Progress.Set(WikiDownloadStage.Starting, _titles.Count);
            (Dictionary<string, (string Title, string Modified)> found, Dictionary<string, string> redirects) = await Metadata(cancel).ConfigureAwait(false);

            // the pages
            Progress.Set(WikiDownloadStage.Pages, _titles.Count);
            var skipped = new ConcurrentBag<string>();
            var pages = new ConcurrentDictionary<string, WikiPage>(StringComparer.Ordinal);
            var imagesOf = new ConcurrentDictionary<string, HashSet<string>>(StringComparer.Ordinal);
            await Parallel.ForEachAsync(_titles, Options(cancel), async (title, ct) =>
            {
                try
                {
                    if (!found.TryGetValue(title, out var page))
                        skipped.Add(title + ": not on the wiki");
                    else if (await Page(page.Title, page.Modified, ct).ConfigureAwait(false) is WikiPage read)
                    {
                        // converted once here, inside this page's own try: a page the converter cannot read is skipped and reported like any other
                        HashSet<string> images = GuidebookBuilder.ImagesOf(read);
                        if (pages.TryAdd(read.Title, read))
                            imagesOf[read.Title] = images;
                    }
                }
                catch (Exception e) when (Skippable(e, cancel))
                {
                    skipped.Add(title + ": " + Why(e));
                }
                Progress.Step();
            }).ConfigureAwait(false);
            if (pages.IsEmpty)
                throw new WikiStopException("no page could be downloaded");

            // the pictures they show
            var sorted = pages.Values.OrderBy(p => p.Title, StringComparer.Ordinal).ToList();
            var builder = new GuidebookBuilder(sorted, redirects);
            var shown = new SortedDictionary<string, List<WikiPage>>(StringComparer.Ordinal); // each picture and the pages that show it
            foreach (WikiPage page in sorted)
                foreach (string name in imagesOf[page.Title])
                {
                    if (!shown.TryGetValue(name, out List<WikiPage> on))
                        shown[name] = on = new List<WikiPage>();
                    on.Add(page);
                }
            List<string> names = shown.Keys.Take(MaxPictures).ToList();
            Dictionary<string, Thumb> thumbs = await Thumbs(names, cancel).ConfigureAwait(false);
            Progress.Set(WikiDownloadStage.Pictures, thumbs.Count);
            var images = new ConcurrentDictionary<string, ImageRef>(StringComparer.Ordinal);
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int skippedPictures = shown.Count - thumbs.Count;
            await Parallel.ForEachAsync(thumbs, Options(cancel), async (pair, ct) =>
            {
                try
                {
                    if (!GuidebookBuilder.IsStationMap(pair.Value.Width, pair.Value.Height, shown[pair.Key]) // left out: the game has a minimap
                        && await Picture(pair.Key, pair.Value, staging, files, ct).ConfigureAwait(false) is ImageRef written)
                        images[pair.Key] = written;
                    else
                        Interlocked.Increment(ref skippedPictures);
                }
                catch (Exception e) when (Skippable(e, cancel))
                {
                    Interlocked.Increment(ref skippedPictures);
                }
                Progress.Step();
            }).ConfigureAwait(false);

            // the guidebook's files, then they take the earlier download's place
            Progress.Set(WikiDownloadStage.Writing, 1);
            (GuidebookIndex index, List<GuidebookPage> built) = builder.BuildPages(images, downloaded, cancel);
            index.Skipped = skipped.OrderBy(s => s, StringComparer.Ordinal).ToList();
            File.WriteAllText(Path.Combine(staging, "index.json"), JsonSerializer.Serialize(index, GuidebookData.Json));
            for (int i = 0; i < built.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                File.WriteAllText(Path.Combine(staging, "pages", index.Pages[i].File + ".json"), JsonSerializer.Serialize(built[i], GuidebookData.Json));
            }
            cancel.ThrowIfCancellationRequested(); // the last moment a Cancel keeps the earlier download: the swap is not stopped halfway
            Replace(root, staging);
            Progress.Step();
            return new WikiDownloadResult(built.Count, images.Count, index.Skipped, skippedPictures);
        }
        catch
        {
            DeleteFolder(staging);
            throw;
        }
    }

    private static ParallelOptions Options(CancellationToken cancel) => new() { MaxDegreeOfParallelism = WikiClient.MaxInFlight, CancellationToken = cancel };

    // one page or picture failing is skipped; a stop, a cancel and a bug in the caller's code are not hidden
    private static bool Skippable(Exception e, CancellationToken cancel) =>
        e is not WikiStopException && !cancel.IsCancellationRequested
        && e is System.Net.Http.HttpRequestException or IOException or TimeoutException or TaskCanceledException or JsonException or InvalidDataException or FormatException
            or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentException;

    private static string Why(Exception e) => e is TaskCanceledException or TimeoutException ? "timed out" : e.Message;

    private static void DeleteFolder(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private static void Replace(string root, string staging)
    {
        string live = WikiFolder(root), old = Path.Combine(root, OldFolderName);
        DeleteFolder(old);
        if (Directory.Exists(live))
            Directory.Move(live, old);
        try
        {
            Directory.Move(staging, live);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (Directory.Exists(old) && !Directory.Exists(live))
                Directory.Move(old, live); // the earlier download back in its place
            throw;
        }
        try { DeleteFolder(old); }
        catch (IOException) { } // left for the next download to remove
    }

    // ---- the API

    /// <summary>An API address: api.php with these parameters, JSON in its format version 2.</summary>
    public static Uri ApiUri(IEnumerable<(string Key, string Value)> parameters)
    {
        var sb = new StringBuilder(WikiClient.Api.ToString()).Append('?');
        foreach ((string key, string value) in parameters.Append(("format", "json")).Append(("formatversion", "2")))
            sb.Append(Uri.EscapeDataString(key)).Append('=').Append(Uri.EscapeDataString(value)).Append('&');
        sb.Length--;
        return new Uri(sb.ToString());
    }

    private async Task<JsonElement> Query(IEnumerable<(string, string)> parameters, int maxBytes, CancellationToken cancel)
    {
        byte[] body = await _client.GetAsync(ApiUri(parameters), maxBytes, cancel).ConfigureAwait(false);
        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement root = doc.RootElement.Clone();
        if (root.ValueKind != JsonValueKind.Object)
            throw new FormatException("the wiki's answer is not an object");
        if (root.TryGetProperty("error", out JsonElement error))
            throw new FormatException("the wiki says: " + Clip(Str(error, "info") ?? Str(error, "code") ?? "an error"));
        return root;
    }

    /// <summary>
    /// Each listed title's page on the wiki (normalized and through a redirect, as the wiki names it) with its last edit, and every redirect
    /// to those pages (its title to "Title" or "Title#Anchor"). A failure here stops the download: the wiki cannot be reached.
    /// </summary>
    private async Task<(Dictionary<string, (string, string)>, Dictionary<string, string>)> Metadata(CancellationToken cancel)
    {
        var found = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int at = 0; at < _titles.Count; at += Batch)
        {
            List<string> chunk = _titles.Skip(at).Take(Batch).ToList();
            var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
            var pages = new Dictionary<string, string>(StringComparer.Ordinal); // a page's title to its last edit
            var more = new List<(string, string)>();
            for (int round = 0; round <= MaxContinues; round++)
            {
                var parameters = new List<(string, string)>
                {
                    ("action", "query"), ("titles", string.Join("|", chunk)), ("prop", "revisions|redirects"), ("rvprop", "timestamp"),
                    ("rdprop", "title|fragment"), ("rdlimit", "max"), ("redirects", "1"),
                };
                JsonElement root;
                try
                {
                    root = await Query(parameters.Concat(more), MaxQueryBytes, cancel).ConfigureAwait(false);
                }
                catch (Exception e) when (Skippable(e, cancel))
                {
                    throw new WikiStopException("could not read the wiki's page list (" + Why(e) + ")");
                }
                if (root.TryGetProperty("query", out JsonElement query) && query.ValueKind == JsonValueKind.Object)
                {
                    foreach (string list in new[] { "normalized", "redirects" })
                        foreach (JsonElement e in Items(query, list))
                            if (Title(e, "from") is string from && Title(e, "to") is string to)
                                renamed[from] = to;
                    foreach (JsonElement page in Items(query, "pages"))
                    {
                        if (Title(page, "title") is not string title || page.TryGetProperty("missing", out _))
                            continue;
                        string modified = Items(page, "revisions").Select(r => Str(r, "timestamp")).FirstOrDefault(t => t != null) ?? "";
                        if (modified.Length > 0 || !pages.ContainsKey(title))
                            pages[title] = modified.Length >= 10 ? modified.Substring(0, 10) : "";
                        foreach (JsonElement r in Items(page, "redirects"))
                            if (Title(r, "title") is string alias)
                                redirects[alias] = Str(r, "fragment") is string f && f.Length > 0 ? title + "#" + Clip(f) : title;
                    }
                }
                if (!root.TryGetProperty("continue", out JsonElement next) || next.ValueKind != JsonValueKind.Object)
                    break;
                more = next.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String).Select(p => (p.Name, p.Value.GetString())).ToList();
            }
            foreach (string listed in chunk)
            {
                string title = listed;
                for (int hop = 0; hop < 3 && renamed.TryGetValue(title, out string to); hop++)
                    title = to; // normalized, then through a redirect
                if (pages.TryGetValue(title, out string modified))
                    found[listed] = (title, modified);
            }
        }
        return (found, redirects);
    }

    /// <summary>The page's rendered HTML and categories; null when the wiki has no text for it.</summary>
    private async Task<WikiPage> Page(string title, string modified, CancellationToken cancel)
    {
        JsonElement root = await Query(new[]
        {
            ("action", "parse"), ("page", title), ("prop", "text|categories"), ("redirects", "1"), ("disableeditsection", "1"), ("disabletoc", "1"),
        }, MaxPageBytes, cancel).ConfigureAwait(false);
        if (!root.TryGetProperty("parse", out JsonElement parse) || parse.ValueKind != JsonValueKind.Object || Str(parse, "text") is not string html)
            throw new FormatException("no page text in the wiki's answer");
        string name = Title(parse, "title") ?? title;
        var categories = Items(parse, "categories").Select(c => Str(c, "category")).Where(c => c != null).Select(c => c.Replace('_', ' ')).ToList();
        return new WikiPage(name, PageUrl(name), modified, html, categories);
    }

    /// <summary>A page's address on the wiki, as the guidebook's attribution line names it.</summary>
    public static string PageUrl(string title) =>
        GuidebookBuilder.Source + string.Join("/", title.Replace(' ', '_').Split('/').Select(Uri.EscapeDataString)).Replace("%3A", ":");

    /// <summary>A picture's thumbnail address and its original size.</summary>
    private readonly record struct Thumb(Uri Url, int Width, int Height);

    /// <summary>The thumbnails of the pictures (the wiki's file names), 50 a request; a picture the wiki does not have, or a batch that fails, is left out.</summary>
    private async Task<Dictionary<string, Thumb>> Thumbs(List<string> names, CancellationToken cancel)
    {
        var thumbs = new Dictionary<string, Thumb>(StringComparer.Ordinal);
        var wanted = new HashSet<string>(names, StringComparer.Ordinal);
        Progress.Set(WikiDownloadStage.PictureList, names.Count);
        for (int at = 0; at < names.Count; at += Batch)
        {
            List<string> chunk = names.Skip(at).Take(Batch).ToList();
            for (int i = 0; i < chunk.Count; i++)
                Progress.Step();
            JsonElement root;
            try
            {
                root = await Query(new[]
                {
                    ("action", "query"), ("titles", string.Join("|", chunk.Select(n => "File:" + n))), ("prop", "imageinfo"), ("iiprop", "url|size|mime"),
                    ("iiurlwidth", GuidebookBuilder.MaxImageSide.ToString()), ("iiurlheight", GuidebookBuilder.MaxImageSide.ToString()),
                }, MaxQueryBytes, cancel).ConfigureAwait(false);
            }
            catch (Exception e) when (Skippable(e, cancel))
            {
                continue;
            }
            if (!root.TryGetProperty("query", out JsonElement query) || query.ValueKind != JsonValueKind.Object)
                continue;
            foreach (JsonElement page in Items(query, "pages"))
            {
                if (Title(page, "title") is not string title || !title.StartsWith("File:", StringComparison.Ordinal))
                    continue;
                string name = title.Substring(5).Replace(' ', '_');
                JsonElement info = Items(page, "imageinfo").FirstOrDefault();
                if (!wanted.Contains(name) || info.ValueKind != JsonValueKind.Object)
                    continue;
                string url = Str(info, "thumburl"); // the wiki's thumbnail only: with none, the picture is left out rather than its original fetched
                if (url != null && Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && WikiClient.Allowed(uri))
                    thumbs[name] = new Thumb(uri, Num(info, "width"), Num(info, "height"));
            }
        }
        return thumbs;
    }

    /// <summary>Downloads one thumbnail, makes it the guidebook's picture and writes it under images/; null when it is not a picture.</summary>
    private async Task<ImageRef?> Picture(string name, Thumb thumb, string staging, HashSet<string> files, CancellationToken cancel)
    {
        byte[] bytes = await _client.GetAsync(thumb.Url, MaxPictureBytes, cancel).ConfigureAwait(false);
        if (_picture(bytes) is not WikiPicture picture || picture.Width <= 0 || picture.Height <= 0
            || picture.Extension is not (".png" or ".webp"))
            return null;
        string stem = Path.GetFileNameWithoutExtension(GuidebookBuilder.SafeName(name)), file;
        lock (files)
        {
            file = stem + picture.Extension;
            for (int n = 2; !files.Add(file); n++)
                file = $"{stem}_{n}{picture.Extension}";
        }
        await File.WriteAllBytesAsync(Path.Combine(staging, "images", file), picture.Bytes, cancel).ConfigureAwait(false);
        return new ImageRef(GuidebookImages.ResPrefix + file, picture.Width, picture.Height);
    }

    // ---- reading the JSON defensively: a field of the wrong kind is as good as missing

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();

    private static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Num(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;

    // a page title: a string of at most MediaWiki's 255 characters with no line breaks
    private static string Title(JsonElement e, string name) =>
        Str(e, name) is string t && t.Length is > 0 and <= MaxTitleLength && t.IndexOfAny(new[] { '\n', '\r', '\0' }) < 0 ? t : null;

    private static string Clip(string s) => s.Length <= 200 ? s : s.Substring(0, 200);
}
