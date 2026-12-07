using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Tg;

public class GrandRitualOwnershipTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SeventhCompletionFollowsTheMindWhileItOwnsTheRole(bool transfer, bool removeRole)
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var oldBody = Dm.@new<mob_living>(Builtins.locate(1, 1, 1));
        var mind = new datum_mind();
        mind.set_current(oldBody);
        oldBody.mind = mind;
        var original = new datum_objective_escape { owner = mind };
        var role = Dm.@new<datum_antagonist_wizard>();
        role.owner = mind;
        role.objectives = Dm.list(original);
        mind.antag_datums = Dm.list(role);
        GLOB.the_station_areas = Dm.list();
        role.assign_ritual();
        var action = role.ritual;
        Waiting.NoSleep(role.apply_innate_effects(oldBody));
        Assert.Same(oldBody, action.owner);
        action.times_completed = 6;

        if (transfer)
        {
            var newBody = Dm.@new<mob_living>(Builtins.locate(2, 1, 1));
            Dm.@new<datum_controller_subsystem_processing_antag_hud>();
            SStgui = new datum_controller_subsystem_tgui();
            Waiting.NoSleep(mind.transfer_to(newBody));
            Assert.Same(newBody, action.owner);
            Assert.Same(role, mind.antag_datums[1]);
        }

        if (removeRole)
            Waiting.NoSleep(role.on_removal());

        var rune = Dm.@new<obj_effect_grand_rune>(Builtins.locate(1, 1, 1));
        action.rune = (datum_weakref)WEAKREF(rune);
        action.RegisterSignal(rune, COMSIG_GRAND_RUNE_COMPLETE, nameof(action.on_rune_complete));
        rune.SEND_SIGNAL(COMSIG_GRAND_RUNE_COMPLETE, Dm.list(rune, 0));
        Assert.Equal(7, action.times_completed);
        Assert.Null(action.rune);
        if (removeRole)
        {
            Assert.Same(original, role.objectives[1]);
            Assert.Null(action.owner);
            return;
        }
        var victory = Assert.IsType<datum_objective_custom>(role.objectives[1]);
        Assert.Same(mind, victory.owner);
        Assert.True(Dm.truthy(victory.completed));
        action.SEND_SIGNAL(COMSIG_GRAND_RITUAL_FINAL_COMPLETE, Dm.list(action));
        Assert.Same(victory, role.objectives[1]);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CheeseUsesAFreeHandOrTheWizardsTile(int handsInUse)
    {
        var fixture = new Wave4.Mob.MobTestWorld();
        using var world = fixture.World.Enter();
        var floor = Builtins.locate(1, 1, 1);
        var caster = Dm.@new<mob_living_carbon_human_species_monkey>(floor);
        caster.held_items = Dm.list(null, null);
        caster.active_hand_index = 1;
        var hat = Dm.@new<obj_item_clothing_head_beret>(caster);
        caster.head = hat;
        var held = new List<obj_item>();
        for (int slot = 1; slot <= handsInUse; slot++)
        {
            var item = Dm.@new<obj_item>(caster);
            caster.held_items[slot] = item;
            held.Add(item);
        }
        SSticker = new datum_controller_subsystem_ticker();
        SSstation = new datum_controller_subsystem_processing_station
        {
            announcer = new datum_centcom_announcer { event_sounds = Dm.list() },
        };
        Waiting.NoSleep(new datum_grand_finale_cheese().trigger(caster));
        for (int i = 0; i < held.Count; i++)
        {
            Assert.Same(held[i], caster.held_items[i + 1]);
            Assert.Same(caster, held[i].loc);
        }
        Assert.Same(hat, caster.get_item_by_slot(ITEM_SLOT_HEAD));
        Assert.Same(caster, hat.loc);
        if (handsInUse == 2)
        {
            var dropped = Assert.Single(Dm.each<obj_item_gun_magic_staff_chaos_true_wabbajack>(floor.contents));
            Assert.Same(floor, dropped.loc);
        }
        else
        {
            var reward = Assert.IsType<obj_item_gun_magic_staff_chaos_true_wabbajack>(caster.held_items[handsInUse + 1]);
            Assert.Same(caster, reward.loc);
        }
    }
}
