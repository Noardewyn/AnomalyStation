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
/// tg's screentips of the items, ported: through a real server and a headless client, a human holds a transfer valve with a tank on it and
/// a jumpsuit, and the held-item strip carries tg's lines for them (the alt-click the strip names does what it says); she holds a welder
/// over a stack of rods and the prompt carries the rods' welder lines.
/// </summary>
public class ItemScreentipsGameplayTests
{
    private const int Second = 20;
    private const int X = 10, Y = 10;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // clears the human's tile and the next one east to iron floor, empties her hands and puts a fresh item made by hold in her active hand
    private static T Holding<T>(RealHeadlessWorld w, mob_living_carbon_human body, Func<turf, T> hold) where T : obj_item => In(w, () =>
    {
        int z = (int)Dm.num(body.z);
        for (int cx = X; cx <= X + 1; cx++)
        {
            turf cell = locate(cx, Y, z);
            foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                qdel(thing);
            if (cell is not turf_open_floor_iron)
                Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
        }
        foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
            if (item != null)
                qdel(item);
        Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
        T made = hold(locate(X, Y, z));
        Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(made))));
        return made;
    });

    // looks away and back at target and returns the server's answer, which the session takes as the game scene does
    private static ContextHintsMessage Look(RealHeadlessWorld w, RealHeadlessWorld.Player player, List<ContextHintsMessage> hints, ClickTarget target, int z)
    {
        Assert.True(player.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X, Y + 1, z), w.Now));
        w.Run(4);
        int before = hints.Count;
        Assert.True(player.Session.Hover(target, w.Now));
        w.Run(4);
        Assert.True(hints.Count > before, "the server answered the look");
        return hints.Last();
    }

    private static string Strip(List<PromptLine> lines) => string.Join(" | ", lines.Select(l => $"{l.Key} {l.Text}"));

    // tg's valve context (transfer_valve.dm:50): with a tank on it, the valve in hand names its alt-click "Remove [tank]", and that alt-click
    // (transfer_valve.dm:70) takes the tank off
    [Fact]
    public void A_transfer_valve_in_hand_names_removing_its_tank_and_the_alt_click_removes_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15311, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        obj_item_tank_internals_plasma tank = null;
        var valve = Holding(w, body, at =>
        {
            var made = Dm.@new<obj_item_transfer_valve>(at);
            tank = Dm.@new<obj_item_tank_internals_plasma>(made);
            made.tank_one = tank;
            return made;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived;
        alice.Session.HandsNow(In(w, () => (int)Dm.num(body.active_hand_index)), valve.dm_id, false);

        ContextHintsMessage answer = Look(w, alice, hints, new ClickTarget(TargetKind.Turf, 0, X + 1, Y, z), z);
        string remove = In(w, () => Dm.text("Remove []", tank));
        Assert.Equal(remove, answer.HeldAlt);
        List<PromptLine> strip = LiveHud.HintLines(KeyBindings.Defaults(), alice.Session.Held);
        Assert.True(strip.Contains(new PromptLine(KeyChips.KeyOf(KeyBindings.Defaults(), PlayAction.AltUseInHand), remove)), Strip(strip));

        Assert.True(alice.Session.Click(InventoryRules.MenuTarget(valve.dm_id), ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        Assert.Null(In(w, () => valve.tank_one)); // the tank came off, as the strip said
        Assert.NotSame(valve, In(w, () => tank.loc));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // tg's jumpsuit context (_under.dm:74): in hand it names its alt-click "Wear casually", and that alt-click (_under.dm:191) rolls it down
    [Fact]
    public void A_jumpsuit_in_hand_names_wearing_it_casually_and_the_alt_click_rolls_it_down()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15312, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        var suit = Holding(w, body, at => Dm.@new<obj_item_clothing_under_color_grey>(at));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived;
        alice.Session.HandsNow(In(w, () => (int)Dm.num(body.active_hand_index)), suit.dm_id, false);

        ContextHintsMessage answer = Look(w, alice, hints, new ClickTarget(TargetKind.Turf, 0, X + 1, Y, z), z);
        Assert.Equal("Wear casually", answer.HeldAlt);
        List<PromptLine> strip = LiveHud.HintLines(KeyBindings.Defaults(), alice.Session.Held);
        Assert.True(strip.Contains(new PromptLine(KeyChips.KeyOf(KeyBindings.Defaults(), PlayAction.AltUseInHand), "Wear casually")), Strip(strip));

        Assert.True(alice.Session.Click(InventoryRules.MenuTarget(suit.dm_id), ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        Assert.Equal((float)ALT_STYLE, In(w, () => suit.adjusted)); // rolled down, as the strip said
        answer = Look(w, alice, hints, new ClickTarget(TargetKind.Turf, 0, X + 1, Y, z), z);
        Assert.Equal("Wear normally", answer.HeldAlt);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // tg's rods (rods.dm:58): a welder held over a stack of rods names its left click "Craft iron sheets" and its right click "Craft floor tiles"
    [Fact]
    public void A_welder_over_a_stack_of_rods_names_tgs_crafts()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15313, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        Holding(w, body, at => Dm.@new<obj_item_weldingtool>(at));
        var rods = In(w, () => Dm.@new<obj_item_stack_rods>(locate(X + 1, Y, z), 10));
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;

        ContextHintsMessage answer = Look(w, alice, hints, new ClickTarget(TargetKind.Entity, In(w, () => rods.dm_id), 0, 0, 0, 16, 16), z);
        List<ContextHint> lines = answer.Hints.Where(h => h.Action == ContextHintAction.Click).ToList();
        string seen = string.Join(" | ", lines.Select(h => $"{h.Button} {h.Modifiers} {h.Label}"));
        Assert.True(lines.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, "Craft iron sheets")), seen);
        Assert.True(lines.Contains(new ContextHint(ClickButton.Right, ClickModifiers.None, "Craft floor tiles")), seen);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
