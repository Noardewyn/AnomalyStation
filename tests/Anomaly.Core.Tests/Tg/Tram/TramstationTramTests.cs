using System.IO;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.P2;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.Tram;

/// <summary>
/// The tram port: tg's Tramstation (maps/map_jsons/tramstation.json) booted whole; its tram links its platforms, cabinet and
/// landmarks, and a call button sends it along the line to the button's platform, carrying what stands on it. The boot takes a
/// minute, so these are Meta facts (left out of the quick run).
/// </summary>
public class TramstationTramTests
{
    private static string Folder()
    {
        string folder = MetaMaps.Folder();
        return folder != null && File.Exists(Path.Combine(folder, "map_jsons", "tramstation.json")) ? folder : null;
    }

    // Tramstation's modular map roots read strings/modular_maps/Tramstation.toml (modular_map_loader.dm:30), which the world does not
    // hold yet: each root's load stops at the read and its maintenance room stays unloaded (an open item; with the toml and the
    // converted rooms the station's init hangs, a room's template load inside the station's own map load)
    private static List<Exception> Unexpected(TgTestWorld.Log log)
        => log.Runtimes.Where(e => !(e.ToString() ?? "").Contains("load_map", StringComparison.Ordinal)).ToList();

    private static World Boot(string folder, out TgTestWorld.Log log)
    {
        World world = TgTestWorld.Boot(out log, configure: w => MapSeam.Select(w, new MapSelection(folder, "tramstation")), compiledMap: TgWorld.CompiledMap, maxTicks: 600);
        TgTestWorld.RunLevel(world, RUNLEVEL_GAME);
        world.Step(20);
        return world;
    }

    private static datum_transport_controller_linear_tram Tram()
    {
        DmList trams = (DmList)SStransport.transports_by_type[TRANSPORT_TYPE_TRAM];
        Assert.NotNull(trams);
        return Assert.Single(Dm.each<datum_transport_controller_linear_tram>(trams));
    }

    [MetaFact]
    public void TheMiningShuttlesAreLoadedWithAir()
    {
        string folder = Folder();
        if (folder == null)
            return;
        World world = Boot(folder, out TgTestWorld.Log log);
        using (world.Enter())
        {
            AssertAir(Dm.each<turf_open>(Dm.world).Where(t => t.loc is area_shuttle_mining).ToList(), "at the station");
        }
        // flown down: the station's docks face east and Lavaland's west, so each shuttle turns round on the way
        foreach ((string shuttle, string dock) in new[] { ("mining", "mining_away"), ("mining_common", "lavaland_common_away") })
        {
            obj_docking_port_mobile port;
            using (world.Enter())
            {
                port = (obj_docking_port_mobile)SSshuttle.getShuttle(shuttle);
                port.request((obj_docking_port_stationary)SSshuttle.getDock(dock));
            }
            for (int i = 0; i < 1200; i++)
            {
                world.Step();
                using (world.Enter())
                {
                    if (port.get_docked() is obj_docking_port_stationary d && Dm.eq(d.shuttle_id, dock))
                        break;
                }
            }
            world.Step(20);
            using (world.Enter())
            {
                Assert.Equal(dock, Dm.str(((obj_docking_port_stationary)port.get_docked()).shuttle_id));
                AssertAir(Dm.each<turf_open>(port.return_turfs()).Where(t => t.loc is area_shuttle).ToList(), shuttle + " on Lavaland");
            }
        }
    }

    private static void AssertAir(List<turf_open> floors, string where)
    {
        floors = floors.Where(t => t is not turf_open_floor_plating_airless).ToList();
        Assert.NotEmpty(floors);
        var empty = floors.Where(t => t.air == null || Dm.num(t.air.total_moles()) < 50).ToList();
        Assert.True(empty.Count == 0, where + ": " + string.Join("; ", empty.Take(10).Select(t => $"{t.GetType().Name} {t.x},{t.y},{t.z} {t.loc.GetType().Name} moles {(t.air == null ? -1 : Dm.num(t.air.total_moles()))}")));
    }

    [MetaFact]
    public void ACallButtonSendsTheTramToItsPlatformCarryingWhatStandsOnIt()
    {
        string folder = Folder();
        if (folder == null)
            return;
        World world = Boot(folder, out TgTestWorld.Log log);
        datum_transport_controller_linear_tram tram;
        obj_effect_landmark_transport_nav_beacon_tram_platform target;
        obj_item_wrench rider;
        float startX;
        using (world.Enter())
        {
            Assert.Empty(Unexpected(log));
            tram = Tram();
            Assert.NotNull(tram.paired_cabinet);
            Assert.NotNull(tram.idle_platform);
            Assert.True(Dm.truthy(tram.controller_operational));
            Assert.NotEmpty(Dm.each<obj_structure_transport_linear_tram>(tram.transport_modules));

            // the call button of a platform the tram does not stand at
            obj_item_assembly_control_transport_call_button button = Dm.each<obj_item_assembly_control_transport_call_button>()
                .First(b => !Dm.eq(b.specific_transport_id, null) && Dm.eq(b.specific_transport_id, tram.specific_transport_id) && !Dm.eq(b.id, tram.idle_platform.platform_code));
            target = Dm.each<obj_effect_landmark_transport_nav_beacon_tram_platform>()
                .First(p => Dm.eq(p.specific_transport_id, tram.specific_transport_id) && Dm.eq(p.platform_code, button.id));

            obj_structure_transport_linear_tram platform = Dm.each<obj_structure_transport_linear_tram>(tram.transport_modules).First();
            rider = Dm.@new<obj_item_wrench>(platform.locs[1]);
            startX = rider.x;
            Waiting.Detach(button.activate());
        }
        world.Step(20);
        using (world.Enter())
        {
            Assert.True(Dm.truthy(tram.controller_active), "the tram took the call");
            Assert.Equal(startX, rider.x); // the door chime (1.4 s) and the doors' closing (3 s) come first
        }
        world.Step(120);
        using (world.Enter())
            Assert.NotEqual(startX, rider.x); // the wrench rides with it
        for (int i = 0; i < 60; i++)
        {
            using (world.Enter())
                if (!Dm.truthy(tram.controller_active))
                    break;
            world.Step(20);
        }
        using (world.Enter())
        {
            Assert.False(Dm.truthy(tram.controller_active), "the tram stopped");
            Assert.Same(target, tram.idle_platform);
            Assert.Empty(Unexpected(log));
        }
    }
}
