// Translated from tgstation (snapshot 1d99bd7f): code/modules/unit_tests/combat_welder.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.UnitTests;

// ADAPTED (the blob B1): the whole file. The room is the toy room (TgToyRoom.Install); EASY_ALLOCATE is allocate of the declared type.

// tg: code/modules/unit_tests/combat_welder.dm:1 (/datum/unit_test/welder_combat; class named by rules 2.3)
public sealed class datum_unit_test_welder_combat : TgUnitTest
{
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/combat_welder.dm:3
    public override async DmTask Run()
    {
        mob_living_carbon_human tider = allocate<mob_living_carbon_human_consistent>();
        mob_living_carbon_human victim = allocate<mob_living_carbon_human_consistent>();
        obj_item_weldingtool weapon = allocate<obj_item_weldingtool>();

        await tider.put_in_active_hand(weapon, forced: TRUE);
        tider.set_combat_mode(TRUE);
        await weapon.attack_self(tider);
        await weapon.melee_attack_chain(tider, victim);

        TEST_ASSERT_NOTEQUAL(victim.get_fire_loss(), 0, "Victim did not get burned by welder.");
        TEST_ASSERT_EQUAL(weapon.get_fuel(), weapon.max_fuel - 1, "Welder did not consume fuel on attacking a mob");

        obj_structure_blob blobby = allocate<obj_structure_blob>();
        await weapon.melee_attack_chain(tider, blobby);

        TEST_ASSERT_NOTEQUAL(blobby.get_integrity(), blobby.max_integrity, "Blob did not get burned by welder.");
        TEST_ASSERT_EQUAL(weapon.get_fuel(), weapon.max_fuel - 2, "Welder did not consume fuel on attacking a blob");

        weapon.force = 999;
        await weapon.melee_attack_chain(tider, blobby);

        TEST_ASSERT(QDELETED(blobby), "Blob was not destroyed by welder.");
        TEST_ASSERT_EQUAL(weapon.get_fuel(), weapon.max_fuel - 3, "Welder did not consume fuel on deleting a blob");
    }
}
