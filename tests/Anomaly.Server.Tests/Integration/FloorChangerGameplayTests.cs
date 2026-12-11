using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The cyborg's floor changer through the real server on the two-level fixture (tests/fixtures/maps/t2/multiz): a player made a
/// cyborg stands on a ladder with another above it; a click on the right half of the changer on her HUD climbs up, one on its left
/// half climbs back down (screen_objects.dm:423, the ladder's use from mob/up and mob/down, mob_movement.dm:534 and :557).
/// </summary>
public class FloorChangerGameplayTests
{
    private const int Second = 20;

    private static string Fixture()
    {
        for (string dir = AppContext.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
        {
            string candidate = Path.Combine(dir, "tests", "fixtures", "maps", "t2", "multiz");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException("tests/fixtures/maps/t2/multiz not found");
    }

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void A_cyborg_climbs_a_ladder_up_and_down_from_her_floor_changer()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19203, TimeoutSteps = 400 }, MapJoinTests.MapConfig("multiz", Fixture()), strict: false);
        RealHeadlessWorld.Player p = w.Join("Climber");
        var human = (mob_living_carbon_human)w.MobOf(p);
        var borg = In(w, () => (mob_living_silicon_robot)Waiting.NoSleep(human.Robotize()));
        w.Run(2 * Second);
        Assert.Same(borg, w.MobOf(p));
        using (w.World.Enter())
        {
            Dm.@new<obj_structure_ladder>(locate(2, 2, 1));
            Dm.@new<obj_structure_ladder>(locate(2, 2, 2));
            Waiting.NoSleep(borg.forceMove(locate(2, 2, 1)));
        }
        w.Run(Second);

        long changer = In(w, () => ((atom)borg.hud_used.screen_objects[HUD_MOB_FLOOR_CHANGER]).dm_id);
        Assert.True(In(w, () => Dm.@in(borg.hud_used.screen_objects[HUD_MOB_FLOOR_CHANGER], borg.client.screen)), "the changer is on her screen");
        // the cyborg's changer is tg's wide one: icon-x past the middle is up
        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Screen, changer, 0, 0, 0, 24, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(4 * Second);
        Assert.Equal(2, In(w, () => (int)Dm.num(borg.z)));

        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Screen, changer, 0, 0, 0, 8, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(4 * Second);
        Assert.Equal(1, In(w, () => (int)Dm.num(borg.z)));
    }
}
