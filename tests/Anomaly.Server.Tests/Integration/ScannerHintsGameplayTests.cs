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
/// ui-overhaul.md section 19, #57: the hints and the world wheel follow tg's click order with a held item. A human looks at a crate beside her while
/// she holds an export scanner. tg's left click runs the target's item_interaction first (atom_tool_acts.dm:31-47), then the scanner's
/// interact_with_atom (universal_scanner.dm:62). A closed ordinary crate's item_interaction returns NONE for a scanner (closets.dm:695-810), so the
/// scanner takes the click and the crate's own left-click entry is not offered; its right click (tg's item_interaction_secondary, opening the crate)
/// stays. An open crate's and a large crate's item_interaction take the click before the scanner (the open one moves the tool to the floor or
/// skips to the attack, the large one blocks), so their left-click entries stay. With an empty hand the crate's entries are unchanged.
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

    // Alice in a cleared room at (X, Y); the thing made by make on the next tile; an export scanner on her own tile, put in her hand when hold.
    private static (mob_living_carbon_human Body, obj_item_universal_scanner Scanner, T Thing) Room<T>(RealHeadlessWorld w, RealHeadlessWorld.Player alice, Func<turf, T> make, bool hold)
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
                    foreach (obj debris in Dm.each_cast<obj>(cell).ToList())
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
            var scanner = Dm.@new<obj_item_universal_scanner>(locate(X, Y, z));
            if (hold)
                Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(scanner))));
            return (body, scanner, thing);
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

    [Fact]
    public void An_export_scanner_in_hand_takes_a_closed_crates_left_click_and_leaves_its_right_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4502, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_item_universal_scanner scanner, obj_structure_closet_crate crate) = Room(w, alice, t => Dm.@new<obj_structure_closet_crate>(t), hold: false);
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the crate stands closed");
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // the empty hand: the crate's own left and right click are offered (tg's line "Open" for both)
        ContextHintsMessage empty = Look(w, alice, body, crate, null, hints);
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        Assert.Contains(empty.Hints, h => h.Button == ClickButton.Right && h.Modifiers == ClickModifiers.None && h.Label == "Open");
        List<ScreentipHint> emptyClicks = In(w, () => HintExtras.Clicks(body, crate));
        Assert.Contains(emptyClicks, c => c.Label == "Left click");
        Assert.Contains(emptyClicks, c => c.Label == "Right click");

        // the export scanner in hand: the scanner takes the left click, so the crate's left click is not offered; its right click is
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(scanner)));
        ContextHintsMessage holding = Look(w, alice, body, crate, scanner, hints);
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
        ContextHintsMessage tagger = Look(w, alice, body, crate, scanner, hints);
        Assert.Contains(tagger.Hints, h => h.Label == "Left click");
        Assert.Contains(In(w, () => HintExtras.Clicks(body, crate)), c => c.Label == "Left click");
        Assert.False(In(w, () => Dm.truthy(crate.opened)));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void An_open_crates_left_click_stays_offered_with_an_export_scanner_in_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4503, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_item_universal_scanner scanner, obj_structure_closet_crate crate) = Room(w, alice, t => Dm.@new<obj_structure_closet_crate>(t), hold: true);
        In(w, () => { Waiting.NoSleep(crate.open()); return 0; });
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(crate.opened)), "the crate stands open");
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // tg's left click reaches the open crate first (closets.dm:800: the tool is put on the floor, or the click skips to the attack in combat)
        ContextHintsMessage answer = Look(w, alice, body, crate, scanner, hints);
        Assert.Contains(answer.Hints, h => h.Label == "Left click");
        Assert.Contains(In(w, () => HintExtras.Clicks(body, crate)), c => c.Label == "Left click");
        Assert.Same(scanner, In(w, () => body.get_active_held_item()));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_large_crates_left_click_stays_offered_with_an_export_scanner_in_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4504, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        (mob_living_carbon_human body, obj_item_universal_scanner scanner, obj_structure_closet_crate_large crate) = Room(w, alice, t => Dm.@new<obj_structure_closet_crate_large>(t), hold: true);
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the large crate stands shut");
        int runtimes = w.World.RuntimeErrorCount;
        List<ContextHintsMessage> hints = Listen(alice);

        // tg's large crate blocks any tool's click out of combat (large.dm:32), so the scanner never sees the click
        ContextHintsMessage answer = Look(w, alice, body, crate, scanner, hints);
        Assert.Contains(answer.Hints, h => h.Label == "Left click");
        Assert.Contains(In(w, () => HintExtras.Clicks(body, crate)), c => c.Label == "Left click");
        Assert.False(In(w, () => Dm.truthy(crate.opened)), "the large crate stays shut");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
