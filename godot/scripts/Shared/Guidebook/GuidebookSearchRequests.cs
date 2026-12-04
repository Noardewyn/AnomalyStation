namespace Anomaly.Client.Shared.Guidebook;

/// <summary>
/// The search palette's searches that run off the main thread: which finished search may still be shown (only the one for the text typed
/// last) and whether Enter, pressed while it was running, opens its first result. Closing the palette or the window cancels both. Engine-free.
/// </summary>
public sealed class GuidebookSearchRequests
{
    /// <summary>The number of the newest text; a search started for an older one is dropped when it finishes.</summary>
    public int Serial { get; private set; }

    /// <summary>Enter was pressed while the results were on their way.</summary>
    public bool OpenWhenReady { get; private set; }

    /// <summary>
    /// The text changed (typed, or set when the palette opens or the guidebook has loaded): a search still running is for an older text. A key
    /// typed after Enter means the new text's results are shown, not opened (<paramref name="keepOpen"/> false).
    /// </summary>
    public int TextChanged(bool keepOpen)
    {
        Serial++;
        if (!keepOpen)
            OpenWhenReady = false;
        return Serial;
    }

    /// <summary>Enter pressed while the search is busy.</summary>
    public void Enter() => OpenWhenReady = true;

    /// <summary>The palette or the window closed: nothing still running is shown or opened.</summary>
    public void Cancel()
    {
        Serial++;
        OpenWhenReady = false;
    }

    /// <summary>
    /// A search finished: whether its results are shown (it is for the newest text and the palette is open) and whether its first result is
    /// opened (Enter waited for it and no newer search is on its way).
    /// </summary>
    public (bool Show, bool Open) Finished(int serial, bool stillBusy, bool paletteOpen)
    {
        if (serial != Serial || !paletteOpen)
            return (false, false);
        bool open = OpenWhenReady && !stillBusy;
        if (open)
            OpenWhenReady = false;
        return (true, open);
    }
}
