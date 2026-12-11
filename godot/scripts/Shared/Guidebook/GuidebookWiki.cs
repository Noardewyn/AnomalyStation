using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Anomaly.Client.Shared.Guidebook;

/// <summary>A finished load: the guidebook (the downloaded wiki, if any, and the game's own pages), its search, and why the download could not be read, if so.</summary>
public sealed record GuidebookLoaded(GuidebookData Data, GuidebookSearch Search, string WikiError, long Milliseconds);

/// <summary>What a download did since the last frame.</summary>
public enum WikiDownloadStep { Idle, Running, Cancelled, Failed, Finished }

/// <summary>
/// What the "/tg/station wiki" panel, or a page not downloaded yet, shows: its line (empty: none), its button (drawn in the accent colour when
/// <paramref name="Highlight"/>), the progress bar, a note (an error in the accent colour) and the panel's Delete button (null: none).
/// </summary>
public sealed record WikiPanelView(string Text, string Button, bool ButtonEnabled, bool ShowBar, float Fill, string Note, bool NoteIsError, bool Highlight = false,
    string Delete = null);

/// <summary>
/// The guidebook window's steps that need no engine (docs/ai/specs/guidebook.md, "Downloading"), which GuidebookWindow runs and the gameplay
/// test drives: what a load builds (the downloaded wiki from the cache folder, the game's own pages after it, the search index; off the main
/// thread), the "/tg/station wiki" panel's words and buttons, which download the contents and every guide's text or delete the download, and a
/// page's own Download, which downloads its pictures (or the page, when its text failed); one download at a time, started, cancelled and finished here (after which the window loads again). The window only polls it each frame and
/// draws what it says.
/// </summary>
public sealed class GuidebookWiki
{
    /// <summary>The guidebook's cache folder: the downloaded wiki is <c>wiki/</c> in it.</summary>
    public const string CacheFolder = "user://guidebook";

    public const string DownloadButton = "Get guides from the wiki", AgainButton = "Update the guides", CancelButton = "Cancel";
    public const string DeleteButton = "Delete the wiki", DeleteAgainButton = "Press again to delete";
    public const string DeleteText = "This deletes every guide and picture downloaded from the wiki.";
    public const string PageButton = "Download this guide", PicturesButton = "Download pictures";
    public const string PageText = "This guide is on the /tg/station wiki and has not been downloaded yet. Once downloaded, it stays on your computer.";

    /// <summary>What a page whose pictures are not downloaded yet says above its text.</summary>
    public static string PicturesText(int missing) =>
        $"{missing} {(missing == 1 ? "picture" : "pictures")} of this guide {(missing == 1 ? "is" : "are")} not downloaded yet. Once downloaded, they stay on your computer.";

    private readonly Func<byte[], WikiPicture> _picture;
    private readonly Func<WikiClient> _client;
    private readonly IReadOnlyList<string> _titles;
    private Task<string> _download;
    private CancellationTokenSource _cancel;

    /// <param name="root">The cache folder as a path on disk.</param>
    /// <param name="picture">A downloaded picture to the file to keep (the window's Godot Image code).</param>
    /// <param name="client">Makes the client a download uses; null: the network.</param>
    /// <param name="titles">The pages the contents list; null: <see cref="GuidebookWikiPages.Titles"/>.</param>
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
    /// <summary>The page being downloaded; null while the contents are, or nothing is.</summary>
    public string DownloadingPage { get; private set; }
    /// <summary>The download's progress (the last one's once it is over).</summary>
    public WikiDownloadProgress Progress { get; private set; }
    /// <summary>What the panel says about the last download of the contents (cancelled, failed); null when there is nothing to say.</summary>
    public string Note { get; private set; }
    public bool NoteIsError { get; private set; }
    /// <summary>What a page says about its last download (cancelled, failed), and which page; null when there is nothing to say.</summary>
    public (string Title, string Text, bool IsError)? PageNote { get; private set; }
    /// <summary>What the last download that finished did, for the log.</summary>
    public string LastResult { get; private set; }

    /// <summary>The panel's button: downloads the contents and every guide's text off the calling thread; false while a download runs or the pages are being read.</summary>
    public bool StartDownload(string today) => Start(null, today);

    /// <summary>A page's Download: downloads that page and its pictures off the calling thread; false while a download runs or the pages are being read.</summary>
    public bool StartPageDownload(string title) => Start(title, null);

