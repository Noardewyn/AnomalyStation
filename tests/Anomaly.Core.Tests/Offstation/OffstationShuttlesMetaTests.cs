using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.P2;
using Anomaly.Core.Tg;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The shuttles the off-station campaign converted, on MetaStation: the white ship's templates, the ruins' own shuttles and the rest of
/// the emergency catalogue are mounted; the Scrapheap Challenge loads with its modular pieces filled in, and the Arena loads its arena
/// level, whose portals carry a crewmember into the arena and keep them there until they bring a head.
/// </summary>
public class OffstationShuttlesMetaTests
{
    private readonly ITestOutputHelper _output;

    public OffstationShuttlesMetaTests(ITestOutputHelper output) => _output = output;

    private static readonly string[] Mounted =
    {
        "whiteship_meta", "whiteship_pubby", "whiteship_box", "whiteship_cere", "whiteship_kilo", "whiteship_donut", "whiteship_delta",
        "whiteship_tram", "whiteship_birdshot", "whiteship_personalshuttle", "whiteship_obelisk", "ruin_caravan_victim",
        "ruin_cyborg_mothership", "ruin_pirate_cutter", "ruin_syndicate_dropship", "ruin_syndicate_fighter_shiv", "emergency_arena",
        "emergency_scrapheap", "emergency_pod", "emergency_cramped",
    };

    [MetaFact]
    public void The_Scrapheap_loads_its_pieces_and_the_Arena_its_level_with_working_portals()
    {
        World world = MetaMaps.Boot(out TgTestWorld.Log log);
        int bootRuntimes = log.Runtimes.Count;
        float levels;
        using (world.Enter())
        {
            foreach (string id in Mounted)
                Assert.True(SSmapping.shuttle_templates[id] is datum_map_template_shuttle, id + " is mounted");

            // the Scrapheap: its modular map roots load their pieces and go
            Waiting.Detach(SSshuttle.action_load((datum_map_template_shuttle)SSmapping.shuttle_templates["emergency_scrapheap"], replace: TRUE));
        }
        for (int i = 0; i < 40; i++)
            world.Step(); // the roots load their pieces detached, as tg's do from Initialize
        using (world.Enter())
        {
            Assert.Empty(Dm.each<obj_modular_map_root>(Dm.world));
            int shuttleTurfs = Dm.each<turf>(SSshuttle.emergency.return_turfs()).Count();
            _output.WriteLine($"Scrapheap: {shuttleTurfs} turfs");

            // the Arena: its post_load loads the arena level once
            levels = Dm.world.maxz;
            Waiting.Detach(SSshuttle.action_load((datum_map_template_shuttle)SSmapping.shuttle_templates["emergency_arena"], replace: TRUE));
        }
        for (int i = 0; i < 40; i++)
            world.Step();
        using (world.Enter())
        {
            foreach (Exception e in log.Runtimes.Skip(bootRuntimes))
                _output.WriteLine($"runtime: {e.GetType().Name}: {e.Message} {e.StackTrace}");
            Assert.Equal(levels + 1, Dm.world.maxz);
            var entrances = Dm.each<obj_effect_landmark_shuttle_arena_entrance>(GLOB.landmarks_list).ToList();
            var safe = Dm.each<obj_effect_landmark_shuttle_arena_safe>(GLOB.landmarks_list).ToList();
            Assert.NotEmpty(entrances);
            Assert.NotEmpty(safe);

            // a crewmember steps into the entrance portal: carried to the arena, in a mayhem
            var portal = Dm.each<obj_effect_forcefield_arena_shuttle_entrance>(Dm.world).First();
            var bob = Dm.@new<mob_living_carbon_human>(get_step(portal, SOUTH));
            portal.Bumped(bob);
            Assert.Contains(bob.loc, entrances.Select(e => (object)get_turf(e)));
            Assert.NotNull(bob.has_status_effect(typeof(datum_status_effect_mayhem)));

            // the exit portal refuses them empty-handed, and takes a dragged head for the hall of champions and a skeleton key
            var exit = Dm.each<obj_effect_forcefield_arena_shuttle>(Dm.world).First();
            object before = bob.loc;
            exit.Bumped(bob);
            Assert.Same(before, bob.loc);
            var head = Dm.@new<obj_item_bodypart_head>(bob.loc);
            Waiting.NoSleep(bob.start_pulling(head));
            Assert.Same(head, bob.pulling);
            exit.Bumped(bob);
            Assert.Contains(bob.loc, safe.Select(e => (object)get_turf(e)));
            Assert.True(QDELETED(head));
            Assert.NotNull(Dm.locate<obj_item_skeleton_key>(bob.contents));
        }
        foreach (Exception e in log.Runtimes.Skip(bootRuntimes))
            _output.WriteLine($"runtime: {e.GetType().Name}: {e.Message}");
        Assert.Equal(bootRuntimes, log.Runtimes.Count);
    }
}
