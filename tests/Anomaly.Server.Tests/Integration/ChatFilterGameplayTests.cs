using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's message of the day and word filter through the real server, read from the host's config folder (motd.txt, word_filter.toml).
/// In the lobby a joining player reads the MOTD and reads it again with the MOTD verb. In the round (where the local players hold no
/// admin rank, which bypasses the filter) OOC refuses a word of the shared filter with tg's reason and lets an IC-only word through; a
/// player who ignores another (tg's Ignore verb) no longer reads his OOC until he unignores him; a said line with an IC word is refused
/// and never heard, a clean line is, and a custom emote with the word is refused too.
/// </summary>
public sealed class ChatFilterGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-chatfilter-" + Guid.NewGuid().ToString("N"));

    public ChatFilterGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "motd.txt"), "<!-- a note for the host -->\n<h1>Welcome to the filter test!</h1>");
        File.WriteAllText(Path.Combine(_folder, "word_filter.toml"),
            "[shared]\n\"blockedinshared\" = \"Not allowed anywhere.\"\n[ic]\n\"blockedinic\" = \"Not allowed IC.\"\n");
        // the players are not admins (an admin bypasses the filter, and tg's OOC ignores no admin): another name is the only admin
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config(ulong seed, bool lobby) => new()
    {
        Seed = seed, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = lobby,
    };

    // a player whose chat is heard from the connection on, so the login's lines are in it
    private static (RealHeadlessWorld.Player Player, List<string> Texts) Join(RealHeadlessWorld w, string name)
    {
        var client = new GameClient(w.Network.CreateClient(), "127.0.0.1", w.Server.Port, name);
        var texts = new List<string>();
        client.ServerTextReceived += t => texts.Add(t.Html ?? "");
        Assert.Equal(FeedPhase.Playing, w.Connect(client));
        return (w.Adopt(name, client), texts);
    }

    private static void Say(RealHeadlessWorld w, RealHeadlessWorld.Player p, string channel, string text)
    {
        p.Session.Say(new SayOut(SayTypes.Entry, channel, text, false));
        w.Run(Second);
    }

    private static int Count(List<string> texts, string part) => texts.Count(t => t.Contains(part, StringComparison.Ordinal));

    // answers the player's open list prompt (tgui_input_list's ListInputWindow) with its entry
    private static void Pick(RealHeadlessWorld w, RealHeadlessWorld.Player p, string entry)
    {
        UiWindowState window = p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "ListInputWindow");
        Assert.True(window != null, "no ListInputWindow (" + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + ")");
        Assert.True(p.Session.UiAct(window.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of(entry)))));
        w.Run(Second);
    }

    [Fact]
    public void A_player_ignores_and_unignores_another_on_OOC()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19112, TimeoutSteps = 4000 }, Config(19112, lobby: false), strict: false);
        (RealHeadlessWorld.Player alice, List<string> aliceTexts) = Join(w, "Alice");
        (RealHeadlessWorld.Player bob, List<string> bobTexts) = Join(w, "Bob");
        w.Run(4 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;

        Say(w, bob, SayChannels.Ooc, "well blockedinshared then");
        Assert.Equal(1, Count(bobTexts, "The word <b>blockedinshared</b> is prohibited: Not allowed anywhere."));
        Assert.Equal(0, Count(aliceTexts, "well blockedinshared then"));
        Say(w, bob, SayChannels.Ooc, "blockedinic is fine out of character");
        Assert.Equal(1, Count(aliceTexts, "blockedinic is fine out of character"));

        alice.Session.RunVerb("unignore"); // tg's Unignore verb with nobody ignored
        w.Run(Second);
        Assert.Equal(1, Count(aliceTexts, "You haven't ignored any players!"));

        alice.Session.RunVerb("ignore"); // tg's Ignore verb: the other players in a list
        w.Run(Second);
        Pick(w, alice, "Bob");
        Assert.Equal(1, Count(aliceTexts, "You are now ignoring Bob on the OOC channel."));

        Say(w, bob, SayChannels.Ooc, "can anyone hear me");
        Assert.Equal(1, Count(bobTexts, "can anyone hear me"));
        Assert.Equal(0, Count(aliceTexts, "can anyone hear me"));

        alice.Session.RunVerb("unignore");
        w.Run(Second);
        Pick(w, alice, "Bob");
        Assert.Equal(1, Count(aliceTexts, "You are no longer ignoring Bob on the OOC channel."));
        Say(w, bob, SayChannels.Ooc, "hello again");
        Assert.Equal(1, Count(aliceTexts, "hello again"));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_lobby_shows_the_MOTD()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19110, TimeoutSteps = 4000 }, Config(19110, lobby: true), strict: false);
        (RealHeadlessWorld.Player alice, List<string> aliceTexts) = Join(w, "Alice");
        (RealHeadlessWorld.Player bob, List<string> bobTexts) = Join(w, "Bob");
        w.Run(4 * Second); // tgui_say.initialize sleeps 3 s, then sends the window's props
        int bootRuntimes = w.World.RuntimeErrorCount;

        Assert.Equal(1, Count(bobTexts, "<div class=\"motd\"><!-- a note for the host -->\n<h1>Welcome to the filter test!</h1><br></div>"));
        bob.Session.RunVerb("motd"); // tg's MOTD verb, by its command name
        w.Run(Second);
        Assert.Equal(2, Count(bobTexts, "Welcome to the filter test!"));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void In_the_round_a_said_line_or_an_emote_with_an_IC_word_is_refused()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19111, TimeoutSteps = 4000 }, Config(19111, lobby: false), strict: false);
        (RealHeadlessWorld.Player alice, List<string> aliceTexts) = Join(w, "Alice");
        (RealHeadlessWorld.Player bob, List<string> bobTexts) = Join(w, "Bob");
        w.Run(4 * Second);
        using (w.World.Enter()) // within earshot
            Anomaly.Core.Kernel.Waiting.NoSleep(w.MobOf(alice).forceMove(Builtins.get_step(w.MobOf(bob), Anomaly.Core.DmShim.Dm.EAST)));
        w.Run(Second);
        int bootRuntimes = w.World.RuntimeErrorCount;

        Say(w, bob, SayChannels.Say, "you are blockedinic");
        Assert.Equal(1, Count(bobTexts, "That message contained a word prohibited in IC chat!"));
        Assert.Equal(1, Count(bobTexts, "The word <b>blockedinic</b> is prohibited: Not allowed IC."));
        Assert.Equal(0, Count(aliceTexts, "you are blockedinic"));

        Say(w, bob, SayChannels.Say, "hello there");
        Assert.Equal(1, Count(aliceTexts, "Hello there")); // tg capitalizes a said line

        Say(w, bob, SayChannels.Me, "dances blockedinic");
        Assert.Equal(1, Count(bobTexts, "That emote contained a word prohibited in IC emotes!"));
        Assert.Equal(0, Count(aliceTexts, "dances blockedinic"));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
