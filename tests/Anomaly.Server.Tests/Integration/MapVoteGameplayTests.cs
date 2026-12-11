using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The map rotation through the real server: its config folder's maps.txt names the Showroom and the multi-z debug map. On the Showroom
/// the map vote opens as the emergency shuttle's departure opens it; Bob opens the vote window by the chat's link and both players vote
/// for the debug map in it; at the vote's end tg's Map Vote box names the map, whose tallies are kept in the persistence folder. Alice
/// ends the round with the dev console's End Round (tg's admin verb), the server reboots, and the next round is built on the debug map.
/// </summary>
public sealed class MapVoteGameplayTests(ITestOutputHelper output) : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "anomaly-mapvote-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void RunUntil(RealHeadlessWorld w, Func<bool> until, int maxTicks, string what)
    {
        for (int i = 0; i < maxTicks && !until(); i++)
            w.Run(1);
        Assert.True(until(), what + "\n" + string.Join("\n", w.Err.ToString().Split('\n').Take(12)));
    }

    private static UiWindowState Window(RealHeadlessWorld.Player p) => p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "VotePanel");

    private static UiNode Drawn(UiWindowState window)
        => Anomaly.Client.Shared.Tgui.Interfaces.VotePanel.Render(new TguiContext(window.Window, window.Interface, window.Title, 2, window.Merged, (_, _) => { }, new TguiLocalState()));

    private static string RepoMaps()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            string candidate = Path.Combine(dir, "maps");
            if (File.Exists(Path.Combine(candidate, "map_jsons", "showroom.json"))) return candidate;
        }
        throw new InvalidOperationException("maps/map_jsons/showroom.json not found");
    }

    [Fact]
    public void The_map_vote_is_voted_in_the_vote_window_and_the_next_round_is_built_on_the_winner()
    {
        string persistence = Path.Combine(_folder, "persistence");
        Directory.CreateDirectory(persistence);
        File.WriteAllText(Path.Combine(_folder, "maps.txt"), "map showroom\n\tvotable\nendmap\nmap multiz_debug\n\tvotable\nendmap\n");
        var config = new ServerConfig
        {
            Seed = 18650, Console = false, StatusEveryTicks = 100000, Map = "showroom", MapsFolder = RepoMaps(), DevCommands = true,
            ConfigFile = Path.Combine(_folder, "server.txt"), PersistenceSavesFolder = persistence,
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18650, TimeoutSteps = 8000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice"), bob = w.Join("Bob");
        var aliceTexts = new List<string>();
        var bobTexts = new List<string>();
        alice.Client.ServerTextReceived += t => aliceTexts.Add(t.Html);
        bob.Client.ServerTextReceived += t => bobTexts.Add(t.Html);
        w.Run(Second);
        Assert.Equal(new[] { "MultiZ Debug", "Showroom" }, In(w, () => Dm.each<object>(config_maplist()).Select(Dm.str).Order(StringComparer.Ordinal).ToArray()));
        Assert.Contains("Map", In(w, () => Dm.each<object>(SSvote.possible_votes).Select(Dm.str).ToArray()));
        In(w, () => Waiting.NoSleep(GlobalProcs.config.Set(typeof(datum_config_entry_number_vote_period), 40))); // 4 s, as an admin's config would

        // ---- 1. The map vote opens as the shuttle's departure opens it (emergency.dm:245), with tg's box and its link.
        In(w, () => Waiting.Detach(SSvote.initiate_vote(typeof(datum_vote_map_vote), vote_initiator_name: "Map Rotation", forced: Dm.TRUE)));
        w.Run(4);
        Assert.Contains(bobTexts, t => t.Contains("Map vote started by Map Rotation.", StringComparison.Ordinal) && t.Contains("byond://winset?command=vote", StringComparison.Ordinal));

        // ---- 2. Both vote for the debug map in the vote window.
        Assert.True(bob.Session.Topic(HtmlText.VoteCommand));
        Assert.True(alice.Session.Topic(HtmlText.VoteCommand));
        w.Run(4);
        UiNode[] bobButtons = Drawn(Window(bob)).Walk().Where(n => n.Kind == UiKind.Button).ToArray();
        Assert.Contains(bobButtons, b => b.Key == "vote-Showroom");
        Assert.Contains(bobButtons, b => b.Key == "vote-MultiZ Debug" && !b.Disabled);
        Assert.True(bob.Session.UiAct(Window(bob).Window, "voteSingle", UiValue.ObjectOf(("voteOption", UiValue.Of("MultiZ Debug")))));
        Assert.True(alice.Session.UiAct(Window(alice).Window, "voteSingle", UiValue.ObjectOf(("voteOption", UiValue.Of("MultiZ Debug")))));
        w.Run(4);
        Assert.Equal(2f, In(w, () => Dm.num(SSvote.current_vote.choices["MultiZ Debug"])));

        // ---- 3. The vote ends: tg's Map Vote box names the map; the tallies are in the persistence folder.
        w.Run(Second * 5);
        string selected = Assert.Single(bobTexts, t => t.Contains("Map Vote", StringComparison.Ordinal) && t.Contains("Map Selected", StringComparison.Ordinal));
        output.WriteLine(selected);
        Assert.Contains("MultiZ Debug", selected);
        Assert.Equal("MultiZ Debug", In(w, () => SSmap_vote.next_map_config.map_name));
        Assert.True(File.Exists(Path.Combine(persistence, "map_vote_cache.json")), "the tallies are kept in the persistence folder");

        // ---- 4. The dev console's End Round: the round ends, the server reboots, the next round is built on the debug map.
        alice.Session.DevCommand("endround");
        RunUntil(w, () => In(w, () => Dm.eq(SSticker.current_state, GAME_STATE_FINISHED)), 30 * Second, "the round ended");
        if (w.Host.Restarts == 0)
            alice.Session.DevCommand("reboot now");
        RunUntil(w, () => w.Host.Restarts == 1, 20 * Second, "the server rebooted into the next round");
        Assert.Equal("multiz_debug", w.Host.MapName);
        RunUntil(w, () => In(w, () => SSmapping?.current_map != null && Dm.truthy(SSatoms?.initialized)), 120 * Second, "the next round set up");
        Assert.Equal("MultiZ Debug", In(w, () => SSmapping.current_map.map_name));
        Assert.Null(In(w, () => SSmap_vote.next_map_config));
    }

    private static DmList config_maplist() => GlobalProcs.config.maplist;
}
