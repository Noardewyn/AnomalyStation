using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

public sealed class WizardBookRefundTests
{
    [Fact]
    public void A_fresh_book_refunds_a_previously_learned_spell_only_once_at_the_lair()
    {
        using var world = new RealHeadlessWorld(strict: false);
        var player = world.Join("Alice");
        var human = (mob_living_carbon_human)world.MobOf(player);
        obj_item_spellbook book;
        using (world.World.Enter())
        {
            var tile = (turf)human.loc;
            tile.change_area((area)tile.loc, Dm.@new<area_centcom_wizard_station>());
            Waiting.NoSleep(Dm.@new<datum_action_cooldown_spell_summonitem>(human.mind).Grant(human));
            if (human.get_active_held_item() is obj_item held)
                Waiting.NoSleep(human.dropItemToGround(held));
            book = Dm.@new<obj_item_spellbook>(tile);
            Assert.True(Dm.truthy(Waiting.NoSleep(human.put_in_active_hand(book))));
        }
        world.Run(10);
        player.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        player.Session.Keybinding(KeybindingCode.ActivateInhand);
        world.Run(10);
        var windows = new TguiWindows { SendAct = (id, act, args) => player.Session.UiAct(id, act, args) };
        windows.Sync(player.Session.Replica.UiWindows, 1280, 720, 1);
        var refund = windows.Open.Single(ui => ui.Interface == "Spellbook").Content.Walk().Single(n => n.Text == "Refund Summon Item");
        refund.OnClick();
        world.Run(15);
        Assert.Equal(11f, book.uses);
        refund.OnClick();
        world.Run(10);
        Assert.Equal(11f, book.uses);
        using (world.World.Enter())
            Assert.Empty(Dm.each<datum_action_cooldown_spell_summonitem>(human.actions));
    }
}
