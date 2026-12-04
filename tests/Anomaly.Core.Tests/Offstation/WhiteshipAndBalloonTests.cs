using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The white ship's consoles (`shuttle_consoles/white_ship.dm`): the bridge console's distress signal and the navigation computer
/// that a war declaration jams; and `admin/fun_balloon.dm`: the sentience balloon's pop and the station crash marker that moves the
/// emergency shuttle's station dock.
/// </summary>
public class WhiteshipAndBalloonTests
{
    private const int Second = 20;

    [Fact]
    public void The_bridge_console_broadcasts_the_white_ships_distress_signal()
    {
        var r = new AudioRoom(9, 9, seed: 81);
        var console = r.In(() => Dm.@new<obj_machinery_computer_shuttle_white_ship_bridge>(locate(4, 4, 1)));
        var gps = r.In(() => console.GetComponent(typeof(datum_component_gps)) as datum_component_gps);
        Assert.NotNull(gps);
        Assert.Equal(SPACE_SIGNAL_GPSTAG_WHITE_SHIP, gps.gpstag);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_navigation_computer_joins_the_war_declaration_jam_list_until_destroyed()
    {
        var r = new AudioRoom(9, 9, seed: 82);
        var docker = r.In(() => Dm.@new<obj_machinery_computer_camera_advanced_shuttle_docker_whiteship>(locate(4, 4, 1)));
        Assert.True(r.In(() => GLOB.jam_on_wardec.Contains(docker)));
        r.In(() => qdel(docker));
        Assert.False(r.In(() => GLOB.jam_on_wardec.Contains(docker)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Popping_the_sentience_balloon_runs_its_ghost_poll_and_pops_it()
    {
        var r = new AudioRoom(9, 9, seed: 83);
        var bob = r.Join(3, 4, "Bob");
        var balloon = r.In(() => Dm.@new<obj_effect_fun_balloon_sentience>(locate(4, 4, 1)));
        r.In(() => Waiting.Detach(balloon.ui_act("pop", Dm.list(), Dm.@new<datum_tgui>(bob, balloon, "SentienceFunBalloon"))));
        Assert.Equal(TRUE, balloon.popped);
        r.Step(11 * Second); // with no ghost to ask, the poll ends at once
        Assert.True(r.In(() => QDELETED(balloon)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_emergency_shuttle_balloon_waits_for_a_called_shuttle()
    {
        var r = new AudioRoom(9, 9, seed: 84);
        var balloon = r.In(() => Dm.@new<obj_effect_fun_balloon_sentience_emergency_shuttle>(locate(4, 4, 1)));
        Assert.Equal(FALSE, r.In(() => balloon.check()));
        r.In(() => balloon.process(2));
        Assert.Equal(0f, balloon.popped);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_station_crash_marker_moves_the_emergency_dock_into_the_station()
    {
        var r = new AudioRoom(41, 41, seed: 85);
        var dock = r.In(() =>
        {
            var d = Dm.@new<obj_docking_port_stationary>(locate(20, 20, 1));
            d.shuttle_id = "emergency_home";
            d.dir = NORTH;
            Dm.combine(SSshuttle.stationary_docking_ports, d);
            return d;
        });
        var crash = r.In(() => Dm.@new<obj_effect_station_crash>(locate(5, 5, 1)));
        Assert.True(r.In(() => QDELETED(crash)));
        Assert.Equal(20f, dock.x);
        float moved = 20 - dock.y; // the dock faces north, so it moves south, by the crash strength
        Assert.InRange(moved, crash.min_crash_strength, crash.max_crash_strength);
        r.AssertNoRuntimes();
    }
}
