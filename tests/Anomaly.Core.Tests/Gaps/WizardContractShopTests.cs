using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WizardContractShopTests
{
    [Fact]
    public void BuyInSpellbookUiAndUseUnusedContractOnBook()
    {
        var room = new AudioRoom(7, 7);
        var wizard = room.Join(3, 3, "ContractBuyer");
        var book = room.In(() =>
        {
            var item = Dm.@new<obj_item_spellbook>(wizard.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(wizard.put_in_hands(item))));
            wizard.swap_hand(wizard.get_held_index_of_item(item));
            return item;
        });
        room.Command(() => ClientSeam.UseHeld(wizard.client));
        room.Step(5);
        Assert.Same(wizard.mind, book.owner);
        room.Command(() => ClientSeam.UseHeld(wizard.client));
        room.Step(5);

        var entry = room.In(() => Assert.Single(Dm.each<datum_spellbook_entry_item_contract>(book.entries)));
        var points = book.uses;
        var window = room.In(() => Assert.Single(Dm.each<datum_tgui>(wizard.tgui_open_uis),
            ui => ui.src_object == book && Dm.eq(ui.@interface, "Spellbook")));
        room.Command(() => ClientSeam.TguiMessage(wizard.client, Dm.str(window.window.id), "act/purchase",
            Dm.list(Dm.kv("spellref", REF(entry)))));
        room.Step(5);

        Assert.Equal(points - entry.cost, book.uses);
        Assert.Equal(1f, entry.times);
        var contract = room.In(() =>
        {
            var item = Assert.Single(Dm.each<obj_item_antag_spawner_contract>(wizard.held_items));
            Assert.False(Dm.truthy(item.used));
            Assert.True(HAS_TRAIT(item, TRAIT_CONTRABAND));
            wizard.swap_hand(wizard.get_held_index_of_item(item));
            Assert.Same(item, wizard.get_active_held_item());
            return item;
        });

        room.Command(() => ClientSeam.Click(wizard.client, book, "icon-x=16;icon-y=16;left=1;button=left"));
        room.Step(5);
        room.In(() =>
        {
            Assert.True(QDELETED(contract));
            Assert.DoesNotContain(contract, Dm.each<obj_item>(wizard.held_items));
        });
        Assert.Equal(points, book.uses);
        Assert.Equal(0f, entry.times);
        room.AssertNoRuntimes();
    }
}
