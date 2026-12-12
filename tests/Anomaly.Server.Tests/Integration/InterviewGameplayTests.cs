using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's panic bunker interviews through the real server: with the bunker and its interviews on, a new player under the living hours
/// gets tg's questionnaire instead of the lobby, answers it and submits it; the admins hear of it, see it on the stat panel's Tickets
/// tab and in the Interview Manager, and approve it, which reconnects the player into the lobby, or deny it, which puts him on the
/// cooldown. An admin and a player with the hours are not interviewed.
/// </summary>
public sealed class InterviewGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-interview-" + Guid.NewGuid().ToString("N"));

    public InterviewGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), """
            Name = Host
            Include = EVERYTHING
            Exclude =
            Edit = EVERYTHING
            """.Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // the bunker as an admin's verb turns it on: 60 living minutes, the interviews on, the playtime tracked
    private ServerConfig Config(ulong seed) => new()
    {
        Seed = seed, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"),
        TgConfig = ["PANIC_BUNKER", "PANIC_BUNKER_INTERVIEW", "PANIC_BUNKER_LIVING 60", "USE_EXP_TRACKING"],
    };

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static List<ServerText> Listen(GameClient c)
    {
        var chat = new List<ServerText>();
        c.ServerTextReceived += chat.Add;
        return chat;
    }

    private static bool Heard(List<ServerText> chat, params string[] parts)
        => chat.Any(t => t.Html != null && parts.All(part => t.Html.Contains(part, StringComparison.Ordinal)));

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.LastOrDefault(v => v.Interface == @interface);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, string action, params (string Key, UiValue Value)[] pairs)
    {
        UiWindowState window = Window(p, @interface);
        Assert.NotNull(window);
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf(pairs)), action);
        w.Run(Second / 2);
    }

    private static client ClientOf(string ckey) => GLOB.directory[ckey] as client;

    private static List<string> Lines(UiValue rows) => rows?.Kind == UiValueKind.Array
        ? rows.Items.Select(r => r.Kind == UiValueKind.Array ? string.Join("|", r.Items.Select(i => i.Text ?? "")) : r.Get("status")?.Text ?? "").ToList()
        : new List<string>();

    // the newbie's questionnaire, every question answered (the third over tg's 500 characters), then submitted
    private static void AnswerAndSubmit(RealHeadlessWorld w, RealHeadlessWorld.Player newbie)
    {
        for (int q = 1; q <= 5; q++)
            Act(w, newbie, "Interview", "update_answer", ("qidx", UiValue.Of(q)), ("answer", UiValue.Of(q == 3 ? new string('x', 600) : "answer " + q)));
        Act(w, newbie, "Interview", "submit");
    }

    [Fact]
    public void A_new_player_answers_the_interview_and_an_admin_approves_it_from_the_tickets_tab()
    {
        using var w = new RealHeadlessWorld(config: Config(19268), strict: false);
        // tg checks the bunker at the lobby's Login, inside client/New's ..(), before the admin's rights attach: an admin
        // without the living minutes is interviewed as well, so the admin here has played
        Assert.True(w.Host.Database.AddRoleTimes(new[] { ("boss", EXP_TYPE_LIVING, 120L) }));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        List<ServerText> bossChat = Listen(boss.Client);
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
        RealHeadlessWorld.Player newbie = w.Join("Newbie");
        List<ServerText> newbieChat = Listen(newbie.Client);
        w.Run(2 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;

        // the admin who has played is no interviewee; the new player without living minutes is, and tg's questionnaire opens for him at once
        In(w, () =>
        {
            Assert.False(Dm.truthy(ClientOf("boss").interviewee));
            Assert.True(Dm.truthy(ClientOf("newbie").interviewee));
            Assert.IsType<mob_dead_new_player>(ClientOf("newbie").mob);
            var interview = GLOB.interviews.open_interviews["newbie"] as datum_interview;
            Assert.NotNull(interview);
            Assert.Equal(1f, interview.id);
            Assert.Equal(5f, interview.questions.len);
            return 0;
        });
        UiWindowState form = Window(newbie, "Interview");
        Assert.NotNull(form);
        // tg keeps the map screen for an interviewee (lobby_menu.dm:140): no lobby window behind the questionnaire; his stat panel stays
        // (needs_stat_panel), its one tab the Interview verb's, and it has loaded (no check_panel_loaded warning 30 seconds on)
        Assert.False(newbie.Session.Replica.UiWindows.TryGetValue(Limits.LobbyUiWindow, out UiWindowState lobby) && lobby.Interface == Limits.LobbyUiInterface);
        Assert.True(newbie.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(newbie.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
        w.Run(30 * Second);
        UiValue newbiePanel = newbie.Session.Replica.UiWindows[Limits.StatPanelUiWindow].Merged;
        Assert.True(newbiePanel.Get("shown").Truthy);
        Assert.Contains("Interview|Open Interview", Lines(newbiePanel.Get("verbs")));
        Assert.DoesNotContain("OOC|Who", Lines(newbiePanel.Get("verbs")));
        Assert.False(Heard(newbieChat, "Statpanel failed to load"));
        Assert.False(newbie.Session.Replica.UiWindows.TryGetValue(Limits.LobbyUiWindow, out lobby) && lobby.Interface == Limits.LobbyUiInterface);
        Assert.StartsWith("Welcome to our server.", form.Merged.Get("welcome_message").Text, StringComparison.Ordinal);
        Assert.Equal(5, form.Merged.Get("questions").Items.Count);
        Assert.False(form.Merged.Get("is_admin").Truthy);

        // closed, it comes back from his Open Interview verb, the one verb he has
        Assert.True(newbie.Session.UiClose(form.Window));
        w.Run(Second / 2);
        Assert.Null(Window(newbie, "Interview"));
        newbie.Session.RunVerb("Open-Interview");
        w.Run(Second / 2);
        Assert.NotNull(Window(newbie, "Interview"));

        AnswerAndSubmit(w, newbie);
        UiValue submitted = Window(newbie, "Interview").Merged;
        Assert.True(submitted.Get("read_only").Truthy);
        Assert.Equal(1d, submitted.Get("queue_pos").Number);
        Assert.Equal(500, submitted.Get("questions").Items[2].Get("response").Text.Length);
        Assert.Equal("answer 5", submitted.Get("questions").Items[4].Get("response").Text);
        Assert.True(Heard(bossChat, "Interview #1", "for newbie enqueued for review. Current position in queue: 1"));
        Assert.False(Heard(newbieChat, "No active admins are online"));

        // the Tickets tab: the counts and the queued interview, whose link opens it; the manager's link opens the manager
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Tickets")))));
        w.Run(Second);
        UiValue panel = boss.Session.Replica.UiWindows[Limits.StatPanelUiWindow].Merged;
        Assert.Equal(new[] { "Active:|1 (1 online / 0 disconnected)", "Queued:|1", "Closed:|0" }, Lines(panel.Get("interview_counts")));
        Assert.Equal(new[] { "[1]: newbie [INT-1]" }, Lines(panel.Get("interviews")));
        Assert.True(boss.Session.Topic(panel.Get("interview_manager_links").Items[0].Text));
        w.Run(Second / 2);
        UiValue manager = Window(boss, "InterviewManager").Merged;
        UiValue listed = Assert.Single(manager.Get("open_interviews").Items);
        Assert.Equal("newbie", listed.Get("ckey").Text);
        Assert.True(listed.Get("queued").Truthy);
        Assert.True(boss.Session.Topic(panel.Get("interviews_links").Items[0].Text));
        w.Run(Second / 2);
        UiValue adminView = Window(boss, "Interview").Merged;
        Assert.True(adminView.Get("is_admin").Truthy);
        Assert.True(adminView.Get("connected").Truthy);
        Assert.False(adminView.Get("centcom_connected").Truthy);

        // approved: the player is told, and five seconds later reconnected into the lobby as a player who passed
        Act(w, boss, "Interview", "approve");
        Assert.True(Heard(newbieChat, "Your interview was approved, you will now be reconnected in 5 seconds."));
        Assert.True(Heard(bossChat, "has approved", "Interview #1", "for newbie"));
        In(w, () =>
        {
            Assert.True(Dm.@in("newbie", GLOB.interviews.approved_ckeys));
            Assert.Equal(0f, GLOB.interviews.open_interviews.len);
            Assert.Equal(1f, GLOB.interviews.closed_interviews.len);
            Assert.Equal(0f, GLOB.interviews.interview_queue.len);
            return 0;
        });
        client before = In(w, () => ClientOf("newbie"));
        w.Run(6 * Second);
        Assert.Contains("reconnect #", w.Out.ToString(), StringComparison.Ordinal);
        Assert.Equal(FeedPhase.Playing, newbie.Client.Phase);
        In(w, () =>
        {
            client after = ClientOf("newbie");
            Assert.NotNull(after);
            Assert.NotSame(before, after);
            Assert.False(Dm.truthy(after.interviewee));
            Assert.NotNull(after.mob);
            return 0;
        });
        Assert.Null(Window(newbie, "Interview"));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_denied_player_waits_out_the_cooldown_and_his_interview_follows_him_across_a_disconnect()
    {
        using var w = new RealHeadlessWorld(config: Config(19269), strict: false);
        Assert.True(w.Host.Database.AddRoleTimes(new[] { ("boss", EXP_TYPE_LIVING, 120L) }));
        RealHeadlessWorld.Player boss = w.Join("Boss");
        // the stat panel opens on its first tab, as the client's does; the admin tabs and their href token follow
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
        RealHeadlessWorld.Player newbie = w.Join("Newbie");
        List<ServerText> newbieChat = Listen(newbie.Client);
        w.Run(2 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;

        AnswerAndSubmit(w, newbie);
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Tickets")))));
        w.Run(Second);
        UiValue panel = boss.Session.Replica.UiWindows[Limits.StatPanelUiWindow].Merged;
        Assert.True(boss.Session.Topic(panel.Get("interview_manager_links").Items[0].Text));
        w.Run(Second / 2);
        Act(w, boss, "InterviewManager", "open", ("id", UiValue.Of(1)));
        Act(w, boss, "Interview", "deny");
        Assert.True(Heard(newbieChat, "Unfortunately your interview was denied."));
        Assert.Equal("interview_denied", Window(newbie, "Interview").Merged.Get("status").Text);
        In(w, () =>
        {
            Assert.True(Dm.@in("newbie", GLOB.interviews.cooldown_ckeys));
            Assert.False(Dm.@in("newbie", GLOB.interviews.approved_ckeys));
            return 0;
        });

        // on the cooldown his verb makes no new interview; tg's 18 seconds later it does, the second of the round
        newbie.Session.RunVerb("Open-Interview");
        w.Run(Second / 2);
        Assert.True(Heard(newbieChat, "You are on cooldown for interviews."));
        w.Run(18 * Second);
        newbie.Session.RunVerb("Open-Interview");
        w.Run(Second / 2);
        var second = In(w, () => GLOB.interviews.open_interviews["newbie"] as datum_interview);
        Assert.NotNull(second);
        Assert.Equal(2f, second.id);
        Assert.False(Window(newbie, "Interview").Merged.Get("read_only").Truthy);

        // the interview keeps its owner's ckey while he is away (client_logout), and the counts say so
        w.Leave(newbie);
        In(w, () =>
        {
            Assert.Null(second.owner);
            Assert.Equal("newbie", second.owner_ckey);
            Assert.Equal(0f, ((DmList)Waiting.NoSleep(second.ui_data(null)))["connected"]);
            SSstatpanels.set_tickets_tab(ClientOf("boss"));
            return 0;
        });
        w.Run(Second / 2);
        panel = boss.Session.Replica.UiWindows[Limits.StatPanelUiWindow].Merged;
        Assert.Equal(new[] { "Active:|1 (0 online / 1 disconnected)", "Queued:|0", "Closed:|1" }, Lines(panel.Get("interview_counts")));
        Assert.Empty(Lines(panel.Get("interviews")));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_player_with_the_living_hours_is_not_interviewed()
    {
        var config = Config(19270);
        using var w = new RealHeadlessWorld(config: config, strict: false);
        // tg's Living minutes of the playtime table, over the bunker's 60
        Assert.True(w.Host.Database.AddRoleTimes(new[] { ("veteran", EXP_TYPE_LIVING, 120L) }));
        RealHeadlessWorld.Player veteran = w.Join("Veteran");
        w.Run(2 * Second);
        In(w, () =>
        {
            Assert.False(Dm.truthy(ClientOf("veteran").interviewee));
            Assert.Null(GLOB.interviews.open_interviews["veteran"]);
            return 0;
        });
        Assert.Null(Window(veteran, "Interview"));
    }
}
