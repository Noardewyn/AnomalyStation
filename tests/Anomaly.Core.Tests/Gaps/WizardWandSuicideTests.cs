using System.Reflection;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The wands, staves and magic projectiles of the Wizard whose own procs tg overrides: each is declared on its type, and the
/// behaviours the port lost without them (the shame suicides, the pax wand's self-pacify, a mimic changing owner) are as in tg.
/// </summary>
public class WizardWandSuicideTests
{
    public static IEnumerable<object[]> Procs()
    {
        string[] suicide = { "resurrection", "death", "polymorph", "teleport", "door", "shrink", "animate", "babel", "bald", "freeze", "hallucination",
            "levitate", "pax", "pizza", "plague", "prank", "rebel", "swap", "tentacles", "zap" };
        foreach (string wand in suicide)
            yield return new object[] { Type.GetType("Anomaly.Core.Tg.obj_item_gun_magic_wand_" + wand + ", Anomaly.Core.Tg", true), "do_suicide" };
        foreach (string staff in new[] { "change", "animate", "healing", "chaos", "door", "spellblade", "locker", "shrink" })
            yield return new object[] { Type.GetType("Anomaly.Core.Tg.obj_item_gun_magic_staff_" + staff + ", Anomaly.Core.Tg", true), "do_suicide" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_repulse), "suicide_act" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_pax), "fire_gun" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_bald), "process_fire" };
        yield return new object[] { typeof(obj_item_gun_magic_staff_change), "transform_self" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_animate), "animate_atom_living" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_nothing), "do_suicide" };
        yield return new object[] { typeof(obj_item_gun_magic_wand_nothing), "animate_atom_living" };
        yield return new object[] { typeof(obj_item_gun_magic_staff_babel), "do_suicide" };
        yield return new object[] { typeof(obj_item_gun_magic_staff_animate), "animate_atom_living" };
        yield return new object[] { typeof(mob_living_basic_mimic_copy), "animate_atom_living" };
        yield return new object[] { typeof(obj_projectile_magic_door), "CreateDoor" };
        yield return new object[] { typeof(obj_projectile_magic_door), "OpenDoor" };
        yield return new object[] { typeof(obj_projectile_magic_zap), "on_range" };
    }

    [Theory]
    [MemberData(nameof(Procs))]
    public void TheProcIsDeclaredOnItsOwnType(Type type, string proc)
    {
        MethodInfo[] declared = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        Assert.Contains(declared, method => method.Name == proc);
    }

    private static mob_living_carbon_human Gifted(AudioRoom room, int x = 3)
    {
        var user = room.Join(x, 3, "Wizard");
        room.In(() => ADD_TRAIT(user, TRAIT_MAGICALLY_GIFTED, "test"));
        return user;
    }

    [Theory]
    [InlineData(typeof(obj_item_gun_magic_wand_pax))]
    [InlineData(typeof(obj_item_gun_magic_wand_swap))]
    [InlineData(typeof(obj_item_gun_magic_wand_babel))]
    [InlineData(typeof(obj_item_gun_magic_wand_resurrection))]
    [InlineData(typeof(obj_item_gun_magic_wand_nothing))]
    [InlineData(typeof(obj_item_gun_magic_staff_healing))]
    [InlineData(typeof(obj_item_gun_magic_staff_babel))]
    public void TheShameSuicidesLeaveTheUserAliveAndSpendCharges(Type wandType)
    {
        var room = new AudioRoom(7, 7);
        var user = Gifted(room);
        room.Step(10);
        room.In(() =>
        {
            var wand = (obj_item_gun_magic)Dm.@new(wandType, user.loc);
            var charges = wand.charges;
            Assert.True(Dm.eq(Waiting.NoSleep(wand.suicide_act(user)), SHAME));
            Assert.False(Dm.eq(user.stat, DEAD));
            Assert.True(wand.charges < charges, "suicide_act spends a charge, and the wand's own zap_self may spend another, as in tg");
        });
        room.AssertNoRuntimes();
    }

    public static IEnumerable<object[]> Shapes()
    {
        // the value tg's override returns and whether the user is deleted (handle_suicide would otherwise run on a deleted mob)
        yield return new object[] { typeof(obj_item_gun_magic_wand_polymorph), MANUAL_SUICIDE, true };
        yield return new object[] { typeof(obj_item_gun_magic_wand_pizza), MANUAL_SUICIDE, true };
        yield return new object[] { typeof(obj_item_gun_magic_wand_hallucination), MANUAL_SUICIDE, true };
        yield return new object[] { typeof(obj_item_gun_magic_wand_zap), FIRELOSS, false };
        yield return new object[] { typeof(obj_item_gun_magic_wand_plague), TOXLOSS, false };
        yield return new object[] { typeof(obj_item_gun_magic_wand_door), BRUTELOSS, false };
        yield return new object[] { typeof(obj_item_gun_magic_staff_locker), BRUTELOSS, false };
        yield return new object[] { typeof(obj_item_gun_magic_staff_spellblade), BRUTELOSS, false };
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void TheOverridesReturnTgsValueAndLeaveTheUserAsTgDoes(Type wandType, float expected, bool userDeleted)
    {
        var room = new AudioRoom(7, 7);
        var user = Gifted(room);
        room.Step(10);
        // the spellblade sleeps between limbs, so the call is run to its end (the room steps) rather than read at once
        object result = null;
        bool finished = false;
        async DmTask Run(obj_item_gun_magic wand)
        {
            result = await wand.suicide_act(user);
            finished = true;
        }
        room.In(() => Waiting.Detach(Run(Dm.@new(wandType, user.loc) as obj_item_gun_magic)));
        room.Step(60);
        room.In(() =>
        {
            Assert.True(finished, "the suicide ran to its end");
            Assert.True(Dm.eq(result, expected));
            Assert.Equal(userDeleted, QDELETED(user));
        });
    }

    [Fact]
    public void ThePolymorphWandLeavesACorpseNamedAfterTheUser()
    {
        var room = new AudioRoom(7, 7);
        var user = Gifted(room);
        room.Step(10);
        room.In(() =>
        {
            var tile = (atom)user.loc;
            string name = Dm.str(user.real_name);
            var wand = Dm.@new<obj_item_gun_magic_wand_polymorph>(tile);
            Waiting.NoSleep(wand.suicide_act(user));
            Assert.Contains(Dm.each<atom>(tile.contents), thing => thing is obj_effect_decal_cleanable_insectguts or obj_item_food_deadmouse or obj_item_trash_bee && Dm.str(thing.name) == name);
        });
    }

    [Fact]
    public void TheWandOfDeathKillsItsUserAndIsTheRealSuicide()
    {
        var room = new AudioRoom(7, 7);
        var user = Gifted(room);
        room.Step(10);
        room.In(() =>
        {
            var wand = Dm.@new<obj_item_gun_magic_wand_death>(user.loc);
            Assert.True(Dm.eq(Waiting.NoSleep(wand.suicide_act(user)), MANUAL_SUICIDE));
            Assert.True(Dm.eq(user.stat, DEAD));
        });
    }

    [Fact]
    public void TheWandOfIceTurnsTheUserIntoASnowmanAndRemovesThem()
    {
        var room = new AudioRoom(7, 7);
        var user = Gifted(room);
        room.Step(10);
        room.In(() =>
        {
            var tile = (atom)user.loc;
            var wand = Dm.@new<obj_item_gun_magic_wand_freeze>(tile);
            Assert.True(Dm.eq(Waiting.NoSleep(wand.suicide_act(user)), MANUAL_SUICIDE));
            Assert.True(QDELETED(user));
            Assert.NotNull(Dm.locate_type(typeof(obj_structure_statue_snow_snowman), tile.contents));
        });
    }

    [Fact]
    public void ThePaxWandPacifiesAndHealsItsUserWhenFired()
    {
        var room = new AudioRoom(11, 7);
        var user = Gifted(room);
        var target = room.Dummy(6, 3);
        var wand = room.In(() =>
        {
            var pax = Dm.@new<obj_item_gun_magic_wand_pax>(user.loc);
            Waiting.NoSleep(user.put_in_hands(pax));
            Waiting.NoSleep(user.adjust_brute_loss(40));
            return pax;
        });
        room.Step(10);
        GapsHarness.Click(room, user, target);
        room.Step(10);
        room.In(() =>
        {
            Assert.NotNull(user.has_status_effect(typeof(datum_status_effect_pacify_visible)));
            Assert.True(Dm.num(user.get_brute_loss()) <= 10);
            Assert.Equal(wand.max_charges - 1, wand.charges);
        });
        room.AssertNoRuntimes();
    }

    // DEVIATION(DV1026): tg's mimic_animator.bt.json sets an undefined "key" on its ranged attack, move_to_target and acquire_target nodes, which made building this controller throw (only when a wand or staff of animation is itself animated)
    [Theory]
    [InlineData(typeof(obj_item_gun_magic_wand_animate))]
    [InlineData(typeof(obj_item_gun_magic_staff_animate))]
    public void TheAnimatedGunMimicHuntsAndShootsALooseItem(Type gunType)
    {
        var room = new AudioRoom(15, 7);
        var user = Gifted(room);
        room.Step(10);
        var (mimic, crowbar) = room.In(() =>
        {
            var gun = (obj_item_gun_magic)Dm.@new(gunType, locate(8, 3, 1));
            var made = Assert.IsType<mob_living_basic_mimic_copy_ranged>(Waiting.NoSleep(gun.animate_atom_living(user)));
            Assert.IsType<datum_ai_controller_basic_controller_mimic_copy_gun_animator>(made.ai_controller);
            return (made, Dm.@new<obj_item_crowbar>(locate(12, 3, 1)));
        });
        // it hunts items and structures it can animate: the crowbar becomes its target, then is shot alive
        bool hunted = false;
        for (int i = 0; i < 60 && !hunted; i++)
        {
            room.Step(10);
            hunted = room.In(() => Equals(((datum_ai_controller)mimic.ai_controller).blackboard[BB_CURRENT_HUNTING_TARGET], crowbar) || crowbar.loc is mob_living_basic_mimic_copy);
        }
        Assert.True(hunted, "the mimic took the crowbar as its hunting target");
        room.Step(300);
        room.In(() => Assert.IsAssignableFrom<mob_living_basic_mimic_copy>(crowbar.loc));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void AnimatingAMimicAgainHandsItToTheNewOwner()
    {
        var room = new AudioRoom(7, 7);
        var first = Gifted(room);
        var second = room.Dummy(5, 3);
        room.Step(10);
        room.In(() =>
        {
            var staff = Dm.@new<obj_item_gun_magic_staff_animate>(first.loc);
            var mimic = Dm.@new<mob_living_basic_mimic_copy_ranged>(first.loc, staff, first);
            Waiting.NoSleep(mimic.animate_atom_living(second));
            Assert.Same(second, (mimic.creator_ref as datum_weakref)?.resolve());
        });
        room.AssertNoRuntimes();
    }
}
