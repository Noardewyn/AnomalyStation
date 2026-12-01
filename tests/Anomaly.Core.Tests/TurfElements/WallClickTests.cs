using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tests.Tg.UnitTests;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.TurfElements;

/// <summary>
/// Clicks on the turf a wall-mounted thing is drawn over (redirect_attack_hand_from_turf.dm): a light switch hung on the floor
/// beside a wall, 26 pixels toward it, takes the empty-handed clicks on that wall; a fire alarm names its clicks in the wall's
/// screentip; an airlock and a morgue door take the clicks on their own floor unless the clicker is pulling something; the
/// redirect follows its thing when it moves, and a false wall under it takes no redirect.
/// </summary>
public class WallClickTests
{
    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(12, 10, seed: seed);
        r.In(() => (get_area(locate(5, 5, 1)) as area).requires_power = FALSE);
        r.Step(2);
        return r;
    }

    private static void Click(AudioRoom r, mob_living who, atom what, bool right = false)
    {
        DmList p = right ? Dm.list(Dm.kv(RIGHT_CLICK, 1), Dm.kv(BUTTON, RIGHT_CLICK)) : null;
        r.In(() => Waiting.NoSleep(TgClicks.click_wrapper(who, what, p)));
        r.Step(2);
    }

    [Fact]
    public void AClickOnTheWallALightSwitchHangsOnFlipsTheRoomsLights()
    {
        var r = Room(15601);
        var bob = r.Dummy(5, 2);
        obj_machinery_light_switch sw = r.In(() => Dm.@new<obj_machinery_light_switch_directional_south>(locate(5, 2, 1)));
        turf wall = r.In(() => locate(5, 1, 1));
        r.In(() =>
        {
            var redirect = (datum_component_redirect_attack_hand_from_turf)sw.GetComponent(typeof(datum_component_redirect_attack_hand_from_turf));
            Assert.NotNull(redirect);
            Assert.Same(wall, redirect.current_turf); // get_turf_pixel: 26 pixels down is the wall's tile
        });
        area room = r.In(() => get_area(sw) as area);
        float before = room.lightswitch;
        Click(r, bob, wall);
        Assert.NotEqual(before, room.lightswitch);
        Click(r, bob, wall);
        Assert.Equal(before, room.lightswitch);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFireAlarmsWallNamesItsClicksForAnEmptyHand()
    {
        var r = Room(15602);
        var bob = r.Dummy(6, 2);
        obj_machinery_firealarm alarm = r.In(() => Dm.@new<obj_machinery_firealarm_directional_south>(locate(6, 2, 1)));
        r.In(() =>
        {
            turf wall = locate(6, 1, 1);
            Assert.True(Dm.truthy(Dm.bitand(wall.flags_1, HAS_CONTEXTUAL_SCREENTIPS_1)));
            DmList context = Dm.list();
            object result = wall._SendSignal(COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, Dm.list(wall, context, null, bob));
            Assert.True(Dm.truthy(Dm.bitand(result, CONTEXTUAL_SCREENTIP_SET)));
            Assert.Equal("Turn on alarm", context[SCREENTIP_CONTEXT_LMB]);
            Assert.Equal("Turn off alarm", context[SCREENTIP_CONTEXT_RMB]);
            // with a held item the wall names nothing of the alarm's
            DmList held = Dm.list();
            object withItem = wall._SendSignal(COMSIG_ATOM_REQUESTING_CONTEXT_FROM_ITEM, Dm.list(wall, held, Dm.@new<obj_item_wrench>(locate(6, 2, 1)), bob));
            Assert.Null(held[SCREENTIP_CONTEXT_LMB]);
            Assert.False(Dm.truthy(Dm.bitand(withItem, CONTEXTUAL_SCREENTIP_SET)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFloorUnderAnOpenAirlockClosesItButNotWhilePulling()
    {
        var r = Room(15603);
        var bob = r.Dummy(6, 5);
        obj_machinery_door_airlock door = r.In(() => Dm.@new<obj_machinery_door_airlock_public_glass>(locate(5, 5, 1)));
        r.In(() => Waiting.Detach(door.open()));
        r.Step(Second * 2);
        Assert.False(Dm.truthy(door.density));
        // pulling a crate, the click on the floor is the floor's (drag_check)
        var crate = r.In(() => Dm.@new<obj_structure_closet_crate>(locate(7, 5, 1)));
        r.In(() => Waiting.NoSleep(bob.start_pulling(crate)));
        Assert.Same(crate, bob.pulling);
        r.In(() =>
        {
            var redirect = (datum_component_redirect_attack_hand_from_turf)door.GetComponent(typeof(datum_component_redirect_attack_hand_from_turf));
            Assert.Equal((float)NONE, Dm.num(redirect.on_attack_hand((turf)get_turf(door), bob, Dm.list())));
        });
        r.In(() => Waiting.NoSleep(bob.stop_pulling()));
        Click(r, bob, r.In(() => get_turf(door)));
        r.Step(Second * 2);
        Assert.True(Dm.truthy(door.density), "the click on its floor closed the airlock");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheRedirectFollowsItsThingAndSkipsAFalseWall()
    {
        var r = Room(15604);
        obj_machinery_light_switch sw = r.In(() => Dm.@new<obj_machinery_light_switch_directional_south>(locate(5, 2, 1)));
        r.In(() =>
        {
            var redirect = (datum_component_redirect_attack_hand_from_turf)sw.GetComponent(typeof(datum_component_redirect_attack_hand_from_turf));
            turf old_wall = locate(5, 1, 1);
            Waiting.NoSleep(sw.forceMove(locate(5, 4, 1)));
            Assert.Same(locate(5, 3, 1), redirect.current_turf);
            Assert.False(Dm.truthy(old_wall._listen_lookup?[COMSIG_ATOM_ATTACK_HAND]), "the old wall lets go");
            // a false wall's tile is not taken
            Dm.@new<obj_structure_falsewall>(locate(8, 3, 1));
            Waiting.NoSleep(sw.forceMove(locate(8, 4, 1)));
            Assert.False(Dm.truthy(((turf)locate(8, 3, 1))._listen_lookup?[COMSIG_ATOM_ATTACK_HAND]));
        });
        r.AssertNoRuntimes();
    }
}
