using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's round logs through the real server: with a logs folder, a player's speech and OOC go into the round's game log on disk
/// (tg's data/logs/DATE/round-N/game.log, log_holder with tg's LOG_SAY and LOG_OOC); without one tg's logging flags stay off.
/// </summary>
public sealed class RoundLogGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-logs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { File.Delete(_folder); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static ServerConfig Config(string logs, bool devCommands = false) => new()
    {
        Seed = 9, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = devCommands, LogsFolder = logs,
    };

    private static int Warnings(RealHeadlessWorld w) => w.Out.ToString().Split('\n').Count(l => l.TrimEnd('\r') == ServerHost.NoLogsWarning);

    private static void Talk(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        w.Run(Second);
        p.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "The engine is on fire", false));
        p.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "brb"));
        w.Run(2 * Second);
    }

    [Fact]
    public void A_players_speech_and_ooc_are_written_to_the_rounds_game_log_on_disk()
    {
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            Talk(w, w.Join("Alice"));
            Assert.Equal(0, w.World.RuntimeErrorCount);
            Assert.DoesNotContain(ServerHost.NoLogsWarning, w.Out.ToString(), StringComparison.Ordinal);
        }
        string game = Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories));
        Assert.Matches(@"[\\/]round-[^\\/]+[\\/]game\.log$", game);
        string[] lines = File.ReadAllLines(game);
        Assert.Contains(lines, l => l.Contains("SAY: ", StringComparison.Ordinal) && l.Contains("Alice", StringComparison.Ordinal)
            && l.Contains("\"The engine is on fire\"", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("OOC: ", StringComparison.Ordinal) && l.Contains("Alice", StringComparison.Ordinal)
            && l.Contains("\"brb\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Restarting_a_host_with_an_in_memory_database_keeps_both_rounds_logs()
    {
        foreach (string message in new[] { "First shift", "Second shift" })
        {
            using var w = new RealHeadlessWorld(config: Config(_folder));
            var player = w.Join("Alice");
            w.Run(Second);
            player.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, message, false));
            w.Run(Second);
        }
        string[] logs = Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();
        Assert.Equal(2, logs.Length);
        Assert.Single(logs, log => log.Contains("First shift") && !log.Contains("Second shift"));
        Assert.Single(logs, log => log.Contains("Second shift") && !log.Contains("First shift"));
    }

    [Fact]
    public void A_line_break_in_speech_cannot_forge_a_second_entry()
    {
        const string fake = "[2026-01-01 00:00:00.000] OOC: Admin/(Admin): \"forged\"";
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            w.Run(Second);
            alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "hello\n" + fake, false));
            w.Run(2 * Second);
        }
        string[] lines = File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories))).Split('\n');
        Assert.Single(lines, l => l.Contains("SAY: ", StringComparison.Ordinal) && l.Contains("hello#[2026-01-01", StringComparison.Ordinal)); // tg's sanitize: \n is #
        Assert.DoesNotContain(lines, l => l.StartsWith("[2026-01-01", StringComparison.Ordinal));
    }

    [Fact]
    public void The_next_round_starts_with_the_warning_again()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9, TimeoutSteps = 4000 }, Config(null, devCommands: true), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(10);
        alice.Session.DevCommand("reboot now");
        for (int i = 0; i < 2000 && !(w.Host.Restarts == 1 && !w.Host.BuildingNextWorld); i++)
            w.Run(1);
        Assert.Equal(1, w.Host.Restarts);
        Assert.Equal(2, Warnings(w));
    }

    [Fact]
    public void A_say_cut_short_by_a_hit_is_in_the_speech_indicator_log()
    {
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            var me = (mob_living_carbon_human)w.MobOf(alice);
            w.Run(Second);
            alice.Session.Say(new SayOut(SayTypes.Open, SayChannels.Say, null, false));
            w.Run(2);
            using (w.World.Enter())
                me.force_say(); // tg's force_say, as a hit while typing calls it
            w.Run(Second);
            Assert.Equal(0, w.World.RuntimeErrorCount);
        }
        string log = File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "speech-indiciator.log", SearchOption.AllDirectories)));
        Assert.Contains("Alice", log, StringComparison.Ordinal);
        Assert.Contains("FORCED to stop typing, indicators enabled.", log, StringComparison.Ordinal);
    }

    private static int Failures(RealHeadlessWorld w) => w.Out.ToString().Split('\n').Count(l => l.StartsWith(ServerHost.LogsFailedWarning, StringComparison.Ordinal));

    private static bool Heard(List<ServerText> chat, string words) => chat.Any(t => t.Html.Contains(words, StringComparison.Ordinal));

    [Fact]
    public void A_round_whose_logs_folder_cannot_be_made_says_so_once_and_its_players_still_speak()
    {
        File.WriteAllText(_folder, ""); // a file where the folder should be: no directory can be made under it
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 9, TimeoutSteps = 4000 }, Config(_folder, devCommands: true), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var chat = new List<ServerText>();
        alice.Client.ServerTextReceived += chat.Add;
        w.Run(Second);
        Assert.Equal(1, Failures(w)); // the round's start: tg's log files' headers
        alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "Can anyone hear me", false));
        w.Run(2 * Second);
        Assert.True(Heard(chat, "Can anyone hear me"), "the line was lost with its log write");
        Assert.Equal(1, Failures(w));
        Assert.Equal(0, w.World.RuntimeErrorCount);

        alice.Session.DevCommand("reboot now");
        for (int i = 0; i < 2000 && !(w.Host.Restarts == 1 && !w.Host.BuildingNextWorld); i++)
            w.Run(1);
        Assert.Equal(1, w.Host.Restarts);
        Assert.Equal(2, Failures(w)); // once more for the next round
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_log_file_deleted_mid_round_is_rebuilt_by_tgs_recovery_and_the_line_is_logged()
    {
        string game;
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            var chat = new List<ServerText>();
            alice.Client.ServerTextReceived += chat.Add;
            w.Run(Second);
            game = Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories));
            File.Delete(game); // the folder still works: tg's file recovery writes the header again (log_entry.dm:98-111)
            alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "After the cleanup", false));
            w.Run(2 * Second);
            Assert.True(Heard(chat, "After the cleanup"), "the line was lost");
            Assert.Equal(0, Failures(w));
            Assert.Equal(0, w.World.RuntimeErrorCount);
        }
        string log = File.ReadAllText(game);
        Assert.Contains("Starting up round ID", log, StringComparison.Ordinal);
        Assert.Contains("\"After the cleanup\"", log, StringComparison.Ordinal);
    }

    [Fact]
    public void A_log_write_refused_mid_round_is_dropped_and_the_line_is_still_spoken()
    {
        using var w = new RealHeadlessWorld(config: Config(_folder));
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var chat = new List<ServerText>();
        alice.Client.ServerTextReceived += chat.Add;
        w.Run(Second);
        Assert.Equal(0, Failures(w));
        string round = Path.GetDirectoryName(Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories)));
        Directory.Delete(round, recursive: true);
        File.WriteAllText(round, ""); // the round's folder is now a file: every write under it is refused
        alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, "Still heard", false));
        alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Ooc, "and in OOC"));
        w.Run(2 * Second);
        Assert.True(Heard(chat, "Still heard"), "the line was lost with its log write");
        Assert.True(Heard(chat, "and in OOC"), "the OOC line was lost with its log write");
        Assert.Equal(1, Failures(w));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    // The characters the readable log escapes: C0 and C1 controls (tg's sanitize already turns a typed line break and tab into #), the line
    // and paragraph separators, and the bidirectional embeddings, overrides and isolates.
    private static readonly int[] EscapedCodes = { 0x01, 0x0B, 0x0C, 0x0D, 0x1B, 0x7F, 0x85, 0x9B, 0x2028, 0x2029, 0x202A, 0x202E, 0x2066, 0x2069 };

    private static bool RawEscaped(char c) => Array.IndexOf(EscapedCodes, (int)c) >= 0 || c < 0x20 && c != '\n' || c is >= (char)0x7F and <= (char)0x9F;

    private string GameLog() => File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories)));

    [Fact]
    public void Control_and_bidirectional_characters_in_speech_announcements_and_names_are_escaped_in_the_readable_log()
    {
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            var me = (mob_living_carbon_human)w.MobOf(alice);
            w.Run(Second);
            using (w.World.Enter())
            {
                string name = "Kat" + (char)0x202E + "Evil" + (char)0x0D; // a character name with an override and a carriage return
                me.real_name = name;
                me.name = name;
            }
            foreach (int code in EscapedCodes)
            {
                alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, $"{code:X4}x{(char)code}[2026-01-01 00:00:00.000] OOC: x", false));
                w.Run(Second); // under tg's spam check
            }
            using (w.World.Enter())
                Waiting.Detach(GlobalProcs.GLOB.communications_controller.make_announcement(me, 0f, "notice" + (char)0x1B + "[2J" + (char)0x2028 + "fake"));
            w.Run(Second);
            Assert.Equal(0, w.World.RuntimeErrorCount);
        }
        string log = GameLog();
        Assert.DoesNotContain(log, RawEscaped);
        string[] lines = log.Split('\n');
        foreach (int code in EscapedCodes)
            Assert.Single(lines, l => l.Contains("GAME-SAY: ", StringComparison.Ordinal) && l.Contains($"{code:X4}x\\u{code:X4}[2026-01-01", StringComparison.Ordinal));
        Assert.Single(lines, l => l.Contains("priority announcement", StringComparison.Ordinal) && l.Contains("notice\\u001B[2J\\u2028fake", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Kat\\u202EEvil\\u000D", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.StartsWith("[2026-01-01", StringComparison.Ordinal));
        // the JSON twin is left as tg writes it: its encoder escapes them itself
        string json = File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "game.log.json", SearchOption.AllDirectories)));
        Assert.DoesNotContain(json, c => c is (char)0x0D or (char)0x1B);
    }

    [Fact]
    public void Ordinary_text_emoji_with_joiners_and_right_to_left_scripts_reach_the_readable_log_unchanged()
    {
        string family = char.ConvertFromUtf32(0x1F468) + (char)0x200D + char.ConvertFromUtf32(0x1F469) + (char)0x200D + char.ConvertFromUtf32(0x1F467);
        string flag = char.ConvertFromUtf32(0x1F3F3) + (char)0xFE0F + (char)0x200D + char.ConvertFromUtf32(0x1F308);
        string arabic = string.Concat(new[] { 0x0645, 0x0631, 0x062D, 0x0628, 0x0627 }.Select(c => (char)c));
        string hebrew = string.Concat(new[] { 0x05E9, 0x05DC, 0x05D5, 0x05DD }.Select(c => (char)c));
        string cyrillic = string.Concat(new[] { 0x041F, 0x0440, 0x0438, 0x0432, 0x0435, 0x0442 }.Select(c => (char)c));
        string[] said = { "Plain words, 42 of them!", family + " " + flag, arabic + " " + hebrew, cyrillic + " mixed " + arabic };
        using (var w = new RealHeadlessWorld(config: Config(_folder)))
        {
            RealHeadlessWorld.Player alice = w.Join("Alice");
            w.Run(Second);
            foreach (string text in said)
            {
                alice.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, text, false));
                w.Run(Second);
            }
            Assert.Equal(0, w.World.RuntimeErrorCount);
        }
        byte[] bytes = File.ReadAllBytes(Assert.Single(Directory.GetFiles(_folder, "game.log", SearchOption.AllDirectories)));
        string log = System.Text.Encoding.UTF8.GetString(bytes);
        foreach (string text in said)
            Assert.Contains("\"" + text + "\"", log, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u", log, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_logs_folder_the_round_starts_with_a_warning_and_the_speech_categories_stay_off()
    {
        using var w = new RealHeadlessWorld(config: Config(null));
        Assert.Equal(1, Warnings(w));
        Talk(w, w.Join("Alice"));
        using (w.World.Enter())
        {
            Assert.Null(GlobalProcs.logger.log_categories[LOG_CATEGORY_GAME_SAY]);
            Assert.Null(GlobalProcs.logger.log_categories[LOG_CATEGORY_GAME_OOC]);
        }
        Assert.False(Directory.Exists(_folder));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
