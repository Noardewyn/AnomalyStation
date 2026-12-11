using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>What a download is doing: reading the contents, the page, the pictures' addresses, the pictures, or writing the files.</summary>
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

    /// <summary>The progress line ("Downloading 12 of 30 pictures") and the bar's fill, 0 to 1.</summary>
    public (string Text, float Done) Describe()
    {
        int done = Done, total = Total;
        float fill = Math.Clamp(done / (float)Math.Max(1, total), 0, 1);
        static string N(int v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        return Stage switch
        {
            WikiDownloadStage.Pages => (total > 1 ? $"Downloading {N(done)} of {N(total)} guides" : "Downloading the guide…", fill),
            WikiDownloadStage.PictureList => ($"Finding {N(done)} of {N(total)} pictures", fill),
            WikiDownloadStage.Pictures => ($"Downloading {N(done)} of {N(total)} pictures", fill),
            WikiDownloadStage.Writing => ("Writing…", 1),
            _ => ("Getting the list of guides from the wiki…", 0),
        };
    }
}

/// <summary>A page's finished download: its pictures (downloaded, or on disk before) and the ones left out.</summary>
public sealed record WikiPageResult(int Pictures, int SkippedPictures);

/// <summary>A finished download of the guides' text: the contents, the guides downloaded, the ones kept (unchanged on the wiki) and the ones that failed.</summary>
public sealed record WikiIndexResult(GuidebookIndex Index, int Downloaded, int Kept, int Failed);

/// <summary>
/// Downloads the guidebook's wiki pages on the player's machine, when the player asks (docs/ai/specs/guidebook.md, "Downloading"), in two
/// steps. The text (<see cref="RunIndexAsync"/>): the listed pages' last edits, categories and redirects (<c>action=query</c>, 50 titles
/// a request), written as index.json, then every page's HTML (<c>action=parse</c>) that changed since it was downloaded, converted
/// (<see cref="GuidebookBuilder"/>) without the pictures not on disk yet, so the whole wiki can be searched at once. A page's pictures
/// (<see cref="RunPageAsync"/>), when the player opens it and asks: its HTML again and its pictures' thumbnails at most 1,024 on a side
/// (<c>prop=imageinfo</c> with <c>iiurlwidth</c>/<c>iiurlheight</c>, so originals are never fetched), into the file <see cref="GuidebookData.Load"/> reads. Everything
/// downloaded is untrusted: every response is capped (<see cref="WikiClient"/>), the JSON and HTML are parsed defensively, a picture that
/// fails is skipped, every file name is made from <see cref="GuidebookBuilder.SafeName"/> inside the cache folder, and each file is written
/// beside its place and moved there whole, so a cancelled or failed download leaves the earlier files as they were. Runs on the thread pool.
/// </summary>
public sealed class WikiDownloader
{
    public const int MaxQueryBytes = 1024 * 1024;
    public const int MaxPageBytes = 4 * 1024 * 1024;
    public const int MaxPictureBytes = 8 * 1024 * 1024;
    /// <summary>The most pictures one page's download fetches.</summary>
    public const int MaxPictures = 8000;
    private const int Batch = 50; // titles in one action=query request, MediaWiki's limit
    private const int MaxContinues = 10;
    private const int MaxTitleLength = 255; // MediaWiki's own

    public const string WikiFolderName = "wiki";

    private readonly WikiClient _client;
    private readonly Func<byte[], WikiPicture> _picture;
    private readonly IReadOnlyList<string> _titles;

    /// <param name="picture">A downloaded picture's bytes to the file to keep (decoded, scaled to at most 1,024, encoded again); null when it is not a picture.</param>
    /// <param name="titles">The pages the contents list; null: <see cref="GuidebookWikiPages.Titles"/>.</param>
    public WikiDownloader(WikiClient client, Func<byte[], WikiPicture> picture, IReadOnlyList<string> titles = null)
    {
        _client = client;
        _picture = picture;
        _titles = titles ?? GuidebookWikiPages.Titles;
    }

    public WikiDownloadProgress Progress { get; } = new();

    /// <summary>The folder the downloaded wiki is in, under the guidebook's cache folder <paramref name="root"/>.</summary>
    public static string WikiFolder(string root) => Path.Combine(root, WikiFolderName);

