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
/// ui-overhaul.md section 10 (DV693): the bottom slots' keys through a real server and a headless
/// client. Alice's client turns a key's press and release into what it sends exactly as the game scene does (<see cref="SlotKeys"/> over her own
/// screen entries and Storages message, then <see cref="SlotKeys.Send"/>): tg's click on the slot's screen entry with the active hand, or the scroll
/// strip's draw, the Tab inventory's move of a stored item into the active hand. The server does it with tg's own code. Nothing new is on the wire.
/// </summary>
public class HotbarGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private sealed record Rig(RealHeadlessWorld W, RealHeadlessWorld.Player Alice, mob_living_carbon_human Body) : IDisposable
    {
        public SlotKeys Keys { get; } = new();

        public PlaySession Session => Alice.Session;

        public void Dispose() => W.Dispose();
    }

    // Alice in a jumpsuit with nothing else worn or held, then dressed by `dress` (inside the world).
    internal static readonly ServerConfig SlotKeysConfig = new()
    {
        Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, InventoryKeys = InventoryKeyMode.SlotKeys,
    };

    private static Rig Make(ulong seed, Action<mob_living_carbon_human> dress = null)
    {
        // the slot keys' server (inventory_keys=slot_keys; the belt hotbar's are BeltHotbarGameplayTests)
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 9000 }, SlotKeysConfig);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.belt, body.back, body.l_store, body.r_store, body.wear_id, body.s_store, body.wear_suit,
                body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            dress?.Invoke(body);
        });
        w.Run(Second);
        return new Rig(w, alice, body);
    }

    // ui-overhaul.md section 10: the slot keys' server tells its client so (protocol 106's flag), sends no cells, and does nothing with a hotbar press
    [Fact]
    public void TheSlotKeysServerTellsTheClientItsModeAndAHotbarPressDoesNothing()
    {
        using Rig g = Make(6101, body => Wear<obj_item_storage_belt_utility_full>(body, ITEM_SLOT_BELT));
        Assert.Equal(InventoryKeyMode.SlotKeys, In(g.W, () => InventoryKeys.Of(g.W.World).Mode));
        HotbarModel bar = g.Session.Hotbar;
        Assert.True(bar.Bar && bar.SlotKeys && !bar.BeltWorn);
        Assert.All(bar.Cells, c => Assert.Equal(HotbarCellState.Empty, c.State));
        var keys = KeyBindings.Defaults();
        keys.SlotKeysLive = bar.SlotKeys; // as the game sets it each frame: 1 is the suit storage slot's key, 7 nothing
        Assert.Equal(PlayAction.SlotSuitStorage, keys.ActionOfPress("Key1", shift: false));
        Assert.Null(keys.ActionOfPress("Key7", shift: false));
        Assert.False(g.Session.HotbarPress(3)); // the client sends none
        int tools = In(g.W, () => Dm.each<obj_item>(g.Body.belt.atom_storage.real_location.contents).Count());
        In(g.W, () => BeltHotbar.Press(g.Body.client, 1)); // one sent anyway (a client of the belt hotbar's mode) is ignored
        g.W.Run(Second);
        Assert.Null(In(g.W, () => g.Body.get_active_held_item() as obj_item));
        Assert.Equal(tools, In(g.W, () => Dm.each<obj_item>(g.Body.belt.atom_storage.real_location.contents).Count()));
        Assert.Null(In(g.W, () => g.Body.dm_hotbar)); // no cells are kept
    }

    private static T Wear<T>(mob_living_carbon_human body, int slot) where T : obj_item
    {
        T item = Dm.@new<T>(get_turf(body));
        Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(item, slot))), typeof(T).Name + " worn");
        return item;
    }

    private static T Hold<T>(Rig g) where T : obj_item
    {
        T item = In(g.W, () =>
        {
            T made = Dm.@new<T>(get_turf(g.Body));
            Assert.True(Dm.truthy(Waiting.NoSleep(g.Body.put_in_active_hand(made))));
            return made;
        });
        g.W.Run(4);
        return item;
    }

    private static CarriedStorage StorageOf(Rig g, int cell) => SlotKeys.StorageOf(g.Session.Storages.Storages, cell);

    // The key goes down at `now` and (when `release` is set) up `held` seconds later, with `scroll` steps of the wheel between: what the client sends,
    // sent; then the server's ticks.
    private static (SlotKeyAct Down, SlotKeyAct Up) Key(Rig g, int cell, double now = 0, double held = -1, int scroll = 0)
    {
        (int hand, long item) = SlotKeys.ActiveHand(g.Session.Replica);
        SlotKeyAct down = g.Keys.Press(cell, item, StorageOf(g, cell), now);
        SlotKeys.Send(g.Session, down, SlotKeys.SlotEntry(g.Session.Replica, cell), hand);
        for (int i = 0; i < scroll; i++)
            g.Keys.Scroll(1, StorageOf(g, cell));
        SlotKeyAct up = SlotKeyAct.None;
        if (held >= 0)
        {
            up = g.Keys.Release(cell, StorageOf(g, cell), now + held);
            SlotKeys.Send(g.Session, up, SlotKeys.SlotEntry(g.Session.Replica, cell), hand);
        }
        g.W.Run(Second);
        return (down, up);
    }

    private static obj_item Active(Rig g) => In(g.W, () => g.Body.get_active_held_item() as obj_item);

    private static obj_item Worn(Rig g, int slot) => In(g.W, () => g.Body.get_item_by_slot(slot) as obj_item);

    private static List<obj_item> Contents(Rig g, obj_item storage) => In(g.W, () => Dm.each<obj_item>(storage.atom_storage.real_location.contents).ToList());

    [Fact]
    public void Each_slot_key_with_an_empty_hand_takes_that_slots_item()
    {
        obj_item analyzer = null, card = null, left = null, right = null;
        using Rig g = Make(7101, body =>
        {
            Wear<obj_item_clothing_suit_toggle_labcoat>(body, ITEM_SLOT_OCLOTHING);
            analyzer = Wear<obj_item_healthanalyzer>(body, ITEM_SLOT_SUITSTORE);
            card = Wear<obj_item_card_id>(body, ITEM_SLOT_ID);
            left = Wear<obj_item_pen>(body, ITEM_SLOT_LPOCKET);
            right = Wear<obj_item_pen>(body, ITEM_SLOT_RPOCKET);
        });
        int runtimes = g.W.World.RuntimeErrorCount;
        foreach ((int cell, int slot, obj_item item) in new[] { (1, ITEM_SLOT_SUITSTORE, analyzer), (2, ITEM_SLOT_ID, card), (5, ITEM_SLOT_LPOCKET, left), (6, ITEM_SLOT_RPOCKET, right) })
        {
            Assert.NotEqual(0, SlotKeys.SlotEntry(g.Session.Replica, cell));
            Assert.Null(StorageOf(g, cell)); // no storage there: the press is tg's click
            (SlotKeyAct down, _) = Key(g, cell);
            Assert.Equal(new SlotKeyAct(SlotKeyActKind.ClickSlot, cell), down);
            Assert.Same(item, Active(g));
            Assert.Null(Worn(g, slot));
            In(g.W, () => Waiting.NoSleep(g.Body.dropItemToGround(item))); // the hand empty again for the next key
            g.W.Run(4);
        }
        Assert.Equal(runtimes, g.W.World.RuntimeErrorCount);
    }

    [Fact]
    public void Each_slot_key_with_an_item_in_hand_puts_it_into_that_slot_and_into_a_worn_belt_or_backpack()
    {
        obj_item belt = null, bag = null;
        using Rig g = Make(7102, body =>
        {
            Wear<obj_item_clothing_suit_toggle_labcoat>(body, ITEM_SLOT_OCLOTHING);
            belt = Wear<obj_item_storage_belt_utility>(body, ITEM_SLOT_BELT);
            bag = Wear<obj_item_storage_backpack>(body, ITEM_SLOT_BACK);
        });
        int runtimes = g.W.World.RuntimeErrorCount;
        obj_item analyzer = Hold<obj_item_healthanalyzer>(g);
        Assert.Equal(SlotKeyActKind.ClickSlot, Key(g, 1).Down.Kind);
        Assert.Same(analyzer, Worn(g, ITEM_SLOT_SUITSTORE));
        obj_item card = Hold<obj_item_card_id>(g);
        Key(g, 2);
        Assert.Same(card, Worn(g, ITEM_SLOT_ID));
        obj_item wrench = Hold<obj_item_wrench>(g);
        Assert.Equal(SlotKeyActKind.ClickSlot, Key(g, 3).Down.Kind); // an item held: never the strip
        Assert.True(In(g.W, () => wrench.loc == belt.atom_storage.real_location), "into the worn belt, as tg's click with an item on it");
        obj_item crowbar = Hold<obj_item_crowbar>(g);
        Key(g, 4);
        Assert.True(In(g.W, () => crowbar.loc == bag.atom_storage.real_location), "into the worn backpack");
        obj_item pen = Hold<obj_item_pen>(g);
        Key(g, 5);
        Assert.Same(pen, Worn(g, ITEM_SLOT_LPOCKET));
        obj_item other = Hold<obj_item_pen>(g);
        Key(g, 6);
        Assert.Same(other, Worn(g, ITEM_SLOT_RPOCKET));
        Assert.Null(Active(g));
        Assert.Equal(runtimes, g.W.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_belt_strip_draws_the_third_item_and_the_belt_key_stows_it_back()
    {
        obj_item belt = null;
        using Rig g = Make(7103, body => belt = Wear<obj_item_storage_belt_utility_full>(body, ITEM_SLOT_BELT));
        int runtimes = g.W.World.RuntimeErrorCount;
        List<obj_item> tools = Contents(g, belt);
        Assert.Equal(7, tools.Count);
        // the strip lists the belt's items in tg's order, as the server's Storages message names them
        Assert.Equal(tools.Select(t => t.dm_id), SlotKeys.ItemsOf(StorageOf(g, 3)).Select(i => i.Entity));
        // held: the strip shows after a tap's time; two steps of the wheel and the release draw the third into the active hand
        (SlotKeyAct down, SlotKeyAct up) = Key(g, 3, now: 0, held: 0.6, scroll: 2);
        Assert.Equal(SlotKeyAct.None, down);
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.Draw, 3, tools[2].dm_id), up);
        Assert.Same(tools[2], Active(g));
        Assert.Equal(6, Contents(g, belt).Count);
        // with it in hand the belt key is tg's click: it goes back into the belt
        Assert.Equal(SlotKeyActKind.ClickSlot, Key(g, 3).Down.Kind);
        Assert.Null(Active(g));
        Assert.Contains(tools[2], Contents(g, belt));
        Assert.Equal(7, Contents(g, belt).Count);
        Assert.Equal(0L, g.Session.Storages.RefusedItem);
        Assert.Equal(runtimes, g.W.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_tap_of_the_belt_key_takes_nothing_and_opens_the_inventory_on_the_belts_panel()
    {
        obj_item belt = null;
        using Rig g = Make(7104, body => belt = Wear<obj_item_storage_belt_utility_full>(body, ITEM_SLOT_BELT));
        List<obj_item> tools = Contents(g, belt);
        (_, SlotKeyAct up) = Key(g, 3, now: 0, held: 0.1);
        // the client's act: the inventory key's opening with the belt's panel scrolled into view (GameScene: OnInteractionKey, as OpenBelt); the
        // belt's panel there shows all its items
        Assert.Equal(new SlotKeyAct(SlotKeyActKind.OpenInventory, 3, Place: StoragePlace.Belt), up);
        StoragePanel panel = StorageColumn.Panels(g.Session.Storages.Storages).Single(p => p.Place == up.Place);
        Assert.Equal(tools.Select(t => t.dm_id), panel.Cells.Where(c => c.Entity != 0).Select(c => c.Entity));
        Assert.Null(Active(g));
        Assert.Equal(7, Contents(g, belt).Count);
    }

    [Fact]
    public void A_wizards_wand_belt_needs_one_hold_scroll_and_release_for_every_wand()
    {
        obj_item belt = null;
        using Rig g = Make(7105, body => belt = Wear<obj_item_storage_belt_wands_full>(body, ITEM_SLOT_BELT));
        int runtimes = g.W.World.RuntimeErrorCount;
        List<obj_item> wands = Contents(g, belt);
        Assert.True(wands.Count >= 3, "tg's full wand belt");
        // a tap draws nothing
        Key(g, 3, now: 0, held: 0.05);
        Assert.Null(Active(g));
        // a hold and a release draw the first wand; the same release again, or a press with it in hand, never draws a second
        Assert.Equal(SlotKeyActKind.Draw, Key(g, 3, now: 1, held: 0.4).Up.Kind);
        Assert.Same(wands[0], Active(g));
        Assert.Equal(SlotKeyAct.None, g.Keys.Release(3, StorageOf(g, 3), 1.5));
        (SlotKeyAct down, SlotKeyAct up) = Key(g, 3, now: 2, held: 0.4);
        Assert.Equal((SlotKeyActKind.ClickSlot, SlotKeyActKind.None), (down.Kind, up.Kind)); // tg's click stows the wand
        Assert.Null(Active(g));
        Assert.Equal(wands.Count, Contents(g, belt).Count);
        // the second wand takes its own hold, a step of the wheel and its release (the stowed one went last in tg's order)
        List<obj_item> now = Contents(g, belt);
        Assert.Equal(SlotKeyActKind.Draw, Key(g, 3, now: 3, held: 0.4, scroll: 1).Up.Kind);
        Assert.Same(now[1], Active(g));
        Assert.Equal(runtimes, g.W.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_back_keys_strip_draws_from_the_backpack_and_an_empty_backpack_draws_nothing()
    {
        obj_item bag = null, wrench = null;
        using Rig g = Make(7106, body =>
        {
            bag = Wear<obj_item_storage_backpack>(body, ITEM_SLOT_BACK);
            wrench = Dm.@new<obj_item_wrench>(bag);
        });
        Assert.Equal(SlotKeyActKind.Draw, Key(g, 4, now: 0, held: 0.4).Up.Kind);
        Assert.Same(wrench, Active(g));
        In(g.W, () => Waiting.NoSleep(g.Body.dropItemToGround(wrench)));
        g.W.Run(4);
        Assert.Empty(SlotKeys.ItemsOf(StorageOf(g, 4)));
        Assert.Equal(SlotKeyAct.None, Key(g, 4, now: 1, held: 0.4).Up);
        Assert.Null(Active(g));
    }

    [Fact]
    public void A_ghost_has_no_bottom_slots_and_its_slot_keys_send_nothing()
    {
        obj_item belt = null;
        using Rig g = Make(7107, body => belt = Wear<obj_item_storage_belt_utility_full>(body, ITEM_SLOT_BELT));
        RealHeadlessWorld w = g.W;
        int runtimes = w.World.RuntimeErrorCount;
        List<obj_item> tools = Contents(g, belt);
        In(w, () => g.Body.ghostize(Dm.TRUE));
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.each<client>(GLOB.clients).First(c => c.key as string == "Alice").mob) is mob_dead_observer);
        for (int cell = 1; cell <= SlotKeys.Count; cell++)
        {
            Assert.Equal(0, SlotKeys.SlotEntry(g.Session.Replica, cell));
            Assert.Null(StorageOf(g, cell));
            Assert.False(SlotKeys.Send(g.Session, new SlotKeyAct(SlotKeyActKind.ClickSlot, cell), SlotKeys.SlotEntry(g.Session.Replica, cell), 1));
        }
        Assert.Equal(tools, Contents(g, belt));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void Two_hundred_slot_key_sends_in_a_tick_are_held_by_the_rate_limit_and_no_item_is_duplicated_or_lost()
    {
        obj_item belt = null;
        using Rig g = Make(7108, body => belt = Wear<obj_item_storage_belt_utility_full>(body, ITEM_SLOT_BELT));
        RealHeadlessWorld w = g.W;
        List<obj_item> tools = Contents(g, belt);
        Session session = w.Host.LiveSession("Alice");
        long limited = session.RateLimited;
        (int hand, _) = SlotKeys.ActiveHand(g.Session.Replica);
        long entry = SlotKeys.SlotEntry(g.Session.Replica, 3);
        var rng = new Random(5);
        for (int i = 0; i < 200; i++)
        {
            // draws of any tool and clicks on the belt's slot, as a flood of key presses would send them
            SlotKeyAct act = rng.Next(2) == 0 ? new SlotKeyAct(SlotKeyActKind.Draw, 3, tools[rng.Next(tools.Count)].dm_id) : new SlotKeyAct(SlotKeyActKind.ClickSlot, 3);
            Assert.True(SlotKeys.Send(g.Session, act, entry, hand));
        }
        w.Run(2 * Second);
        Assert.Equal(FeedPhase.Playing, g.Alice.Client.Phase); // held, not kicked
        Assert.True(session.RateLimited - limited >= 100, "dropped: " + (session.RateLimited - limited));
        In(w, () =>
        {
            List<obj_item> held = Dm.each<obj_item>(g.Body.held_items).ToList();
            List<obj_item> stored = Dm.each<obj_item>(belt.atom_storage.real_location.contents).ToList();
            foreach (obj_item tool in tools)
            {
                Assert.False(QDELETED(tool));
                Assert.True(stored.Contains(tool) || held.Contains(tool), Dm.str(tool.name));
            }
            Assert.Equal(7, held.Count + stored.Count);
            Assert.Empty(held.Intersect(stored));
        });
    }
}
