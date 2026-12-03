using System;
using System.Linq;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using Xunit;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The creatures' small leftovers: a monkey's paw on an airlock and a floor (airlock.dm:883, floor.dm:100), an animal clawing an
/// electrified airlock (airlock.dm:878), Cayenne carrying the nuke disk (nuclear_bomb_operator.dm, carp.dm:271), a creature's
/// spent casing fading (ranged_attacks.dm:90), the mothroaches fleeing a damaged wardrobe (wardrobes.dm:34), the edible mobs
/// (consumable_mob.dm) and the cake cat (keeki.dm).
/// </summary>
public class CreatureLeftoverTests
{
    private const int Second = 20;

    private static DmList LeftClick() => Dm.list(Dm.kv(LEFT_CLICK, "1"));

    private static T Quiet<T>(AudioRoom r, T pawn) where T : mob_living
    {
        r.In(() =>
        {
            if (pawn.ai_controller is datum_ai_controller controller)
                Waiting.NoSleep(controller.force_ai_off());
        });
        return pawn;
    }

    private static bool HasOverlay(AudioRoom r, atom who, string state) => r.In(() => Dm.each(who.overlays).Any(o => o switch
    {
        mutable_appearance m => m.icon_state == state,
        DmAppearance d => d.icon_state == state,
        _ => false,
    }));

