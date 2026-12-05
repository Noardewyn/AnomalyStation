using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg.Boot;
using Anomaly.Core.Tests.Tg.M3Maps.T2;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.MultiZ;

/// <summary>
/// DV925: the searches tg runs on their own level reach through a tall room's open space (MetaStation Tall's monitors on its upper level), on the
/// fixture tests/fixtures/maps/t2/multiz.dmm (open space at (3, 3, 2) over the lower room).
/// </summary>
public class WallScreenTests
{
    [Fact]
    public void AVitalsDisplayOverOpenSpaceConnectsToTheTableBelowAndShowsItsPatient()
    {
        World world = T2Maps.Boot("multiz", out TgTestWorld.Log log);
        TgTestWorld.RunLevel(world, RUNLEVEL_GAME);
        obj_structure_table_optable table;
        obj_machinery_vitals_reader overHole, overFloor;
        using (world.Enter())
        {
            table = Dm.@new<obj_structure_table_optable>(locate(3, 3, 1));
            overHole = Dm.@new<obj_machinery_vitals_reader>(locate(3, 3, 2));
            overFloor = Dm.@new<obj_machinery_vitals_reader>(locate(2, 2, 2)); // a sealed floor between it and the table: tg's own level only
        }
        world.Step(20);
        using (world.Enter())
        {
            Assert.Same(table, overHole.connected);
            Assert.Null(overFloor.connected);
            mob_living_carbon_human patient = Dm.@new<mob_living_carbon_human>(locate(3, 3, 1));
            Waiting.NoSleep(table.set_patient(patient));
            Assert.Same(patient, overHole.patient);
            var states = Dm.each(overHole.overlays).OfType<IDmAppearance>().Select(o => o.icon_state).ToList();
            Assert.Contains("ekg", states);
            Assert.Contains("human_head", states);
            Assert.Empty(log.Runtimes);
        }

        using (world.Enter())
        {
            // the surgery's precise stats: the patient below sees the display over the open space (tg's view(4, patient))
            mob_living_carbon_human surgeon = Dm.@new<mob_living_carbon_human>(locate(2, 3, 1));
            var tend = Dm.@new<datum_surgery_operation_basic_tend_wounds>();
            Assert.True(Dm.truthy(tend.show_stats(surgeon, overHole.patient)));
            Assert.Empty(log.Runtimes);
        }
    }

    private static T Mapped<T>(int x, int y, int z, DmList edits) where T : atom
    {
        float previous = Dm.num(SSatoms.initialized);
        SSatoms.initialized = INITIALIZATION_INNEW_MAPLOAD;
        Dm.world.preloader_setup(edits, typeof(T));
        T made = Dm.@new<T>(locate(x, y, z));
        SSatoms.initialized = previous;
        return made;
    }

    [Fact]
    public void ABrigTimerOverOpenSpaceFindsItsCellBelow()
    {
        World w = T2Maps.Boot("multiz", out TgTestWorld.Log log);
        using (w.Enter())
        {
            Mapped<obj_structure_closet_secure_closet_brig>(3, 2, 1, Dm.list(Dm.kv("id", "Cell 1")));
            Mapped<obj_machinery_flasher>(4, 2, 1, Dm.list(Dm.kv("id", "Cell 1")));
            var timer = Mapped<obj_machinery_status_display_door_timer>(3, 3, 2, Dm.list(Dm.kv("id", "Cell 1")));
            Assert.Equal(1f, Dm.num(Dm.length(timer.closets)));
            Assert.Equal(1f, Dm.num(Dm.length(timer.flashers)));
            Assert.Empty(log.Runtimes);
        }
    }
}
