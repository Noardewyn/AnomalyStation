using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// A camera's flash (camera.dm:69, the overlay_lighting/camera component; on_flash turns it on for FLASH_LIGHT_DURATION): taking a
/// picture lights the photographer for a moment, a bright white light that the photographer's client and another player's client both
/// receive on the photographer's entity, and it goes out again. The shot is asked for with the flash (DV702), so the client renders it in that light.
/// </summary>
public class CameraFlashGameplayTests(ITestOutputHelper output)
{
    [Fact]
    public void A_cameras_flash_lights_the_photographer_for_both_clients_and_goes_out()
    {
        using var w = new RealHeadlessWorld(config: new ServerConfig { Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        w.Run(20);
        mob_living alices = w.MobOf(alice);
        obj_item_camera camera;
        turf target;
        using (w.World.Enter())
        {
            camera = Dm.@new<obj_item_camera>(alices.loc);
            camera.can_customise = Dm.FALSE;
            Waiting.NoSleep(alices.put_in_active_hand(camera));
            Waiting.NoSleep(w.MobOf(bob).forceMove(Builtins.locate(alices.x, alices.y + 1, alices.z)));
            target = Builtins.locate(alices.x + 2, alices.y, alices.z) as turf;
        }
        w.Run(20);
        Assert.False(Light(alice, alices.dm_id).On, "the flash is off until a picture is taken");

        using (w.World.Enter())
            camera.attempt_picture(target, alices);
        bool mine = false, seen = false;
        LightState flash = LightState.None;
        for (int tick = 0; tick < 10; tick++)
        {
            w.Run(1);
            mine |= Light(alice, alices.dm_id).On;
            if (Light(bob, alices.dm_id).On)
                (seen, flash) = (true, Light(bob, alices.dm_id));
        }
        output.WriteLine($"the flash as Bob sees it: {flash}");
        Assert.True(mine, "the photographer's client saw the flash");
        Assert.True(seen, "another player's client saw the flash");
        Assert.Equal(8f, flash.Range); // DV702: 8 tiles all around (tg: a cone of 6)
        Assert.Equal(4f, flash.Power);
        Assert.True(alice.Client.TryTakePhotoRequest(out PhotoRequestMessage request) && request.Flash, "the shot is asked for in the flash's light");
        w.Run(20);
        Assert.False(Light(alice, alices.dm_id).On, "the flash went out");
        Assert.False(Light(bob, alices.dm_id).On, "the flash went out for the other player too");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    private static LightState Light(RealHeadlessWorld.Player p, long id) =>
        p.Session.Replica.TryGet(id, out ReplicaEntity e) ? e.Light : LightState.None;
}