    [Fact]
    public void AMonkeysPawOpensAnAirlockButNotALockedOne()
    {
        var r = new AudioRoom(11, 9, seed: 16512);
        var monkey = Quiet(r, r.In(() => Dm.@new<mob_living_carbon_human_species_monkey>(locate(4, 4, 1))));
        var door = r.In(() => Dm.@new<obj_machinery_door_airlock>(locate(5, 4, 1)));
        var locked = r.In(() => Dm.@new<obj_machinery_door_airlock>(locate(4, 5, 1)));
        r.In(() => locked.req_access = Dm.list(ACCESS_CAPTAIN));
        r.Step(Second);
        Assert.False(r.In(() => ISADVANCEDTOOLUSER(monkey)), "a monkey has paws, not hands");

        r.In(() => Waiting.Detach(monkey.UnarmedAttack(door, TRUE, LeftClick())));
        r.In(() => Waiting.Detach(monkey.UnarmedAttack(locked, TRUE, LeftClick())));
        r.Step(2 * Second);
        Assert.False(r.In(() => Dm.truthy(door.density)), "the paw opened the airlock");
        Assert.True(r.In(() => Dm.truthy(locked.density)), "the captain's airlock denied the monkey");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AMonkeysPawOnAFloorDragsWhatItPullsThere()
    {
        var r = new AudioRoom(11, 9, seed: 16513);
        var monkey = Quiet(r, r.In(() => Dm.@new<mob_living_carbon_human_species_monkey>(locate(4, 4, 1))));
        var crate = r.In(() => Dm.@new<obj_structure_closet_crate>(locate(5, 4, 1)));
        r.In(() => Waiting.NoSleep(locate(5, 5, 1).ChangeTurf(typeof(turf_open_floor_iron)))); // the toy room's floor is not a /turf/open/floor
        r.Step(Second);
        r.In(() => Waiting.NoSleep(monkey.start_pulling(crate)));
        Assert.Same(crate, monkey.pulling);

        var floor = r.In(() => (turf)locate(5, 5, 1));
        r.In(() => Waiting.Detach(monkey.UnarmedAttack(floor, TRUE, LeftClick())));
        r.Step(Second);
        Assert.True(ReferenceEquals(floor, r.In(() => crate.loc)), r.In(() => $"the crate at {Dm.num(((atom)crate.loc).x)},{Dm.num(((atom)crate.loc).y)}, pulled by {monkey.pulling}, the monkey at {Dm.num(monkey.x)},{Dm.num(monkey.y)}")); // turf.dm:248, Move_Pulled
        r.AssertNoRuntimes();
    }

    // airlock.dm:878 tries the shock first, but electrocute_mob (power.dm) shocks carbons only: a bear claws on and dents the airlock
    // (obj_defense.dm:72), as in tg
    [Fact]
    public void ABearClawingAnElectrifiedAirlockIsNotShockedAndDentsIt()
    {
        obj_machinery_door_airlock door = null;
        var r = new AudioRoom(13, 10, seed: 16514, mapExtras: w =>
        {
            ((area)GLOB.areas_by_type[typeof(area_misc_testroom)]).requires_power = TRUE;
            Dm.@new<obj_structure_cable>(locate(3, 2, 1));
            Dm.@new<obj_machinery_power_apc_auto_name_directional_south>(locate(3, 2, 1));
            door = Dm.@new<obj_machinery_door_airlock>(locate(9, 5, 1));
        });
        var bear = Quiet(r, r.In(() => Dm.@new<mob_living_basic_bear>(locate(8, 5, 1))));
        r.Step(Second);
        float before = r.In(() =>
        {
            Assert.True(Dm.truthy(door.hasPower()));
            door.secondsElectrified = MACHINE_ELECTRIFIED_PERMANENT;
            return Dm.num(door.get_integrity());
        });
        r.In(() => Waiting.Detach(bear.UnarmedAttack(door, TRUE, LeftClick())));
        r.Step(2);
        Assert.Equal(0f, r.In(() => Dm.num(bear.get_fire_loss())));
        Assert.True(r.In(() => Dm.num(door.get_integrity())) < before, "the bear dented the airlock");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void CayenneCarriesTheDiskInHerMouthAndDropsItWhenSheDies()
    {
        var r = new AudioRoom(11, 9, seed: 16515);
        var cayenne = Quiet(r, r.In(() => Dm.@new<mob_living_basic_carp_pet_cayenne>(locate(4, 4, 1))));
        var disk = r.In(() => Dm.@new<obj_item_disk_nuclear>(locate(5, 4, 1)));
        r.Step(Second);
        Assert.True(r.In(() => HAS_TRAIT(cayenne, TRAIT_CAN_USE_NUKE)), "the bomb operator's traits");

        r.In(() => Waiting.Detach(cayenne.UnarmedAttack(disk, TRUE, LeftClick())));
        r.Step(2);
        Assert.Same(cayenne, r.In(() => disk.loc));
        Assert.True(HasOverlay(r, cayenne, "disk_overlay"), "the disk shows in her mouth");
        Assert.True(HasOverlay(r, cayenne, "disk_mouth"));

        r.In(() => Waiting.NoSleep(cayenne.death()));
        Assert.Same(r.In(() => locate(4, 4, 1)), r.In(() => disk.loc));
        Assert.False(HasOverlay(r, cayenne, "disk_overlay"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACreaturesSpentCasingFadesAwayAfterThirtySeconds()
    {
        var r = new AudioRoom(13, 9, seed: 16516);
        var trooper = Quiet(r, r.In(() => Dm.@new<mob_living_basic_trooper_syndicate_ranged>(locate(3, 4, 1))));
        r.Step(Second);
        var ranged = r.In(() => (datum_component_ranged_attacks)trooper.GetComponent(typeof(datum_component_ranged_attacks)));
        r.In(() => Waiting.Detach(ranged.async_fire_ranged_attack(trooper, (atom)locate(10, 4, 1), null)));
        var casing = r.In(() => Dm.locate<obj_item_ammo_casing>(locate(3, 4, 1)));
        Assert.NotNull(casing);
        r.Step(25 * Second);
        Assert.False(r.In(() => QDELETED(casing)), "the casing stays for its life time");
        r.Step(6 * Second);
        Assert.True(r.In(() => QDELETED(casing)), "the casing faded into nothing (fade_into_nothing.dm:2)");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheMothroachesInADamagedWardrobeFleeIt()
    {
        var r = new AudioRoom(11, 9, seed: 16517);
        var wardrobe = r.In(() => Dm.@new<obj_machinery_vending_wardrobe_sec_wardrobe>(locate(5, 4, 1)));
        var roach = r.In(() => Dm.@new<mob_living_basic_mothroach>(locate(4, 4, 1)));
        r.Step(Second);
        r.In(() => Waiting.NoSleep(roach.forceMove(wardrobe)));
        r.In(() => Waiting.NoSleep(wardrobe.take_damage(5, BRUTE, MELEE)));
        Assert.Same(r.In(() => wardrobe.drop_location()), r.In(() => roach.loc));
        var controller = r.In(() => roach.ai_controller as datum_ai_controller);
        Assert.Same(wardrobe, r.In(() => controller.blackboard[BB_BASIC_MOB_FLEE_TARGET]));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABiteOfTheCakeCatOrTheButterBearFeedsWhoeverHitsThem()
    {
        var r = new AudioRoom(11, 9, seed: 16518);
        var bob = r.Dummy(4, 4);
        var keeki = Quiet(r, r.In(() => Dm.@new<mob_living_basic_pet_cat_cak>(locate(5, 4, 1))));
        var bear = Quiet(r, r.In(() => Dm.@new<mob_living_basic_bear_butter>(locate(4, 5, 1))));
        r.Step(Second);
        float Amount(Type reagent) => r.In(() => Dm.num((bob.reagents as datum_reagents).get_reagent_amount(reagent)));

        r.In(() => Waiting.NoSleep(keeki.attack_hand(bob, LeftClick())));
        Assert.Equal(0f, Amount(typeof(datum_reagent_consumable_nutriment))); // a pat, not a bite

        r.In(() => bob.set_combat_mode(TRUE));
        r.In(() => Waiting.NoSleep(keeki.attack_hand(bob, LeftClick())));
        Assert.Equal(0.4f, Amount(typeof(datum_reagent_consumable_nutriment)), 3);
        Assert.Equal(0.4f, Amount(typeof(datum_reagent_consumable_nutriment_vitamin)), 3);

        // the butter bear feeds twice: its own attack_hand (_bear.dm:159) and the consumable element, as tg has it
        r.In(() => Waiting.NoSleep(bear.attack_hand(bob, LeftClick())));
        Assert.Equal(2.4f, Amount(typeof(datum_reagent_consumable_nutriment)), 3);
        Assert.Equal(0.6f, Amount(typeof(datum_reagent_consumable_nutriment_vitamin)), 3);
        r.AssertNoRuntimes();
    }

    // a new donut comes sprinkled one time in three (donuts.dm:25): keep an undecorated one
    private static obj_item_food_donut_plain PlainDonut(AudioRoom r, int x, int y) => r.In(() =>
    {
        for (int i = 0; i < 50; i++)
        {
            var donut = Dm.@new<obj_item_food_donut_plain>(locate(x, y, 1));
            if (!Dm.truthy(donut.is_decorated))
                return donut;
            qdel(donut);
        }
        throw new InvalidOperationException("every donut came sprinkled");
    });

    [Fact]
    public void TheCakeCatDecoratesTheDonutsBesideHerWhenSheSpins()
    {
        var r = new AudioRoom(11, 9, seed: 16519);
        var keeki = Quiet(r, r.In(() => Dm.@new<mob_living_basic_pet_cat_cak>(locate(4, 4, 1))));
        var near = PlainDonut(r, 5, 4);
        var far = PlainDonut(r, 8, 4);
        r.Step(Second);
        Assert.Equal(0f, r.In(() => near.is_decorated));
        r.In(() => keeki.spin(4, 1));
        r.Step(Second);
        Assert.Equal(1f, r.In(() => near.is_decorated));
        Assert.Equal(0f, r.In(() => far.is_decorated));
        Assert.True(r.In(() => keeki.GetComponent(typeof(datum_component_regenerator)) != null), "the cake cat regenerates");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheNewlyLiveTypesAreCreatedAndDestroyedCleanly()
    {
        var r = new AudioRoom(9, 9, seed: 16520);
        foreach (Type type in new[]
        {
            typeof(datum_element_consumable_mob), typeof(datum_component_nuclear_bomb_operator), typeof(mob_living_basic_pet_cat_cak),
        })
            Assert.False(InertSeam.IsInertType(type), type.Name);
        foreach (Type type in new[] { typeof(mob_living_basic_pet_cat_cak), typeof(mob_living_basic_carp_pet_cayenne), typeof(mob_living_basic_bear_butter) })
        {
            var made = r.In(() => Dm.@new(type, locate(4, 4, 1)) as mob_living);
            r.Step(1);
            r.In(() => qdel(made));
            r.Step(1);
            Assert.True(r.In(() => QDELETED(made)), type.Name);
        }
        r.AssertNoRuntimes();
    }
}
