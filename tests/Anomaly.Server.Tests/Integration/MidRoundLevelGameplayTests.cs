using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A level added in the round (tg's SSmapping.add_new_zlevel: an admin's Load Away Mission, code/controllers/subsystem/mapping.dm:602)
/// reaches the clients that joined before it: the server sends them the grown map before the Delta that names it, and they keep playing.
/// Here the world is the multi-z debug map, so the check runs without MetaStation; AwayMissionGameplayTests has the same on MetaStation.
/// Even this small map's round world is 255 by 255 when the round starts (the wire's largest, Limits.MaxMapSize), so a wider world
/// (world.increase_max_x/y) is not reached here; MapGrowthTests covers the clients laying their cells out for one.
/// </summary>
public sealed class MidRoundLevelGameplayTests(ITestOutputHelper output) : IDisposable
{
    private const int Second = 20;
    private readonly string _folder = Directory.CreateTempSubdirectory("anomaly-midlevel-").FullName;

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

    private static UiWindowState Window(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.FirstOrDefault(v => v.Interface == @interface);

    private static void Act(RealHeadlessWorld w, RealHeadlessWorld.Player p, string @interface, string action, string key, UiValue value)
    {
        UiWindowState window = Window(p, @interface);
        Assert.True(window != null, "no " + @interface + " window (" + string.Join(", ", p.Session.Replica.UiWindows.Values.Select(v => v.Interface)) + ")");
        Assert.True(p.Session.UiAct(window.Window, action, UiValue.ObjectOf((key, value))), action);
        w.Run(Second / 2);
    }

    /// <summary>The admin answers tg's Load Away Mission and the map loads: its questions, the list of enabled maps, then the level.</summary>
    internal static void LoadAwayMission(RealHeadlessWorld w, RealHeadlessWorld.Player admin, string name, bool gatewayOnStation)
    {
        int levels = In(w, () => (int)Dm.world.maxz);
        admin.Session.DevCommand("admin-verb load_away_mission");
        w.Run(Second);
        if (!gatewayOnStation)
            Act(w, admin, "AlertModal", "choose", "choice", UiValue.Of("Yes")); // no home gateway: continue
        Act(w, admin, "AlertModal", "choose", "choice", UiValue.Of("No")); // not secret (the museum's own ztrait makes it so)
        UiWindowState kinds = Window(admin, "ListInputWindow");
        Assert.NotNull(kinds);
        string map = kinds.Merged.Get("items").Items.Select(i => i.Text).Single(t => t != null && t.Contains(name, StringComparison.Ordinal));
        Act(w, admin, "ListInputWindow", "submit", "entry", UiValue.Of(map));
        for (int t = 0; t < 120 * Second && In(w, () => (int)Dm.world.maxz) == levels; t++)
            w.Run(1);
        Assert.True(In(w, () => (int)Dm.world.maxz) > levels, "the away mission " + map + " added no level: "
            + string.Join(" | ", (w.Out + "\n" + w.Err).Split('\n').Where(l => l.Contains("runtime", StringComparison.OrdinalIgnoreCase) || l.Contains("away", StringComparison.OrdinalIgnoreCase)).TakeLast(12)));
        w.Run(2 * Second);
    }

    /// <summary>The client is still joined and in step: no close, no desync, no second Snapshot (nothing it held was sent again).</summary>
    internal static void AssertStillPlaying(RealHeadlessWorld.Player p)
    {
        Assert.True(p.Client.Phase == FeedPhase.Playing, p.Name + ": " + p.Client.Phase + " (" + p.Client.CloseReason + ")");
        Assert.False(p.Session.Replica.IsDesynced, p.Name + "'s replica is out of sync");
        Assert.Equal(1, p.Session.Replica.SnapshotsApplied);
    }

    [Fact]
    public void An_away_mission_an_admin_loads_reaches_every_joined_client()
    {
        File.WriteAllText(Path.Combine(_folder, "server.txt"), "");
        File.WriteAllText(Path.Combine(_folder, "awaymissionconfig.txt"), "_maps/RandomZLevels/museum.dmm\n");
        File.WriteAllText(Path.Combine(_folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(_folder, "admins.txt"), "Boss = Host\n");
        string maps = MultizDebugBreachTests.RepoMaps();
        if (maps == null)
            return; // the converted maps are not here (tools/convert-maps.sh)
        var config = new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Map = "multiz_debug", MapsFolder = maps,
            ConfigFile = Path.Combine(_folder, "server.txt"), Lobby = false,
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18746, TimeoutSteps = 40000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice"), boss = w.Join("Boss");
        mob aliceMob = w.MobOf(alice), bossMob = w.MobOf(boss);
        w.Run(4 * Second);
        (int width, int height, int levels) = In(w, () => ((int)Dm.world.maxx, (int)Dm.world.maxy, (int)Dm.world.maxz));
        int ax = In(w, () => (int)aliceMob.x), ay = In(w, () => (int)aliceMob.y), az = In(w, () => (int)aliceMob.z);
        string aliceFloor = alice.Session.Replica.TurfTypeAt(ax, ay, az);
        Assert.NotNull(aliceFloor);
        var grown = new List<MapGrowth>();
        alice.Session.Replica.MapGrown += grown.Add;

        LoadAwayMission(w, boss, "museum", gatewayOnStation: false);
        obj_machinery_gateway_away away = In(w, () => Dm.each<obj_machinery_gateway_away>(Dm.world).Single());
        int awayZ = In(w, () => (int)away.z);
        Assert.Equal((width, height, levels + 1), In(w, () => ((int)Dm.world.maxx, (int)Dm.world.maxy, (int)Dm.world.maxz)));
        foreach (RealHeadlessWorld.Player p in new[] { alice, boss })
        {
            AssertStillPlaying(p);
            Assert.Equal((width, height, levels + 1), (p.Session.Replica.Map.Width, p.Session.Replica.Map.Height, p.Session.Replica.Map.Levels));
        }
        MapGrowth level = Assert.Single(grown);
        Assert.False(level.Relaid);
        Assert.Equal((width, height, levels), (level.OldWidth, level.OldHeight, level.OldLevels));
        Assert.Equal(aliceFloor, alice.Session.Replica.TurfTypeAt(ax, ay, az));
        turf awayFront = In(w, () => get_step(away, SOUTH));
        int fx = (int)awayFront.x, fy = (int)awayFront.y;
        Assert.Equal(In(w, () => DmTypes.PathOf(awayFront.GetType())), alice.Session.Replica.TurfTypeAt(fx, fy, awayZ));

        // Boss jumps onto the museum's arrival tile; a wall built beside him reaches Alice, who stayed on the station
        boss.Session.DevCommand($"tp me {fx} {fy} {awayZ}");
        w.Run(2 * Second);
        Assert.Same(awayFront, In(w, () => bossMob.loc));
        Assert.True(boss.Session.Replica.TryGet(away.dm_id, out ReplicaEntity gateway) && gateway.State.Z == awayZ, "the museum's gateway reaches Boss");

        // the minimap learns of the new level: Boss's client gets its picture, tg's load_z of the museum. tg's away mission areas skip the
        // minimap (/area/awaymission, away_content.dm:14), so only the cordon around the museum is drawn and its rooms are left blank
        MinimapMessage museum = boss.Client.MinimapOf(awayZ);
        Assert.NotNull(museum);
        int[] cells = museum.ExpandPixels();
        int arrival = (fy - museum.MinY) * museum.Width + (fx - museum.MinX);
        Assert.True(arrival < 0 || arrival >= cells.Length || cells[arrival] == 0, "the museum's arrival tile is drawn");
        Assert.Contains(cells, c => c != 0);
        output.WriteLine($"the museum's minimap: {museum.Width} x {museum.Height} from ({museum.MinX}, {museum.MinY}), {cells.Count(c => c != 0)} of {cells.Length} cells drawn, areas: {string.Join(", ", museum.AreaNames)}");

        In(w, () => Waiting.NoSleep(locate(fx + 2, fy, awayZ).ChangeTurf(typeof(turf_closed_wall))));
        w.Run(Second);
        Assert.Equal("/turf/closed/wall", alice.Session.Replica.TurfTypeAt(fx + 2, fy, awayZ));

        foreach (RealHeadlessWorld.Player p in new[] { alice, boss })
            AssertStillPlaying(p);
        output.WriteLine($"{width}x{height}x{levels} -> {width}x{height}x{levels + 1}; growths: {string.Join(", ", grown)}");
    }
}
