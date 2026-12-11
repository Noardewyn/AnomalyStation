using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The away missions through the real server on MetaStation with a headless client: the round start loads the museum (the host's
/// ROUNDSTART_AWAY with a config folder that enables it) on a new away level; Alice at the station's gateway control console picks its
/// gateway in tg's Gateway window and activates it; the window shows the map of the destination, whose turfs become her second eye, so
/// the museum's gateway reaches her client while she is still on the station, and the map's 3 by 3 tiles are its view area; she walks into the station's gateway, arrives in front
/// of the museum's gateway, and walks back into it to the station.
/// </summary>
public class AwayMissionGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static UiNode Shown(TguiWindows windows, ReplicaWorld replica, int index)
    {
        windows.Sync(replica.UiWindows, 1280, 720, 1);
        return windows.Get(index)?.Content;
    }

    // Walks the player north, as a player holding the forward key facing north, until its mob leaves level z (or the time runs out).
    private static void WalkNorthOffLevel(RealHeadlessWorld w, RealHeadlessWorld.Player p, mob m, float z, int maxTicks = 6 * Second)
    {
        for (int ticks = 0; ticks < maxTicks && In(w, () => m.z) == z; ticks++)
        {
            p.Keys = MoveKeys.Forward;
            p.Yaw = 0; // Godot's yaw: 0 faces north
            w.Run(1);
        }
        p.Keys = MoveKeys.None;
        w.Run(Second);
    }

    // A config folder whose awaymissionconfig.txt enables the museum alone; the round start loads it with ROUNDSTART_AWAY.
    private static string MuseumConfigFolder()
    {
        string folder = Directory.CreateTempSubdirectory("anomaly-away-").FullName;
        File.WriteAllText(Path.Combine(folder, "server.txt"), "");
        File.WriteAllText(Path.Combine(folder, "awaymissionconfig.txt"), "_maps/RandomZLevels/museum.dmm\n");
        return folder;
    }

    [MetaServerFact]
    public void A_player_activates_the_gateway_to_the_round_starts_mission_steps_through_and_comes_back()
    {
        string folder = MuseumConfigFolder();
        var config = new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, Map = "metastation", MapsFolder = MetaServer.Folder(), MoveSpeedScale = 1f,
            ConfigFile = Path.Combine(folder, "server.txt"), TgConfig = ["ROUNDSTART_AWAY", "GATEWAY_DELAY 0"],
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18743, TimeoutSteps = 40000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        mob aliceMob = w.MobOf(alice);
        ReplicaWorld sees = alice.Session.Replica;
        var windows = new TguiWindows { SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters), SendClose = window => alice.Session.UiClose(window) };
        w.Run(Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };

        // the round start loaded the museum on a new away level, behind its own gateway
        float stationZ = In(w, () => aliceMob.z);
        obj_machinery_gateway_centerstation home = In(w, () => GLOB.the_gateway);
        obj_machinery_computer_gateway_control console = In(w, () => Dm.each<obj_machinery_computer_gateway_control>(Dm.world).Single());
        obj_machinery_gateway_away away = In(w, () => Dm.each<obj_machinery_gateway_away>(Dm.world).Single());
        float awayZ = In(w, () => away.z);
        Assert.Equal(TRUE, In(w, () => SSmapping.level_trait(awayZ, ZTRAIT_AWAY)));
        Assert.Equal("Away Mission", In(w, () => ((datum_space_level)SSmapping.z_list[awayZ]).name));
        Assert.Same(home, In(w, () => console.G));
        turf homeFront = In(w, () => get_step(home, SOUTH)), awayFront = In(w, () => get_step(away, SOUTH));
        output.WriteLine($"home gateway {home.x},{home.y},{home.z}; the museum's {away.x},{away.y},{away.z}");

        // Alice at the console: tg's Gateway window lists the museum's gateway; she activates it
        turf beside = In(w, () => new float[] { SOUTH, NORTH, EAST, WEST }.Select(d => get_step(console, d)).First(t => t is turf_open && !Dm.truthy(t.density)
            && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density))));
        Do(w, () => Waiting.NoSleep(aliceMob.forceMove(beside)));
        w.Run(Second);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, console.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        UiWindowState state = Assert.Single(sees.UiWindows.Tgui());
        Assert.Equal("Gateway", state.Interface);
        string destination = In(w, () => Dm.str(REF(away.destination)));
        UiNode tree = Shown(windows, sees, state.Window);
        UiNode activate = tree.Walk().Single(n => n.Key == "dest:" + destination).Walk().Single(n => n.Key == "activate");
        Assert.False(sees.TryGet(away.dm_id, out _), "the museum's gateway is not Alice's before the view shows it");
        activate.OnClick();
        w.Run(2 * Second);
        Assert.Same(away.destination, In(w, () => home.target));
        Assert.Same(home.destination, In(w, () => away.target)); // the far gateway opens back to the station
        Assert.True(In(w, () => Dm.truthy(home.transport_active) && Dm.truthy(away.transport_active)));

        // the window draws the destination's map; its turfs (tg's TURF_NEIGHBORS of the arrival turf) are Alice's second eye
        tree = Shown(windows, sees, state.Window);
        string mapKey = In(w, () => Dm.str(home.portal_visuals.assigned_map));
        Assert.Contains(tree.Walk(), n => n.Kind == UiKind.ByondUi && n.MapRef == mapKey);
        Assert.Equal(8, In(w, () => home.portal_visuals.vis_contents.len));
        Assert.True(sees.TryGet(away.dm_id, out _), "the museum's gateway reaches Alice through the console's view");
        // the map's tiles reach her client as its view area, on the museum's level around the arrival turf: the window draws them from
        // above there, though that level is no part of her own stack (D383)
        ViewArea area = Assert.Single(sees.ViewAreas, a => a.Map == mapKey);
        Assert.Equal(0, area.ScreenId);
        Assert.Equal((int)awayZ, area.Z);
        Assert.Equal(((int)awayFront.x - 1, (int)awayFront.y - 1, (int)awayFront.x + 1, (int)awayFront.y + 1), (area.X1, area.Y1, area.X2, area.Y2));
        alice.Session.UiClose(state.Window);
        w.Run(Second);

        // through the station's gateway to the museum: she arrives in front of its gateway
        Do(w, () => Waiting.NoSleep(aliceMob.forceMove(homeFront)));
        w.Run(Second);
        WalkNorthOffLevel(w, alice, aliceMob, stationZ);
        Assert.Equal(awayZ, In(w, () => aliceMob.z));
        Assert.Same(awayFront, In(w, () => aliceMob.loc));
        Assert.True(sees.TryGet(aliceMob.dm_id, out ReplicaEntity there) && there.State.Z == (int)awayZ, "Alice's client shows her on the away level");
        Assert.Equal((int)awayZ, alice.Session.Prediction.RenderPosition().Z); // her own capsule, which her camera follows
        output.WriteLine($"Alice arrives at {awayFront.x},{awayFront.y},{awayFront.z} in {In(w, () => get_area(aliceMob).GetType().Name)}");

        // and back the same way
        WalkNorthOffLevel(w, alice, aliceMob, awayZ);
        Assert.Equal(stationZ, In(w, () => aliceMob.z));
        Assert.Same(homeFront, In(w, () => aliceMob.loc));
        Assert.True(sees.TryGet(aliceMob.dm_id, out ReplicaEntity back) && back.State.Z == (int)stationZ, "Alice's client shows her back on the station");
        Assert.True(runtimes.Count == 0, string.Join("\n----\n", runtimes));
        Directory.Delete(folder, recursive: true);
    }

    // An admin's Load Away Mission in the round (tg's mapping.dm verb; SSmapping.add_new_zlevel after the players joined): both joined
    // clients get the grown map before the Delta that names the new level, keep everything they held (no Snapshot again) and stay; Boss,
    // the admin, jumps onto the secret museum and his client has its turfs and its gateway; a wall built there reaches Alice on the station.
    [MetaServerFact]
    public void An_away_mission_an_admin_loads_mid_round_reaches_the_joined_clients()
    {
        string folder = MuseumConfigFolder();
        File.WriteAllText(Path.Combine(folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(folder, "admins.txt"), "Boss = Host\n");
        var config = new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, Map = "metastation", MapsFolder = MetaServer.Folder(), MoveSpeedScale = 1f,
            ConfigFile = Path.Combine(folder, "server.txt"), TgConfig = ["GATEWAY_DELAY 0"],
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18745, TimeoutSteps = 40000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice"), boss = w.Join("Boss");
        mob bossMob = w.MobOf(boss);
        w.Run(Second);
        int levels = In(w, () => (int)Dm.world.maxz);
        Assert.Empty(In(w, () => Dm.each<obj_machinery_gateway_away>(Dm.world).ToList()));
        var grown = new List<MapGrowth>();
        alice.Session.Replica.MapGrown += grown.Add;
        boss.Session.Replica.MapGrown += grown.Add;

        MidRoundLevelGameplayTests.LoadAwayMission(w, boss, "museum", gatewayOnStation: true);
        obj_machinery_gateway_away away = In(w, () => Dm.each<obj_machinery_gateway_away>(Dm.world).Single());
        int awayZ = In(w, () => (int)away.z), maxz = In(w, () => (int)Dm.world.maxz);
        Assert.True(awayZ > levels, $"the museum is on level {awayZ}, the station had {levels}");
        foreach (RealHeadlessWorld.Player p in new[] { alice, boss })
        {
            MidRoundLevelGameplayTests.AssertStillPlaying(p);
            Assert.Equal(maxz, p.Session.Replica.Map.Levels);
        }
        Assert.Equal(levels, grown.Min(g => g.OldLevels));
        Assert.All(grown, g => Assert.False(g.Relaid)); // MetaStation is as wide as the museum: levels only
        turf awayFront = In(w, () => get_step(away, SOUTH));
        int fx = (int)awayFront.x, fy = (int)awayFront.y;
        Assert.Equal(In(w, () => DmTypes.PathOf(awayFront.GetType())), alice.Session.Replica.TurfTypeAt(fx, fy, awayZ));

        // Boss jumps onto the museum's arrival tile: his client has him there, with the museum's gateway in front of him
        boss.Session.DevCommand($"tp me {fx} {fy} {awayZ}");
        w.Run(2 * Second);
        Assert.Same(awayFront, In(w, () => bossMob.loc));
        Assert.True(boss.Session.Replica.TryGet(bossMob.dm_id, out ReplicaEntity there) && there.State.Z == awayZ, "Boss's client has him on the museum");
        Assert.True(boss.Session.Replica.TryGet(away.dm_id, out ReplicaEntity gateway) && gateway.State.Z == awayZ, "the museum's gateway reaches Boss");
        Assert.Equal(awayZ, boss.Session.Prediction.RenderPosition().Z);

        // a wall built beside him on the new level reaches Alice on the station
        turf built = In(w, () => (turf)Waiting.NoSleep(locate(fx + 2, fy, awayZ).ChangeTurf(typeof(turf_closed_wall))));
        w.Run(Second);
        Assert.Equal("/turf/closed/wall", alice.Session.Replica.TurfTypeAt(fx + 2, fy, awayZ));
        Assert.True(alice.Session.Replica.IsSolidServer(fx + 2, fy, awayZ));
        foreach (RealHeadlessWorld.Player p in new[] { alice, boss })
            MidRoundLevelGameplayTests.AssertStillPlaying(p);
        output.WriteLine($"the museum on level {awayZ} of {maxz}; {grown.Count} growths; Boss at {fx},{fy}; {built.GetType().Name} built");
        Directory.Delete(folder, recursive: true);
    }

    // The console's teleport onto the museum, whose ztrait injector makes its level secret (tg's ZTRAIT_SECRET): mob/abstract_move keeps
    // Alice, no admin, on the station and the console says why; Boss, an admin, arrives, and his own client follows him to the away level.
    [MetaServerFact]
    public void The_console_teleport_takes_only_an_admin_onto_the_secret_museum_and_his_client_follows()
    {
        string folder = MuseumConfigFolder();
        File.WriteAllText(Path.Combine(folder, "admin_ranks.txt"), "Name = Host\nInclude = EVERYTHING\nExclude =\nEdit = EVERYTHING\n");
        File.WriteAllText(Path.Combine(folder, "admins.txt"), "Boss = Host\n");
        var config = new ServerConfig
        {
            Seed = 7, Console = false, StatusEveryTicks = 100000, Map = "metastation", MapsFolder = MetaServer.Folder(), MoveSpeedScale = 1f,
            ConfigFile = Path.Combine(folder, "server.txt"), TgConfig = ["ROUNDSTART_AWAY", "GATEWAY_DELAY 0"],
        };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18744, TimeoutSteps = 40000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice"), boss = w.Join("Boss");
        mob aliceMob = w.MobOf(alice), bossMob = w.MobOf(boss);
        var heard = new List<string>();
        alice.Client.ServerTextReceived += t => heard.Add(t.Html ?? "");
        w.Run(Second);
        float awayZ = In(w, () => Dm.each<obj_machinery_gateway_away>(Dm.world).Single().z);
        Assert.True(In(w, () => Dm.truthy(is_secret_level(awayZ))), "the museum's level is secret");
        float stationZ = In(w, () => aliceMob.z);

        alice.Session.DevCommand($"tp me 110 100 {awayZ}");
        w.Run(Second);
        Assert.Equal(stationZ, In(w, () => aliceMob.z));
        Assert.Contains(heard, line => line.Contains("was not moved") && line.Contains("secret level"));

        boss.Session.DevCommand($"tp me 110 100 {awayZ}");
        w.Run(Second);
        Assert.Same(In(w, () => locate(110, 100, (int)awayZ)), In(w, () => bossMob.loc));
        Assert.True(boss.Session.Replica.TryGet(bossMob.dm_id, out ReplicaEntity there) && there.State.Z == (int)awayZ, "Boss's client has him on the away level");
        (float x, float y, int z) = boss.Session.Prediction.RenderPosition();
        Assert.Equal(((int)awayZ, 110, 100), (z, (int)MathF.Round(x), (int)MathF.Round(y)));
        Directory.Delete(folder, recursive: true);
    }
}
