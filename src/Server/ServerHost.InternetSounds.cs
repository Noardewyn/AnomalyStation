using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Admin;

namespace Anomaly.Server;

// Protocol version 107 (docs/ai/specs/protocol.md section 111): the host's part of Play Internet Sound (DV1070) and of tg's input() as file (DV1072).
//
// Internet sounds: the world asks for a track through the InternetSoundSeam (the server's yt-dlp, off the world's thread); its answers are world input,
// so each poll's answer goes into the replay log and a replay, which fetches nothing, is given the recorded ones. A client the world told to play (a
// WebSoundCommand of client.play_music) is sent the track in an InternetSound message after the tick; a stop is a message of its own.
//
// File prompts: the world opens one on a client (client.dm_file_prompt); the host sends it as a FilePrompt message, takes the file back in FilePart
// messages in order, checks the size against the prompt's cap before it keeps a byte, and hands the finished file to the world (FilePromptSeam.Answer).
// A part for no open prompt is a strike, except the late parts of a prompt that timed out.
public sealed partial class ServerHost
{
    private YtDlpSounds _ownYtDlp;

    /// <summary>
    /// The host of the internet sounds: null is the server's own yt-dlp (<see cref="ServerConfig.YtDlp"/>), a test fakes it so that no test runs
    /// yt-dlp or reaches the network.
    /// </summary>
    public IInternetSounds InternetSounds { get; set; }

    private IInternetSounds InternetSoundsHost => InternetSounds ?? (_config.YtDlp == null ? null : _ownYtDlp ??= new YtDlpSounds(_config.YtDlp, _config.Ffmpeg));

    private void InstallInternetSounds(World world)
    {
        if (_config.YtDlp != null || InternetSounds != null)
            InternetSoundSeam.Install(world, new HostInternetSounds(this));
    }

    // The jobs' numbers are the host's; a replay, which has no yt-dlp, numbers its own and reads each poll's answer from the log.
    private sealed class HostInternetSounds(ServerHost host) : IInternetSounds
    {
        private long _replayJobs;

        public long Begin(bool download, string url)
        {
            IInternetSounds inner = host.InternetSoundsHost;
            return host._db != null && inner != null ? inner.Begin(download, url) : ++_replayJobs;
        }

        public InternetSoundResult Poll(long job)
            => host.Recorded(() => host.InternetSoundsHost?.Poll(job) ?? new InternetSoundResult(true, "the server has no yt-dlp", false, null, 0)) ?? InternetSoundResult.Running;

        public void Cancel(long job)
        {
            if (host._db != null)
                host.InternetSoundsHost?.Cancel(job);
        }

        public byte[] Track(uint soundId) => host.InternetSoundsHost?.Track(soundId);
    }

    // The folder's files as the world sees them. A replay has no folder, so what the world learns from it (a listing, whether a file is there, a
    // track's length) is recorded live and given back in order; the files an upload writes in the meantime go to a store in memory.
    private IDmFileSystem _replayJukebox;

    private IDmFileSystem JukeboxFolder()
        => new RecordedFiles(this, _replay ? _replayJukebox ??= new DmMemoryFiles() : new DmDirectoryFiles(Path.Combine(_config.ConfigFolder, "jukebox_music")));

    // SStitle's title screens (config/title_screens/images/), recorded as the jukebox folder is: a replay is given back the listing and the picture
    private IDmFileSystem _replayTitleScreens;

    private IDmFileSystem TitleScreensFolder()
        => new RecordedFiles(this, _replay ? _replayTitleScreens ??= new DmMemoryFiles() : new DmDirectoryFiles(Path.Combine(_config.ConfigFolder, "title_screens")), recordBytes: true);

    // recordBytes: a file's bytes are recorded too (a title screen's picture, read once a round; never the jukebox's tracks)
    private sealed class RecordedFiles(ServerHost host, IDmFileSystem inner, bool recordBytes = false) : IDmFileSystem
    {
        public bool Exists(string path) => host.Recorded(() => inner.Exists(path));

        public string ReadText(string path) => inner.ReadText(path);

        public void WriteText(string path, string text) => inner.WriteText(path, text);

        public void AppendText(string path, string text) => inner.AppendText(path, text);

        public bool Delete(string path) => inner.Delete(path);

        public bool Copy(string source, string destination) => inner.Copy(source, destination);

        public IReadOnlyList<string> List(string path) => host.Recorded<string[]>(() => [.. inner.List(path)]) ?? [];

        public byte[] ReadBytes(string path) => recordBytes ? host.Recorded(() => inner.ReadBytes(path)) : inner.ReadBytes(path);

        public void WriteBytes(string path, byte[] bytes) => inner.WriteBytes(path, bytes);

        public float? OggSeconds(string path) => host.Recorded(() => inner.OggSeconds(path));
    }

    private uint _fileSoundNumber;
    private (uint Id, int Volume, byte[] Message) _lastInternetSound;

