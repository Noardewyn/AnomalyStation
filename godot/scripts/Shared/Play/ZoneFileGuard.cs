using Anomaly.Core.Tg;

namespace Anomaly.Client.Shared;

/// <summary>
/// The zone painter's guards (ui-overhaul.md section 21): a file that did not load is never written over, and a frame whose direction count the
/// sheet and the file disagree on is not painted. The painter would otherwise save its empty set in place of the author's maps, which the parse
/// error had hidden.
/// </summary>
public static class ZoneFileGuard
{
    /// <summary>Why Save is refused, null when it may write: the parse error of a file that did not load.</summary>
    public static string SaveRefusal(string loadError) => loadError == null
        ? null
        : "Save is off: the file did not load, and saving would overwrite it. Fix the file by hand (" + loadError + ") and reopen the painter.";

    /// <summary>
    /// Why a frame's map cannot be painted, null when it can: the sheet's direction count of the state is 1 or 4, and a map the file keeps for
    /// the state has that same count (<paramref name="storedDirs"/>, null: none stored).
    /// </summary>
    public static string SheetRefusal(int sheetDirs, int? storedDirs)
    {
        if (!AuthoredZoneMaps.IsDirCount(sheetDirs))
            return $"The sheet gives this state {sheetDirs} directions; a xenomorph map takes 1 or 4, so this frame cannot be painted.";
        if (storedDirs is int stored && stored != sheetDirs)
            return $"zone_maps.json gives this state {stored} directions, the sheet {sheetDirs}: fix the file by hand; the painter does not edit it.";
        return null;
    }

    /// <summary>
    /// The parse error of the file as it is on disk now, null when it loads or there is no file. Save reads the file again first: a file the
    /// author broke by hand after the painter read it is not written over (the painter then keeps Save off with this error).
    /// </summary>
    public static string DiskRefusal(string diskText)
    {
        try
        {
            AuthoredZoneMaps.Parse(diskText);
            return null;
        }
        catch (FormatException error)
        {
            return error.Message;
        }
    }

    /// <summary>
    /// Why Save is refused for a file that exists but cannot be read (<paramref name="readError"/>, the engine's open error): it is not taken as
    /// empty, since a save over it could lose the author's maps. Null when there is no file, or it could be read.
    /// </summary>
    public static string UnreadableRefusal(bool exists, string readError) => exists && readError != null
        ? "Not saved: zone_maps.json exists but cannot be read (" + readError + "), so saving over it could lose its maps. Try again once it can be read."
        : null;

    /// <summary>
    /// <see cref="SheetRefusal"/> for selecting a frame: the count the file keeps for its state is that of any map of the state (the maps of one state
    /// share it), so a stale count on another frame of the state is refused here too.
    /// </summary>
    public static string SelectRefusal(AuthoredZoneMaps maps, string icon, string state, int sheetDirs)
    {
        int stored = maps.DirsOf(icon, state);
        return SheetRefusal(sheetDirs, stored == 0 ? null : stored);
    }

    /// <summary>
    /// Whether opening the painter reads zone_maps.json again: when nothing is unsaved, or when the file did not load. Unsaved edits are kept
    /// otherwise, and the file is read on a later open after a Save. A file that did not load is read again even with edits: Save is refused
    /// while it does not load, so those edits could never be saved, and the guard's "reopen the painter" must be true.
    /// </summary>
    public static bool ReloadOnOpen(bool unsaved, bool loadFailed) => loadFailed || !unsaved;
}
