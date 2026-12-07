using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WizardTeleportScrollTests
{
    [Theory]
    [InlineData(typeof(obj_item_teleportation_scroll), 4, "It has 4 uses remaining.")]
    [InlineData(typeof(obj_item_teleportation_scroll_apprentice), 1, "It has 1 use remaining.")]
    public void TheHandScrollCancelsSafelyAndCrumblesAfterItsLastTeleport(Type scrollType, int charges, string examine)
    {
        const string place = "Bar";
        var room = new AudioRoom(11, 11, seed: 7560);
        var caster = room.Join(4, 4, "ScrollBearer");
        var feed = Listen(room);
        turf origin = room.In(() => get_turf(caster));
        turf destination = room.In(() => locate(8, 8, 1));
        room.In(() =>
        {
            var bar = Dm.@new<area_station_service_bar>();
            destination.change_area((area)destination.loc, bar);
            GLOB.teleportlocs = Dm.list(Dm.kv(place, bar));
        });

        var scroll = room.In(() => (obj_item_teleportation_scroll)Dm.@new(scrollType, origin));
        var spell = room.In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_teleport_area_teleport_wizard_scroll>(scroll.actions)));
        room.In(() =>
        {
            Assert.False(InertSeam.IsInert(scroll));
            Assert.False(InertSeam.HasUndeclaredOverride(scroll, nameof(scroll.attack_self)));
            Assert.Equal(charges, scroll.uses);
            Assert.Contains(examine, Dm.each<string>((DmList)Waiting.NoSleep(scroll.examine(caster))));
            Assert.Equal(scroll.name, spell.name);
            Assert.Equal(scroll.icon, spell.button_icon);
            Assert.Equal(scroll.icon_state, spell.button_icon_state);
            Assert.Same(scroll, spell.target);
            Assert.True(Dm.truthy(scroll.item_action_slot_check(ITEM_SLOT_HANDS, caster, spell)));
            Assert.False(Dm.truthy(scroll.item_action_slot_check(ITEM_SLOT_RPOCKET, caster, spell)));
            Assert.Null(spell.owner);
        });

        void Hold()
        {
            room.In(() =>
            {
                Assert.True(Dm.truthy(Waiting.NoSleep(caster.put_in_hands(scroll))));
                Assert.Same(scroll, caster.get_active_held_item());
                Assert.Same(caster, spell.owner);
                Assert.Contains(spell, Dm.each<datum_action>(caster.actions));
                Assert.True(Dm.truthy(Waiting.NoSleep(spell.IsAvailable())));
            });
        }

        string OpenPicker()
        {
            Take(caster);
            room.Command(() => Waiting.Detach(caster.execute_mode()));
            room.Step(8);
            var prompt = LastFullUpdate(Take(caster), out string window);
            Assert.Equal("ListInputWindow", InterfaceOf(prompt));
            Assert.Equal(place, Assert.Single(prompt.GetProperty("static_data").GetProperty("items").EnumerateArray()).GetString());
            return window;
        }

        Hold();
        string picker = OpenPicker();
        room.Command(() => ClientSeam.TguiMessage(caster.client, picker, "close", null));
        room.Step(8);
        Assert.Equal(charges, scroll.uses);
        Assert.Same(origin, room.In(() => get_turf(caster)));

        picker = OpenPicker();
        room.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(caster.dropItemToGround(scroll)))));
        Assert.Null(spell.owner);
        Assert.DoesNotContain(spell, room.In(() => Dm.each<datum_action>(caster.actions).ToArray()));
        Act(room, caster, picker, "submit", ("entry", place));
        Assert.Equal(charges, scroll.uses);
        Assert.Same(origin, room.In(() => get_turf(caster)));

        Hold();
        for (int remaining = charges - 1; remaining >= 0; remaining--)
        {
            Act(room, caster, OpenPicker(), "submit", ("entry", place));
            room.Step(8);
            Assert.Same(destination, room.In(() => get_turf(caster)));
            Assert.Equal(remaining, scroll.uses);
            if (remaining > 0)
                room.In(() => Waiting.NoSleep(caster.forceMove(origin)));
        }

        Assert.True(room.In(() => QDELETED(scroll)));
        Assert.True(room.In(() => QDELETED(spell)));
        Assert.DoesNotContain(spell, room.In(() => Dm.each<datum_action>(caster.actions).ToArray()));
        Assert.Null(room.In(() => caster.get_active_held_item()));
        Assert.True(feed.Any("runs out of uses and crumbles to dust!"));
        room.AssertNoRuntimes();
    }
}