    /// <summary>
    /// Downloads the contents, writes them as index.json in place of the earlier contents, then downloads the text of every listed page that is
    /// not on disk or changed on the wiki since (its last edit), each written as soon as it is converted. A page's pictures already on disk
    /// (shown on another page, or downloaded before the page changed) are kept in it; the others are counted in its
    /// <see cref="GuidebookPage.MissingPictures"/>. The listed titles the wiki does not have, and the pages that fail, are named in the index's
    /// Skipped. A failure of the list stops it: the wiki cannot be reached, or has none of the pages.
    /// </summary>
    /// <param name="root">The guidebook's cache folder (the client's user data folder).</param>
    /// <param name="downloaded">Today, yyyy-MM-dd.</param>
    public async Task<WikiIndexResult> RunIndexAsync(string root, string downloaded, CancellationToken cancel)
    {
        Progress.Set(WikiDownloadStage.Starting, _titles.Count);
        (Dictionary<string, Listed> found, Dictionary<string, string> redirects) = await Metadata(cancel).ConfigureAwait(false);
        List<WikiPage> pages = found.Values.DistinctBy(p => p.Title).OrderBy(p => p.Title, StringComparer.Ordinal)
            .Select(p => new WikiPage(p.Title, PageUrl(p.Title), p.Modified, "", p.Categories)).ToList();
        if (pages.Count == 0)
            throw new WikiStopException("none of the guides is on the wiki");
        var builder = new GuidebookBuilder(pages, redirects);
        GuidebookIndex index = builder.BuildIndex(downloaded);
        index.Skipped = _titles.Where(t => !found.ContainsKey(t)).Select(t => t + ": not on the wiki").OrderBy(s => s, StringComparer.Ordinal).ToList();
        string folder = WikiFolder(root), indexFile = Path.Combine(folder, "index.json"), imagesFolder = Path.Combine(folder, "images");
        GuidebookIndex before = ReadIndex(indexFile);
        Directory.CreateDirectory(Path.Combine(folder, "pages"));
        cancel.ThrowIfCancellationRequested();
        WriteWhole(indexFile, JsonSerializer.Serialize(index, GuidebookData.Json));

        // shortcut: a page unchanged on the wiki keeps the file an earlier converter wrote; deleting the wiki and getting it again converts it anew
        List<GuidebookPageInfo> fetch = index.Pages.Where(p => !Unchanged(before, p, folder)).ToList();
        Progress.Set(WikiDownloadStage.Pages, fetch.Count);
        var failed = new ConcurrentBag<string>();
        var converting = new object(); // one page converted at a time: the downloads overlap, the converter's memory does not
        await Parallel.ForEachAsync(fetch, Options(cancel), async (info, ct) =>
        {
            try
            {
                WikiPage page = await Page(info.Title, info.Modified, ct).ConfigureAwait(false) with { Title = info.Title, Url = PageUrl(info.Title) };
                lock (converting)
                {
                    HashSet<string> shown = GuidebookBuilder.ImagesOf(page);
                    Dictionary<string, ImageRef> have = OnDisk(imagesFolder, shown);
                    GuidebookPage built = builder.BuildPage(page, have);
                    built.MissingPictures = shown.Count - have.Count;
                    GuidebookBuilder.FixAnchors(new GuidebookIndex { Pages = { info } }, new[] { built }, ct);
                    ct.ThrowIfCancellationRequested();
                    WriteWhole(GuidebookData.PageFile(folder, info.File), JsonSerializer.Serialize(built, GuidebookData.Json));
                }
            }
            catch (Exception e) when (Skippable(e, cancel))
            {
                failed.Add(info.Title + ": " + Why(e));
            }
            Progress.Step();
        }).ConfigureAwait(false);
        if (!failed.IsEmpty)
        {
            Progress.Set(WikiDownloadStage.Writing, 1);
            index.Skipped = index.Skipped.Concat(failed).OrderBy(s => s, StringComparer.Ordinal).ToList();
            WriteWhole(indexFile, JsonSerializer.Serialize(index, GuidebookData.Json));
            Progress.Step();
        }
        return new WikiIndexResult(index, fetch.Count - failed.Count, index.Pages.Count - fetch.Count, failed.Count);
    }

