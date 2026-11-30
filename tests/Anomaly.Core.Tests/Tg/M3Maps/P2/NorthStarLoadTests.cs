using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tg;
using Xunit;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.M3Maps.P2;

/// <summary>
/// The North Star (maps/map_jsons/northstar.json, DV796): tg's four-deck station, taken from tg's history and brought up to the
/// snapshot's paths, boots whole: its four levels load, its round-start shuttles stand at their docks, and nothing runtimes.
/// The boot takes a minute, so these are Meta facts (left out of the quick run).
/// </summary>
public class NorthStarLoadTests
{
    private readonly ITestOutputHelper _output;

    public NorthStarLoadTests(ITestOutputHelper output) => _output = output;

    private static string Folder()
    {
        string folder = MetaMaps.Folder();
        return folder != null && File.Exists(Path.Combine(folder, "map_jsons", "northstar.json")) ? folder : null;
    }

    [MetaFact]
    public void The_north_star_boots_with_its_shuttles_docked()
    {
        string folder = Folder();
        if (folder == null)
            return;
        (World world, TgTestWorld.Log log) = MetaMemoryGate.Boot(() =>
        {
            World w = TgTestWorld.Boot(out TgTestWorld.Log l, configure: x => MapSeam.Select(x, new MapSelection(folder, "northstar")), compiledMap: TgWorld.CompiledMap, maxTicks: 600);
            return (w, l);
        });
        using (world.Enter())
        {
            foreach (Exception e in log.Runtimes)
                _output.WriteLine("runtime: " + e);
            _output.WriteLine($"world {Dm.world.maxx}x{Dm.world.maxy}x{Dm.world.maxz}, map {SSmapping.current_map.map_name}");
            var docked = new Dictionary<string, string>();
            foreach (obj_docking_port_mobile m in Dm.each<obj_docking_port_mobile>(SSshuttle.mobile_docking_ports))
            {
                var dock = m.get_docked() as obj_docking_port_stationary;
                docked[Dm.str(m.shuttle_id)] = Dm.str(dock?.shuttle_id);
                _output.WriteLine($"{m.shuttle_id}: at {m.x},{m.y},{m.z} dir {m.dir}, docked at {dock?.shuttle_id}, {m.turf_count} turfs");
            }
            Assert.Empty(log.Runtimes);
            Assert.Equal("NorthStar", SSmapping.current_map.map_name);
            Assert.Equal(4, ((DmList)SSmapping.levels_by_trait(ZTRAIT_STATION)).len);
            Assert.Equal(new[] { "arrival", "backup", "cargo", "colony_drop", "emergency", "ferry", "laborcamp", "mining", "mining_common", "pod", "pod_2", "pod_3" }, docked.Keys.OrderBy(k => k, StringComparer.Ordinal));
            Assert.Equal("arrival_stationary", docked["arrival"]);
            Assert.Equal("mining_home", docked["mining"]);
            Assert.Equal("commonmining_home", docked["mining_common"]);
            Assert.Equal("laborcamp_home", docked["laborcamp"]);
            Assert.Equal("emergency_away", docked["emergency"]);
            Assert.NotNull(SSshuttle.arrivals);
        }
    }
}
