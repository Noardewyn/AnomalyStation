using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public class WizardDenGameplayTests
{
    [MetaServerFact]
    public void The_dev_console_loads_the_wizard_den_and_the_client_arrives_on_its_level()
    {
        using var world = new RealHeadlessWorld(new LoopbackOptions { Seed = 48, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        var player = world.Join("Alice");
        var body = world.MobOf(player);
        var stationZ = body.z;
        player.Session.DevCommand("lazyload LT_WIZARDDEN");
        for (int tick = 0; tick < 1200 && body.z == stationZ; tick += 5)
            world.Run(5);
        world.Run(5);

        using (world.World.Enter())
        {
            var template = Assert.IsType<datum_lazy_template_wizard_dem>(GLOB.lazy_templates[LAZY_TEMPLATE_KEY_WIZARDDEN]);
            var reservation = Assert.Single(Dm.each<datum_turf_reservation>(template.reservations));
            var corner = Assert.IsAssignableFrom<turf>(reservation.bottom_left_turfs[1]);
            Assert.Equal(corner.z, body.z);
            Assert.NotEqual(stationZ, body.z);
            var bedTile = Builtins.locate(corner.x + 5, corner.y + 27, corner.z);
            Assert.Same(bedTile, Assert.Single(Dm.each<turf>(GLOB.wizardstart)));
            Assert.Null(Dm.locate<obj_effect_landmark_start_wizard>(bedTile));
            var job = Dm.@new<datum_job_space_wizard>();
            Assert.Same(bedTile, Anomaly.Core.Kernel.Waiting.NoSleep(job.get_roundstart_spawn_point()));
            Assert.Same(bedTile, Anomaly.Core.Kernel.Waiting.NoSleep(job.get_latejoin_spawn_point()));
            Assert.IsType<area_centcom_wizard_station>(get_area(bedTile));
            Assert.NotNull(Dm.locate<obj_item_bedsheet_wiz>(bedTile));
        }
        Assert.True(player.Client.Replica.TryGet(player.Client.OwnEntity, out var avatar));
        // The reservation corner is moving transit space. The client can be a movement update behind.
        Assert.Equal((int)body.z, avatar.State.Z);
    }
}
