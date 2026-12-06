using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// ui-overhaul.md section 12, slice 4B-2: the Tab inventory's client rules against a real server and a headless client. Alice wears a backpack (a
/// screwdriver, a wrench, a pair of gloves) and a toolbelt (a crowbar); her client builds the right column's panels from the server's Storages message
/// (StorageColumn; ui-overhaul.md section 10: the belt's panel shows all its items), names the places a drag starts and ends on as the HUD pick would
/// (InventoryRules.Resolve over her screen entries and the panels' ids), and sends what InventoryRules.Drop says for a drag from a panel's cell to a
/// hand box, to the belt's panel, to the gloves slot and to the floor: each one move, which tg does.
/// </summary>
public class TabInventoryGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void Drags_from_a_panel_cell_to_a_hand_the_belt_a_slot_and_the_floor_are_sent_by_the_clients_rule_and_tg_does_them()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7401, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        obj_item backpack = null, belt = null, screwdriver = null, wrench = null, gloves = null;
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.back, body.belt, body.l_store, body.r_store, body.s_store, body.gloves,
                body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            backpack = Dm.@new<obj_item_storage_backpack>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(backpack, ITEM_SLOT_BACK))));
            screwdriver = Dm.@new<obj_item_screwdriver>(backpack);
            wrench = Dm.@new<obj_item_wrench>(backpack);
            gloves = Dm.@new<obj_item_clothing_gloves_color_black>(backpack);
            belt = Dm.@new<obj_item_storage_belt_utility>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(belt, ITEM_SLOT_BELT))));
            Dm.@new<obj_item_crowbar>(belt);
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        PlaySession session = alice.Session;

        // what the client's HUD would have this frame: the panels and the screen entries the pick resolves against
        List<StoragePanel> panels = null;
        void Refresh() => panels = StorageColumn.Panels(session.Storages.Storages);
        InvPlace Pick(ClickTarget target) => InventoryRules.Resolve(target, session.Replica.Screen, panels);
        var screen = (long Id) => new ClickTarget(TargetKind.Screen, Id, 0, 0, 0, 16, 16);
        int CellOf(obj_item item)
        {
            Refresh();
            Assert.Equal(backpack.dm_id, panels[0].Storage);
            int cell = Array.FindIndex(panels[0].Cells, c => c.Entity == item.dm_id);
            Assert.True(cell >= 0, "the item is in the backpack's panel");
            return cell;
        }
        long HandEntry(int index) => session.Replica.Screen.Values.Single(e => e.HandIndex == index).Id;
        int active = In(w, () => (int)Dm.num(body.active_hand_index));
        void Drag(obj_item item, ClickTarget over)
        {
            InvPlace from = Pick(screen(StorageColumn.CellId(0, CellOf(item))));
            Assert.Equal((InvKind.Cell, item.dm_id), (from.Kind, from.Item));
            InvSend send = InventoryRules.Drop(from, Pick(over), active);
            Assert.Equal(InvSendKind.Move, send.Kind);
            Assert.True(session.InventoryMove(send.Item, send.To, send.Storage, send.Index));
            w.Run(10);
            Refresh();
        }

        // a panel cell onto the other hand's box
        int otherHand = active == 1 ? 2 : 1;
        Drag(wrench, screen(HandEntry(otherHand)));
        Assert.True(In(w, () => body.get_item_for_held_index(otherHand) == wrench));
        Assert.DoesNotContain(panels[0].Cells, c => c.Entity == wrench.dm_id);

        // a panel cell onto an empty cell of the belt's panel (the crowbar holds its first): into the belt, which its panel then shows
        Refresh();
        int beltPanel = panels.FindIndex(p => p.Storage == belt.dm_id);
        Assert.Equal((InvKind.Cell, belt.dm_id), (Pick(screen(StorageColumn.CellId(beltPanel, 3))).Kind, Pick(screen(StorageColumn.CellId(beltPanel, 3))).Storage));
        Drag(screwdriver, screen(StorageColumn.CellId(beltPanel, 3)));
        Assert.True(In(w, () => screwdriver.loc == belt));
        Assert.Contains(screwdriver.dm_id, session.Storages.At(StoragePlace.Belt).Items.Select(i => i.Entity));
        Assert.Contains(screwdriver.dm_id, panels[beltPanel].Cells.Select(c => c.Entity));

        // a panel cell onto the gloves slot's cell: tg's worn slot entry, which exists while tg's inventory is expanded (the client presses tg's toggle
        // for the Tab inventory, InventoryExpander)
        ScreenEntry toggle = session.Replica.Screen.Values.Single(e => LiveHud.RoleOf(session.Replica, e) == LiveHudRole.InventoryToggle);
        session.Click(screen(toggle.Id), ClickButton.Left, ClickModifiers.None);
        w.Run(10);
        long glovesSlot = session.Replica.Screen.Values.Single(e => e.SlotId == ITEM_SLOT_GLOVES).Id;
        Assert.Equal((InvKind.Slot, (int)ITEM_SLOT_GLOVES), (Pick(screen(glovesSlot)).Kind, Pick(screen(glovesSlot)).Index));
        Drag(gloves, screen(glovesSlot));
        Assert.True(In(w, () => body.gloves == gloves));

        // a panel cell onto the floor in the view (a turf): dropped at the feet
        obj_item crowbarBack = In(w, () => (obj_item)Dm.@new<obj_item_crowbar>(backpack));
        w.Run(10);
        Assert.True(In(w, () => crowbarBack.loc == backpack));
        turf here = In(w, () => get_turf(body));
        Drag(crowbarBack, new ClickTarget(TargetKind.Turf, 0, (int)Dm.num(here.x), (int)Dm.num(here.y), (int)Dm.num(here.z), 0, 0));
        Assert.True(In(w, () => crowbarBack.loc == get_turf(body)));
        Assert.DoesNotContain(panels[0].Cells, c => c.Entity != 0);

        Assert.Equal(0L, session.Storages.RefusedItem);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void Of_two_identical_crowbars_in_the_belts_panel_a_drag_of_the_second_cell_moves_the_one_that_cell_holds()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7402, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        obj_item backpack = null, belt = null;
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.back, body.belt, body.l_store, body.r_store, body.s_store,
                body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            backpack = Dm.@new<obj_item_storage_backpack>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(backpack, ITEM_SLOT_BACK))));
            belt = Dm.@new<obj_item_storage_belt_utility>(get_turf(body));
            // two items of one picture (tg gives each screwdriver a random handle colour, so crowbars)
            Dm.@new<obj_item_crowbar>(belt);
            Dm.@new<obj_item_crowbar>(belt);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(belt, ITEM_SLOT_BELT))));
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        PlaySession session = alice.Session;
        // ui-overhaul.md section 10: the belt's panel names each cell's item: two crowbars of one picture, told apart by their entities, in tg's order
        List<StoragePanel> panels = StorageColumn.Panels(session.Storages.Storages);
        int beltPanel = panels.FindIndex(p => p.Storage == belt.dm_id);
        List<long> inBelt = In(w, () => Dm.each<obj_item>(belt.atom_storage.real_location.contents).Select(i => i.dm_id).ToList());
        Assert.Equal(inBelt, panels[beltPanel].Cells.Where(c => c.Entity != 0).Select(c => c.Entity));
        Assert.Equal(panels[beltPanel].Cells[0].Appearance, panels[beltPanel].Cells[1].Appearance);
        long first = inBelt[0], second = inBelt[1];
        Assert.NotEqual(first, second);
        // a drag of the second cell onto the backpack's header, as the client's rule sends it
        var screen = (long Id) => new ClickTarget(TargetKind.Screen, Id, 0, 0, 0, 16, 16);
        InvPlace from = InventoryRules.Resolve(screen(StorageColumn.CellId(beltPanel, 1)), session.Replica.Screen, panels);
        Assert.Equal((InvKind.Cell, second), (from.Kind, from.Item));
        int bag = panels.FindIndex(p => p.Storage == backpack.dm_id);
        InvPlace over = InventoryRules.Resolve(screen(StorageColumn.PanelId(bag)), session.Replica.Screen, panels);
        InvSend send = InventoryRules.Drop(from, over, 1);
        Assert.Equal(InvSend.Move(second, InventoryTarget.Storage, backpack.dm_id, 0), send);
        Assert.True(session.InventoryMove(send.Item, send.To, send.Storage, send.Index));
        w.Run(10);
        // the second cell's crowbar is in the backpack; the first stays in the belt
        Assert.True(In(w, () => w.World.Objects.TryGet(second, out object o) && o is obj_item moved && moved.loc == backpack));
        Assert.True(In(w, () => w.World.Objects.TryGet(first, out object o) && o is obj_item kept && kept.loc == belt));
        Assert.Equal(0L, session.Storages.RefusedItem);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_drop_onto_a_belt_panel_cell_puts_the_item_at_that_place_and_the_belt_keys_strip_follows_tgs_order()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7403, TimeoutSteps = 9000 }, HotbarGameplayTests.SlotKeysConfig); // the slot keys' server
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        obj_item backpack = null, belt = null, screwdriver = null;
        obj_item[] tools = null;
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.back, body.belt, body.l_store, body.r_store, body.s_store,
                body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            backpack = Dm.@new<obj_item_storage_backpack>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(backpack, ITEM_SLOT_BACK))));
            screwdriver = Dm.@new<obj_item_screwdriver>(backpack);
            belt = Dm.@new<obj_item_storage_belt_utility>(get_turf(body));
            tools = new obj_item[] { Dm.@new<obj_item_crowbar>(belt), Dm.@new<obj_item_wrench>(belt), Dm.@new<obj_item_wirecutters>(belt),
                Dm.@new<obj_item_multitool>(belt), Dm.@new<obj_item_weldingtool>(belt) };
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(belt, ITEM_SLOT_BELT))));
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        PlaySession session = alice.Session;
        List<long> Belt() => In(w, () => Dm.each<obj_item>(belt.atom_storage.real_location.contents).Select(i => i.dm_id).ToList());
        Assert.Equal(tools.Select(t => t.dm_id), Belt());
        var screen = (long Id) => new ClickTarget(TargetKind.Screen, Id, 0, 0, 0, 16, 16);
        int Panel(long storage) => StorageColumn.Panels(session.Storages.Storages).FindIndex(p => p.Storage == storage);
        void Drag(ClickTarget from, ClickTarget over)
        {
            List<StoragePanel> panels = StorageColumn.Panels(session.Storages.Storages);
            InvSend send = InventoryRules.Drop(InventoryRules.Resolve(from, session.Replica.Screen, panels),
                InventoryRules.Resolve(over, session.Replica.Screen, panels), 1);
            Assert.Equal(InvSendKind.Move, send.Kind);
            Assert.True(session.InventoryMove(send.Item, send.To, send.Storage, send.Index));
            w.Run(Second);
        }

        // the backpack's screwdriver onto the belt's first cell (the crowbar's): it goes into the belt at that place in tg's contents
        Drag(screen(StorageColumn.CellId(Panel(backpack.dm_id), 0)), screen(StorageColumn.CellId(Panel(belt.dm_id), 0)));
        Assert.True(In(w, () => screwdriver.loc == belt));
        Assert.Equal(new[] { screwdriver.dm_id }.Concat(tools.Select(t => t.dm_id)), Belt());
        // the belt's panel shows the new order, which the belt key's strip follows: two steps of the wheel and the release take the third, the wrench
        Assert.Equal(Belt(), session.Storages.At(StoragePlace.Belt).Items.Select(i => i.Entity));
        int active = In(w, () => (int)Dm.num(body.active_hand_index));
        var keys = new SlotKeys();
        CarriedStorage Listed() => SlotKeys.StorageOf(session.Storages.Storages, 3);
        keys.Press(3, held: 0, Listed(), now: 0.0);
        keys.Scroll(1, Listed());
        keys.Scroll(1, Listed());
        SlotKeyAct act = keys.Release(3, Listed(), now: 0.1);
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.Draw, 3, tools[1].dm_id), act);
        Assert.True(SlotKeys.Send(session, act, SlotKeys.SlotEntry(session.Replica, 3), active));
        w.Run(Second);
        Assert.True(In(w, () => body.get_item_for_held_index(active) == tools[1]));
        Assert.Equal(0L, session.Storages.RefusedItem);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
