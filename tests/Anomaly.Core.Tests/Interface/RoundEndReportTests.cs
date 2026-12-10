using System.Text.Json;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Interface;

/// <summary>
/// tg's round-end report window and what opens it again (roundend.dm:373-458, :672-698; client_procs.dm:303; ooc.dm:308-314): the
/// report opens in the "roundend" browser window and is kept in the player's file and the server's; the "Show roundend report" action
/// button and its chat link reopen it once the round is over; a player who connects with report files on the server gets the
/// "Your Last Round" and "Server's Last Round" verbs, which show those files.
/// </summary>
public class RoundEndReportTests
{
    private const string Common = "<div class='panel stationborder'>the common report</div>";
    private const string Survivors = "the survivors line";

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.In(() =>
        {
            GLOB.common_report = Common;
            GLOB.survivor_report = Survivors;
        });
        return (r, bob);
    }

    // the last page the player's "roundend" browser window got: its html, width and height
    private static JsonElement? ReportWindow(mob who)
    {
        TguiOutput page = Take(who).LastOrDefault(o => o.Kind == TguiOutputKind.Browse && o.WindowId == "roundend");
        return page == null ? null : JsonDocument.Parse(page.Json).RootElement.Clone();
    }

    private sealed class Feed(List<string> chat) : IMessageSink
    {
        void IMessageSink.Chat(object target, DmList message) => chat.Add(Dm.str(message?["html"]));

        public void Output(object target, string text) { }

        public void Balloon(object viewer, object atom, string text) { }
    }

    [Fact]
    public void TheReportOpensInItsWindowAndIsKeptInThePlayersAndTheServersFiles()
    {
        var (r, bob) = Room(19073);
        Take(bob);
        r.In(() =>
        {
            SSticker.log_roundend_report();
            Waiting.NoSleep(SSticker.show_roundend_report(bob.client));
        });

        JsonElement page = Assert.NotNull(ReportWindow(bob));
        Assert.Equal(800, page.GetProperty("width").GetInt32());
        Assert.Equal(600, page.GetProperty("height").GetInt32());
        string html = page.GetProperty("html").GetString();
        Assert.Contains("You managed to survive the events on", html, StringComparison.Ordinal); // personal_report, alive
        Assert.Contains(Survivors, html, StringComparison.Ordinal);
        Assert.Contains("the common report", html, StringComparison.Ordinal);

        string personal = r.In(() => Dm.file2text("data/roundend_reports/bob.html"));
        Assert.Contains("You managed to survive the events on", personal, StringComparison.Ordinal);
        Assert.EndsWith(Common, personal, StringComparison.Ordinal);
        string server = r.In(() => Dm.file2text("data/server_last_roundend_report.html"));
        Assert.Contains("<div class='panel stationborder'>" + Survivors + "</div>" + Common, server, StringComparison.Ordinal);
        Assert.Equal(server, r.In(() => Dm.file2text(Dm.text("[]/round_end_data.html", GLOB.log_directory))));

        // a second report replaces the player's file (fdel, then text2file)
        r.In(() => Waiting.NoSleep(SSticker.show_roundend_report(bob.client)));
        Assert.Equal(personal, r.In(() => Dm.file2text("data/roundend_reports/bob.html")));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheActionButtonAndItsChatLinkReopenTheReportOnlyOnceTheRoundIsOver()
    {
        var (r, bob) = Room(19074);
        mob_living_carbon_human ann = r.Join(6, 4, "Ann");
        var chat = new List<string>();
        PresentationSinks.Of(r.World).Messages = new Feed(chat);
        r.In(() => Waiting.NoSleep(SSticker.give_show_report_button(bob.client)));

        datum_action_report button = r.In(() => Dm.each_cast<datum_action>(bob.actions).OfType<datum_action_report>().Single());
        Assert.Contains(button, r.In(() => Dm.each(bob.client.persistent_client.player_actions).ToList()));
        Assert.Equal("round_end", r.In(() => button.button_icon_state));
        string line = Assert.Single(chat, l => l.Contains("Show roundend report again", StringComparison.Ordinal));
        string link = System.Text.RegularExpressions.Regex.Match(line, @"href='byond://\?([^']+)'").Groups[1].Value;
        Assert.Contains("report=1", link, StringComparison.Ordinal);

        // the round is not over: the button does nothing
        Take(bob);
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(button.Trigger(bob)))));
        Assert.Null(ReportWindow(bob));

        r.In(() => SSticker.current_state = GAME_STATE_FINISHED);
        Assert.True(Dm.truthy(r.In(() => Waiting.NoSleep(button.Trigger(bob)))));
        Assert.NotNull(ReportWindow(bob));

        // the chat link: the button's owner reopens it, another player's click is refused (usr != owner)
        r.Command(() => ClientSeam.Topic(ann.client, link));
        r.Step(2);
        Assert.Null(ReportWindow(ann));
        r.Command(() => ClientSeam.Topic(bob.client, link));
        r.Step(2);
        Assert.Contains("the common report", ReportWindow(bob)?.GetProperty("html").GetString(), StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APlayerWhoConnectsWithReportFilesGetsTheLastRoundVerbs()
    {
        var r = new AudioRoom(9, 9, seed: 19075);
        r.In(() =>
        {
            Dm.text2file("Bob's own last report", "data/roundend_reports/bob.html");
            Dm.text2file("the server's last report", "data/server_last_roundend_report.html");
        });
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human ann = r.Join(6, 4, "Ann");

        // client/New: Bob has his own report file, and both have the server's
        List<string> bobs = r.In(() => VerbPaths.OfClient(bob.client).Select(v => v.Path).ToList());
        Assert.Contains("/client/proc/show_previous_roundend_report", bobs);
        Assert.Contains("/client/proc/show_servers_last_roundend_report", bobs);
        List<string> anns = r.In(() => VerbPaths.OfClient(ann.client).Select(v => v.Path).ToList());
        Assert.DoesNotContain("/client/proc/show_previous_roundend_report", anns);
        Assert.Contains("/client/proc/show_servers_last_roundend_report", anns);
        Assert.Equal("OOC", r.In(() => VerbPaths.Of("/client/proc/show_previous_roundend_report").Category));

        Take(bob);
        r.Command(() => ClientSeam.RunCommand(bob.client, "Your Last Round"));
        r.Step(2);
        Assert.Contains("Bob's own last report", ReportWindow(bob)?.GetProperty("html").GetString(), StringComparison.Ordinal);
        r.Command(() => ClientSeam.RunCommand(ann.client, "Server's Last Round"));
        r.Step(2);
        Assert.Contains("the server's last report", ReportWindow(ann)?.GetProperty("html").GetString(), StringComparison.Ordinal);
        r.AssertNoRuntimes();
    }
}
