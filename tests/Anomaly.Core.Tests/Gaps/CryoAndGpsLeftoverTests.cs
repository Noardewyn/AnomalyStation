using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The radar tower's GPS signal (mining_weather_monitor.dm:77), the communications console's board tracker (_computer.dm:121),
/// and the cryo cell's beaker in an explosion and its occupant visual on a z change (cryo.dm:148, :320).
/// </summary>
public class CryoAndGpsLeftoverTests
{
    private const int Second = 20;

    private static datum_component_gps Gps(AudioRoom r, datum holder) => r.In(() => holder.GetComponent(typeof(datum_component_gps)) as datum_component_gps);

    [Fact]
    public void TheRadarTowerSendsAGpsSignal()
    {
        var r = new AudioRoom(9, 9, seed: 17011);
        var tower = r.In(() => Dm.@new<obj_machinery_power_weather_tower>(locate(4, 4, 1)));
        r.Step(Second);
        datum_component_gps gps = Gps(r, tower);
        Assert.NotNull(gps);
        Assert.Equal("Radar Tower", gps.gpstag);
        r.In(() => qdel(tower));
        r.Step(Second);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCommunicationsConsoleTagsItsBoardOnce()
    {
        var r = new AudioRoom(9, 9, seed: 17012);
        var console = r.In(() => Dm.@new<obj_machinery_computer_communications>(locate(4, 4, 1)));
        r.Step(Second);
        var board = r.In(() => Dm.each<obj_item_circuitboard_computer>(console.contents).Single());
        Assert.Null(Gps(r, board));

        r.In(() => Waiting.NoSleep(console.imprint_gps("Encrypted Communications Channel")));
        datum_component_gps gps = Gps(r, board);
        Assert.NotNull(gps);
        Assert.Equal("Encrypted Communications Channel", gps.gpstag);

        r.In(() => Waiting.NoSleep(console.imprint_gps("Another Signal")));
        Assert.Same(gps, Gps(r, board));
        Assert.Equal("Encrypted Communications Channel", gps.gpstag);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACryoCellsBeakerTakesItsShareOfAnExplosion()
    {
        var r = new AudioRoom(9, 9, seed: 17013);
        var cell = r.In(() => Dm.@new<obj_machinery_cryo_cell>(locate(4, 4, 1)));
        var beaker = r.In(() => Dm.@new<obj_item_reagent_containers_cup_beaker_cryoxadone>(cell));
        r.In(() => cell.beaker = beaker);
        r.Step(Second);

        r.In(() => Waiting.NoSleep(cell.contents_explosion(EXPLODE_HEAVY, cell)));
        Assert.True(r.In(() => Dm.@in(beaker, SSexplosions.med_mov_atom)), "a heavy blast reaches the beaker inside");
        Assert.False(r.In(() => Dm.@in(beaker, SSexplosions.high_mov_atom)));
        r.In(() => Dm.remove(ref SSexplosions.med_mov_atom, beaker));

        r.In(() => Waiting.NoSleep(cell.contents_explosion(EXPLODE_LIGHT, cell)));
        Assert.True(r.In(() => Dm.@in(beaker, SSexplosions.low_mov_atom)), "a light blast reaches the beaker inside");
        r.In(() => Dm.remove(ref SSexplosions.low_mov_atom, beaker));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACryoCellsOccupantVisualKeepsItsTruePlaneOnAZChange()
    {
        var r = new AudioRoom(9, 9, seed: 17014);
        var cell = r.In(() => Dm.@new<obj_machinery_cryo_cell>(locate(4, 4, 1)));
        r.Step(Second);
        float plane = r.In(() => cell.occupant_vis.plane);
        var here = r.In(() => (turf)locate(4, 4, 1));
        var there = r.In(() => (turf)locate(5, 4, 1));

        r.In(() => Waiting.NoSleep(cell.on_changed_z_level(here, there, Dm.FALSE, null)));
        Assert.Equal(Dm.num(r.In(() => MUTATE_PLANE(Dm.num(PLANE_TO_TRUE(plane)), there))), r.In(() => cell.occupant_vis.plane));
        r.AssertNoRuntimes();
    }
}
