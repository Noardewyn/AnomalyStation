using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.UiOverhaul;

/// <summary>
/// ui-overhaul.md section 10 (DV693; the belt hotbar is retired): what the server does with what the bottom slots' keys send, in a booted toy room
/// with one joined player, Alice, in a jumpsuit. A key press with the active hand is tg's click on that slot's screen object (the slot's
/// <c>Click</c>: the worn item's click, else <c>attack_ui</c>), and the scroll strip's draw is the Tab inventory's move of a stored item into the
/// active hand (<see cref="CarriedStorages.Move"/>), so every check is tg's own: a held item goes into a worn storage or onto an empty slot, an
/// empty hand takes a worn item, nothing happens while incapacitated or dead, and a full hand draws nothing.
/// </summary>
public class BeltHotbarTests
{
    private const int Second = 20;

    private sealed record Rig(AudioRoom R, mob_living_carbon_human Alice);

    private static Rig Build(ulong seed)
    {
        var r = new AudioRoom(9, 7, seed: seed);
        InventoryKeys.Of(r.World).Mode = InventoryKeyMode.SlotKeys; // the slot keys' server (ServerConfig.InventoryKeys)
        mob_living_carbon_human alice = r.Join(4, 3, "Alice");
        r.Step(Second);
        r.In(() =>
        {
            if (alice.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(alice.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(alice), ITEM_SLOT_ICLOTHING))));
            foreach (obj_item worn in new[] { alice.belt, alice.back, alice.l_store, alice.r_store, alice.wear_id, alice.s_store, alice.wear_suit })
                if (worn != null)
                    qdel(worn);
        });
        r.Step(1);
        return new Rig(r, alice);
    }

    private static T Make<T>(Rig g) where T : obj_item => g.R.In(() => Dm.@new<T>(get_turf(g.Alice)));

    private static T Wear<T>(Rig g, int slot) where T : obj_item
    {
        T item = Make<T>(g);
        g.R.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(g.Alice.equip_to_slot_if_possible(item, slot))), "worn in " + slot));
        g.R.Step(1);
        return item;
    }

    private static T Hold<T>(Rig g) where T : obj_item
    {
        T item = Make<T>(g);
        g.R.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(g.Alice.put_in_active_hand(item)))));
        g.R.Step(1);
        return item;
    }

    // The slot key's press: tg's click on the own slot's screen object, as the client's click on the bar's cell sends it (ClientSeam.Click), then a
    // second for tg's click cooldown.
    private static void Key(Rig g, int slot)
    {
        var box = g.R.In(() => g.Alice.hud_used.screen_objects[Dm.text("item_slot:[]", slot)] as atom_movable_screen_inventory);
        Assert.NotNull(box);
        g.R.Command(() => ClientSeam.Click(g.Alice.client, box, "left=1;button=left"));
        g.R.Step(Second);
    }

    // The scroll strip's release: the move of the highlighted stored item into the active hand.
    private static void Draw(Rig g, obj_item item)
    {
        g.R.Command(() => CarriedStorages.Move(g.Alice.client, item.dm_id, MoveTarget.Hand, 0, (int)Dm.num(g.Alice.active_hand_index)));
        g.R.Step(Second);
    }

    private static obj_item Active(Rig g) => g.R.In(() => g.Alice.get_active_held_item() as obj_item);

    private static obj_item Worn(Rig g, int slot) => g.R.In(() => g.Alice.get_item_by_slot(slot) as obj_item);

    private static List<obj_item> Contents(Rig g, obj_item storage) => g.R.In(() => Dm.each<obj_item>(storage.atom_storage.real_location.contents).ToList());

    private static bool In(Rig g, obj_item storage, obj_item item) => g.R.In(() => item.loc == storage.atom_storage.real_location);

    // ---- an item held: the press puts it into the slot ----

    [Fact]
    public void TheBeltKeyWithAToolInHandPutsItIntoTheWornBelt()
    {
        var g = Build(9601);
        obj_item belt = Wear<obj_item_storage_belt_utility>(g, ITEM_SLOT_BELT);
        obj_item tool = Hold<obj_item_screwdriver>(g);
        Key(g, ITEM_SLOT_BELT);
        Assert.Null(Active(g));
        Assert.True(In(g, belt, tool));
        Assert.Same(belt, Worn(g, ITEM_SLOT_BELT));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheBackKeyWithAnItemInHandPutsItIntoTheWornBackpack()
    {
        var g = Build(9602);
        obj_item bag = Wear<obj_item_storage_backpack>(g, ITEM_SLOT_BACK);
        obj_item item = Hold<obj_item_wrench>(g);
        Key(g, ITEM_SLOT_BACK);
        Assert.Null(Active(g));
        Assert.True(In(g, bag, item));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheBeltKeyWithABeltInHandAndNoBeltWornPutsItOn()
    {
        var g = Build(9603);
        obj_item belt = Hold<obj_item_storage_belt_utility>(g);
        Key(g, ITEM_SLOT_BELT);
        Assert.Same(belt, Worn(g, ITEM_SLOT_BELT));
        Assert.Null(Active(g));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheBackKeyWithABackpackInHandAndNothingOnTheBackPutsItOn()
    {
        var g = Build(9604);
        obj_item bag = Hold<obj_item_storage_backpack>(g);
        Key(g, ITEM_SLOT_BACK);
        Assert.Same(bag, Worn(g, ITEM_SLOT_BACK));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void ThePocketKeysWithAnItemInHandPutItIntoThatEmptyPocket()
    {
        var g = Build(9605);
        obj_item pen = Hold<obj_item_pen>(g);
        Key(g, ITEM_SLOT_LPOCKET);
        Assert.Same(pen, Worn(g, ITEM_SLOT_LPOCKET));
        obj_item other = Hold<obj_item_pen>(g);
        Key(g, ITEM_SLOT_RPOCKET);
        Assert.Same(other, Worn(g, ITEM_SLOT_RPOCKET));
        Assert.Null(Active(g));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheIdKeyWithACardInHandPutsItOnTheEmptyIdSlot()
    {
        var g = Build(9606);
        obj_item card = Hold<obj_item_card_id>(g);
        Key(g, ITEM_SLOT_ID);
        Assert.Same(card, Worn(g, ITEM_SLOT_ID));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheSuitStorageKeyWithAnAllowedItemInHandPutsItInSuitStorage()
    {
        var g = Build(9607);
        Wear<obj_item_clothing_suit_toggle_labcoat>(g, ITEM_SLOT_OCLOTHING);
        obj_item analyzer = Hold<obj_item_healthanalyzer>(g);
        Key(g, ITEM_SLOT_SUITSTORE);
        Assert.Same(analyzer, Worn(g, ITEM_SLOT_SUITSTORE));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemTheBeltRefusesStaysInTheHand()
    {
        var g = Build(9608);
        obj_item belt = Wear<obj_item_storage_belt_utility>(g, ITEM_SLOT_BELT);
        obj_item toolbox = Hold<obj_item_storage_toolbox_mechanical>(g); // too big for a toolbelt
        Key(g, ITEM_SLOT_BELT);
        Assert.Same(toolbox, Active(g));
        Assert.Empty(Contents(g, belt));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void AnItemTheSlotRefusesStaysInTheHandWithNothingWorn()
    {
        var g = Build(9609);
        obj_item toolbox = Hold<obj_item_storage_toolbox_mechanical>(g); // tg's equip rules: no pocket, no ID slot for it
        Key(g, ITEM_SLOT_LPOCKET);
        Key(g, ITEM_SLOT_ID);
        Assert.Same(toolbox, Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Null(Worn(g, ITEM_SLOT_ID));
        g.R.AssertNoRuntimes();
    }

    // ---- an empty hand: the press takes the slot's item ----

    [Fact]
    public void ThePocketKeyWithAnEmptyHandTakesThePocketsItem()
    {
        var g = Build(9610);
        obj_item pen = Wear<obj_item_pen>(g, ITEM_SLOT_RPOCKET);
        Key(g, ITEM_SLOT_RPOCKET);
        Assert.Same(pen, Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_RPOCKET));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheIdKeyWithAnEmptyHandTakesTheIdCard()
    {
        var g = Build(9611);
        obj_item card = Wear<obj_item_card_id>(g, ITEM_SLOT_ID);
        Key(g, ITEM_SLOT_ID);
        Assert.Same(card, Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_ID));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheSuitStorageKeyWithAnEmptyHandTakesTheStoredItem()
    {
        var g = Build(9612);
        Wear<obj_item_clothing_suit_toggle_labcoat>(g, ITEM_SLOT_OCLOTHING);
        obj_item analyzer = Wear<obj_item_healthanalyzer>(g, ITEM_SLOT_SUITSTORE);
        Key(g, ITEM_SLOT_SUITSTORE);
        Assert.Same(analyzer, Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_SUITSTORE));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheBeltKeyWithAnEmptyHandTakesABeltSlotItemThatIsNoStorage()
    {
        var g = Build(9613);
        obj_item wrench = Wear<obj_item_wrench>(g, ITEM_SLOT_BELT); // tg's wrench fits the belt slot
        Key(g, ITEM_SLOT_BELT);
        Assert.Same(wrench, Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_BELT));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void AnEmptyHandOnAnEmptySlotDoesNothing()
    {
        var g = Build(9614);
        Key(g, ITEM_SLOT_LPOCKET);
        Key(g, ITEM_SLOT_BELT);
        Assert.Null(Active(g));
        Assert.Null(Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Null(Worn(g, ITEM_SLOT_BELT));
        g.R.AssertNoRuntimes();
    }

    // ---- tg's checks ----

    [Fact]
    public void StunnedOrDeadAPressMovesNothing()
    {
        var g = Build(9615);
        obj_item pen = Wear<obj_item_pen>(g, ITEM_SLOT_LPOCKET);
        g.R.In(() => Waiting.NoSleep(g.Alice.Paralyze(30 * SECONDS))); // tg's slot click: incapacitated, nothing
        g.R.Step(2);
        Key(g, ITEM_SLOT_LPOCKET);
        Assert.Same(pen, Worn(g, ITEM_SLOT_LPOCKET));
        g.R.In(() => Waiting.NoSleep(g.Alice.SetParalyzed(0)));
        g.R.In(() => Waiting.NoSleep(g.Alice.death()));
        g.R.Step(2);
        Key(g, ITEM_SLOT_LPOCKET);
        Assert.Same(pen, Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Null(Active(g));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void ALockedStorageTakesNothingAndGivesNothing()
    {
        var g = Build(9616);
        obj_item bag = Wear<obj_item_storage_backpack>(g, ITEM_SLOT_BACK);
        obj_item kept = Make<obj_item_wrench>(g);
        g.R.In(() => Assert.True(Dm.truthy(bag.atom_storage.attempt_insert(kept, null, messages: Dm.FALSE))));
        g.R.In(() => bag.atom_storage.set_locked(STORAGE_FULLY_LOCKED));
        obj_item held = Hold<obj_item_screwdriver>(g);
        Key(g, ITEM_SLOT_BACK);
        Assert.Same(held, Active(g));
        g.R.In(() => Waiting.NoSleep(g.Alice.dropItemToGround(held)));
        g.R.Step(2);
        Draw(g, kept);
        Assert.True(In(g, bag, kept));
        Assert.Null(Active(g));
        g.R.AssertNoRuntimes();
    }

    // ---- the scroll strip's draw and the stow back ----

    [Fact]
    public void TheStripDrawTakesTheThirdBeltItemAndTheBeltKeyStowsItBack()
    {
        var g = Build(9617);
        obj_item belt = Wear<obj_item_storage_belt_utility_full>(g, ITEM_SLOT_BELT);
        List<obj_item> tools = Contents(g, belt);
        Assert.Equal(7, tools.Count);
        Draw(g, tools[2]);
        Assert.Same(tools[2], Active(g));
        Assert.Equal(6, Contents(g, belt).Count);
        Key(g, ITEM_SLOT_BELT);
        Assert.Null(Active(g));
        Assert.True(In(g, belt, tools[2]));
        Assert.Equal(7, Contents(g, belt).Count);
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void ADrawIntoAFullHandIsRefusedAndTheItemStaysStored()
    {
        var g = Build(9618);
        obj_item belt = Wear<obj_item_storage_belt_utility_full>(g, ITEM_SLOT_BELT);
        List<obj_item> tools = Contents(g, belt);
        obj_item held = Hold<obj_item_pen>(g);
        Draw(g, tools[0]);
        Assert.Same(held, Active(g));
        Assert.True(In(g, belt, tools[0]));
        Assert.Equal(1, g.R.In(() => g.Alice.dm_carried.Refusals));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void AWandBeltGivesOneWandPerDrawAndASecondDrawWithAWandInHandIsRefused()
    {
        var g = Build(9619);
        obj_item belt = Wear<obj_item_storage_belt_wands_full>(g, ITEM_SLOT_BELT);
        List<obj_item> wands = Contents(g, belt);
        Assert.True(wands.Count >= 3, "the full wand belt holds tg's wands");
        Draw(g, wands[0]);
        Assert.Same(wands[0], Active(g));
        Draw(g, wands[1]); // the hand is full: tg's click on a stored item with an item held is no take-out
        Assert.Same(wands[0], Active(g));
        Assert.True(In(g, belt, wands[1]));
        Key(g, ITEM_SLOT_BELT); // stowed
        Assert.True(In(g, belt, wands[0]));
        Draw(g, wands[1]);
        Assert.Same(wands[1], Active(g));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void ADrawOfAnItemNoLongerInTheBeltDoesNothing()
    {
        var g = Build(9620);
        obj_item belt = Wear<obj_item_storage_belt_utility_full>(g, ITEM_SLOT_BELT);
        obj_item tool = Contents(g, belt)[1];
        g.R.In(() => Waiting.NoSleep(tool.forceMove(get_turf(g.Alice)))); // on the floor: not the sender's carried item
        g.R.Step(1);
        Draw(g, tool);
        Assert.Null(Active(g));
        Assert.True(g.R.In(() => tool.loc == get_turf(g.Alice)));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void TheBackpacksDrawTakesTheItemAndTheBackKeyStowsItBackIntoTheBackpack()
    {
        var g = Build(9621);
        obj_item bag = Wear<obj_item_storage_backpack>(g, ITEM_SLOT_BACK);
        obj_item a = Make<obj_item_wrench>(g), b = Make<obj_item_crowbar>(g);
        g.R.In(() =>
        {
            Assert.True(Dm.truthy(bag.atom_storage.attempt_insert(a, null, messages: Dm.FALSE)));
            Assert.True(Dm.truthy(bag.atom_storage.attempt_insert(b, null, messages: Dm.FALSE)));
        });
        Draw(g, b);
        Assert.Same(b, Active(g));
        Key(g, ITEM_SLOT_BACK);
        Assert.Null(Active(g));
        Assert.Equal(new[] { a, b }, Contents(g, bag));
        g.R.AssertNoRuntimes();
    }

    [Fact]
    public void NoPathSwapsAHeldItemWithAWornOneAsTgsRuleIsAnEmptyHandToTakeAndAnEmptySlotToPut()
    {
        var g = Build(9622);
        obj_item worn = Wear<obj_item_pen>(g, ITEM_SLOT_LPOCKET);
        obj_item belt = Wear<obj_item_storage_belt_utility_full>(g, ITEM_SLOT_BELT);
        obj_item held = Hold<obj_item_card_id>(g);
        // the slot key with an item in hand on a full pocket: tg's click on the worn pen with the card, no swap
        Key(g, ITEM_SLOT_LPOCKET);
        Assert.Same(worn, Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Same(held, Active(g));
        // the inventory's drag of the held card onto the full pocket: tg's mob_can_equip refuses a full slot
        g.R.Command(() => CarriedStorages.Move(g.Alice.client, held.dm_id, MoveTarget.Slot, 0, ITEM_SLOT_LPOCKET));
        g.R.Step(Second);
        Assert.Same(worn, Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Same(held, Active(g));
        // the worn pen onto the full active hand: refused, the hand keeps the card
        g.R.Command(() => CarriedStorages.Move(g.Alice.client, worn.dm_id, MoveTarget.Hand, 0, (int)Dm.num(g.Alice.active_hand_index)));
        g.R.Step(Second);
        Assert.Same(worn, Worn(g, ITEM_SLOT_LPOCKET));
        Assert.Same(held, Active(g));
        // the strip's draw of a belt tool into the full hand: refused (ADrawIntoAFullHandIsRefused...), the belt keeps it
        obj_item tool = Contents(g, belt)[0];
        Draw(g, tool);
        Assert.True(In(g, belt, tool));
        Assert.Same(held, Active(g));
        Assert.Equal(3, g.R.In(() => g.Alice.dm_carried.Refusals)); // the three moves, each refused
        g.R.AssertNoRuntimes();
    }
}
