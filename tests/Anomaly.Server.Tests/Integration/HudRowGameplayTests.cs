using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>DV780 against a real server and a headless client: the HUD's options that put tg's worn slots on the screen, used as a player uses them.</summary>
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

    // Alice wears a backpack. With the hands together and the storage slots on, the row's backpack slot is drawn and picked as HudLayer does (tg's
    // worn-slot entry in LiveHud.RowStorageCell): a click there with an empty hand opens the backpack as tg's click on the slot does, and a drag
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
        HandsLayout hands = LiveHud.Hands(metrics, active == 1, active == 2, LiveHud.Layout(metrics, human: true), arrangement: HandsArrangement.Together, storageEnds: true);
        HudRect cell = LiveHud.RowStorageCell(hands, ITEM_SLOT_BACK);
        Assert.True(cell.Width > 0f, "the row shows the backpack slot");
        ScreenEntry slot = session.Replica.Screen.Values.Single(e => e.SlotId == ITEM_SLOT_BACK);
        var drawn = new List<HudDrawn>();
        LiveHud.SlotCellDrawn(cell, hands.Unit, slot.Id, Array.Empty<HudChildDrawn>(), drawn);
        PickHit hit = new HudPicker(new Surface(drawn)).PickScreen(cell.Left + cell.Width / 2f, cell.Top + cell.Height / 2f);
        Assert.Equal(slot.Id, hit.Id);
        var target = new ClickTarget(TargetKind.Screen, hit.Id, 0, 0, 0, 16, 16);

        // a drag from it names the worn backpack in its slot, as the inventory's cell for the same slot does
        List<StoragePanel> panels = StorageColumn.Panels(session.Storages.Storages, StorageColumn.BeltOnBar(session.Hotbar));
        InvPlace from = InventoryRules.Resolve(target, session.Replica.Screen, panels, 0, new long[HotbarMessage.BeltCells]);
        Assert.Equal(new InvPlace(InvKind.Slot, backpack.dm_id, (int)ITEM_SLOT_BACK), from);

        // a click with the empty active hand: tg opens the backpack
        Assert.True(session.Click(target, ClickButton.Left, ClickModifiers.None));
        w.Run(10);
        Assert.True(In(w, () => Dm.truthy(Dm.@in(body, backpack.atom_storage.is_using))), "tg opened the backpack");

        // a drag from the row's cell onto the other hand's box: tg takes the backpack off into that hand
        long otherBox = session.Replica.Screen.Values.Single(e => e.HandIndex == other).Id;
        InvSend send = InventoryRules.Drop(from, InventoryRules.Resolve(new ClickTarget(TargetKind.Screen, otherBox, 0, 0, 0, 16, 16), session.Replica.Screen, panels, 0,
            new long[HotbarMessage.BeltCells]), active);
        Assert.Equal(InvSend.Move(backpack.dm_id, InventoryTarget.Hand, 0, other), send);
        Assert.True(session.InventoryMove(send.Item, send.To, send.Storage, send.Index));
        w.Run(10);
        Assert.True(In(w, () => body.get_item_for_held_index(other) == backpack && body.back == null));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
