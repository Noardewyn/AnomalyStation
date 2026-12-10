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
/// ui-overhaul.md section 19, #57: the hints and the world wheel follow tg's click order with a held item. A human holds an export scanner and looks at a
/// closed crate beside her: tg's left click runs the scanner's interact_with_atom (universal_scanner.dm:62) before anything the crate would do, so the
/// crate's own left-click entry is not offered, while its right click (tg's item_interaction_secondary, opening the crate) stays. With an empty hand the
/// crate's left and right click are offered as before. Switching the scanner to the sales tagger (which takes no click on a crate) brings the left click back.
/// </summary>
public class ScannerHintsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void An_export_scanner_in_hand_takes_the_crates_left_click_and_leaves_its_right_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4502, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        (obj_structure_closet_crate crate, obj_item_universal_scanner scanner) = In(w, () =>
        {
            for (int x = X - 1; x <= X + 2; x++)
            {
                for (int y = Y - 1; y <= Y + 1; y++)
                {
                    turf cell = locate(x, y, z);
                    foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                        qdel(thing);
                    if (cell is not turf_open_floor_iron)
                        Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
                }
            }
            foreach (obj_item item in new[] { body.belt, body.back, body.l_store, body.r_store, body.s_store, body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null)
                    qdel(item);
            if (body.w_uniform == null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.equip_to_slot_if_possible(Dm.@new<obj_item_clothing_under_color_grey>(body), ITEM_SLOT_ICLOTHING))));
            Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
            var box = Dm.@new<obj_structure_closet_crate>(locate(X + 1, Y, z));
            var export = Dm.@new<obj_item_universal_scanner>(locate(X, Y, z));
            return (box, export);
        });
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the crate stands closed");
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived; // as the game scene's OnHints hands them to the session
        var target = new ClickTarget(TargetKind.Entity, crate.dm_id, 0, 0, 0, 16, 16);
        ContextHintsMessage Newest() => hints.LastOrDefault(h => h.TargetKind == TargetKind.Entity && h.Target == crate.dm_id);
        int hand = In(w, () => (int)Dm.num(body.active_hand_index));

        // the empty hand: the crate's own left and right click are offered (tg's line "Open" for both)
        alice.Session.HandsNow(hand, 0, false);
        Assert.True(alice.Session.Hover(target, w.Now));
        w.Run(4);
        ContextHintsMessage empty = Newest();
        Assert.NotNull(empty);
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Right && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        List<ScreentipHint> emptyClicks = In(w, () => HintExtras.Clicks(body, crate));
        Assert.Contains(emptyClicks, c => c.Label == "Left click");
        Assert.Contains(emptyClicks, c => c.Label == "Right click");

        // the export scanner in hand: the scanner takes the left click, so the crate's left click is not offered; its right click is
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(scanner)));
        alice.Session.HandsNow(hand, scanner.dm_id, false);
        Assert.True(alice.Session.Hover(target, w.Now));
        w.Run(4);
        ContextHintsMessage holding = Newest();
        Assert.NotNull(holding);
        Assert.DoesNotContain(holding.Hints, h => h.Label == "Left click");
        Assert.DoesNotContain(holding.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        Assert.Contains(holding.Hints, h => h.Label == "Right click");
        List<ScreentipHint> heldClicks = In(w, () => HintExtras.Clicks(body, crate));
        Assert.DoesNotContain(heldClicks, c => c.Label == "Left click");
        Assert.Contains(heldClicks, c => c.Label == "Right click");
        Assert.DoesNotContain(KeyChips.Prompts(holding, KeyBindings.Defaults()), l => l.Key == "LMB");
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the question moved nothing");

        // the sales tagger takes no click on a crate: the left click is offered again
        In(w, () => { scanner.scanning_mode = SCAN_SALES_TAG; return 0; });
        alice.Session.HandsNow(hand, 0, false);
        alice.Session.HandsNow(hand, scanner.dm_id, false);
        Assert.True(alice.Session.Hover(target, w.Now));
        w.Run(4);
        ContextHintsMessage tagger = Newest();
        Assert.Contains(tagger.Hints, h => h.Label == "Left click");
        Assert.Contains(In(w, () => HintExtras.Clicks(body, crate)), c => c.Label == "Left click");
        Assert.False(In(w, () => Dm.truthy(crate.opened)));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
