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
/// ui-overhaul.md section 19, round B (#57): with an item in the active hand the hints follow tg's screentips strictly. tg's contextual line for the
/// held item on the target is offered (a beaker on a sink: "Fill container", sink.dm:69). A click only the held item's handlers would take (an export
/// scanner on a crate, a wrench on an airlock: the target's item_interaction, attackby or tool act, and their right clicks) is no entry, since tg
/// names no line for it. The target's clicks that need no item (Alt, Ctrl) stay, and with an empty hand the answers are unchanged.
/// </summary>
public class ScannerHintsGameplayTests
{
    private const int Second = 20;
    private const int X = 10, Y = 10;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // Alice in a cleared room at (X, Y), her hands empty, with the thing made by make on the next tile; the item made by hold on her own tile is put
    // in her active hand (none without hold).
    private static (mob_living_carbon_human Body, T Thing, obj_item Held) Room<T>(RealHeadlessWorld w, RealHeadlessWorld.Player alice, Func<turf, T> make, Func<turf, obj_item> hold = null)
        where T : obj
    {
        var body = (mob_living_carbon_human)w.MobOf(alice);
        return In(w, () =>
        {
            int z = (int)Dm.num(body.z);
            for (int x = X - 1; x <= X + 2; x++)
            {
                for (int y = Y - 1; y <= Y + 1; y++)
                {
                    turf cell = locate(x, y, z);
                    foreach (obj debris in Dm.each_cast<atom>(cell).OfType<obj>().ToList()) // a mob standing there is not an object
                        qdel(debris);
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
            T thing = make(locate(X + 1, Y, z));
            obj_item held = hold?.Invoke(locate(X, Y, z));
            if (held != null)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(held))));
            return (body, thing, held);
        });
    }

    // The answers Alice receives, kept in order.
    private static List<ContextHintsMessage> Listen(RealHeadlessWorld.Player alice)
    {
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived; // as the game scene's OnHints hands them to the session
        return hints;
    }

    // Alice looks at the thing with `held` in her active hand (null: empty) and returns the answer for it.
    private static ContextHintsMessage Look(RealHeadlessWorld w, RealHeadlessWorld.Player alice, mob_living_carbon_human body, obj thing, obj_item held, List<ContextHintsMessage> hints)
    {
        int hand = In(w, () => (int)Dm.num(body.active_hand_index));
        alice.Session.HandsNow(hand, 0, false);
        alice.Session.HandsNow(hand, held?.dm_id ?? 0, false);
        Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Entity, thing.dm_id, 0, 0, 0, 16, 16), w.Now));
        w.Run(4);
        ContextHintsMessage answer = hints.LastOrDefault(h => h.TargetKind == TargetKind.Entity && h.Target == thing.dm_id);
        Assert.NotNull(answer);
        return answer;
    }

    // The plain left and right clicks (no modifier key) among the answer's entries.
    private static IEnumerable<ContextHint> PlainClicks(ContextHintsMessage answer) =>
        answer.Hints.Where(h => h.Action == ContextHintAction.Click && h.Modifiers == ClickModifiers.None && h.Button is ClickButton.Left or ClickButton.Right);

    [Fact]
    public void An_export_scanner_in_hand_gives_a_shut_crate_no_click_entries()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4502, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_structure_closet_crate crate, _) = Room(w, alice, t => Dm.@new<obj_structure_closet_crate>(t));
        obj_item_universal_scanner scanner = In(w, () => Dm.@new<obj_item_universal_scanner>(body.loc));
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the crate stands closed");
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // the empty hand: tg's line "Open" on both buttons, and the crate's left and right clicks
        ContextHintsMessage empty = Look(w, alice, body, crate, null, hints);
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Right && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        List<ScreentipHint> emptyClicks = In(w, () => HintExtras.Clicks(body, crate));
        Assert.Contains(emptyClicks, c => c.Label == "Left click");
        Assert.Contains(emptyClicks, c => c.Label == "Right click");

        // the scanner in hand: tg names no line for the crate, so neither its left click (the scanner's) nor its right click (tg's
        // item_interaction_secondary) is an entry
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(scanner)));
        ContextHintsMessage holding = Look(w, alice, body, crate, scanner, hints);
        Assert.Empty(PlainClicks(holding));
        Assert.DoesNotContain(holding.Hints, h => h.Label == "Left click" || h.Label == "Right click");
        Assert.Empty(In(w, () => HintExtras.Clicks(body, crate)));
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the question moved nothing");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_beaker_on_a_sink_keeps_tgs_fill_container_line_and_no_other_left_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4505, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_structure_sink sink, obj_item beaker) =
            Room(w, alice, t => Dm.@new<obj_structure_sink>(t), t => Dm.@new<obj_item_reagent_containers_cup_beaker>(t));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // tg's sink names "Fill container" for a refillable container that is not full (sink.dm:69); that is the one left click
        ContextHintsMessage answer = Look(w, alice, body, sink, beaker, hints);
        Assert.Single(PlainClicks(answer), h => h.Button == ClickButton.Left);
        Assert.Contains(answer.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Fill container");
        Assert.DoesNotContain(answer.Hints, h => h.Label == "Left click");
        Assert.DoesNotContain(In(w, () => HintExtras.Clicks(body, sink)), c => c.Label == "Left click" || c.Label == "Right click");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_wrench_on_an_airlock_gives_no_wrench_entry()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4506, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_machinery_door_airlock airlock, obj_item wrench) =
            Room(w, alice, t => Dm.@new<obj_machinery_door_airlock>(t), t => Dm.@new<obj_item_wrench>(t));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // tg's airlock names no line for a wrench (airlock.dm:751-810: only the screwdriver, crowbar, welder and bolter's wrench have one)
        ContextHintsMessage answer = Look(w, alice, body, airlock, wrench, hints);
        Assert.Empty(PlainClicks(answer));
        Assert.DoesNotContain(answer.Hints, h => h.Label == "Left click" || h.Label == "Right click");
        Assert.Empty(In(w, () => HintExtras.Clicks(body, airlock)));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_Alt_and_Ctrl_clicks_of_a_target_stay_with_an_item_in_hand_and_with_an_empty_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4507, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");

        // a revolver on the floor: its Alt click spins the chamber (tg's click_alt, which takes no item)
        (mob_living_carbon_human body, obj_item_gun_ballistic_revolver revolver, _) = Room(w, alice, t => Dm.@new<obj_item_gun_ballistic_revolver>(t));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);
        ContextHintsMessage empty = Look(w, alice, body, revolver, null, hints);
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.Alt && h.Label == "Spin chamber");
        obj_item_universal_scanner scanner = In(w, () => Dm.@new<obj_item_universal_scanner>(body.loc));
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(scanner)));
        ContextHintsMessage holding = Look(w, alice, body, revolver, scanner, hints);
        Assert.Contains(holding.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.Alt && h.Label == "Spin chamber");
        Assert.Contains(In(w, () => HintExtras.Clicks(body, revolver)), c => c.Label == "Alt-click" && c.Alt);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);

        // a pump on the floor: tg's own context names its Ctrl click "Turn on" with any hand (pump.dm:33), and its click_ctrl takes no item, so
        // the Clicks entry "Ctrl-click" stays under that line
        var (body2, pump, _) = Room(w, alice, t => Dm.@new<obj_machinery_atmospherics_components_binary_pump>(t));
        w.Run(Second);
        int pumpRuntimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> pumpHints = Listen(alice);
        ContextHintsMessage pumpEmpty = Look(w, alice, body2, pump, null, pumpHints);
        Assert.Contains(pumpEmpty.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.Ctrl && h.Label == "Turn on");
        obj_item wrench = In(w, () => Dm.@new<obj_item_wrench>(body2.loc));
        In(w, () => Waiting.NoSleep(body2.put_in_active_hand(wrench)));
        ContextHintsMessage pumpHolding = Look(w, alice, body2, pump, wrench, pumpHints);
        Assert.Contains(pumpHolding.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.Ctrl && h.Label == "Turn on");
        Assert.Contains(In(w, () => HintExtras.Clicks(body2, pump)), c => c.Label == "Ctrl-click" && c.Ctrl);
        Assert.Equal(pumpRuntimes, w.World.RuntimeErrorCount);
    }
}
