using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The combat items' leftovers: a shot sets off a grenade held by the man it hits and bursts a held flamethrower's tank, the C-20r and the
/// WT-550 take a knife as a bayonet and stab with it, the kinetic accelerator's bolt and the blown kiss can be parried, and a hitscan
/// tracer that turned in flight draws each segment with the line it had there.
/// </summary>
public class CombatItemLeftoverTests
{
    private const int Ty = 4;

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, Ty, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(who.loc));
        r.Step(2);
        r.In(() =>
        {
            if (who.get_active_held_item() is obj_item held)
                Waiting.NoSleep(who.dropItemToGround(held));
            Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(thing))));
        });
        return thing;
    }

    // A weak bullet from the man at (8, Ty) at Bob, run until it is gone; Bob is healed after it, so the shots never fell him.
    private static void ShootBob(AudioRoom r, mob_living_carbon_human shooter, mob_living_carbon_human bob)
    {
        var shot = r.In(() =>
        {
            var p = Dm.@new<obj_projectile_bullet>(get_turf(shooter));
            p.damage = 5;
            p.firer = shooter;
            Waiting.NoSleep(p.aim_projectile(bob, shooter));
            Waiting.NoSleep(p.fire());
            return p;
        });
        for (int i = 0; i < Second && !r.In(() => QDELETED(shot)); i++)
            r.Step();
        r.In(() => Waiting.NoSleep(bob.fully_heal(HEAL_ALL)));
    }

    [Fact]
    public void AShotSetsOffAHeldGrenadeButAStunBoltOrAPunchNever()
    {
        var (r, feed, bob) = Room(16901);
        var grenade = Hold<obj_item_grenade_smokebomb>(r, bob);
        mob_living_carbon_human rob = r.Dummy(8, Ty);
        r.Step(2);

        // tg's roll is 15 % a hit with damage, a projectile's, and not stamina
        for (int i = 0; i < 50; i++)
        {
            Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(grenade.hit_reaction(bob, rob, "the bolt", 0, 30, PROJECTILE_ATTACK, STAMINA)))));
            Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(grenade.hit_reaction(bob, rob, "the punch", 0, 10, MELEE_ATTACK, BRUTE)))));
        }
        Assert.False(r.In(() => QDELETED(grenade)));

        for (int i = 0; i < 40 && !r.In(() => QDELETED(grenade)); i++)
            ShootBob(r, rob, bob);
        Assert.True(r.In(() => QDELETED(grenade)), "forty shots never set the grenade off");
        Assert.True(feed.Any("setting it off! What a shot!"), "no message of the shot grenade");
        r.Step(Second);
        Assert.True(r.In(() => Dm.each_cast<atom>(range(2, bob)).Any(a => a is obj_effect_particle_effect_fluid_smoke)), "the smoke grenade made no smoke");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AShotBurstsAHeldFlamethrowersTankIntoFire()
    {
        var (r, feed, bob) = Room(16902);
        var flamer = Hold<obj_item_flamethrower_full_tank>(r, bob);
        mob_living_carbon_human rob = r.Dummy(8, Ty);
        r.Step(2);
        Assert.NotNull(r.In(() => flamer.GetComponent(typeof(datum_component_bullet_intercepting))));
        Assert.NotNull(r.In(() => flamer.ptank));

        for (int i = 0; i < 40 && r.In(() => flamer.ptank != null && !QDELETED(flamer.ptank)); i++)
            ShootBob(r, rob, bob);
        Assert.True(r.In(() => flamer.ptank == null || QDELETED(flamer.ptank)), "forty shots never burst the tank");
        Assert.True(feed.Any("rupturing it! What a shot!"), "no message of the burst tank");
        r.AssertNoRuntimes();
    }

    [Theory]
    [InlineData(typeof(obj_item_gun_ballistic_automatic_c20r), 16903)]
    [InlineData(typeof(obj_item_gun_ballistic_automatic_wt550), 16904)]
    public void ARifleTakesAKnifeAsABayonetAndStabsWithIt(Type gunType, int seed)
    {
        var (r, _, bob) = Room((ulong)seed);
        var gun = r.In(() => (obj_item_gun)Dm.@new(gunType, bob.loc));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(gun)))));
        var mount = r.In(() => gun.GetComponent(typeof(datum_component_bayonet_attachable)) as datum_component_bayonet_attachable);
        Assert.NotNull(mount);

        var knife = r.In(() => Dm.@new<obj_item_knife_combat>(bob.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(gun.attackby(knife, bob)));
        r.Step(2);
        Assert.Same(gun, r.In(() => knife.loc));
        Assert.Same(knife, r.In(() => mount.bayonet));

        // in combat mode the gun's melee swing is the knife's
        mob_living_carbon_human rob = r.Dummy(4, Ty);
        r.Step(2);
        r.In(() => bob.set_combat_mode(TRUE));
        r.In(() => bob.next_click = -1);
        Click(r, bob, rob);
        r.Step(Second);
        Assert.True(r.In(() => Dm.num(rob.get_brute_loss())) > 0, "the bayonet did not stab");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMinerWithTheParryTraitBoostsHisOwnKineticBolt()
    {
        var (r, feed, bob) = Room(16905);
        r.In(() => ADD_TRAIT(bob, TRAIT_MINING_PARRYING, "test"));
        var kiss = r.In(() => Dm.@new<obj_projectile_kiss>(bob.loc));
        Assert.NotNull(r.In(() => kiss.GetComponent(typeof(datum_component_parriable_projectile))));
        r.In(() => qdel(kiss));

        var bolt = r.In(() =>
        {
            var p = Dm.@new<obj_projectile_kinetic>(get_turf(bob));
            p.firer = bob;
            p.speed = 0.2f; // slow enough to be clicked in flight
            Waiting.NoSleep(p.aim_projectile(locate(11, Ty, 1), bob));
            Waiting.NoSleep(p.fire());
            return p;
        });
        var parry = r.In(() => bolt.GetComponent(typeof(datum_component_parriable_projectile)) as datum_component_parriable_projectile);
        Assert.NotNull(parry);
        float damage = r.In(() => Dm.num(bolt.damage));
        // the click on a turf the bolt has just crossed, within its grace period
        for (int i = 0; i < 3 && r.In(() => Dm.length(parry.parry_turfs) == 0); i++)
            r.Step();
        Assert.False(r.In(() => QDELETED(bolt)), "the bolt is gone before it could be parried");
        turf crossed = r.In(() => Dm.each_cast<turf>(parry.parry_turfs).FirstOrDefault());
        Assert.NotNull(crossed);
        r.In(() => crossed._SendSignal(COMSIG_CLICK, Dm.list(crossed, crossed, null, Dm.list(), bob)));
        Assert.True(r.In(() => Dm.truthy(parry.parried)), "the bolt was not parried");
        Assert.Equal(damage * 1.5f, r.In(() => Dm.num(bolt.damage)), 3);
        Assert.Equal("ka_tracer", r.In(() => bolt.icon_state as string)); // on_parry: the boosted bolt is drawn even without the tracer modkit
        Assert.True(feed.Any("boost"), "no message of the boost");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AHitscanTracerKeepsTheLineEachSegmentHadBeforeItTurned()
    {
        var (r, _, _) = Room(16906);
        var shot = r.In(() =>
        {
            var p = Dm.@new<obj_projectile_beam_emitter_hitscan>(locate(3, Ty + 2, 1));
            p.angle = 90;
            p.dm_shot = true;
            p.dm_origin_x = 3 * 32;
            p.dm_origin_y = (Ty + 2) * 32;
            p.dm_origin_h = 40;
            p.dm_slope = -0.1f;
            p.fired = TRUE;
            p.record_hitscan_start(offset: FALSE);
            Waiting.NoSleep(p.forceMove(locate(6, Ty + 2, 1)));
            p.set_angle(270); // a reflection: the line starts again here, turned back west
            Waiting.NoSleep(p.forceMove(locate(4, Ty + 2, 1)));
            Waiting.NoSleep(p.generate_hitscan_tracers(impact_visual: FALSE));
            return p;
        });
        var tracers = r.In(() => Enumerable.Range(2, 6).SelectMany(x => Dm.each_cast<atom>(locate(x, Ty + 2, 1).contents)).OfType<obj_effect_projectile_tracer>()
            .Select(t => (t.dm_shot_angle, t.dm_origin_x, t.dm_origin_h, t.dm_slope)).ToList());
        Assert.Contains(tracers, t => t.dm_shot_angle == 90 && t.dm_origin_x == 3 * 32 && t.dm_origin_h == 40 && t.dm_slope == -0.1f); // before the turn
        Assert.Contains(tracers, t => t.dm_shot_angle == 270 && t.dm_origin_x == 6 * 32 && Math.Abs(t.dm_origin_h - (40 - 0.1f * 96)) < 0.01f); // after it
        r.In(() => qdel(shot));
        r.AssertNoRuntimes();
    }

    private static readonly Type[] Touched =
    {
        typeof(obj_item_grenade_smokebomb), typeof(obj_item_flamethrower), typeof(obj_item_flamethrower_full), typeof(obj_item_flamethrower_full_tank),
        typeof(obj_item_gun_ballistic_automatic_c20r), typeof(obj_item_gun_ballistic_automatic_c20r_unrestricted), typeof(obj_item_gun_ballistic_automatic_wt550),
        typeof(obj_projectile_kiss), typeof(obj_projectile_kinetic),
    };

    [Fact]
    public void TheTouchedTypesSpawnAndDeleteCleanly()
    {
        var (r, _, bob) = Room(16907);
        foreach (Type t in Touched)
        {
            atom made = r.In(() => Dm.@new(t, bob.loc) as atom);
            r.Step(2);
            Assert.False(r.In(() => QDELETED(made)), t.Name);
            r.In(() => qdel(made));
            r.Step(2);
        }
        r.AssertNoRuntimes();
    }
}
