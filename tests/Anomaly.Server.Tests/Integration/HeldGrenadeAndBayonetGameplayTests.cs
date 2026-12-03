using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// On a real server with two players: Alice shoots Bob, who holds a smoke grenade, with a laser gun until a shot sets the grenade off in his
/// hand (tg's 15 % a hit); and Alice fixes a combat knife to a WT-550 as a bayonet, from her other hand, and stabs Bob with it.
/// </summary>
public class HeldGrenadeAndBayonetGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static bool Clear(turf t) => t is turf_open && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density));

    // The farthest clear tile in a straight line from the mob, from `most` tiles down to `least`.
    private static turf ClearLine(RealHeadlessWorld w, mob from, int most, int least) => In(w, () =>
    {
        for (int tiles = most; tiles >= least; tiles--)
        {
            foreach (int dir in new[] { EAST, WEST, NORTH, SOUTH })
            {
                turf t = get_turf(from);
                bool ok = true;
                for (int i = 0; i < tiles && ok; i++)
                {
                    t = get_step(t, dir) as turf;
                    ok = t != null && Clear(t);
                }
                if (ok)
                    return t;
            }
        }
        return null;
    });

    private static ShotAim AimAt(RealHeadlessWorld.Player p, double x, double y, double up)
    {
        (float ox, float oy, int z) = p.Session.Prediction.RenderPosition();
        double eastE = (ox - 0.5) * 2, northE = (oy - 0.5) * 2, upE = WorldScale.DefaultEyeHeight;
        double dx = (x - 0.5) * 2 - eastE, dy = (y - 0.5) * 2 - northE, dz = up - upE, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        return PlaySession.AimOf(new PickRay(eastE, northE, upE, z, dx / length, dy / length, dz / length, 10));
    }

    private static T PutInHand<T>(RealHeadlessWorld w, mob_living_carbon_human who, bool active = true) where T : obj_item => In(w, () =>
    {
        var thing = Dm.@new<T>(get_turf(who));
        Assert.True(Dm.truthy(Waiting.NoSleep(active ? who.put_in_active_hand(thing) : who.put_in_inactive_hand(thing))));
        return thing;
    });

    [Fact]
    public void A_shot_that_hits_a_man_can_set_off_the_grenade_in_his_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16911, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var bobTexts = new List<ServerText>();
        bob.Client.ServerTextReceived += t => bobTexts.Add(t);
        w.Run(10);
        turf at = ClearLine(w, aliceMob, 4, 3);
        Assert.NotNull(at);
        In(w, () => Waiting.NoSleep(bobMob.forceMove(at)));
        w.Run(10);
        var grenade = PutInHand<obj_item_grenade_smokebomb>(w, bobMob);
        var gun = PutInHand<obj_item_gun_energy_laser>(w, aliceMob);
        w.Run(Second);

        int shots = 0;
        for (; shots < 40 && !In(w, () => QDELETED(grenade)); shots++)
        {
            (double bx, double by) = In(w, () => LocomotionSeam.TryGetState(w.World, bobMob.dm_id, out Anomaly.Core.Motion.MotionState s, out _)
                ? (s.X / 256.0, s.Y / 256.0) : (Dm.num(bobMob.x), Dm.num(bobMob.y)));
            In(w, () =>
            {
                aliceMob.next_click = -1;
                Waiting.NoSleep(gun.cell.give(gun.cell.maxcharge));
            });
            var bobTarget = new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, 16, 18, AimZone.Chest);
            Assert.True(alice.Session.Click(bobTarget, ClickButton.Left, ClickModifiers.None, AimAt(alice, bx, by, 0.8)));
            w.Run(Second);
            In(w, () => Waiting.NoSleep(bobMob.fully_heal(HEAL_ALL)));
        }
        output.WriteLine($"the grenade went off after {shots} shots");
        Assert.True(In(w, () => QDELETED(grenade)), "forty laser shots never set the grenade off");
        Assert.Contains(bobTexts, t => t.Html.Contains("setting it off! What a shot!", StringComparison.Ordinal));
        w.Run(Second);
        Assert.True(In(w, () => Dm.each_cast<atom>(range(2, bobMob)).Any(a => a is obj_effect_particle_effect_fluid_smoke)), "the grenade made no smoke");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_knife_fixed_to_a_wt550_is_a_bayonet_that_stabs()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16912, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        turf next = ClearLine(w, aliceMob, 1, 1);
        Assert.NotNull(next);
        In(w, () => Waiting.NoSleep(bobMob.forceMove(next)));
        w.Run(10);
        var gun = PutInHand<obj_item_gun_ballistic_automatic_wt550>(w, aliceMob, active: false);
        var knife = PutInHand<obj_item_knife_combat>(w, aliceMob);
        w.Run(Second);

        // the knife in her hand on the gun in the other
        In(w, () => aliceMob.next_click = -1);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, gun.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        var mount = In(w, () => gun.GetComponent(typeof(datum_component_bayonet_attachable)) as datum_component_bayonet_attachable);
        Assert.Same(knife, In(w, () => mount.bayonet));
        Assert.Same(gun, In(w, () => knife.loc));
        Assert.True(In(w, () => Dm.each(gun.overlays).Any(o => o switch
        {
            mutable_appearance m => Dm.str(m.icon_state) == "bayonet",
            DmAppearance d => Dm.str(d.icon_state) == "bayonet",
            _ => false,
        })), "no bayonet drawn on the gun");

        // the gun in her hand, in combat mode: the swing is the knife's
        In(w, () =>
        {
            aliceMob.swap_hand();
            aliceMob.set_combat_mode(TRUE);
            aliceMob.next_click = -1;
        });
        Assert.Same(gun, In(w, () => aliceMob.get_active_held_item()));
        w.Run(2);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, 16, 18, AimZone.Chest), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(In(w, () => Dm.num(bobMob.get_brute_loss())) > 0, "the bayonet did not stab");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
