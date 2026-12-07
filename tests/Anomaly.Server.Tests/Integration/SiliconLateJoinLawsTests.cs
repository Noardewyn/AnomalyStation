using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV1015 through the real server on MetaStation Tall (lobby, OPEN_JOBS): a cyborg late-joins in a chair of the arrivals shuttle, and the shuttle
/// leaves the station when it is empty. A cyborg that joins while it is away is created off the station and cannot link to the core law rack
/// (tg's can_link_to: both on station levels or on the same z); it is linked and told its laws when the shuttle docks. A cyborg that joins
/// while the shuttle is docked, one that syncs with an AI and one freed from its rack are as in tg when they leave the station and come back.
/// </summary>
public class SiliconLateJoinLawsTests
{
    private const int Second = 20;
    private const string FirstLaw = "You may not injure a human being";

    private sealed class Round : IDisposable
    {
        public readonly RealHeadlessWorld World;
        public readonly Dictionary<string, List<string>> Chat = new();
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("anomaly-latejoin-");

        public Round(ulong seed, params string[] players)
        {
            var config = new ServerConfig
            {
                Seed = seed, Console = false, StatusEveryTicks = 100000, Map = "metastation_tall", MapsFolder = MetaServer.Folder(), MoveSpeedScale = 1f,
                Lobby = true, OpenJobs = true, NoInterest = true,
                ConfigFile = Path.Combine(_folder.FullName, "server.txt"), PlayerSavesFolder = Path.Combine(_folder.FullName, "saves"),
            };
            Directory.CreateDirectory(config.PlayerSavesFolder);
            World = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 40000 }, config, strict: false);
            for (int i = 0; i < 10 * Second && In(() => SSticker.current_state) < 1; i++)
                World.Run(1);
            foreach (string name in players)
            {
                RealHeadlessWorld.Player player = World.Join(name);
                Chat[name] = new List<string>();
                player.Client.ServerTextReceived += t => Chat[name].Add(t.Html);
            }
            World.Run(Second);
            // the first player readies and starts the round; the others stay in the lobby to late-join
            RealHeadlessWorld.Player starter = World.Players[0];
            Window(Windows(starter), starter, Limits.LobbyUiInterface).Context.Act("ready_toggle");
            World.Run(Second / 2);
            starter.Session.DevCommand("startnow");
            for (int i = 0; i < 40 * Second && In(() => SSticker.current_state) != 3; i++)
                World.Run(1);
            World.Run(2 * Second);
        }

        public T In<T>(Func<T> get)
        {
            using (World.World.Enter())
                return get();
        }

        private static TguiWindows Windows(RealHeadlessWorld.Player p) => new()
        {
            SendAct = (window, action, parameters) => p.Session.UiAct(window, action, parameters),
            SendClose = window => p.Session.UiClose(window),
        };

        private static TguiWindow Window(TguiWindows windows, RealHeadlessWorld.Player p, string iface)
        {
            windows.Sync(p.Session.Replica.UiWindows, 1280, 720, 1);
            return windows.Open.FirstOrDefault(x => x.Interface == iface);
        }

        /// <summary>The lobby's Join button, the job menu and its select_job: tg's AttemptLateSpawn.</summary>
        public mob_living_silicon LateJoin(string name, string job)
        {
            RealHeadlessWorld.Player p = World.Players.Single(x => x.Name == name);
            TguiWindows windows = Windows(p);
            Chat[name].Clear();
            Window(windows, p, Limits.LobbyUiInterface).Context.Act("join", ("ctrlClick", false));
            World.Run(Second / 2);
            Window(windows, p, "JobSelection").Context.Act("select_job", ("job", job));
            World.Run(2 * Second);
            return Assert.IsAssignableFrom<mob_living_silicon>(MobOf(name));
        }

        public mob MobOf(string name) => World.World.Objects.TryGet(World.Host.AvatarOf(name), out object o) ? o as mob : null;

        public bool ShuttleOnStation() => In(() => Dm.truthy(is_station_level(SSshuttle.arrivals.z)));

        public bool ShuttleDocked() => In(() => Dm.truthy(is_station_level(SSshuttle.arrivals.z)) && Dm.str(SSshuttle.arrivals.mode) == "idle");

        public void RunUntil(Func<bool> done, int seconds)
        {
            for (int i = 0; i < seconds * Second && !done(); i++)
                World.Run(1);
        }

        /// <summary>Moves the mob to a turf of the first level that is not a station level, waits, and moves it back (what a trip to mining or space is).</summary>
        public void Excursion(mob m)
        {
            turf home = In(() => get_turf(m));
            turf away = In(() =>
            {
                for (int z = 1; z <= Dm.num(Dm.world.maxz); z++)
                    if (!Dm.truthy(is_station_level(z)))
                        return locate(home.x, home.y, z) as turf;
                return null;
            });
            Assert.NotNull(away);
            In(() => Waiting.NoSleep(m.forceMove(away)));
            World.Run(2 * Second);
            Assert.False(In(() => Dm.truthy(is_station_level(get_turf(m).z))));
            In(() => Waiting.NoSleep(m.forceMove(home)));
            World.Run(2 * Second);
            Assert.True(In(() => Dm.truthy(is_station_level(get_turf(m).z))));
        }

        public int LawCount(mob_living_silicon s) => In(() => Dm.each(s.laws.get_law_list(include_zeroth: Dm.TRUE, render_html: Dm.FALSE)).Cast<object>().Count());

        public bool Linked(mob_living_silicon s) => In(() => s.get_law_rack() != null);

        public int LawMessages(string name) => Chat[name].Count(h => h.Contains(FirstLaw, StringComparison.Ordinal));

        public void Dispose()
        {
            World.Dispose();
            _folder.Delete(recursive: true);
        }
    }

    [MetaServerFact]
    public void A_cyborg_that_late_joins_while_the_arrivals_shuttle_is_away_links_to_the_rack_when_it_docks()
    {
        using var round = new Round(77, "Zed", "Carol");
        // an empty arrivals shuttle leaves the station once the round has started
        round.RunUntil(() => !round.ShuttleOnStation(), 90);
        Assert.False(round.ShuttleOnStation());

        var borg = (mob_living_silicon_robot)round.LateJoin("Carol", "Cyborg");
        // created in the shuttle off the station: no rack, no AI, no laws, the law message empty (tg's order of events, unchanged)
        Assert.False(round.In(() => Dm.truthy(is_station_level(get_turf(borg).z))));
        Assert.False(round.Linked(borg));
        Assert.Equal(0, round.LawCount(borg));
        Assert.Equal(0, round.LawMessages("Carol"));

        // the shuttle docks: the cyborg is linked to the core rack and told its laws (DV1015)
        round.RunUntil(round.ShuttleDocked, 90);
        round.World.Run(2 * Second);
        Assert.True(round.ShuttleDocked());
        Assert.True(round.In(() => Dm.truthy(is_station_level(get_turf(borg).z))));
        Assert.True(round.Linked(borg));
        Assert.Equal(3, round.LawCount(borg));
        Assert.Equal(1, round.LawMessages("Carol")); // shown once, on docking
    }

    [MetaServerFact]
    public void A_docked_late_joiner_and_a_synced_cyborg_are_as_in_tg_when_they_leave_the_station_and_return()
    {
        using var round = new Round(78, "Zed", "Alice", "Dan", "Bob");
        // the shuttle is still at the station just after the round starts: the cyborg is made on a station level and links at creation
        Assert.True(round.ShuttleOnStation());
        var docked = (mob_living_silicon_robot)round.LateJoin("Alice", "Cyborg");
        Assert.True(round.Linked(docked));
        Assert.Equal(3, round.LawCount(docked));
        int messages = round.LawMessages("Alice");
        Assert.True(messages >= 1);
        round.World.Run(10 * Second);
        Assert.Equal(messages, round.LawMessages("Alice")); // nothing is told again
        round.Excursion(docked);
        Assert.True(round.Linked(docked));
        Assert.Equal(3, round.LawCount(docked));
        Assert.Equal(messages, round.LawMessages("Alice"));

        // with an AI the cyborg syncs its laws with it and has no rack of its own
        round.LateJoin("Dan", "AI");
        var synced = (mob_living_silicon_robot)round.LateJoin("Bob", "Cyborg");
        Assert.True(round.In(() => Dm.truthy(synced.lawupdate)));
        Assert.False(round.Linked(synced));
        Assert.Equal(3, round.LawCount(synced));
        int syncedMessages = round.LawMessages("Bob");
        round.World.Run(10 * Second);
        Assert.Equal(syncedMessages, round.LawMessages("Bob"));
        round.Excursion(synced);
        Assert.True(round.In(() => Dm.truthy(synced.lawupdate)));
        Assert.False(round.Linked(synced));
        Assert.Equal(3, round.LawCount(synced));
        Assert.Equal(syncedMessages, round.LawMessages("Bob"));
    }

    [MetaServerFact]
    public void A_cyborg_freed_from_its_rack_stays_without_laws_when_it_leaves_the_station_and_returns()
    {
        using var round = new Round(79, "Zed", "Alice");
        Assert.True(round.ShuttleOnStation());
        var borg = (mob_living_silicon_robot)round.LateJoin("Alice", "Cyborg");
        Assert.True(round.Linked(borg));
        // tg's unlink_silicon (a destroyed or deconstructed rack, the rack's UI) clears every law and leaves the cyborg free
        round.In(() => { Waiting.NoSleep(borg.unlink_from_law_rack()); return 0; });
        Assert.False(round.Linked(borg));
        Assert.Equal(0, round.LawCount(borg));
        int messages = round.LawMessages("Alice");
        round.Excursion(borg);
        Assert.False(round.Linked(borg));
        Assert.Equal(0, round.LawCount(borg));
        Assert.Equal(messages, round.LawMessages("Alice"));
    }
}
