using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's stat panel through the real server: a player's client gets the stat panel window with the Status tab's round lines and the
/// verb tabs, runs a verb by its name, and hides the panel with tg's Toggle Stat Panel; an admin gets the admin tabs and, on the MC
/// tab, every subsystem's line; on the Tickets tab he sees a player's ticket and its links open the ticket and the ticket list.
/// </summary>
public sealed class StatPanelGameplayTests : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-statpanel-" + Guid.NewGuid().ToString("N"));

    public StatPanelGameplayTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private ServerConfig Config() => new()
    {
        Seed = 19050, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        DevCommands = false, ConfigFile = Path.Combine(_folder, "server.txt"),
    };

    private static UiValue Panel(RealHeadlessWorld.Player p)
    {
        UiWindowState window = p.Session.Replica.UiWindows.GetValueOrDefault(Limits.StatPanelUiWindow);
        Assert.NotNull(window);
        Assert.Equal(Limits.StatPanelUiInterface, window.Interface);
        return window.Merged;
    }

    // the client's page loads (statbrowser.js): it opens its Status tab and asks for its verbs, which marks the panel ready
    private static void LoadPage(RealHeadlessWorld.Player p)
    {
        Assert.True(p.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(p.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
    }

    private static List<string> Lines(UiValue rows) => rows?.Kind == UiValueKind.Array
        ? rows.Items.Select(r => r.Kind == UiValueKind.Array ? string.Join("|", r.Items.Select(i => i.Text ?? "")) : r.Text ?? "").ToList()
        : new List<string>();

    [Fact]
    public void A_player_reads_the_round_on_the_status_tab_runs_a_verb_and_hides_the_panel()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(4 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;
        // the page opens on its Status tab and asks for its verbs (statbrowser.js)
        Assert.True(bob.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(bob.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
        w.Run(3 * Second);

        UiValue panel = Panel(bob);
        List<string> status = Lines(panel.Get("status"));
        Assert.Contains(status, l => l.StartsWith("Map: ", StringComparison.Ordinal) || l == "Loading");
        Assert.Contains(status, l => l.StartsWith("Shift Time/PT: ", StringComparison.Ordinal));
        Assert.Contains(status, l => l.StartsWith("Round ID: ", StringComparison.Ordinal));
        Assert.False(panel.Get("shown").Truthy); // DV1313: the statpanel preference starts off
        Assert.Contains("OOC|Who", Lines(panel.Get("verbs")));
        Assert.False(panel.Get("admin")?.Truthy ?? false);
        Assert.Equal(UiValueKind.Null, panel.Get("mc")?.Kind ?? UiValueKind.Null);

        // the Toggle Stat Panel button runs the hidden verb by its command name; the panel shows and hides again
        bob.Session.RunVerb("toggle-stat-panel");
        w.Run(Second);
        Assert.True(Panel(bob).Get("shown").Truthy);
        bob.Session.RunVerb("toggle-stat-panel");
        w.Run(Second);
        Assert.False(Panel(bob).Get("shown").Truthy);
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void An_admin_gets_the_admin_tabs_and_reads_the_MC_tab()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player boss = w.Join("Boss");
        LoadPage(boss);
        w.Run(4 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;
        Assert.True(Panel(boss).Get("admin").Truthy);

        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("MC")))));
        w.Run(2 * Second);
        List<string> mc = Lines(Panel(boss).Get("mc"));
        Assert.StartsWith("|Location:|", mc[0], StringComparison.Ordinal);
        Assert.Contains(mc, l => l.StartsWith("|Instances:|", StringComparison.Ordinal));
        Assert.Contains(mc, l => l.Contains("|Garbage|", StringComparison.Ordinal)); // a subsystem's row: its state, name and line
        Assert.Contains(Lines(Panel(boss).Get("verbs")), l => l.StartsWith("Admin.", StringComparison.Ordinal));

        // back on the Status tab the MC rows stop coming but stay drawn until the page drops them
        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        w.Run(Second);
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void An_admin_sees_a_ticket_on_the_tickets_tab_and_opens_it_from_there()
    {
        using var w = new RealHeadlessWorld(config: Config(), strict: false);
        RealHeadlessWorld.Player boss = w.Join("Boss");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        LoadPage(boss);
        w.Run(4 * Second);
        int bootRuntimes = w.World.RuntimeErrorCount;
        // the player's Admin Help from the Esc menu
        Assert.True(bob.Session.UiAct(Limits.EscapeMenuUiWindow, "create_ticket", null));
        w.Run(Second);
        UiWindowState box = Assert.Single(bob.Session.Replica.UiWindows.Values, v => v.Interface == "Adminhelp");
        Assert.True(bob.Session.UiAct(box.Window, "ahelp", UiValue.ObjectOf(("message", UiValue.Of("The clown stole my shoes")), ("urgent", UiValue.Of(false)))));
        w.Run(Second);

        Assert.True(boss.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Tickets")))));
        w.Run(Second);
        UiValue panel = Panel(boss);
        List<string> tickets = Lines(panel.Get("tickets"));
        Assert.StartsWith("Active Tickets:|1|", tickets[0], StringComparison.Ordinal);
        Assert.StartsWith("#1. ", tickets[1], StringComparison.Ordinal); // "#1. [initiator_key_name]:|[the ticket's name]|[its ref]"
        Assert.Contains("Bob", tickets[1].Split('|')[0], StringComparison.Ordinal);
        Assert.Contains("The clown stole my shoes", tickets[1], StringComparison.Ordinal);
        Assert.Contains(tickets, l => l.StartsWith("Resolved Tickets:|0|", StringComparison.Ordinal));
        List<string> links = panel.Get("tickets_links").Items.Select(l => l.Text).ToList();
        Assert.Equal(tickets.Count, links.Count);

        // the ticket's line opens its panel through the admin holder, the count's statclick the list of the active tickets
        Assert.True(boss.Session.Topic(links[1]));
        w.Run(Second);
        Assert.Contains(boss.Session.Replica.UiWindows.Values, v => v.Interface == Limits.BrowseUiInterface && v.Title == "Ticket #1");
        Assert.True(boss.Session.Topic(links[0]));
        w.Run(Second);
        Assert.Contains(boss.Session.Replica.UiWindows.Values, v => v.Interface == Limits.BrowseUiInterface && v.Title == "Active Tickets");
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
