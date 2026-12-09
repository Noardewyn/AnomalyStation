using System.IO;
using System.Text.RegularExpressions;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Luau;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Admin;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Play Internet Sound and the jukebox upload, as admins use them on a real server: the verb exists only with a yt-dlp configured, the server's fetcher
/// is a fake (no test runs yt-dlp or reaches the network), every client with the sound on gets the track as an Ogg Vorbis file, the players' requests
/// reach the Requests Manager, and the file prompt (tg's input() as file) takes a file from a client under its caps: the jukebox's upload keeps only
/// a plain name with Ogg Vorbis bytes. Rights are refused without the flag tg checks, also after the admin is deadmined during a prompt.
/// </summary>
public sealed class AdminSoundUploadGameplayTests : IDisposable
{
    private const int Second = 20;
    private const string JukeboxFolder = "config/jukebox_music/sounds/";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-adminsound-" + Guid.NewGuid().ToString("N"));

    public AdminSoundUploadGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Moderator
            Include = ADMIN
            Exclude =
            Edit =

            Name = Sounder
            Include = SOUND
            Exclude =
            Edit =

            Name = Server
            Include = SERVER
            Exclude =
            Edit =

            Name = Debugger
            Include = DEBUG
            Exclude =
            Edit =

            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\nMod = Moderator\nSnd = Sounder\nSrv = Server\nDbg = Debugger\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private int _hashEvery; // the state hash every so many ticks, for the test that compares a replay with its run