    // After the tick: the sound commands the world gave this client.
    private void SendInternetSounds(Session s)
    {
        client c = s.Client;
        if (c == null || c.dm_web_sounds.Count == 0)
            return;
        WebSoundCommand[] commands = c.dm_web_sounds.ToArray();
        c.dm_web_sounds.Clear();
        if (_replay)
            return;
        foreach (WebSoundCommand command in commands)
        {
            if (command.SoundId == 0 && command.FilePath == null)
            {
                Send(s, Channel.Media, Codec.Encode(new InternetSoundMessage(InternetSoundKind.Stop, 0, 0, null)));
                s.InternetSoundsSent++;
                continue;
            }

            uint id = command.SoundId;
            byte[] track;
            if (command.FilePath != null)
            {
                // a file of the world's files (the jukebox moderation's Play): read it as the world holds it, and only as an Ogg Vorbis file
                using (World.Enter())
                    track = DmWorldState.Current.Files.ReadBytes(command.FilePath);
                if (track == null || track.Length > Limits.MaxInternetSoundBytes || !OggVorbis.IsOggVorbis(track))
                    continue;
                id = 0x80000000u | ++_fileSoundNumber;
            }
            else
                track = InternetSoundsHost?.Track(id);
            if (track == null)
                continue;
            if (_lastInternetSound.Message == null || _lastInternetSound.Id != id || _lastInternetSound.Volume != command.Volume || command.FilePath != null)
                _lastInternetSound = (id, command.Volume, Codec.Encode(new InternetSoundMessage(InternetSoundKind.Play, id, (byte)Math.Clamp(command.Volume, 0, 100), track)));
            Send(s, Channel.Media, _lastInternetSound.Message); // a track is up to 12 MB: on its own channel, so the deltas on State keep flowing
            s.InternetSoundsSent++;
        }
    }

    // After the tick: the file prompt the world opened on this client, once.
    private void SendFilePrompt(Session s)
    {
        FilePromptRequest prompt = s.Client?.dm_file_prompt;
        if (prompt == null || prompt.Sent || _replay)
            return;
        prompt.Sent = true;
        Send(s, Channel.State, Codec.Encode(new FilePromptMessage(prompt.Id, prompt.Title, prompt.Filter, prompt.MaxBytes)));
        s.FilePromptsSent++;
    }

    private void ReceiveFilePart(Session s, ReadOnlySpan<byte> message)
    {
        if (s.State != SessionState.Joined) { Strike(s, "a command before Welcome"); return; }
        if (!Codec.TryDecode(message, out FilePart part, out ProtocolError error)) { Strike(s, "a malformed FilePart (" + error + ")"); return; }
        client c = s.Client;
        // the rest of a file that was refused at its first part is dropped (the one strike was its violation), not struck again part by part
        if (s.FileSkipId == part.Id && part.Offset > 0 && part.Total == s.FileSkipTotal)
        {
            if (!s.FilePartDropBucket.Take(World.Tick)) { RateLimited(s); return; }
            if (part.Offset + part.Bytes.Length >= part.Total)
                s.FileSkipId = 0;
            return;
        }

        FilePromptRequest prompt = c?.dm_file_prompt;
        if (prompt == null || prompt.Id != part.Id || prompt.Answered || s.FileQueuedId == part.Id)
        {
            s.FileBody = null;
            if (!s.FilePartDropBucket.Take(World.Tick)) { RateLimited(s); return; }
            // the late parts of a prompt that ran out are an honest client's; a part for any other prompt is a forgery, struck once for the whole file
            if (c == null || c.dm_file_prompt_closed != part.Id)
            {
                if (part.Offset == 0 && part.Total > 0)
                {
                    s.FileSkipId = part.Id;
                    s.FileSkipTotal = part.Total;
                }
                Strike(s, "a FilePart that answers no file prompt");
            }
            return;
        }

        if (part.Total == 0)
        {
            s.FileBody = null;
            QueueAnswer(s, part.Id, null, null);
            return;
        }

        if (part.Offset == 0)
        {
            // the cap is checked before anything is kept
            if (part.Total > Math.Min(prompt.MaxBytes, Limits.MaxPickedFileBytes))
            {
                s.FilesRefused++;
                s.FileBody = null;
                s.FileSkipId = part.Id;
                s.FileSkipTotal = part.Total;
                Strike(s, "a file over its prompt's cap");
                QueueAnswer(s, part.Id, null, null); // the proc that waits for the file goes on with none
                return;
            }

            s.FileBody = new MemoryStream();
            s.FileId = part.Id;
            s.FileTotal = part.Total;
            s.FileName = part.Name;
        }

        if (s.FileBody == null || part.Id != s.FileId || part.Total != s.FileTotal || part.Offset != s.FileBody.Length) { Strike(s, "a FilePart out of order"); return; }
        s.FileBody.Write(part.Bytes);
        if (s.FileBody.Length < s.FileTotal)
            return;
        byte[] bytes = s.FileBody.ToArray();
        s.FileBody = null;
        QueueAnswer(s, part.Id, s.FileName, bytes);
    }

    // An answer is world input: it goes to the world as a command (and so into the replay log), applied in the next tick.
    private void QueueAnswer(Session s, uint id, string name, byte[] bytes)
    {
        s.FileQueuedId = id;
        _queue.Enqueue(new QueuedCommand(World.Tick + 1, s.Ordinal, QueuedCommand.LeaveSeq - 1, CommandKind.FileAnswer, name, Target: id, FileBytes: bytes));
    }

    private void ApplyFileAnswer(Session s, in QueuedCommand command)
    {
        if (s == null)
            return;
        uint id = (uint)command.Target;
        byte[] bytes = command.FileBytes;
        string name = command.Text;
        string refused;
        using (World.Enter())
            refused = FilePromptSeam.Answer(s.Client, id, name, bytes);
        if (refused == null)
        {
            if (bytes != null)
                s.FilesTaken++;
            return;
        }

        s.FilesRefused++;
        _err.WriteLine("warning: the file of " + s.Ckey + " for the prompt " + id + " was refused: " + refused);
    }
}
