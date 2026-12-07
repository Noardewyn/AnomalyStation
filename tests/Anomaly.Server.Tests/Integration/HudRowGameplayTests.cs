using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>The bottom bar (ui-overhaul.md section 10) and DV789 against a real server and a headless client: tg's worn slots on the screen, used as a player uses them.</summary>
public class HudRowGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private sealed class Surface(List<HudDrawn> drawn) : IHudSurface
    {
        public void Collect(List<HudDrawn> bottomToTop) => bottomToTop.AddRange(drawn);
    }

    [Fact]
    public void Run_HUD_click_changes_move_intent_and_replicates_the_new_art_in_both_directions()
    {
        using var world = new RealHeadlessWorld();
        RealHeadlessWorld.Player player = world.Join("Assistant");
        var body = Assert.IsType<mob_living_carbon_human>(world.MobOf(player));
        PlaySession session = player.Session;
        world.Run(Second);

        ScreenEntry MoveButton() => Assert.Single(session.Replica.Screen.Values,
            entry => LiveHud.RoleOf(session.Replica, entry) == LiveHudRole.MoveIntent);

        string start = In(world, () => body.move_intent);
        Assert.Contains(start, new[] { MOVE_INTENT_RUN, MOVE_INTENT_WALK });
        ScreenEntry button = MoveButton();
        var target = new ClickTarget(TargetKind.Screen, button.Id, 0, 0, 0, 16, 16);
        int runtimes = world.World.RuntimeErrorCount;
        foreach (string expected in new[] { start == MOVE_INTENT_RUN ? MOVE_INTENT_WALK : MOVE_INTENT_RUN, start })
        {
            Assert.True(session.Click(target, ClickButton.Left, ClickModifiers.None));
            world.Run(Second);
            Assert.Equal(expected, In(world, () => body.move_intent));
            ScreenEntry updated = MoveButton();
            Assert.Equal(button.Id, updated.Id);
            Assert.True(session.Replica.TryGetAppearance(updated.Appearance, out AppearanceEntry appearance));
            Assert.Equal(expected == MOVE_INTENT_RUN ? "running" : "walking", session.Replica.ResolveString(appearance.IconState));
        }
        Assert.Equal(runtimes, world.World.RuntimeErrorCount);
    }

    [Theory]
    [InlineData(DockSide.Left)]
    [InlineData(DockSide.Right)]
    public void AJoinedHumansDockedUtilitiesAreVisibleInBothCursorModes(DockSide side)
    {
        using var world = new RealHeadlessWorld();
        var player = world.Join("Assistant");
        Assert.IsType<mob_living_carbon_human>(world.MobOf(player));
        world.Run(Second);
        ReplicaWorld replica = player.Session.Replica;

        var metrics = new PlayOptions().HudMetricsAt(1920, 1080);
        DockedLayout dock = HudFrame.Docked(metrics, 0f, ChatPlace.MinWidth, 0f, side);
        Assert.NotNull(dock);
        var tiles = new List<HudRect>();
        foreach (LiveHudRole role in new[] { LiveHudRole.ZoneSelector, LiveHudRole.Memories, LiveHudRole.Crafting, LiveHudRole.Language })
        {
            ScreenEntry entry = Assert.Single(replica.Screen.Values, e => LiveHud.RoleOf(replica, e) == role);
            Assert.True(ScreenLoc.TryParse(entry.ScreenLoc, out _));
            LiveHudRole placed = LiveHud.Placed(role, humanHud: true);
            Assert.True(LiveHud.Shown(placed, cursorMode: false, docked: true));
            Assert.True(LiveHud.Shown(placed, cursorMode: true, docked: true));

            HudRect square = role == LiveHudRole.ZoneSelector ? dock.ZoneSelector : dock.UtilitySquare(role);
            HudRect art = LiveHud.DrawnPart(role, square);
            Assert.True(art.Left >= dock.World.Left && art.Right <= dock.World.Right && art.Top >= dock.World.Top && art.Bottom <= dock.World.Bottom);
            Assert.All(tiles, tile => Assert.False(art.Left < tile.Right && tile.Left < art.Right && art.Top < tile.Bottom && tile.Top < art.Bottom));
            tiles.Add(art);
        }
    }

    // Alice wears a backpack. The bar's back cell (ui-overhaul.md section 10, the fourth: tg's ui_back left of the hands) is drawn and picked as
    // HudLayer does (tg's slot entry in LiveHud.BarCell): a click there with an empty hand opens the backpack as tg's click on the slot does, and a drag
    // from that cell onto the other hand's box takes the backpack off, as the same slot's drag does in the Tab inventory
    [Fact]
    public void The_rows_backpack_slot_opens_the_backpack_on_a_click_and_comes_off_onto_a_hand_on_a_drag()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7802, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        obj_item backpack = null;
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.back, body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            backpack = Dm.@new<obj_item_storage_backpack>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(backpack, ITEM_SLOT_BACK))));
            Dm.@new<obj_item_wrench>(backpack);
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        PlaySession session = alice.Session;
        int active = In(w, () => (int)Dm.num(body.active_hand_index)), other = active == 1 ? 2 : 1;

        // the row as HudLayer lays it out at 1920x1080 and the default scales, and the backpack slot's cell in it
        var metrics = new HudMetrics(1920, 1080, PlayOptions.DefaultUiScale / 100f) { BarScale = 1.25f };
        HandsLayout hands = LiveHud.Hands(metrics, active == 1, active == 2, LiveHud.Layout(metrics, human: true));
        Assert.Equal(4, LiveHud.BarCellOfSlot(ITEM_SLOT_BACK));
        HudRect cell = LiveHud.BarCell(hands, LiveHud.BarCellOfSlot(ITEM_SLOT_BACK));
        Assert.True(cell.Right <= hands.Left.Left, "the bar shows the back slot left of the hands");
        ScreenEntry slot = session.Replica.Screen.Values.Single(e => e.SlotId == ITEM_SLOT_BACK);
        var drawn = new List<HudDrawn>();
        LiveHud.BarSlotDrawn(hands, slot.Id, LiveHud.BarCellOfSlot(ITEM_SLOT_BACK), Array.Empty<HudChildDrawn>(), drawn);
        PickHit hit = new HudPicker(new Surface(drawn)).PickScreen(cell.Left + cell.Width / 2f, cell.Top + cell.Height / 2f);
        Assert.Equal(slot.Id, hit.Id);
        var target = new ClickTarget(TargetKind.Screen, hit.Id, 0, 0, 0, 16, 16);

        // a drag from it names the worn backpack in its slot, as the inventory's cell for the same slot does
        List<StoragePanel> panels = StorageColumn.Panels(session.Storages.Storages);
        InvPlace from = InventoryRules.Resolve(target, session.Replica.Screen, panels);
        Assert.Equal(new InvPlace(InvKind.Slot, backpack.dm_id, (int)ITEM_SLOT_BACK, backpack.dm_id), from);

        // a click with the empty active hand: tg opens the backpack
        Assert.True(session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(10);
        Assert.True(In(w, () => Dm.truthy(Dm.@in(body, backpack.atom_storage.is_using))), "tg opened the backpack");

        // a drag from the bar's cell onto the other hand's box: tg takes the backpack off into that hand
        long otherBox = session.Replica.Screen.Values.Single(e => e.HandIndex == other).Id;
        InvSend send = InventoryRules.Drop(from, InventoryRules.Resolve(new ClickTarget(TargetKind.Screen, otherBox, 0, 0, 0, 16, 16), session.Replica.Screen, panels), active);
        Assert.Equal(InvSend.Move(backpack.dm_id, InventoryTarget.Hand, 0, other), send);
        Assert.True(session.InventoryMove(send.Item, send.To, send.Storage, send.Index));
        w.Run(10);
        Assert.True(In(w, () => body.get_item_for_held_index(other) == backpack && body.back == null));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // DV789: the worn tab's open block at the bottom left: its mask cell, drawn and picked as HudLayer does, names tg's worn mask slot; a click there
    // with a lit lighter in hand lights the cigarette in the mouth, as the same slot's click does in the Tab inventory
    [Fact]
    public void The_worn_blocks_mask_cell_lights_the_cigarette_in_the_mouth_with_a_lighter_in_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7803, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        obj_item_cigarette cigarette = null;
        In(w, () =>
        {
            foreach (obj_item item in new[] { body.wear_mask, body.get_item_for_held_index(1) as obj_item, body.get_item_for_held_index(2) as obj_item })
                if (item != null)
                    qdel(item);
            cigarette = Dm.@new<obj_item_cigarette>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(cigarette, ITEM_SLOT_MASK))));
            var lighter = Dm.@new<obj_item_lighter>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(lighter))));
            lighter.set_lit(1);
            return 0;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        PlaySession session = alice.Session;
        // tg's clothing slots exist while its inventory is expanded, which the client keeps so on the human HUD (InventoryExpander)
        ScreenEntry toggle = session.Replica.Screen.Values.Single(e => LiveHud.RoleOf(session.Replica, e) == LiveHudRole.InventoryToggle);
        if (!session.Replica.Screen.Values.Any(e => e.SlotId == ITEM_SLOT_MASK))
        {
            session.Click(new ClickTarget(TargetKind.Screen, toggle.Id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None);
            w.Run(10);
        }
        ScreenEntry slot = session.Replica.Screen.Values.Single(e => e.SlotId == ITEM_SLOT_MASK);

        var metrics = new HudMetrics(1920, 1080, PlayOptions.DefaultUiScale / 100f) { BarScale = 1.25f };
        (HudRect tab, HudRect block, float cell, float gap, float unit) = WornBlock.Places(metrics, open: true);
        HudRect at = WornBlock.CellOf(block, cell, gap, ITEM_SLOT_MASK);
        Assert.True(at.Width > 0f && at.Bottom <= tab.Top, "the opened block shows the mask slot above the tab");
        var drawn = new List<HudDrawn>();
        LiveHud.SlotCellDrawn(at, unit, slot.Id, Array.Empty<HudChildDrawn>(), drawn);
        drawn.Add(new HudDrawn(WornBlock.TabId, tab, null, 0, 0));
        PickHit hit = new HudPicker(new Surface(drawn)).PickScreen(at.Left + at.Width / 2f, at.Top + at.Height / 2f);
        Assert.Equal(slot.Id, hit.Id);
        Assert.Equal(WornBlock.TabId, new HudPicker(new Surface(drawn)).PickScreen(tab.Left + tab.Width / 2f, tab.Top + tab.Height / 2f).Id);
        var target = new ClickTarget(TargetKind.Screen, hit.Id, 0, 0, 0, 16, 16);
        Assert.Equal(new InvPlace(InvKind.Slot, cigarette.dm_id, (int)ITEM_SLOT_MASK),
            InventoryRules.Resolve(target, session.Replica.Screen, new List<StoragePanel>()));

        // the tab is ours: a click on it is never sent to the server
        Assert.False(session.Click(new ClickTarget(TargetKind.Screen, WornBlock.TabId, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        Assert.False(In(w, () => Dm.truthy(cigarette.lit)));
        Assert.True(session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(10);
        Assert.True(In(w, () => Dm.truthy(cigarette.lit)), "the lighter lit the cigarette in the mouth");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