    private ServerConfig Config(bool ytDlp = true) => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        ConfigFile = Path.Combine(_folder, "server.txt"), YtDlp = ytDlp ? "fake-yt-dlp" : null, HashEvery = _hashEvery,
    };

    // The server's yt-dlp stand-in: what a lookup and a download answer, and what was asked.
    private sealed class FakeSounds : IInternetSounds
    {
        public readonly List<(bool Download, string Url)> Begun = new();
        public InternetSoundInfo Info = new("A <b>Song</b>", "https://example.test/watch?v=1", "Some <i>Artist</i>", "20240131", "Album", 125);
        public string LookupError, DownloadError;
        public byte[] Track = OggFixture.Make(seconds: 125, bytes: 40_000);
        private readonly List<bool> _jobs = new();

        public long Begin(bool download, string url)
        {
            Begun.Add((download, url));
            _jobs.Add(download);
            return _jobs.Count;
        }

        public InternetSoundResult Poll(long job)
        {
            if (_jobs[(int)job - 1])
                return DownloadError != null ? new InternetSoundResult(true, DownloadError, false, null, 0) : new InternetSoundResult(true, null, false, null, 1);
            return LookupError != null ? new InternetSoundResult(true, LookupError, false, null, 0) : new InternetSoundResult(true, null, false, Info, 0);
        }

        public void Cancel(long job)
        {
        }

        public byte[] Track0(uint id) => id == 1 ? Track : null;

        byte[] IInternetSounds.Track(uint soundId) => Track0(soundId);

        public int Downloads => Begun.Count(b => b.Download);
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a) => In(w, () => { a(); return 0; });

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static string Open(RealHeadlessWorld.Player p) => string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface));

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, UiWindowState window, string action, params (string Key, UiValue Value)[] pairs)
    {
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    private static void Submit(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, UiValue entry)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + Open(p) + ")\n" + w.Err);
        Act(w, p, window, "submit", ("entry", entry));
    }

    private static void Choose(RealHeadlessWorld w, RealHeadlessWorld.Player p, string choice)
    {
        UiWindowState window = Window(p, "AlertModal");
        Assert.True(window != null, "no AlertModal window (" + Open(p) + ")\n" + w.Err);
        Act(w, p, window, "choose", ("choice", UiValue.Of(choice)));
    }

    private static readonly string[] Prompts = { "AlertModal", "TextInputModal", "NumberInputModal", "ListInputWindow" };

    private static bool Prompted(RealHeadlessWorld.Player p) => Prompts.Any(i => Window(p, i) != null);

    private static List<ServerText> Listen(RealHeadlessWorld.Player p)
    {
        var chat = new List<ServerText>();
        p.Client.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(IEnumerable<ServerText> chat, string text) => chat.Any(t => t.Html != null && t.Html.Contains(text, StringComparison.OrdinalIgnoreCase));

    private static string Href(IEnumerable<ServerText> chat, string part)
    {
        foreach (ServerText t in chat.Reverse())
        {
            Match m = Regex.Match(t.Html ?? "", "href='(byond://[^']*" + Regex.Escape(part) + "[^']*)'");
            if (m.Success)
                return m.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal);
        }
        return null;
    }

    private static void Verb(RealHeadlessWorld w, RealHeadlessWorld.Player p, string command)
    {
        p.Session.DevCommand("admin-verb " + command);
        w.Run(Second);
    }

    private (RealHeadlessWorld w, FakeSounds sounds, RealHeadlessWorld.Player boss, RealHeadlessWorld.Player pleb) Start(bool ytDlp = true, params string[] more)
    {
        var w = new RealHeadlessWorld(config: Config(ytDlp), strict: false);
        var sounds = new FakeSounds();
        w.Host.InternetSounds = sounds;
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        foreach (string name in more)
            w.Join(name);
        w.Run(4 * Second);
        return (w, sounds, boss, pleb);
    }

    // the internet sounds a player received since the last call
    private static List<InternetSoundMessage> Sounds(RealHeadlessWorld.Player p)
    {
        var list = new List<InternetSoundMessage>();
        while (p.Client.TryTakeInternetSound(out InternetSoundMessage sound))
            list.Add(sound);
        return list;
    }

    private static List<FilePromptMessage> FilePrompts(RealHeadlessWorld.Player p)
    {
        var list = new List<FilePromptMessage>();
        while (p.Client.TryTakeFilePrompt(out FilePromptMessage prompt))
            list.Add(prompt);
        return list;
    }

    // plays a sound as the boss: the URL, the length warning kept out, the title shown and the player credited
    private static void PlayThrough(RealHeadlessWorld w, RealHeadlessWorld.Player boss, string url, string showTitle = "Yes", string credit = "Yes")
    {
        Verb(w, boss, "play_web_sound");
        Submit(w, boss, "TextInputModal", UiValue.Of(url));
        w.Run(Second);
        Choose(w, boss, showTitle);
        Choose(w, boss, credit);
        w.Run(Second);
    }

    private static void SetSoundPreference(RealHeadlessWorld w, string ckey, int volume) => Do(w, () =>
    {
        var c = (client)GLOB.directory[ckey];
        c.prefs.write_preference((datum_preference)GLOB.preference_entries[typeof(datum_preference_numeric_volume_sound_midi)], volume);
    });

    // ---- Play Internet Sound ----

    [Fact]
    public void The_verb_exists_only_with_a_yt_dlp_configured()
    {
        var (without, _, boss, _) = Start(ytDlp: false);
        using (without)
        {
            Assert.Null(In(without, () => SSadmin_verbs.admin_verbs_by_type[typeof(datum_admin_verb_play_web_sound)]));
            Verb(without, boss, "play_web_sound");
            Assert.False(Prompted(boss), Open(boss));
            // a request cannot be made either: the server cannot play it
            var chat = Listen(boss);
            Do(without, () => ((mob)without.MobOf(boss)).request_internet_sound());
            without.Run(Second);
            Assert.False(Prompted(boss), Open(boss));
            Assert.True(Heard(chat, "disabled internet sound requests"));
        }

        var (with, _, boss2, _) = Start();
        using (with)
        {
            Assert.NotNull(In(with, () => SSadmin_verbs.admin_verbs_by_type[typeof(datum_admin_verb_play_web_sound)]));
            Verb(with, boss2, "play_web_sound");
            Assert.NotNull(Window(boss2, "TextInputModal"));
        }
    }

    [Fact]
    public void Every_client_with_the_sound_on_gets_the_track_and_stop_all_playing_sounds_stops_it()
    {
        var (w, sounds, boss, pleb) = Start(more: "Quiet");
        using (w)
        {
            RealHeadlessWorld.Player quiet = w.Players.Single(p => p.Name == "Quiet");
            SetSoundPreference(w, "quiet", 0);
            SetSoundPreference(w, "pleb", 50);
            var plebChat = Listen(pleb);
            var quietChat = Listen(quiet);
            var bossChat = Listen(boss);

            PlayThrough(w, boss, "https://example.test/watch?v=1");

            // the lookup, then the download of the same address, never a shell: the fetcher is given the address as it was typed
            Assert.Equal(new[] { (false, "https://example.test/watch?v=1"), (true, "https://example.test/watch?v=1") }, sounds.Begun);
            Assert.False(Prompted(boss), Open(boss));

            // the track went to the clients that hear internet sounds: at their own volume; not to the one with the sound off
            InternetSoundMessage bossSound = Assert.Single(Sounds(boss));
            Assert.Equal(InternetSoundKind.Play, bossSound.Kind);
            Assert.Equal(sounds.Track, bossSound.Track);
            Assert.Equal(100, bossSound.Volume);
            InternetSoundMessage plebSound = Assert.Single(Sounds(pleb));
            Assert.Equal(sounds.Track, plebSound.Track);
            Assert.Equal(50, plebSound.Volume);
            Assert.Empty(Sounds(quiet));

            // the "Now Playing" line carries the title and the link, with the media site's text escaped, and credits the admin
            Assert.True(Heard(plebChat, "Now Playing"), "no line");
            Assert.True(Heard(plebChat, "A &lt;b&gt;Song&lt;/b&gt;"));
            Assert.True(Heard(plebChat, "boss played:"));
            Assert.DoesNotContain(plebChat, t => t.Html != null && t.Html.Contains("<b>Song</b>", StringComparison.Ordinal));
            Assert.True(Heard(plebChat, "href=\"https://example.test/watch?v=1\""));
            Assert.False(Heard(quietChat, "Now Playing"));
            Assert.True(Heard(bossChat, "Now Playing"));

            // a second one while the first plays asks to override
            Verb(w, boss, "play_web_sound");
            Choose(w, boss, "No");
            Assert.False(Prompted(boss), Open(boss));
            Assert.Equal(2, sounds.Begun.Count);

            // Stop All Playing Sounds stops it for everyone, the player with the sound off included, and frees the cooldown
            Verb(w, boss, "stop_sounds");
            foreach (RealHeadlessWorld.Player p in new[] { boss, pleb, quiet })
            {
                InternetSoundMessage stop = Assert.Single(Sounds(p));
                Assert.Equal(InternetSoundKind.Stop, stop.Kind);
            }
            Verb(w, boss, "play_web_sound");
            Assert.NotNull(Window(boss, "TextInputModal")); // no question of an override any more
            Submit(w, boss, "TextInputModal", UiValue.Of(""));

            // a blank address stops the web sounds for the clients that hear them
            w.Run(Second);
            Assert.Equal(InternetSoundKind.Stop, Assert.Single(Sounds(boss)).Kind);
            Assert.Equal(InternetSoundKind.Stop, Assert.Single(Sounds(pleb)).Kind);
            Assert.Empty(Sounds(quiet));
        }
    }

    [Fact]
    public void An_address_that_is_not_http_a_track_that_is_too_long_and_a_failed_download_play_nothing()
    {
        var (w, sounds, boss, pleb) = Start();
        using (w)
        {
            var chat = Listen(boss);

            foreach (string bad in new[] { "ytsearch:something", "ftp://example.test/a", "file:///etc/passwd", "javascript:alert(1)", "something with no scheme" })
            {
                Verb(w, boss, "play_web_sound");
                Submit(w, boss, "TextInputModal", UiValue.Of(bad));
                Assert.False(Prompted(boss), bad + ": " + Open(boss));
            }
            Assert.Empty(sounds.Begun);
            Assert.True(Heard(chat, "Non-http(s) URIs are not allowed"));

            // over what the server fetches, and a track with no length
            sounds.Info = sounds.Info with { Seconds = 20 * 60 };
            Verb(w, boss, "play_web_sound");
            Submit(w, boss, "TextInputModal", UiValue.Of("https://example.test/long"));
            Assert.False(Prompted(boss), Open(boss));
            Assert.True(Heard(chat, "does not fetch a sound over"));
            sounds.Info = sounds.Info with { Seconds = 0 };
            Verb(w, boss, "play_web_sound");
            Submit(w, boss, "TextInputModal", UiValue.Of("https://example.test/stream"));
            Assert.True(Heard(chat, "no length"));
            Assert.Equal(0, sounds.Downloads);

            // over ten minutes: tg asks first, and a No stops there
            sounds.Info = sounds.Info with { Seconds = 12 * 60 };
            Verb(w, boss, "play_web_sound");
            Submit(w, boss, "TextInputModal", UiValue.Of("https://example.test/twelve"));
            Choose(w, boss, "No");
            Assert.False(Prompted(boss), Open(boss));
            Assert.Equal(0, sounds.Downloads);

            // a failed lookup shows yt-dlp's text escaped, a failed download as well
            sounds.Info = sounds.Info with { Seconds = 100 };
            sounds.LookupError = "ERROR: <script>x</script> unsupported";
            Verb(w, boss, "play_web_sound");
            Submit(w, boss, "TextInputModal", UiValue.Of("https://example.test/gone"));
            Assert.True(Heard(chat, "yt-dlp URL retrieval FAILED"));
            Assert.True(Heard(chat, "&lt;script&gt;x&lt;/script&gt;"));
            Assert.DoesNotContain(chat, t => t.Html != null && t.Html.Contains("<script>", StringComparison.Ordinal));
            sounds.LookupError = null;
            sounds.DownloadError = "ERROR: no space";
            PlayThrough(w, boss, "https://example.test/ok");
            Assert.True(Heard(chat, "yt-dlp download FAILED"));
            Assert.True(Heard(chat, "ERROR: no space"));
            Assert.Empty(Sounds(boss));
            Assert.Empty(Sounds(pleb));
            Assert.Equal(0, In(w, () => (int)Dm.num(GLOB.web_sound_cooldown))); // nothing played: no cooldown
        }
    }

    [Fact]
    public void A_page_that_is_not_http_is_not_linked_and_a_title_with_markup_is_text()
    {
        var (w, sounds, boss, pleb) = Start();
        using (w)
        {
            sounds.Info = sounds.Info with { WebpageUrl = "javascript:alert(1)", Title = "<img src=x onerror=y>" };
            var chat = Listen(pleb);
            PlayThrough(w, boss, "https://example.test/a");
            Assert.True(Heard(chat, "Now Playing"));
            Assert.DoesNotContain(chat, t => t.Html != null && t.Html.Contains("javascript:", StringComparison.Ordinal));
            Assert.DoesNotContain(chat, t => t.Html != null && t.Html.Contains("<img", StringComparison.Ordinal));
            Assert.True(Heard(chat, "&lt;img src=x onerror=y&gt;"));
        }
    }

    [Fact]
    public void Play_internet_sound_is_refused_without_the_sound_right_and_after_a_deadmin_during_a_prompt()
    {
        var (w, sounds, boss, pleb) = Start(more: new[] { "Mod", "Dbg" });
        using (w)
        {
            RealHeadlessWorld.Player mod = w.Players.Single(p => p.Name == "Mod");
            RealHeadlessWorld.Player dbg = w.Players.Single(p => p.Name == "Dbg");

            // an admin without R_SOUND is given no prompt, and a link or a request act that names the sound is refused
            foreach (RealHeadlessWorld.Player p in new[] { mod, dbg })
            {
                Verb(w, p, "play_web_sound");
                Assert.False(Prompted(p), p.Name + ": " + Open(p));
            }
            foreach (string who in new[] { "mod", "pleb" })
            {
                Do(w, () => ClientSeam.Topic((client)GLOB.directory[who], "byond://?_src_=holder;admin_token=" + Dm.str(GLOB.href_token) + ";play_internet=https%3A%2F%2Fexample.test%2Fa;credit="));
                w.Run(Second);
            }
            Assert.Empty(sounds.Begun);

            // the sound admin deadmined during the prompts plays nothing: the lookup was made, the download is not
            Verb(w, boss, "play_web_sound");
            Submit(w, boss, "TextInputModal", UiValue.Of("https://example.test/a"));
            w.Run(Second);
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Choose(w, boss, "Yes");
            Choose(w, boss, "Yes");
            w.Run(Second);
            Assert.Equal(0, sounds.Downloads);
            Assert.Empty(Sounds(boss));
            Assert.Empty(Sounds(pleb));
        }
    }

    [Fact]
    public void A_players_request_reaches_the_requests_manager_and_an_admin_plays_it_from_the_chat_link_or_the_window()
    {
        var (w, sounds, boss, pleb) = Start();
        using (w)
        {
            var bossChat = Listen(boss);
            var plebChat = Listen(pleb);

            // an address that is not on the allowed list is refused before any admin hears of it
            Do(w, () => ((mob)w.MobOf(pleb)).request_internet_sound());
            w.Run(Second);
            Submit(w, pleb, "TextInputModal", UiValue.Of("https://evil.test/watch?v=1"));
            Assert.False(Prompted(pleb), Open(pleb));
            Assert.True(Heard(plebChat, "Invalid URL"));
            Assert.Equal(0, In(w, () => (int)Dm.num(Dm.length(GLOB.requests.requests_by_id))));

            // a site's name inside the address, after an internal host, is no site: the patterns hold from the start of the address
            foreach (string fake in new[] { "http://169.254.169.254/latest/meta-data?youtube.com/watch?v=1", "http://127.0.0.1/?x=youtu.be/", "https://youtube.com.evil.test/watch?v=1", "https://evil-youtu.be/x", "https://evil.test/@youtu.be/x" })
            {
                Do(w, () => ((mob)w.MobOf(pleb)).request_internet_sound());
                w.Run(Second);
                Submit(w, pleb, "TextInputModal", UiValue.Of(fake));
                Assert.False(Prompted(pleb), fake);
            }
            Assert.Equal(0, In(w, () => (int)Dm.num(Dm.length(GLOB.requests.requests_by_id))));

            Do(w, () => ((mob)w.MobOf(pleb)).request_internet_sound());
            w.Run(Second);
            Submit(w, pleb, "TextInputModal", UiValue.Of("https://youtu.be/abc123"));
            Choose(w, pleb, "Yes");
            w.Run(Second);
            Assert.True(Heard(plebChat, "You requested"));
            Assert.True(Heard(bossChat, "Internet sound requested"));
            Assert.True(Heard(bossChat, "https://youtu.be/abc123"));
            Assert.Equal(1, In(w, () => (int)Dm.num(Dm.length(GLOB.requests.requests_by_id))));
            Assert.Equal("request_internet_sound", In(w, () => Dm.str(((datum_request)GLOB.requests.requests_by_id[1]).req_type)));

            // the PLAY link of the admins' line plays it, crediting the player who asked
            string play = Href(bossChat, "play_internet=");
            Assert.NotNull(play);
            Assert.True(boss.Session.Topic(play));
            w.Run(Second);
            Choose(w, boss, "Yes");
            Choose(w, boss, "No");
            w.Run(Second);
            Assert.Equal((true, "https://youtu.be/abc123"), sounds.Begun[^1]);
            Assert.Single(Sounds(pleb));
            Assert.True(Heard(plebChat, "pleb requested this track."));

            // the Requests Manager's PLAY act plays it the same way; a request that is not an http address is refused
            Verb(w, boss, "requests");
            UiWindowState window = Window(boss, "RequestManager");
            Assert.NotNull(window);
            int id = In(w, () => (int)((datum_request)GLOB.requests.requests_by_id[1]).id);
            Act(w, boss, window, "play", ("id", UiValue.Of(id)));
            w.Run(Second);
            Choose(w, boss, "Yes");
            Choose(w, boss, "Yes");
            w.Run(Second);
            Assert.Equal(2, sounds.Begun.Count(b => b.Download));
            Assert.Single(Sounds(pleb));

            Do(w, () => GLOB.requests.music_request((client)GLOB.directory["pleb"], "ftp://example.test/a"));
            window = Window(boss, "RequestManager");
            int forged = In(w, () => (int)((datum_request)GLOB.requests.requests_by_id[2]).id);
            int before = sounds.Begun.Count;
            Act(w, boss, window, "play", ("id", UiValue.Of(forged)));
            Assert.Equal(before, sounds.Begun.Count);
            Assert.True(Heard(bossChat, "not a valid URL"));
        }
    }

    // ---- the file prompt and the jukebox ----

    private static byte[] Ogg(double seconds = 2, int bytes = 0) => OggFixture.Make(seconds, bytes);

    // the admin runs the upload verb and the client answers its prompt with the file
    private static FilePromptMessage Upload(RealHeadlessWorld w, RealHeadlessWorld.Player admin, string name, byte[] bytes, int maxBytes = Limits.MaxPickedFileBytes)
    {
        FilePrompts(admin);
        Verb(w, admin, "upload_jukebox_music");
        FilePromptMessage prompt = Assert.Single(FilePrompts(admin));
        admin.Client.SendFile(prompt.Id, name, bytes, maxBytes);
        w.Run(Second);
        return prompt;
    }

    [Fact]
    public void An_upload_and_a_folder_the_server_started_with_replay_to_the_same_state()
    {
        // a track the folder held before the round: a replay has no folder, so what the world read of it is given back from the log
        Directory.CreateDirectory(Path.Combine(_folder, "jukebox_music", "sounds"));
        File.WriteAllBytes(Path.Combine(_folder, "jukebox_music", "sounds", "Old+3.ogg"), Ogg(seconds: 3, bytes: 20_000));
        _hashEvery = 10;
        CommandLog log;
        ulong hash;
        long end, at;
        List<string> liveHashes;
        var (w, _, boss, _) = Start();
        using (w)
        {
            at = w.Host.Tick + 3;
            AddJukebox(w.World, at, () => w.Host.AvatarOf("Boss"));
            w.Run(Second);
            Upload(w, boss, "New+5.ogg", Ogg(seconds: 4, bytes: 30_000));
            Assert.Equal(new[] { "New+5.ogg", "Old+3.ogg" }, Stored(w));
            w.Host.RequestStop();
            for (int i = 0; i < 10 && !w.Host.Finished; i++)
                w.Run(1);
            Assert.True(w.Host.Finished);
            (hash, end) = (w.Host.FinalHash, w.Host.Tick);
            liveHashes = Hashes(w.Out.ToString());
            log = CommandLog.Parse(w.Host.Log.ToText(), out string error);
            Assert.Null(error);
        }

        // the answer is a command of the log, with the file's bytes
        QueuedCommand answer = Assert.Single(log.Commands, c => c.Kind == CommandKind.FileAnswer);
        Assert.Equal("New+5.ogg", answer.Text);
        Assert.True(answer.FileBytes is { Length: > 1000 });

        var output = new StringWriter();
        using var replay = new ServerHost(log.ReplayConfig(Config()), replay: log, output: output, strictNotTranslated: false);
        SoundLengths.Install(replay.World, RigSoundLengths.Lengths); // the live world's table (RealHeadlessWorld)
        AddJukebox(replay.World, at, () => replay.AvatarOf("Boss"));
        RunResult result = replay.Run(FastForwardPacer.Instance);
        Assert.Equal(end, result.Tick);
        List<string> replayHashes = Hashes(output.ToString());
        for (int i = 0; i < Math.Min(liveHashes.Count, replayHashes.Count); i++)
            Assert.True(liveHashes[i] == replayHashes[i], "the first difference: live " + liveHashes[i] + " | replay " + replayHashes[i]);
        Assert.Equal(hash, result.FinalHash);
    }

    private static List<string> Hashes(string output) => output.Split((char)10).Where(l => l.StartsWith("hash tick=", StringComparison.Ordinal)).Select(l => l.Trim()).ToList();

    // a jukebox next to the avatar at tick `at`, live and in the replay alike (a world phase), so that the tracks of the folder are in the world's state
    private static void AddJukebox(World world, long at, Func<long> avatar) => world.AddPhase("test jukebox", w =>
    {
        if (w.Tick == at && w.Objects.TryGet(avatar(), out object o) && o is mob who)
            Dm.@new<obj_machinery_jukebox>(get_turf(who));
    });

    private static string[] Stored(RealHeadlessWorld w) => In(w, () => Dm.each<string>(Dm.flist(JukeboxFolder)).ToArray());

    [Fact]
    public void A_valid_ogg_picked_by_the_admin_is_kept_listed_and_played_by_the_jukebox()
    {
        var (w, _, boss, _) = Start();
        using (w)
        {
            obj_machinery_jukebox jukebox = In(w, () => Dm.@new<obj_machinery_jukebox>(get_turf(w.MobOf(boss))));
            w.Run(Second);
            var chat = Listen(boss);

            byte[] ogg = Ogg(seconds: 3, bytes: 90_000);
            FilePromptMessage prompt = Upload(w, boss, "Space Song+5.ogg", ogg);
            Assert.Equal(".ogg", prompt.Filter);
            Assert.Equal(Limits.MaxPickedFileBytes, prompt.MaxBytes);
            Assert.Equal(new[] { "Space Song+5.ogg" }, Stored(w));
            Assert.Equal(ogg, File.ReadAllBytes(Path.Combine(_folder, "jukebox_music", "sounds", "Space Song+5.ogg")));
            Assert.True(Heard(chat, "Successfully uploaded Space Song+5.ogg"));

            // the jukebox's tracks were refreshed: the new one is among them, with the length read from the file
            datum_track track = In(w, () => jukebox.music_player.songs["Space Song"] as datum_track);
            Assert.NotNull(track);
            Assert.Equal(30, In(w, () => track.song_length), 0.5);

            // Browse lists it; Play sends it to the admin as an internet sound; Delete removes it and the jukebox's track
            Sounds(boss);
            Verb(w, boss, "browse_jukebox_music");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Space Song+5.ogg"));
            Choose(w, boss, "Play");
            w.Run(Second);
            InternetSoundMessage played = Assert.Single(Sounds(boss));
            Assert.Equal(ogg, played.Track);
            Verb(w, boss, "browse_jukebox_music");
            Submit(w, boss, "ListInputWindow", UiValue.Of("Space Song+5.ogg"));
            Choose(w, boss, "Delete");
            w.Run(Second);
            Assert.Empty(Stored(w));
            Assert.False(File.Exists(Path.Combine(_folder, "jukebox_music", "sounds", "Space Song+5.ogg")));
            Assert.Null(In(w, () => jukebox.music_player.songs["Space Song"]));
            Assert.True(Heard(chat, "deleted Space Song+5.ogg from the jukebox"));

            // nothing to browse now
            Verb(w, boss, "browse_jukebox_music");
            Assert.True(Heard(chat, "No uploaded tracks found"));
            Assert.False(Prompted(boss), Open(boss));
        }
    }

    [Fact]
    public void A_file_that_is_not_ogg_vorbis_or_has_a_name_that_could_escape_the_folder_is_not_kept()
    {
        var (w, _, boss, _) = Start();
        using (w)
        {
            // an .ogg name over bytes that are a program, a text, an Ogg stream of another codec and an empty file
            byte[] opus = Ogg();
            "OpusHead"u8.CopyTo(opus.AsSpan(28));
            foreach (byte[] bytes in new[] { "MZ this is not music"u8.ToArray(), new byte[5000], opus })
            {
                Upload(w, boss, "fake.ogg", bytes);
                Choose(w, boss, "Ok");
                Assert.Empty(Stored(w));
            }
            Upload(w, boss, "empty.ogg", Array.Empty<byte>());
            Assert.False(Prompted(boss), Open(boss));
            Assert.Empty(Stored(w));

            // not an .ogg name
            Upload(w, boss, "song.mp3", Ogg());
            Choose(w, boss, "Ok");
            Assert.Empty(Stored(w));

            // a name with a path in it is refused by the server before the world sees the file; the one that survives tg's sanitizing as a name
            // without its extension is refused by the verb
            foreach (string name in new[] { "../evil.ogg", "..\\evil.ogg", "dir/evil.ogg", "C:evil.ogg", "a|b.ogg", "..", "a\nb.ogg" })
            {
                Upload(w, boss, name, Ogg());
                Assert.False(Prompted(boss), name + ": " + Open(boss));
                Assert.Empty(Stored(w));
            }
            // tg's SANITIZE_FILENAME takes ".." out of a name: one that is no .ogg without them is refused, one that stays an .ogg is kept as sanitized
            Upload(w, boss, "x..ogg", Ogg());
            Choose(w, boss, "Yes"); // no beat
            Choose(w, boss, "Ok"); // not a name any more
            Upload(w, boss, "evil+1+2.ogg", Ogg());
            Choose(w, boss, "Ok"); // too many beats in the title
            Assert.Empty(Stored(w));
            Assert.False(Directory.EnumerateFiles(_folder, "x*", SearchOption.AllDirectories).Any());
            Upload(w, boss, "evil..+1.ogg", Ogg());
            Assert.Equal(new[] { "evil+1.ogg" }, Stored(w));
            Assert.Equal(new[] { "evil+1.ogg" }, Directory.EnumerateFiles(Path.Combine(_folder, "jukebox_music", "sounds")).Select(Path.GetFileName).ToArray());
            Assert.False(File.Exists(Path.Combine(_folder, "evil+1.ogg")));

            // a title with no beat asks first, and a No keeps nothing
            Upload(w, boss, "NoBeat.ogg", Ogg());
            Choose(w, boss, "No");
            Assert.Equal(new[] { "evil+1.ogg" }, Stored(w));
            Upload(w, boss, "NoBeat.ogg", Ogg());
            Choose(w, boss, "Yes");
            Assert.Equal(new[] { "NoBeat.ogg", "evil+1.ogg" }, Stored(w));
        }
    }

    // asks the client for a file as a translated verb does, and notes what the proc got
    private sealed class Asked
    {
        public bool Done;
        public DmUploadedFile File;
    }

    private static async DmTask AskInto(client c, int maxBytes, Asked into)
    {
        into.File = await FilePromptSeam.Ask(c, "Pick a file", "Test file", ".ogg", maxBytes);
        into.Done = true;
    }

    private static Asked Ask(RealHeadlessWorld w, string ckey, int maxBytes)
    {
        var asked = new Asked();
        Do(w, () => Waiting.Detach(AskInto((client)GLOB.directory[ckey], maxBytes, asked)));
        w.Run(Second / 2);
        return asked;
    }

    [Fact]
    public void A_file_over_the_prompts_cap_an_answer_with_no_prompt_and_a_second_prompt_are_refused()
    {
        var (w, _, boss, pleb) = Start();
        using (w)
        {
            var chat = Listen(pleb);
            Asked asked = Ask(w, "pleb", 10_000);
            FilePromptMessage prompt = Assert.Single(FilePrompts(pleb));
            Assert.Equal((".ogg", 10_000), (prompt.Filter, prompt.MaxBytes));
            Assert.False(asked.Done);

            // a second prompt on a client that has one open is refused and says so; no second dialog is sent
            Asked second = Ask(w, "pleb", 10_000);
            Assert.True(second.Done);
            Assert.Null(second.File);
            Assert.True(Heard(chat, "already have a file prompt open"));
            Assert.Empty(FilePrompts(pleb));

            // a file over the prompt's cap (the client is made to send it all) is refused before any byte is kept, and ends the prompt with no file
            pleb.Client.SendFile(prompt.Id, "big.ogg", Ogg(bytes: 20_000), Limits.MaxPickedFileBytes);
            w.Run(Second);
            Assert.True(asked.Done);
            Assert.Null(asked.File);
            Assert.Equal(1, w.Host.LiveSession("Pleb").Strikes);

            // an answer for another prompt is a forgery too, and leaves the prompt open
            asked = Ask(w, "pleb", 10_000);
            prompt = Assert.Single(FilePrompts(pleb));
            pleb.Client.SendFile(prompt.Id + 1, "other.ogg", Ogg(), Limits.MaxPickedFileBytes);
            w.Run(Second);
            Assert.False(asked.Done);
            Assert.Equal(2, w.Host.LiveSession("Pleb").Strikes);

            // the file within the cap is taken whole, with the name the client gave it
            byte[] ogg = Ogg(seconds: 1, bytes: 9_000);
            Assert.True(ogg.Length <= 10_000);
            pleb.Client.SendFile(prompt.Id, "Song.ogg", ogg, prompt.MaxBytes);
            w.Run(Second);
            Assert.True(asked.Done);
            Assert.Equal("Song.ogg", asked.File.Name);
            Assert.Equal(ogg, asked.File.Bytes);

            // the same prompt answered again has no prompt to answer: a strike too, and the file is the one it was
            w.Run(11 * Second); // the strikes of the window before are old now
            pleb.Client.SendFile(prompt.Id, "again.ogg", ogg, prompt.MaxBytes);
            w.Run(Second);
            Assert.Equal("Song.ogg", asked.File.Name);
            Assert.Equal(3, w.Host.LiveSession("Pleb").Strikes);
            Assert.True(w.Host.LiveSession("Pleb") != null, string.Join(";", w.Host.Sessions.Select(x => x.Ckey + ":" + x.State + ":" + x.CloseText)));
            Assert.Null(In(w, () => ((client)GLOB.directory["pleb"]).dm_file_prompt));
            // the world's own check of an answer with no prompt open
            Assert.NotNull(In(w, () => FilePromptSeam.Answer((client)GLOB.directory["pleb"], prompt.Id, "x.ogg", ogg)));

            // the client picks nothing: the proc gets none
            Asked cancelled = Ask(w, "pleb", 10_000);
            FilePromptMessage again = Assert.Single(FilePrompts(pleb));
            pleb.Client.SendFile(again.Id, null, null, again.MaxBytes);
            w.Run(Second);
            Assert.True(cancelled.Done);
            Assert.Null(cancelled.File);

            // a name with a path, a file over the cap: refused by the world's own check, and the prompt ends with no file
            foreach (string bad in new[] { "../x.ogg", "a/b.ogg", "a\\b.ogg", "a\0b.ogg", "..", "" })
            {
                Asked named = Ask(w, "pleb", 10_000);
                FilePromptMessage third = Assert.Single(FilePrompts(pleb));
                Assert.NotNull(In(w, () => FilePromptSeam.Answer((client)GLOB.directory["pleb"], third.Id, bad, ogg)));
                w.Run(Second);
                Assert.True(named.Done, bad);
                Assert.Null(named.File);
            }
            Asked big = Ask(w, "pleb", 10_000);
            FilePromptMessage last = Assert.Single(FilePrompts(pleb));
            Assert.NotNull(In(w, () => FilePromptSeam.Answer((client)GLOB.directory["pleb"], last.Id, "ok.ogg", new byte[10_001])));
            w.Run(Second);
            Assert.True(big.Done);
            Assert.Null(big.File);
            Asked fine = Ask(w, "pleb", 10_000);
            FilePromptMessage fineMessage = Assert.Single(FilePrompts(pleb));
            Assert.Null(In(w, () => FilePromptSeam.Answer((client)GLOB.directory["pleb"], fineMessage.Id, "ok.ogg", ogg)));
            w.Run(Second);
            Assert.Equal("ok.ogg", fine.File.Name);
        }
    }

    [Fact]
    public void A_prompt_nobody_answers_ends_with_no_file_and_the_late_answer_is_not_a_strike()
    {
        var (w, _, boss, pleb) = Start();
        using (w)
        {
            Asked asked = Ask(w, "pleb", 10_000);
            FilePromptMessage prompt = Assert.Single(FilePrompts(pleb));
            w.Run((int)(FilePromptSeam.TimeoutDeciseconds / 10 * Second) + 2 * Second);
            Assert.True(asked.Done);
            Assert.Null(asked.File);
            Assert.Null(In(w, () => ((client)GLOB.directory["pleb"]).dm_file_prompt));
            pleb.Client.SendFile(prompt.Id, "late.ogg", Ogg(bytes: 5_000), prompt.MaxBytes);
            w.Run(Second);
            Assert.Equal(0, w.Host.LiveSession("Pleb").Strikes);
        }
    }

    [Fact]
    public void The_uploads_are_refused_without_the_server_right_and_after_a_deadmin_during_the_prompt()
    {
        var (w, _, boss, pleb) = Start(more: new[] { "Snd", "Mod" });
        using (w)
        {
            RealHeadlessWorld.Player snd = w.Players.Single(p => p.Name == "Snd");
            RealHeadlessWorld.Player mod = w.Players.Single(p => p.Name == "Mod");
            foreach (RealHeadlessWorld.Player p in new[] { snd, mod, pleb })
            {
                FilePrompts(p);
                Verb(w, p, "upload_jukebox_music");
                Verb(w, p, "browse_jukebox_music");
                Assert.Empty(FilePrompts(p));
                Assert.False(Prompted(p), p.Name + ": " + Open(p));
            }
            // an answer nobody asked for is a forgery and changes nothing
            snd.Client.SendFile(1, "forged.ogg", Ogg(), Limits.MaxPickedFileBytes);
            w.Run(Second);
            Assert.Empty(Stored(w));

            // the Host starts the upload and is deadmined while its dialog is open
            FilePrompts(boss);
            Verb(w, boss, "upload_jukebox_music");
            FilePromptMessage prompt = Assert.Single(FilePrompts(boss));
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            boss.Client.SendFile(prompt.Id, "late+1.ogg", Ogg(), prompt.MaxBytes);
            w.Run(Second);
            Assert.Empty(Stored(w));

            // readmin, a track kept, and the Host deadmined while Browse's prompts are open: nothing is deleted
            Do(w, () => ((datum_admins)GLOB.deadmins["boss"]).activate()); // tg's readmin
            Upload(w, boss, "keep+1.ogg", Ogg());
            Assert.Equal(new[] { "keep+1.ogg" }, Stored(w));
            Verb(w, boss, "browse_jukebox_music");
            Submit(w, boss, "ListInputWindow", UiValue.Of("keep+1.ogg"));
            Do(w, () => ((client)GLOB.directory["boss"]).holder.deactivate());
            Choose(w, boss, "Delete");
            w.Run(Second);
            Assert.Equal(new[] { "keep+1.ogg" }, Stored(w));
        }
    }
    // ---- the Lua editor's file acts use the same prompt ----

    [Fact]
    public void The_lua_editors_file_acts_take_the_script_from_the_admins_file_and_nothing_after_a_deadmin()
    {
        Assert.True(DreamLuau.IsAvailable, "the Luau library is not built for this platform"); // as the Lua editor's own tests
        var (w, _, boss, pleb) = Start(more: new[] { "Dbg" });
        using (w)
        {
            RealHeadlessWorld.Player dbg = w.Players.Single(p => p.Name == "Dbg");
            var chat = Listen(boss);
            Verb(w, dbg, "lua_editor");
            UiWindowState editor = Window(dbg, "LuaEditor");
            Assert.NotNull(editor);
            Act(w, dbg, editor, "newState", ("name", UiValue.Of("files")));

            // Run File: the dialog, then the script of the file runs (the admins hear how many bytes of code)
            FilePrompts(dbg);
            Act(w, dbg, Window(dbg, "LuaEditor"), "runFile");
            FilePromptMessage prompt = Assert.Single(FilePrompts(dbg));
            Assert.Equal((LuaMegabyte, ""), (prompt.MaxBytes, prompt.Filter));
            dbg.Client.SendFile(prompt.Id, "script.lua", System.Text.Encoding.UTF8.GetBytes("return 7"), prompt.MaxBytes);
            w.Run(Second);
            Assert.True(Heard(chat, "executed 8 bytes of lua code"));

            // Run Code File: the same, with the file's text as the code
            Act(w, dbg, Window(dbg, "LuaEditor"), "runCodeFile");
            prompt = Assert.Single(FilePrompts(dbg));
            dbg.Client.SendFile(prompt.Id, "other.lua", System.Text.Encoding.UTF8.GetBytes("return 'abc'"), prompt.MaxBytes);
            w.Run(Second);
            Assert.True(Heard(chat, "executed 12 bytes of lua code"));

            // a dialog closed runs nothing, and an admin deadmined while it is open runs nothing
            int heard = chat.Count(t => t.Html != null && t.Html.Contains("executed", StringComparison.Ordinal));
            Act(w, dbg, Window(dbg, "LuaEditor"), "runFile");
            prompt = Assert.Single(FilePrompts(dbg));
            dbg.Client.SendFile(prompt.Id, null, null, prompt.MaxBytes);
            w.Run(Second);
            Act(w, dbg, Window(dbg, "LuaEditor"), "runFile");
            prompt = Assert.Single(FilePrompts(dbg));
            Do(w, () => ((client)GLOB.directory["dbg"]).holder.deactivate());
            dbg.Client.SendFile(prompt.Id, "late.lua", System.Text.Encoding.UTF8.GetBytes("return 1"), prompt.MaxBytes);
            w.Run(Second);
            Assert.Equal(heard, chat.Count(t => t.Html != null && t.Html.Contains("executed", StringComparison.Ordinal)));
        }
    }

    private const int LuaMegabyte = 1024 * 1024;
}
