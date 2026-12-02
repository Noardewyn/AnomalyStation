// Translated from tgstation (snapshot 1d99bd7f): code/modules/unit_tests/mutant_hands_consistency.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.UnitTests;

// ADAPTED: the room is the toy room (TgToyRoom.Install).

/**
 * Test: Mutant hands component
 *
 * Adding mutant hand component gives two mutant hands in each hand slot
 * Losing a limb removes the associated hand, and re-gaining the limb re-gives the associated hand
 */
// tg: code/modules/unit_tests/mutant_hands_consistency.dm:7 (/datum/unit_test/mutant_hands)
public sealed class datum_unit_test_mutant_hands : TgUnitTest
{
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/mutant_hands_consistency.dm:9
    public override async DmTask Run()
    {
        mob_living_carbon_human incredible_hulk = allocate<mob_living_carbon_human_consistent>();
        obj_item item_to_hold = allocate<obj_item_storage_toolbox>();
        await incredible_hulk.put_in_hands(item_to_hold);
        await incredible_hulk.AddComponent(typeof(datum_component_mutant_hands));

        foreach (object hand in Dm.each(incredible_hulk.held_items))
        {
            if (hand is not obj_item_mutant_hand)
                TEST_FAIL(Dm.text("Dummy didn't have a mutant hand on gaining mutant hands comp! Had: [].", hand ?? "nothing"));
        }

        obj_item_bodypart left_arm = incredible_hulk.get_bodypart(BODY_ZONE_L_ARM) as obj_item_bodypart;
        await left_arm.drop_limb();

        TEST_ASSERT(Dm.truthy(await left_arm.try_attach_limb(incredible_hulk)), "Mutant hands test failed to re-attach the limb after losing it.");

        foreach (object hand in Dm.each(incredible_hulk.held_items))
        {
            if (hand is not obj_item_mutant_hand)
                TEST_FAIL(Dm.text("Dummy didn't have a mutant hand after re-gaining a limb! Had: [].", hand ?? "nothing"));
        }
    }
}

/**
 * Test: Mutant hands component with a nodrop item in place
 *
 * Adding mutant hand component does not force no-drop items out of hands
 * If the no-drop item disappears / is deleted, a new hand should re-appear immediately
 */
// tg: code/modules/unit_tests/mutant_hands_consistency.dm:34 (/datum/unit_test/mutant_hands_with_nodrop)
public sealed class datum_unit_test_mutant_hands_with_nodrop : TgUnitTest
{
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/_unit_tests.dm:99  #define TRAIT_SOURCE_UNIT_TESTS "unit_tests" (inside #if defined(UNIT_TESTS))
    private const string TRAIT_SOURCE_UNIT_TESTS = "unit_tests";

    // tg: code/modules/unit_tests/mutant_hands_consistency.dm:36
    public override async DmTask Run()
    {
        mob_living_carbon_human incredible_hulk = allocate<mob_living_carbon_human_consistent>();
        obj_item item_to_hold = allocate<obj_item_storage_toolbox>();
        ADD_TRAIT(item_to_hold, TRAIT_NODROP, TRAIT_SOURCE_UNIT_TESTS);
        await incredible_hulk.put_in_hand(item_to_hold, 1);
        await incredible_hulk.AddComponent(typeof(datum_component_mutant_hands));

        if (incredible_hulk.held_items[1] is not obj_item_storage_toolbox)
            TEST_FAIL(Dm.text("Dummy's left hand was not a toolbox, though it was supposed to be. Was: [].", incredible_hulk.held_items[1] ?? "nothing"));

        if (incredible_hulk.held_items[2] is not obj_item_mutant_hand)
            TEST_FAIL(Dm.text("Dummy 's right hand was not a mutant hand! Was: [].", incredible_hulk.held_items[2] ?? "nothing"));

        qdel(item_to_hold);

        if (incredible_hulk.held_items[1] is not obj_item_mutant_hand)
            TEST_FAIL(Dm.text("Dummy's left hand was not a mutant hand after losing the nodrop item. Was: [].", incredible_hulk.held_items[1] ?? "nothing"));
    }
}

/**
 * Test: Mutant hands fireman carrying
 *
 * Mutant hands currently do not support fireman carrying despite being theoretically allowed,
 * tests that this continues to be the case. Can be updated if this assertion is changed.
 */
// tg: code/modules/unit_tests/mutant_hands_consistency.dm:60 (/datum/unit_test/mutant_hands_carry)
public sealed class datum_unit_test_mutant_hands_carry : TgUnitTest
{
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/mutant_hands_consistency.dm:62
    public override async DmTask Run()
    {
        mob_living_carbon_human incredible_hulk = allocate<mob_living_carbon_human_consistent>();
        mob_living_carbon_human carried = allocate<mob_living_carbon_human_consistent>();
        await incredible_hulk.AddComponent(typeof(datum_component_mutant_hands));

        await carried.set_resting(TRUE, instant: TRUE);

        // Try a fireman carry. It should fail, we have no open hands
        await incredible_hulk.buckle_mob(carried, force: TRUE, check_loc: TRUE, buckle_mob_flags: CARRIER_NEEDS_ARM);
        TEST_ASSERT(!Dm.truthy(Dm.length(incredible_hulk.buckled_mobs)), "Someone with mutant hands was able to fireman carry, despite having no hands to do so.");
    }
}
