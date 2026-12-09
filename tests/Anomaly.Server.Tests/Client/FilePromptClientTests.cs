using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Integration;

namespace Anomaly.Server.Tests.Client;

/// <summary>
/// The client's side of the file prompt and of the internet sound (protocol 107, the part that needs no Godot): the prompt reaches the client's
/// queue, a file that fits is sent in parts, a file over the prompt's cap or an empty one is answered with the refusal instead of being sent, a
/// refusal ends the prompt without a strike, and an internet sound is queued for the sound player.
/// </summary>
public sealed class FilePromptClientTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "anomaly-fileprompt-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { System.IO.Directory.Delete(_folder, recursive: true); }
        catch (System.IO.IOException) { }
        catch (UnauthorizedAccessException) { }
    }


    private sealed class Asked
    {
        public bool Done;
        public DmUploadedFile File;
    }

    private static async DmTask AskInto(client c, int maxBytes, Asked into)
    {
        into.File = await FilePromptSeam.Ask(c, "Pick a file", "Test file", ".ogg,.txt", maxBytes);
        into.Done = true;
    }

    private static Asked Ask(RealHeadlessWorld w, int maxBytes)
    {
        var asked = new Asked();
        using (w.World.Enter())
            Waiting.Detach(AskInto((client)GLOB_.Directory("pleb"), maxBytes, asked));
        w.Run(Second / 2);
        return asked;
    }

    private static class GLOB_
    {
        public static object Directory(string ckey) => Anomaly.Core.Tg.GlobalProcs.GLOB.directory[ckey];
    }

    private ServerConfig Config() => new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        ConfigFile = System.IO.Path.Combine(_folder, "server.txt"), // the jukebox's folder is the config folder's
    };

    [Fact]
    public void A_prompt_reaches_the_client_and_a_file_that_fits_goes_back_in_parts()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        Assert.False(pleb.Client.TryTakeFilePrompt(out _));

        Asked asked = Ask(w, 20_000);
        Assert.True(pleb.Client.TryTakeFilePrompt(out FilePromptMessage prompt));
        Assert.Equal(("Test file", ".ogg,.txt", 20_000), (prompt.Title, prompt.Filter, prompt.MaxBytes));
        Assert.Equal(1, pleb.Client.FilePromptsReceived);
        Assert.False(pleb.Client.TryTakeFilePrompt(out _));

        byte[] file = new byte[10_000];
        new Random(3).NextBytes(file);
        pleb.Client.SendFile(prompt.Id, "notes.txt", file, prompt.MaxBytes);
        w.Run(Second);
        Assert.True(asked.Done);
        Assert.Equal("notes.txt", asked.File.Name);
        Assert.Equal(file, asked.File.Bytes);
        Assert.Equal(1, w.Host.LiveSession("Pleb").FilesTaken);
    }

    [Fact]
    public void A_file_over_the_prompts_cap_an_empty_one_and_a_closed_dialog_are_answered_with_the_refusal_and_no_strike()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);

        foreach ((string name, byte[] bytes) in new (string, byte[])[] { ("big.ogg", new byte[10_001]), ("empty.ogg", Array.Empty<byte>()), (null, null), ("", new byte[10]) })
        {
            Asked asked = Ask(w, 10_000);
            Assert.True(pleb.Client.TryTakeFilePrompt(out FilePromptMessage prompt));
            pleb.Client.SendFile(prompt.Id, name, bytes, prompt.MaxBytes);
            w.Run(Second);
            Assert.True(asked.Done, name);
            Assert.Null(asked.File);
        }

        Assert.Equal(0, w.Host.LiveSession("Pleb").Strikes);
        Assert.Equal(0, w.Host.LiveSession("Pleb").FilesTaken);
    }

    [Fact]
    public void An_internet_sound_the_server_sends_waits_in_the_clients_queue_in_order()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        byte[] ogg = OggFixture.Make();
        using (w.World.Enter())
        {
            var c = (client)GLOB_.Directory("pleb");
            c.stop_music();
            c.play_file_music("config/jukebox_music/sounds/none.ogg", 80); // a file the world does not hold is not sent
        }
        w.Run(Second);
        Assert.True(pleb.Client.TryTakeInternetSound(out InternetSoundMessage stop));
        Assert.Equal(InternetSoundKind.Stop, stop.Kind);
        Assert.False(pleb.Client.TryTakeInternetSound(out _));
        Assert.Equal(1, pleb.Client.InternetSoundsReceived);

        // a file of the world's files that is not an Ogg Vorbis file is not sent either; one that is, is
        using (w.World.Enter())
        {
            DmWorldState.Current.Files.WriteBytes("config/jukebox_music/sounds/text.ogg", "this is no sound"u8.ToArray());
            DmWorldState.Current.Files.WriteBytes("config/jukebox_music/sounds/real.ogg", ogg);
            var c = (client)GLOB_.Directory("pleb");
            c.play_file_music("config/jukebox_music/sounds/text.ogg", 80);
            c.play_file_music("config/jukebox_music/sounds/real.ogg", 80);
        }
        w.Run(Second);
        Assert.True(pleb.Client.TryTakeInternetSound(out InternetSoundMessage play));
        Assert.Equal((InternetSoundKind.Play, (byte)80), (play.Kind, play.Volume));
        Assert.Equal(ogg, play.Track);
        Assert.False(pleb.Client.TryTakeInternetSound(out _));

        // the stop and the track went on the media channel, not behind the deltas of the state channel
        var counters = (Anomaly.Net.IChannelCounters)w.Host.LiveSession("Pleb").Connection;
        Assert.Equal(2, counters.MessagesSentOn(Anomaly.Net.Channel.Media));
        Assert.True(counters.BytesSentOn(Anomaly.Net.Channel.Media) > ogg.Length);
    }

    [Fact]
    public void A_stop_clears_the_internet_sounds_waiting_and_is_never_dropped()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        byte[] ogg = OggFixture.Make();
        for (int i = 0; i < 6; i++)
        {
            using (w.World.Enter())
            {
                DmWorldState.Current.Files.WriteBytes("config/jukebox_music/sounds/t" + i + ".ogg", ogg);
                ((client)GLOB_.Directory("pleb")).play_file_music("config/jukebox_music/sounds/t" + i + ".ogg", 50);
            }
            w.Run(Second / 2);
        }
        using (w.World.Enter())
            ((client)GLOB_.Directory("pleb")).stop_music();
        w.Run(Second);
        Assert.True(pleb.Client.TryTakeInternetSound(out InternetSoundMessage stop));
        Assert.Equal(InternetSoundKind.Stop, stop.Kind);
        Assert.False(pleb.Client.TryTakeInternetSound(out _));
    }

    [Theory]
    [InlineData("Song+5.ogg", true)]
    [InlineData("CON.ogg", false)]
    [InlineData("nul.ogg", false)]
    [InlineData("NUL", false)]
    [InlineData("Com1.ogg", false)]
    [InlineData("lpt9.txt", false)]
    [InlineData("aux .ogg", false)]
    [InlineData("track.ogg.", false)]
    [InlineData("track.ogg ", false)]
    [InlineData("com10.ogg", true)]
    [InlineData("console.ogg", true)]
    public void Windows_device_names_are_not_plain_names_on_any_system(string name, bool plain)
        => Assert.Equal(plain, FilePromptSeam.PlainName(name));

    [Fact]
    public void A_title_over_the_wire_cap_is_cut_by_bytes_and_not_inside_a_surrogate_pair()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player pleb = w.Join("Pleb");
        w.Run(4 * Second);
        // 64 characters of this are 150 bytes, and the 64th character cuts the emoji in two
        string title = new string('€', 42) + "😀" + new string('x', 30);
        var asked = new Asked();
        using (w.World.Enter())
            Waiting.Detach(AskTitled((client)GLOB_.Directory("pleb"), title, asked));
        w.Run(Second);
        Assert.True(pleb.Client.TryTakeFilePrompt(out FilePromptMessage prompt));
        Assert.Equal(new string('€', 42), prompt.Title);
    }

    private static async DmTask AskTitled(client c, string title, Asked into)
    {
        into.File = await FilePromptSeam.Ask(c, "Pick a file", title, ".ogg");
        into.Done = true;
    }
}
