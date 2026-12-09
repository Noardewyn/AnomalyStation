using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;

namespace Anomaly.Core.Tg;

// A host seam, not tg code: tg's web_sound (code/modules/admin/verbs/playsound.dm) shells out to yt-dlp (world.shelleo) for the media site's
// URL and every client's chat panel streams that URL (tgui_panel.play_music). DEVIATION(DV1070): the port's server runs yt-dlp itself, with an
// argument list and no shell, off the world's thread, and gives every client the track as an Ogg Vorbis file (InternetSoundMessage), so
// the clients never contact the media site and their addresses stay private. The world starts a job, polls it from its own proc and reads the answer;
// a world without a host seam (the Core tests) is a server without yt-dlp: the verb exists only when INVOKE_YOUTUBEDL is set, and nothing answers.

/// <summary>The fields of yt-dlp's <c>--dump-single-json</c> that tg's web_sound reads.</summary>
/// <param name="Title">The track's title.</param>
/// <param name="WebpageUrl">The track's page (an http or https address, or empty).</param>
/// <param name="Artist">The artist, or empty.</param>
/// <param name="UploadDate">The upload date as yt-dlp gives it (<c>20240131</c>), or empty.</param>
/// <param name="Album">The album, or empty.</param>
/// <param name="Seconds">The length in seconds.</param>
public sealed record InternetSoundInfo(string Title, string WebpageUrl, string Artist, string UploadDate, string Album, double Seconds);

/// <summary>
/// What a host's job has so far. <see cref="Done"/> is false while it runs; when it is done, <see cref="Error"/> is null on success. A failed
/// lookup's <see cref="Error"/> is yt-dlp's own text (tg's stderr); <see cref="BadJson"/> says that yt-dlp answered with something that is not JSON.
/// A lookup that succeeds has its <see cref="Info"/>; a download that succeeds has the track's <see cref="SoundId"/>, the host's number for the file it keeps.
/// </summary>
public sealed record InternetSoundResult(bool Done, string Error, bool BadJson, InternetSoundInfo Info, uint SoundId)
{
    /// <summary>A job that still runs.</summary>
    public static readonly InternetSoundResult Running = new(false, null, false, null, 0);
}

/// <summary>What a host does with a media site's URL for a world.</summary>
public interface IInternetSounds
{
    /// <summary>
    /// Starts a job off the world's thread and returns its number (1 or more). A lookup (<paramref name="download"/> false) asks yt-dlp for the
    /// metadata of the URL, as tg's <c>--dump-single-json</c> does; a download fetches the audio as Ogg Vorbis. The URL is an http(s) address (the
    /// world checked) and goes to the program as one argument, never through a shell.
    /// </summary>
    long Begin(bool download, string url);

    /// <summary>The job's answer so far: <see cref="InternetSoundResult.Running"/> while it runs. A number the host does not know is a failed job.</summary>
    InternetSoundResult Poll(long job);

    /// <summary>Drops a job nobody waits for any more.</summary>
    void Cancel(long job);

    /// <summary>The Ogg Vorbis file of a downloaded sound, for the host's own sending; null when the host no longer keeps it. The world never reads it.</summary>
    byte[] Track(uint soundId);
}

/// <summary>The world's host for internet sounds (none by default).</summary>
public static class InternetSoundSeam
{
    /// <summary>The longest track the server fetches, in seconds (tg only asks the admin to confirm one over ten minutes).</summary>
    public const double MaxSeconds = 15 * 60;

    /// <summary>How long a job may run before the world gives up on it, in deciseconds.</summary>
    public const float JobTimeout = 150 * 10;

    /// <summary>Installs the world's host (the host, before the boot; null removes it).</summary>
    public static void Install(World world, IInternetSounds sounds)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.GetExtension(static _ => new Holder()).Sounds = sounds;
    }

    /// <summary>The current world's host, or null.</summary>
    public static IInternetSounds Current => World.CurrentOrNull?.GetExtension(static _ => new Holder()).Sounds;

    private sealed class Holder
    {
        internal IInternetSounds Sounds;
    }
}

/// <summary>A sound the host sends to a client's chat player: tg's tgui_panel <c>play_music</c> and <c>stop_music</c>.</summary>
/// <param name="SoundId">The host's number of the track, 0 for the order to stop (or for a track named by <paramref name="FilePath"/>).</param>
/// <param name="Volume">0 to 100.</param>
/// <param name="FilePath">The path of an Ogg Vorbis file in the world's files, for the jukebox moderation's Play: the host reads it when it sends; null otherwise.</param>
public sealed record WebSoundCommand(uint SoundId, int Volume, string FilePath = null);

public partial class client
{
    /// <summary>
    /// The internet sound commands the host has not sent this client yet, oldest first. Presentation output, like <see cref="dm_tgui_output"/>:
    /// not world state.
    /// </summary>
    [NotHashed]
    public readonly List<WebSoundCommand> dm_web_sounds = new();

    /// <summary>The most commands kept for a client nobody takes them from (a bot's): the oldest go.</summary>
    public const int DmWebSoundCap = 8;

    /// <summary>tg's <c>/datum/tgui_panel/proc/play_music</c> (modules/tgui_panel/audio.dm:23): the host sends the track to the client.</summary>
    public void play_music(uint sound_id, int volume)
    {
        if (dm_web_sounds.Count >= DmWebSoundCap)
            dm_web_sounds.RemoveAt(0);
        dm_web_sounds.Add(new WebSoundCommand(sound_id, Math.Clamp(volume, 0, 100)));
    }

    /// <summary>Plays an Ogg Vorbis file of the world's files to this client alone (the jukebox moderation's Play: tg's SEND_SOUND of the file).</summary>
    public void play_file_music(string path, int volume)
    {
        if (dm_web_sounds.Count >= DmWebSoundCap)
            dm_web_sounds.RemoveAt(0);
        dm_web_sounds.Add(new WebSoundCommand(0, Math.Clamp(volume, 0, 100), path));
    }

    /// <summary>tg's <c>/datum/tgui_panel/proc/stop_music</c> (modules/tgui_panel/audio.dm:40).</summary>
    public void stop_music()
    {
        if (dm_web_sounds.Count >= DmWebSoundCap)
            dm_web_sounds.RemoveAt(0);
        dm_web_sounds.Add(new WebSoundCommand(0, 0));
    }
}