    private bool Start(string page, string today)
    {
        if (Downloading || Loading != null)
            return false;
        ConfirmingDelete = false;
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
            {
                if (page == null)
                {
                    WikiIndexResult r = await downloader.RunIndexAsync(root, today, cancel).ConfigureAwait(false);
                    return $"listed {r.Index.Pages.Count} pages: {r.Downloaded} downloaded, {r.Kept} unchanged, {r.Failed} failed ({r.Index.Skipped.Count - r.Failed} not on the wiki)";
                }
                WikiPageResult result = await downloader.RunPageAsync(root, page, cancel).ConfigureAwait(false);
                return $"downloaded \"{page}\" with {result.Pictures} pictures ({result.SkippedPictures} left out)";
            }
        });
        DownloadingPage = page;
        if (page == null)
            (Note, NoteIsError) = (null, false);
        else
            PageNote = null;
        return true;
    }

    /// <summary>Cancel, and leaving the game: the download stops and the files written before stay.</summary>
    public void Cancel() => _cancel?.Cancel();

    /// <summary>The panel's Delete asks before it deletes: true from its first press until it is pressed again or a download starts.</summary>
    public bool ConfirmingDelete { get; private set; }

    /// <summary>
    /// The panel's Delete: the first press asks, the second deletes the downloaded wiki (the whole wiki/ folder; the window then loads again).
    /// True when it was deleted; false while a download runs or the pages are being read, on the first press, or when it could not be deleted.
    /// </summary>
    public bool PressDelete()
    {
        if (Downloading || Loading != null)
            return false;
        if (!ConfirmingDelete)
        {
            ConfirmingDelete = true;
            return false;
        }
        ConfirmingDelete = false;
        PageNote = null;
        try
        {
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, recursive: true);
            (Note, NoteIsError, WikiError) = (null, false, null);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            (Note, NoteIsError) = ("The wiki could not be deleted: " + e.Message, true);
            return false;
        }
    }

    /// <summary>Called each frame: what the download did. <see cref="WikiDownloadStep.Finished"/> means its files are written and the window loads again.</summary>
    public WikiDownloadStep StepDownload()
    {
        if (_download == null)
            return WikiDownloadStep.Idle;
        if (!_download.IsCompleted)
            return WikiDownloadStep.Running;
        Task<string> done = _download;
        string page = DownloadingPage;
        _download = null;
        DownloadingPage = null;
        _cancel.Dispose();
        _cancel = null;
        (string text, bool error, WikiDownloadStep step) = done.IsCanceled || done.Exception?.GetBaseException() is OperationCanceledException
            ? (page == null ? "The download was cancelled; the guides it downloaded so far are kept." : "The download was cancelled; nothing was changed.", false, WikiDownloadStep.Cancelled)
            : done.IsFaulted
                ? ("The download failed: " + (done.Exception?.GetBaseException().Message ?? "unknown error"), true, WikiDownloadStep.Failed)
                : (null, false, WikiDownloadStep.Finished);
        if (step == WikiDownloadStep.Finished)
        {
            LastResult = done.Result;
            if (page == null)
                WikiError = null;
        }
        else if (page == null)
            (Note, NoteIsError) = (text, error);
        else
            PageNote = (page, text, error);
        return step;
    }

    // ---- the panel and a page not downloaded yet

    /// <summary>What the panel shows now, given the guidebook loaded (null while the first load runs).</summary>
    public WikiPanelView Panel(GuidebookData data)
    {
        if (Downloading && DownloadingPage == null)
        {
            (string text, float fill) = Progress.Describe();
            return new WikiPanelView(text, CancelButton, true, true, fill, null, false);
        }
        var wiki = data?.Index.Pages.Select((p, i) => (p, i)).Where(x => !GuidebookGenerated.IsGenerated(x.p)).ToList() ?? new();
        string line = wiki.Count > 0 ? $"{wiki.Count} guides from wiki.tgstation13.org, downloaded on {data.Index.Scraped}." : "";
        string note = ConfirmingDelete ? DeleteText : Note;
        if (note == null && WikiError != null)
            note = "The downloaded wiki could not be read (" + WikiError + "). Get the guides again.";
        List<string> skipped = data?.Index.Skipped;
        if (note == null && wiki.Count > 0 && skipped?.Count > 0)
            note = $"{skipped.Count} {(skipped.Count == 1 ? "guide was" : "guides were")} left out: " + string.Join("; ", skipped.Take(5)) + (skipped.Count > 5 ? "…" : "");
        bool idle = Loading == null && !Downloading;
        string delete = idle && (wiki.Count > 0 || WikiError != null) ? ConfirmingDelete ? DeleteAgainButton : DeleteButton : null;
        return new WikiPanelView(line, wiki.Count > 0 ? AgainButton : DownloadButton, idle, false, 0, note,
            !ConfirmingDelete && (NoteIsError || (Note == null && WikiError != null)), Highlight: wiki.Count == 0, Delete: delete);
    }

    /// <summary>
    /// What a page of the contents shows above its text when its text (<see cref="GuidebookPage.NotDownloaded"/>) or some of its pictures
    /// (<see cref="GuidebookPage.MissingPictures"/>) are not downloaded yet: a line, Download (Cancel while it downloads) and its progress.
    /// </summary>
    public WikiPanelView PageView(string title, GuidebookPage page)
    {
        if (DownloadingPage == title)
        {
            (string text, float fill) = Progress.Describe();
            return new WikiPanelView(text, CancelButton, true, true, fill, null, false);
        }
        (string Title, string Text, bool IsError)? note = PageNote is { } n && n.Title == title ? n : null;
        bool whole = page == null || page.NotDownloaded;
        return new WikiPanelView(whole ? PageText : PicturesText(page.MissingPictures), whole ? PageButton : PicturesButton, !Downloading && Loading == null, false, 0,
            note?.Text, note?.IsError ?? false, Highlight: true);
    }
}