    // the contents downloaded before; null when there are none or they cannot be read (every page is downloaded again)
    private static GuidebookIndex ReadIndex(string file)
    {
        try
        {
            return File.Exists(file) ? GuidebookData.ParseIndex(File.ReadAllText(file)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or FormatException or ArgumentException)
        {
            return null;
        }
    }

    // a page downloaded before under the same file, with the same last edit on the wiki
    private static bool Unchanged(GuidebookIndex before, GuidebookPageInfo now, string folder) =>
        before?.Pages.Find(p => p.Title == now.Title) is { } was && was.File == now.File && now.Modified.Length > 0 && was.Modified == now.Modified
        && File.Exists(GuidebookData.PageFile(folder, now.File));

    /// <summary>
    /// Downloads one page the contents list again, with the pictures it shows that are not on disk yet, and writes it where
    /// <see cref="GuidebookData.Load"/> reads it. A page that cannot be read stops it with a <see cref="WikiStopException"/> saying why; a picture
    /// that fails is left out.
    /// </summary>
    /// <param name="root">The guidebook's cache folder, with the contents downloaded.</param>
    /// <param name="title">The page's title as the contents name it.</param>
    public async Task<WikiPageResult> RunPageAsync(string root, string title, CancellationToken cancel)
    {
        string folder = WikiFolder(root);
        GuidebookIndex index = GuidebookData.ParseIndex(File.ReadAllText(Path.Combine(folder, "index.json")));
        GuidebookPageInfo info = index.Pages.Find(p => p.Title == title) ?? throw new WikiStopException("the page is not in the guidebook's contents");

        Progress.Set(WikiDownloadStage.Pages, 1);
        WikiPage page;
        HashSet<string> shown;
        try
        {
            page = await Page(info.Title, info.Modified, cancel).ConfigureAwait(false) with { Title = info.Title, Url = PageUrl(info.Title) };
            shown = GuidebookBuilder.ImagesOf(page); // converted once here: a page the converter cannot read stops like any other failure
        }
        catch (Exception e) when (Skippable(e, cancel))
        {
            throw new WikiStopException(Why(e));
        }
        Progress.Step();

        // the pictures it shows that are not on disk yet
        string imagesFolder = Path.Combine(folder, "images");
        Directory.CreateDirectory(imagesFolder);
        var images = new ConcurrentDictionary<string, ImageRef>(OnDisk(imagesFolder, shown), StringComparer.Ordinal);
        List<string> names = shown.Where(n => !images.ContainsKey(n)).Order(StringComparer.Ordinal).Take(MaxPictures).ToList();
        Dictionary<string, Thumb> thumbs = await Thumbs(names, cancel).ConfigureAwait(false);
        Progress.Set(WikiDownloadStage.Pictures, thumbs.Count);
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int skippedPictures = shown.Count - images.Count - thumbs.Count;
        await Parallel.ForEachAsync(thumbs, Options(cancel), async (pair, ct) =>
        {
            try
            {
                if (!GuidebookBuilder.IsStationMap(pair.Value.Width, pair.Value.Height, new[] { page }) // left out: the game has a minimap
                    && await Picture(pair.Key, pair.Value, imagesFolder, files, ct).ConfigureAwait(false) is ImageRef written)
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

        // the page's file: its links resolved against every page the contents list, whether downloaded or not
        Progress.Set(WikiDownloadStage.Writing, 1);
        var listed = index.Pages.Select(p => p.Title == info.Title ? page : new WikiPage(p.Title, p.Url, p.Modified, "", Array.Empty<string>())).ToList();
        GuidebookPage built;
        try
        {
            built = new GuidebookBuilder(listed, index.Redirects).BuildPage(page, images);
            GuidebookBuilder.FixAnchors(new GuidebookIndex { Pages = { info } }, new[] { built }, cancel);
        }
        catch (Exception e) when (Skippable(e, cancel))
        {
            throw new WikiStopException(Why(e));
        }
        Directory.CreateDirectory(Path.Combine(folder, "pages"));
        cancel.ThrowIfCancellationRequested();
        WriteWhole(GuidebookData.PageFile(folder, info.File), JsonSerializer.Serialize(built, GuidebookData.Json));
        Progress.Step();
        return new WikiPageResult(images.Count, skippedPictures);
    }

    // written beside its place and moved there in one step: the window never reads half a file, and a failure leaves the earlier one
    private static void WriteWhole(string path, string text)
    {
        string part = path + ".part";
        File.WriteAllText(part, text);
        File.Move(part, path, overwrite: true);
    }

    private static ParallelOptions Options(CancellationToken cancel) => new() { MaxDegreeOfParallelism = WikiClient.MaxInFlight, CancellationToken = cancel };

    // one page or picture failing is skipped; a stop, a cancel and a bug in the caller's code are not hidden
    private static bool Skippable(Exception e, CancellationToken cancel) =>
        e is not WikiStopException && !cancel.IsCancellationRequested
        && e is System.Net.Http.HttpRequestException or IOException or TimeoutException or TaskCanceledException or JsonException or InvalidDataException or FormatException
            or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or ArgumentException;

    private static string Why(Exception e) => e is TaskCanceledException or TimeoutException ? "timed out" : e.Message;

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

    /// <summary>A listed page as the wiki names it, its last edit (yyyy-MM-dd) and its categories.</summary>
    private sealed record Listed(string Title, string Modified, List<string> Categories);

    /// <summary>
    /// Each listed title's page on the wiki (normalized and through a redirect, as the wiki names it) with its last edit and categories, and
    /// every redirect to those pages (its title to "Title" or "Title#Anchor"). A failure here stops the download: the wiki cannot be reached.
    /// </summary>
    private async Task<(Dictionary<string, Listed>, Dictionary<string, string>)> Metadata(CancellationToken cancel)
    {
        var found = new Dictionary<string, Listed>(StringComparer.Ordinal);
        var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int at = 0; at < _titles.Count; at += Batch)
        {
            List<string> chunk = _titles.Skip(at).Take(Batch).ToList();
            var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
            var pages = new Dictionary<string, string>(StringComparer.Ordinal); // a page's title to its last edit
            var categories = new Dictionary<string, List<string>>(StringComparer.Ordinal); // gathered over the continued answers
            var more = new List<(string, string)>();
            for (int round = 0; round <= MaxContinues; round++)
            {
                var parameters = new List<(string, string)>
                {
                    ("action", "query"), ("titles", string.Join("|", chunk)), ("prop", "revisions|redirects|categories"), ("rvprop", "timestamp"),
                    ("rdprop", "title|fragment"), ("rdlimit", "max"), ("cllimit", "max"), ("redirects", "1"),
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
                        if (!categories.TryGetValue(title, out List<string> of))
                            categories[title] = of = new List<string>();
                        foreach (JsonElement c in Items(page, "categories"))
                            if (Title(c, "title") is string category && category.StartsWith("Category:", StringComparison.Ordinal) && of.Count < 100)
                                of.Add(category.Substring("Category:".Length).Replace('_', ' '));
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
                    found[listed] = new Listed(title, modified, categories.GetValueOrDefault(title) ?? new List<string>());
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

    /// <summary>Downloads one thumbnail, makes it the guidebook's picture and writes it in <paramref name="folder"/> (images/); null when it is not a picture.</summary>
    private async Task<ImageRef?> Picture(string name, Thumb thumb, string folder, HashSet<string> files, CancellationToken cancel)
    {
        byte[] bytes = await _client.GetAsync(thumb.Url, MaxPictureBytes, cancel).ConfigureAwait(false);
        if (_picture(bytes) is not WikiPicture picture || picture.Width <= 0 || picture.Height <= 0
            || picture.Extension is not (".png" or ".webp"))
            return null;
        string stem = PictureStem(name), file;
        lock (files)
        {
            file = stem + picture.Extension;
            for (int n = 2; !files.Add(file); n++)
                file = $"{stem}_{n}{picture.Extension}";
        }
        await File.WriteAllBytesAsync(Path.Combine(folder, file), picture.Bytes, cancel).ConfigureAwait(false);
        return new ImageRef(GuidebookImages.ResPrefix + file, picture.Width, picture.Height);
    }

    // pages are downloaded one at a time into one images/ folder, so every file is named with a hash of the wiki's exact name: two pictures
    // whose safe names match, or that differ only in case (one file on Windows), never take each other's file; the same picture on two pages
    // is one file
    private static string PictureStem(string name) =>
        Path.GetFileNameWithoutExtension(GuidebookBuilder.SafeName(name)) + "_" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(name)), 0, 4);

    /// <summary>The pictures of <paramref name="names"/> already in <paramref name="folder"/> (images/), their sizes read from their headers; a file that cannot be read is left out.</summary>
    private static Dictionary<string, ImageRef> OnDisk(string folder, IEnumerable<string> names)
    {
        var found = new Dictionary<string, ImageRef>(StringComparer.Ordinal);
        var head = new byte[64];
        foreach (string name in names)
        {
            foreach (string extension in new[] { ".png", ".webp" })
            {
                string file = PictureStem(name) + extension, path = Path.Combine(folder, file);
                try
                {
                    if (!File.Exists(path))
                        continue;
                    int read;
                    using (FileStream stream = File.OpenRead(path))
                        read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
                    if (WikiPictures.Sniff(head[..read]) is (WikiPictureKind.Png or WikiPictureKind.Webp, int w, int h))
                    {
                        found[name] = new ImageRef(GuidebookImages.ResPrefix + file, w, h);
                        break;
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
        return found;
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
