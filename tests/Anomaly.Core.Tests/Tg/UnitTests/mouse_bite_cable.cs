// Translated from tgstation (snapshot 1d99bd7f): code/modules/unit_tests/mouse_bite_cable.dm
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg.UnitTests;

// ADAPTED: the room is the toy room (TgToyRoom.Install), whose floors are normal floors as tg's normal_floor_required asks; the
// dummy mouse /mob/living/basic/mouse/cable_lover is the test's own type (mouse_bite_cable.dm:47, test code, no DM type of the port).
// The test first lets one tick pass: a fresh toy world starts at world.time 0, where ClickOn's click cooldown (world.time <= next_move)
// refuses the mouse's first click; tg runs its unit tests long after the world started.

/// Unit Test to ensure that a mouse bites a cable, gets shocked, and dies.
// tg: code/modules/unit_tests/mouse_bite_cable.dm:2 (/datum/unit_test/mouse_bite_cable)
public sealed class datum_unit_test_mouse_bite_cable : TgUnitTest
{
    public override void New()
    {
        base.New();
        TgToyRoom.Install(this);
    }

    // tg: code/modules/unit_tests/mouse_bite_cable.dm:5
    public override async DmTask Run()
    {
        // use dummy subtype that will bypass the probability check to bite on a cable
        mob_living_basic_mouse biter = allocate<mob_living_basic_mouse_cable_lover>();
        obj_structure_cable wire = allocate<obj_structure_cable>();
        // Make sure the cable has a powernet.
        wire.powernet = Dm.@new<datum_powernet>();
        // Make sure the powernet has a good amount of power!
        // mice bites check if there is ANY power in the powernet  and passes fine, but better safe than sorry
        wire.powernet.avail = 100000;

        turf stage = get_turf(wire);
        // the unit tests room has normal flooring so let's just make it be interactable for the sake of this test
        stage.underfloor_accessibility = UNDERFLOOR_INTERACTABLE;
        // relocate the rat
        await biter.forceMove(stage);

        // Ai controlling processes expect a seconds_per_tick, supply a real-fake dt
        float fake_dt = SSai_controllers.wait * 0.1f;
        datum_ai_controller brain = biter.ai_controller as datum_ai_controller;
        // Force this fker to be on
        brain.ai_traits = Dm.bitor(brain.ai_traits, RUN_WHILE_UNWATCHED);
        await brain.set_ai_status(AI_STATUS_ON);

        // Mouse eating is chance-based, so we set the hunting target directly, yes, this messed with the test from what it was before, but I'm not sure how to do it better :(
        brain.set_blackboard_key(BB_LOW_PRIORITY_HUNTING_TARGET, wire);

        await sleep(1); // past the click cooldown of a world at time 0 (see the note at the top)

        // Tick the tree until the hunt branch moves onto and bites the cable. Can we do this better in unit tests?? idk..
        for (int i = 1; i <= 5; i++)
        {
            if (QDELETED(biter))
                break;
            brain.SelectBehaviors(fake_dt);
            brain.process(fake_dt);
        }

        // Now check that the bite went through - remember we qdel mice on death
        TEST_ASSERT(QDELETED(biter), "Mouse, did not die after biting a powered cable.");
        TEST_ASSERT(QDELETED(wire), "Cable, was not deleted after being bitten by a mouse.");

        // reset the floor to its original state, to be nice to other tests in case that matters
        stage.underfloor_accessibility = Dm.num(Dm.initial(stage, nameof(stage.underfloor_accessibility)));
    }
}

/// Dummy mouse that is guaranteed to die when biting shocked cables.
// tg: code/modules/unit_tests/mouse_bite_cable.dm:47 (test code, no DM type of the port)
[DmPath("/mob/living/basic/mouse/cable_lover")]
public class mob_living_basic_mouse_cable_lover : mob_living_basic_mouse
{
    public mob_living_basic_mouse_cable_lover()
    {
        cable_zap_prob = 100;
    }
}
