using System.IO;
using Anomaly.Client.Shared.Editor;
using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Server.Replication;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Client.Editor;

/// <summary>
/// A shuttle map opened alone in the editor: a diagonal corner wall on the map's edge found no turf past it for its underlay, and the runtime ended
/// SSicon_smooth's Initialize, so the walls queued after it kept their unjoined picture (shuttle_wall-0).
/// </summary>
public sealed class EditorShuttleSmoothingTests
{
    [Fact]
    public void AShuttleMapsWallsJoinInTheEditorsWorld()
    {
        string file = Path.Combine(RepoRoot(), "maps", "shuttles", "arrival", "arrival_box.as3dmap");
        using EditorSession session = EditorSession.Open(file);
        (string folder, string name, _) = EditorFeed.MapsOf(session.Document, file, Path.GetFileName(file));
        var net = new LoopbackNetwork(new LoopbackOptions { Seed = 1, TimeoutSteps = int.MaxValue });
        var config = new ServerConfig { Seed = 1, Port = 7791, Console = false, StatusEveryTicks = int.MaxValue, Map = name, MapsFolder = folder, Lobby = true, MapEditor = true };
        var output = new StringWriter();
        using var host = new ServerHost(config, net.CreateServer(), new Replicator(new ReplicatorOptions { Interest = null, MapMarkers = true }), output: output, errors: output);
        host.Start();
        for (int tick = 0; !host.JoinsOpen && tick < 3000; tick++)
        {
            host.RunTick();
            net.Advance();
        }
        Assert.True(host.JoinsOpen, output.ToString());
        Assert.DoesNotContain("set_smoothed_icon_state", output.ToString());
        using (host.World.Enter())
        {
            var walls = new List<turf_closed_wall_mineral_titanium>();
            for (int y = 1; y <= (int)Dm.world.maxy; y++)
            {
                for (int x = 1; x <= (int)Dm.world.maxx; x++)
                {
                    if (Builtins.locate(x, y, 1) is turf_closed_wall_mineral_titanium wall)
                        walls.Add(wall);
                }
            }
            Assert.True(walls.Count > 10);
            Assert.All(walls, w => Assert.False(Dm.truthy(Dm.bitand(w.smoothing_flags, SMOOTH_QUEUED)), "a wall still waits in the smoothing queue: " + w.icon_state));
            Assert.Contains(walls, w => w.icon_state is string state && state != "shuttle_wall-0" && !state.EndsWith("-diagonal", StringComparison.Ordinal));
        }
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AnomalyStation.sln")))
                return dir.FullName;
        }
        throw new InvalidOperationException("no repository root above " + AppContext.BaseDirectory);
    }
}
