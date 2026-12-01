using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Through the real server with headless clients, on the fixture tests/fixtures/maps/t2/multiz (two linked levels, a 3 x 3 room each
/// at x and y 2 to 4, walls round them, open space at (3, 3, 2)): a click on the wall a light switch hangs on flips the room's
/// lights (redirect_attack_hand_from_turf); a wrench put down over the open space falls on the head of the player below
/// (falling_hazard); a player who walks into treacherous deep water swims, is drawn sunk in it to the other player and tires (swimming_tile,
/// immerse).
/// </summary>
public class StructureAndWaterGameplayTests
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

    private static RealHeadlessWorld World(ulong seed)
        => new(new LoopbackOptions { Seed = seed, TimeoutSteps = 3000 }, MapJoinTests.MapConfig("multiz", Fixture()), strict: false);

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    [Fact]
    public void A_click_on_the_wall_a_light_switch_hangs_on_flips_the_lights()
    {
        using RealHeadlessWorld w = World(15671);
        RealHeadlessWorld.Player p = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(p);
        obj_machinery_light_switch sw = null;
        Do(w, () =>
        {
            (get_area(locate(2, 3, 1)) as area).requires_power = FALSE;
            Waiting.NoSleep(me.forceMove(locate(2, 3, 1)));
            sw = Dm.@new<obj_machinery_light_switch_directional_west>(locate(2, 3, 1)); // 26 pixels west: drawn on the wall at (1, 3)
        });
        w.Run(Second);
        area room = In(w, () => get_area(sw) as area);
        float before = room.lightswitch;
        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Turf, 0, 1, 3, 1), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.NotEqual(before, room.lightswitch);
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_wrench_put_down_over_the_open_space_falls_on_the_head_below()
    {
        using RealHeadlessWorld w = World(15672);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var dropper = (mob_living_carbon_human)w.MobOf(alice);
        var below = (mob_living_carbon_human)w.MobOf(bob);
        obj_item_wrench wrench = null;
        Do(w, () =>
        {
            Waiting.NoSleep(dropper.forceMove(locate(2, 4, 2)));
            Waiting.NoSleep(below.forceMove(locate(3, 3, 1)));
            wrench = Dm.@new<obj_item_wrench>((turf)locate(2, 4, 2));
            Waiting.NoSleep(dropper.put_in_active_hand(wrench));
        });
        w.Run(40);
        var head = In(w, () => (obj_item_bodypart)below.get_bodypart(BODY_ZONE_HEAD));
        float before = head.brute_dam;
        // the crosshair on the open space's middle, from her eye (PutDownGameplayTests' aim)
        (float ox, float oy, int z) = alice.Session.Prediction.RenderPosition();
        double eastE = (ox - 0.5) * 2, northE = (oy - 0.5) * 2, upE = WorldScale.DefaultEyeHeight;
        double dx = (3 - 0.5) * 2 - eastE, dy = (3 - 0.5) * 2 - northE, dz = -upE, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        ShotAim aim = PlaySession.AimOf(new PickRay(eastE, northE, upE, z, dx / length, dy / length, dz / length, 10));
        Assert.True(alice.Session.PutDown(new ClickTarget(TargetKind.Turf, 0, 3, 3, 2, 16, 16), aim));
        w.Run(3 * Second);
        Assert.Equal(1f, In(w, () => Dm.num(wrench.z)));
        Assert.Equal(In(w, () => Dm.num(wrench.force)), head.brute_dam - before, 3);
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_player_in_deep_water_swims_is_drawn_sunk_and_tires()
    {
        using RealHeadlessWorld w = World(15673);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var swimmer = (mob_living_carbon_human)w.MobOf(bob);
        Do(w, () =>
        {
            Waiting.NoSleep(((turf)locate(3, 3, 1)).ChangeTurf(typeof(turf_open_water_no_planet_atmos_deep_lethal)));
            Waiting.NoSleep(swimmer.forceMove(locate(2, 3, 1)));
            Waiting.NoSleep(w.MobOf(alice).forceMove(locate(4, 4, 1)));
        });
        w.Run(Second);
        float before = In(w, () => Dm.num(swimmer.get_stamina_loss()));
        bob.Yaw = -Math.PI / 2; // east, into the water at (3, 3)
        bob.Keys = MoveKeys.Forward;
        for (int i = 0; i < 40 && In(w, () => swimmer.loc != locate(3, 3, 1)); i++)
            w.Run(1);
        bob.Keys = MoveKeys.None;
        w.Run(5);
        Assert.Same(In(w, () => locate(3, 3, 1)), In(w, () => swimmer.loc));
        Do(w, () =>
        {
            Assert.True(HAS_TRAIT(swimmer, TRAIT_IMMERSED));
            Assert.True(Dm.truthy(swimmer.has_status_effect(typeof(datum_status_effect_swimming))));
            Assert.True(Dm.truthy(swimmer.has_movespeed_modifier(typeof(datum_movespeed_modifier_swimming_deep))));
        });
        // the other player's client draws him with the immersion mask (an inverse alpha filter)
        Assert.True(alice.Session.Replica.TryGet(swimmer.dm_id, out ReplicaEntity seen));
        Assert.True(alice.Session.Replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry look));
        Assert.Contains(look.Filters, f => f.Kind == FilterKind.Alpha);
        // the treacherous water tires every swimmer who dips in (exhaust_swimmer_prob 100): at least half of its 25 entry cost
        Assert.True(In(w, () => Dm.num(swimmer.get_stamina_loss())) >= before + 12.5f, "the swim tires him");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
