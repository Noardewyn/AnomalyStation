using System.Threading;
using Anomaly.Core.Tg;

namespace Anomaly.Client.Shared;

// Package 6b (ui-overhaul.md section 21): the client's copy of the authored zone maps. The zone painter loads godot/assets/zone_maps.json into it,
// edits it live and saves it; the aim and the anatomical focus draw and hit with it. The server's copy (AuthoredZoneMaps.Current) is never edited
// by the client, so a Save reaches the shots only with a server rebuild.
public static class PaintedZoneMaps
{
    private static AuthoredZoneMaps _painted;
    private static long _revision;

    /// <summary>
    /// The maps the client draws and aims with: a scope's maps when one is set (tests, a fixture), else the painted copy, else the copy embedded at
    /// build time.
    /// </summary>
    public static AuthoredZoneMaps Current => AuthoredZoneMaps.Scoped ?? _painted ?? AuthoredZoneMaps.Current;

    /// <summary>Changes of the painted maps (a replaced copy, an edit made with <see cref="Changed"/>); a cache keeps the value it was made at.</summary>
    public static long Revision => Interlocked.Read(ref _revision);

    /// <summary>Makes <paramref name="maps"/> the painted copy; null goes back to the embedded copy.</summary>
    public static void Replace(AuthoredZoneMaps maps)
    {
        _painted = maps;
        Changed();
    }

    /// <summary>Records an edit made in place to <see cref="Current"/>, so the zones drawn from it are made again.</summary>
    public static void Changed() => Interlocked.Increment(ref _revision);
}
