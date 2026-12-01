using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Silicons;

/// <summary>
/// The camera net follows what hides a tile (SScameras' update_visibility and bare_major_chunk_change): an opaque object built between
/// a camera and a tile hides the tile and its deletion shows it again (objs.dm:70,76); an airlock that opens shows the tile behind it
/// and hides it again as it closes (lighting_atom.dm:88, set_opacity); a wall built there hides it and its removal shows it (the turf
/// change, change_turf.dm:198). A motion-monitored area (areas.dm:228, the monitored area component) hands a living mob that walks in to
/// its motion camera, which raises the motion alarm.
/// </summary>
public class CameraVisibilityTests
{
    private const int Second = 20;

    // A room lit by nothing but powered for free (the toy room has no APC), with a camera at its west end looking east along y = 5.
    private static (AudioRoom R, obj_machinery_camera Camera) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        r.In(() => (get_area(locate(6, 5, 1)) as area).requires_power = FALSE);
        var camera = r.In(() => Dm.@new<obj_machinery_camera>(locate(2, 5, 1)));
        r.Step(Second);
        return (r, camera);
    }

    private static bool Seen(AudioRoom r, int x, int y) => r.In(() => SScameras.is_visible_by_cameras(locate(x, y, 1)));

    [Fact]
    public void AnOpaqueObjectBuiltBetweenHidesTheTileAndItsDeletionShowsIt()
    {
        var (r, _) = Room(15130);
        Assert.True(Seen(r, 6, 5), "the camera sees down the room");
        // a false wall is an opaque structure (tg's /obj/structure/falsewall, opacity TRUE)
        var wall = r.In(() => Dm.@new<obj_structure_falsewall>(locate(5, 5, 1)));
        r.Step(Second);
        r.In(() => Assert.True(Dm.truthy(wall.opacity)));
        Assert.False(Seen(r, 6, 5), "the false wall hides the tile behind it");
        Assert.True(Seen(r, 4, 5), "the tile before it is still seen");
        r.In(() => qdel(wall));
        r.Step(Second);
        Assert.True(Seen(r, 6, 5), "with the false wall gone the tile is seen again");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAirlockThatOpensShowsTheTileBehindItAndHidesItAsItCloses()
    {
        var (r, _) = Room(15131);
        var door = r.In(() => Dm.@new<obj_machinery_door_airlock>(locate(5, 5, 1)));
        r.Step(Second);
        Assert.False(Seen(r, 6, 5), "the closed airlock hides the tile behind it");
        r.In(() => Waiting.Detach(door.open()));
        r.Step(2 * Second);
        r.In(() => Assert.False(Dm.truthy(door.density)));
        Assert.True(Seen(r, 6, 5), "the open airlock shows it");
        r.In(() => Waiting.Detach(door.close()));
        r.Step(2 * Second);
        r.In(() => Assert.True(Dm.truthy(door.opacity)));
        Assert.False(Seen(r, 6, 5), "closed again it hides it");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AWallBuiltBetweenHidesTheTileAndItsRemovalShowsIt()
    {
        var (r, _) = Room(15132);
        Assert.True(Seen(r, 6, 5));
        turf spot = r.In(() => locate(5, 5, 1));
        r.In(() => Waiting.NoSleep(spot.ChangeTurf(typeof(turf_closed_wall))));
        r.Step(Second);
        Assert.False(Seen(r, 6, 5), "the wall hides the tile behind it");
        r.In(() => Waiting.NoSleep(locate(5, 5, 1).ChangeTurf(typeof(turf_open_floor_iron))));
        r.Step(Second);
        Assert.True(Seen(r, 6, 5), "the floor shows it again");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMotionMonitoredAreaHandsAnIntruderToItsMotionCameraWhichRaisesTheAlarm()
    {
        var r = new AudioRoom(13, 9, seed: 15133);
        area room = r.In(() => get_area(locate(6, 5, 1)) as area);
        r.In(() => room.requires_power = FALSE);
        var camera = r.In(() => Dm.@new<obj_machinery_camera_motion>(locate(2, 5, 1)));
        r.Step(Second);
        // tg adds the component in the area's LateInitialize when the map marks it motion_monitored (the AI's chambers, the vault)
        var monitor = r.In(() =>
        {
            room.motion_monitored = TRUE;
            return Waiting.NoSleep(room.AddComponent(typeof(datum_component_monitored_area))) as datum_component_monitored_area;
        });
        Assert.NotNull(monitor);
        r.In(() =>
        {
            Assert.Same(monitor.motion_group, camera.area_motion);
            Assert.Contains(camera, Dm.each_cast<obj_machinery_camera>(monitor.motion_group.motion_cameras));
        });
        // a crewman walks in: the camera starts its clock and, after its alarm delay, raises the alarm
        var bob = r.Join(8, 5, "Bob");
        r.In(() =>
        {
            Waiting.NoSleep(bob.moveToNullspace());
            camera.detectTime = 0;
            Waiting.NoSleep(bob.forceMove(locate(8, 5, 1)));
        });
        r.In(() =>
        {
            Assert.True(camera.detectTime > 0, "the camera started its clock");
            Assert.Contains(Dm.each_cast<datum_weakref>(monitor.motion_group.motion_targets), w => w.resolve() == bob);
        });
        r.Step(10 * Second);
        r.In(() => Assert.Equal(-1f, camera.detectTime));
        // the camera is deleted: the group lets it go
        r.In(() => qdel(camera));
        r.Step();
        r.In(() => Assert.Equal(0f, LAZYLEN(monitor.motion_group.motion_cameras)));
        r.In(() => qdel(monitor));
        r.AssertNoRuntimes();
    }
}
