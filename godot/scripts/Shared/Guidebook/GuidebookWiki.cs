using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>A finished load: the guidebook (the downloaded wiki, if any, and the game's own pages), its search, and why the download could not be read, if so.</summary>
public sealed record GuidebookLoaded(GuidebookData Data, GuidebookSearch Search, string WikiError, long Milliseconds);

/// <summary>What a download did since the last frame.</summary>
public enum WikiDownloadStep { Idle, Running, Cancelled, Failed, Finished }

/// <summary>What the "/tg/station wiki" panel shows: its line, its button, the progress bar and a note (an error in the accent colour).</summary>
public sealed record WikiPanelView(string Text, string Button, bool ButtonEnabled, bool ShowBar, float Fill, string Note, bool NoteIsError);

/// <summary>
/// The guidebook window's steps that need no engine (docs/ai/specs/guidebook.md, "Downloading"), which GuidebookWindow runs and the gameplay
/// test drives: what a load builds (the downloaded wiki from the cache folder, the game's own pages after it, the search index; off the main
/// thread), the "/tg/station wiki" panel's words and button, and the download the panel starts, cancels and finishes (after which the window
/// loads again). The window only polls it each frame and draws what it says.
/// </summary>
public sealed class GuidebookWiki
{
    /// <summary>The guidebook's cache folder: the downloaded wiki is <c>wiki/</c> in it.</summary>
    public const string CacheFolder = "user://guidebook";

    public const string IdleText = "The wiki's pages are downloaded from wiki.tgstation13.org when you ask. Downloading sends your IP address to that site.";
    public const string DownloadButton = "Download the wiki", AgainButton = "Download again", CancelButton = "Cancel";

    private readonly Func<byte[], WikiPicture> _picture;
    private readonly Func<WikiClient> _client;
    private readonly IReadOnlyList<string> _titles;
    private Task<WikiDownloadResult> _download;
    private CancellationTokenSource _cancel;

    /// <param name="root">The cache folder as a path on disk.</param>
    /// <param name="picture">A downloaded picture to the file to keep (the window's Godot Image code).</param>
    /// <param name="client">Makes the client a download uses; null: the network.</param>
    /// <param name="titles">The pages to download; null: <see cref="GuidebookWikiPages.Titles"/>.</param>
    public GuidebookWiki(string root, Func<byte[], WikiPicture> picture, Func<WikiClient> client = null, IReadOnlyList<string> titles = null)
    {
        Root = root;
        _picture = picture;
        _client = client ?? (() => new WikiClient());
        _titles = titles;
    }

    public string Root { get; }
    public string Folder => WikiDownloader.WikiFolder(Root);

    // ---- loading

    /// <summary>The load under way (null when none).</summary>
    public Task<GuidebookLoaded> Loading { get; private set; }
    /// <summary>Why the last load could not read the downloaded wiki; null when it could, or there is none.</summary>
    public string WikiError { get; private set; }

    /// <summary>Starts a load off the calling thread with the game's own pages made from these (copies read on the main thread).</summary>
    public Task<GuidebookLoaded> StartLoading(KeyBindings keys, ControlPreset preset, List<GuidebookSetting> settings, string mapsFolder)
    {
        string folder = Folder;
        return Loading = Task.Run(() => Load(folder, keys, preset, settings, mapsFolder));
    }

    /// <summary>The finished load, once (null while it runs or when there is none); a load that failed throws its error here.</summary>
    public GuidebookLoaded TakeLoaded()
    {
        if (Loading is not { IsCompleted: true } done)
            return null;
        Loading = null;
        GuidebookLoaded loaded = done.GetAwaiter().GetResult();
        WikiError = loaded.WikiError;
        return loaded;
    }

    /// <summary>The downloaded wiki in <paramref name="folder"/> (none, or one that cannot be read: the game's own pages only) and the game's own pages.</summary>
    public static GuidebookLoaded Load(string folder, KeyBindings keys, ControlPreset preset, List<GuidebookSetting> settings, string mapsFolder)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        GuidebookPage[] own =
        {
            GuidebookGenerated.Controls(keys, preset),
            GuidebookGenerated.Maps(GuidebookGenerated.ReadMaps(mapsFolder)),
            GuidebookGenerated.Settings(settings ?? new List<GuidebookSetting>()),
        };
        if (GuidebookData.Exists(folder))
        {
            try
            {
                // the downloaded part, its search index included: anything in it that fails leaves the game's own pages
                GuidebookData withWiki = GuidebookGenerated.Add(GuidebookData.Load(folder), own);
                return new GuidebookLoaded(withWiki, new GuidebookSearch(withWiki), null, clock.ElapsedMilliseconds);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                GuidebookData gameOnly = GuidebookGenerated.Add(GuidebookData.Empty(), own); // the panel offers the download again
                return new GuidebookLoaded(gameOnly, new GuidebookSearch(gameOnly), e.Message, clock.ElapsedMilliseconds);
            }
        }
        GuidebookData data = GuidebookGenerated.Add(GuidebookData.Empty(), own);
        return new GuidebookLoaded(data, new GuidebookSearch(data), null, clock.ElapsedMilliseconds);
    }

    // ---- downloading

    public bool Downloading => _download != null;
    /// <summary>The download's progress (the last one's once it is over).</summary>
    public WikiDownloadProgress Progress { get; private set; }
    /// <summary>What the panel says about the last download (cancelled, failed); null when there is nothing to say.</summary>
    public string Note { get; private set; }
    public bool NoteIsError { get; private set; }
    /// <summary>The last download that finished.</summary>
    public WikiDownloadResult LastResult { get; private set; }

    /// <summary>The panel's Download: starts a download off the calling thread; false while one runs or the pages are being read (a download would replace them under the reader).</summary>
    public bool StartDownload(string today)
    {
        if (Downloading || Loading != null)
            return false;
        Directory.CreateDirectory(Root);
        WikiClient client = _client();
        var downloader = new WikiDownloader(client, _picture, _titles);
        Progress = downloader.Progress;
        _cancel = new CancellationTokenSource();
        CancellationToken cancel = _cancel.Token;
        string root = Root;
        _download = Task.Run(async () =>
        {
            using (client)
                return await downloader.RunAsync(root, today, cancel).ConfigureAwait(false);
        });
        (Note, NoteIsError) = (null, false);
        return true;
    }

    /// <summary>The panel's Cancel, and leaving the game: the download stops and the earlier one stays.</summary>
    public void Cancel() => _cancel?.Cancel();

    /// <summary>Called each frame: what the download did. <see cref="WikiDownloadStep.Finished"/> means the new pages are written and the window loads again.</summary>
    public WikiDownloadStep StepDownload()
    {
        if (_download == null)
            return WikiDownloadStep.Idle;
        if (!_download.IsCompleted)
            return WikiDownloadStep.Running;
        Task<WikiDownloadResult> done = _download;
        _download = null;
        _cancel.Dispose();
        _cancel = null;
        if (done.IsCanceled || done.Exception?.GetBaseException() is OperationCanceledException)
        {
            (Note, NoteIsError) = ("The download was cancelled; nothing was changed.", false);
            return WikiDownloadStep.Cancelled;
        }
        if (done.IsFaulted)
        {
            (Note, NoteIsError) = ("The download failed: " + (done.Exception?.GetBaseException().Message ?? "unknown error"), true);
            return WikiDownloadStep.Failed;
        }
        LastResult = done.Result;
        (Note, NoteIsError, WikiError) = (null, false, null);
        return WikiDownloadStep.Finished;
    }

    // ---- the panel

    /// <summary>What the panel shows now, given the guidebook loaded (null while the first load runs).</summary>
    public WikiPanelView Panel(GuidebookData data)
    {
        if (Downloading)
        {
            (string text, float fill) = Progress.Describe();
            return new WikiPanelView(text, CancelButton, true, true, fill, null, false);
        }
        int pages = data?.Index.Pages.Count(p => !GuidebookGenerated.IsGenerated(p)) ?? 0;
        string line = pages > 0
            ? $"{pages} pages downloaded from wiki.tgstation13.org on {data.Index.Scraped}, under {data.Index.Licence}. Downloading again sends your IP address to that site."
            : IdleText;
        string note = Note;
        if (note == null && WikiError != null)
            note = "The downloaded wiki could not be read (" + WikiError + "). Download it again.";
        List<string> skipped = data?.Index.Skipped;
        if (note == null && pages > 0 && skipped?.Count > 0)
            note = $"{skipped.Count} pages could not be downloaded: " + string.Join("; ", skipped.Take(5)) + (skipped.Count > 5 ? "…" : "");
        return new WikiPanelView(line, pages > 0 ? AgainButton : DownloadButton, Loading == null, false, 0, note, NoteIsError || (Note == null && WikiError != null));
    }
}
