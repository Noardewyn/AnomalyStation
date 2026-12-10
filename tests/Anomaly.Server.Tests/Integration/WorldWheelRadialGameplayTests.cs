using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV694, the world wheel (the right button held on a thing in the view), through a real server and a raw headless client: beside tg's context
/// entries and the port's extras it lists every click the thing's class handles (HintExtras.Clicks) by the click's name, as entries that are no
/// click (the crosshair's prompt keeps listing only tg's lines), and a pick (a ContextPick of the label, as the scene sends an Extra) is tg's
/// click on the thing; the thing's tg verbs come the same way (a pick is tg's verb call). The reagent grinder: its left click is tg's radial
/// (ui_interact), its right click, named by tg's context "Remove beaker", takes the beaker out. A closet: tg's own lines keep their labels (no plain twin), beside the wheel's Pull and no
/// Ctrl-click; its verb Toggle Open, a stub here, is not offered; one entry per action.
/// </summary>
public class WorldWheelRadialGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    // the server's answer to the hover of the thing (the wheel opens on it) and the wheel built from it, as the scene builds it (RadialModel.Build)
    private static (ContextHintsMessage Hints, List<RadialEntry> Entries) Wheel(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom thing)
    {
        var answers = new List<ContextHintsMessage>();
        p.Client.ContextHintsReceived += answers.Add;
        p.Session.Rehover();
        Assert.True(p.Session.Hover(On(thing), w.Now));
        w.Run(Second);
        p.Client.ContextHintsReceived -= answers.Add;
        ContextHintsMessage hints = answers.LastOrDefault(h => KeyChips.AnswerFor(h, On(thing)) != null);
        Assert.True(hints != null, "no hints for " + In(w, () => thing.name));
        List<RadialEntry> entries = RadialModel.Build(hints, 0, targetIsEntity: true);
        p.Session.Hover(ClickTarget.None, w.Now + 1);
        w.Run(Second);
        return (hints, entries);
    }

    // one entry per action: a click once (tg's line or the plain one), anything else once by its label
    private static void AssertOneEntryEach(List<RadialEntry> entries)
    {
        List<RadialEntry> clicks = entries.Where(e => e.Kind == RadialKind.Hint).ToList();
        Assert.Equal(clicks.Count, clicks.Select(e => (e.Button, e.Modifiers)).Distinct().Count());
        List<string> others = entries.Where(e => e.Kind != RadialKind.Hint).Select(e => e.Label).ToList();
        Assert.Equal(others.Count, others.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Empty(others.Intersect(clicks.Select(e => e.Label), StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void The_world_wheel_offers_the_grinders_left_and_right_click_and_each_pick_is_tgs_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7621, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var her = (mob_living_carbon_human)w.MobOf(alice);
        obj_machinery_reagentgrinder grinder = In(w, () =>
        {
            foreach (obj_item held in new[] { her.get_item_for_held_index(1) as obj_item, her.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            var g = Dm.@new<obj_machinery_reagentgrinder>(get_step(her, Dm.EAST));
            g.beaker = Dm.@new<obj_item_reagent_containers_cup_beaker_large>(g);
            g.machine_stat = 0; // powered whatever the rig's area: tg offers grind and juice only to an operational grinder
            Dm.@new<obj_item_stack_sheet_mineral_plasma>(g);
            return g;
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;

        (ContextHintsMessage hints, List<RadialEntry> wheel) = Wheel(w, alice, grinder);
        // tg's context (reagentgrinder.dm:50) names the empty hand's right click "Remove beaker" and leaves its left click unnamed
        // the unnamed left click comes as an entry that is no click; the wheel shows it as Use on the left click
        Assert.Equal(ContextHintAction.Extra, Assert.Single(hints.Hints, h => h.Label == "Left click").Action);
        Assert.DoesNotContain(wheel, e => e.Label == "Left click");
        RadialEntry left = Assert.Single(wheel, e => e.Label == "Use");
        Assert.Equal((RadialKind.Hint, ClickButton.Left, ClickModifiers.None), (left.Kind, left.Button, left.Modifiers));
        RadialEntry right = Assert.Single(wheel, e => e.Kind == RadialKind.Hint && e.Button == ClickButton.Right && e.Modifiers == ClickModifiers.None);
        Assert.Equal("Remove beaker", right.Label);
        Assert.DoesNotContain(wheel, e => e.Label == "Right click"); // tg's line, no plain twin
        AssertOneEntryEach(wheel);
        // the crosshair's prompt lists only tg's own lines, not the wheel's clicks
        Assert.DoesNotContain(KeyChips.Prompts(hints, KeyBindings.Defaults()), l => l.Text is "Left click" or "Right click");

        // Left click: tg's left click on the grinder, its ui_interact's radial (grind, juice, eject), nothing picked for her
        Assert.Null(alice.Session.Replica.TopRadial);
        Assert.True(alice.Session.Click(On(grinder), left.Button, left.Modifiers));
        w.Run(Second);
        RadialMenuMessage menu = alice.Session.Replica.TopRadial;
        Assert.NotNull(menu);
        Assert.Contains("eject", menu.Elements.Select(e => e.Name));
        Assert.NotNull(In(w, () => grinder.beaker));

        // Right click: tg's right click takes the beaker out, as the scene sends a click entry
        obj_item beaker = In(w, () => (obj_item)grinder.beaker);
        Assert.True(alice.Session.Click(On(grinder), right.Button, right.Modifiers));
        w.Run(Second);
        Assert.Null(In(w, () => grinder.beaker));
        Assert.NotSame(grinder, In(w, () => beaker.loc));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_world_wheel_keeps_a_closets_own_lines_with_no_twin_and_offers_its_verb()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7622, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var her = (mob_living_carbon_human)w.MobOf(alice);
        obj_structure_closet closet = In(w, () =>
        {
            foreach (obj_item held in new[] { her.get_item_for_held_index(1) as obj_item, her.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            return Dm.@new<obj_structure_closet>(get_step(her, Dm.EAST));
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;

        (_, List<RadialEntry> wheel) = Wheel(w, alice, closet);
        // tg's own lines name its clicks (closets' context: Open on the left click, the rotations on Alt): they keep tg's labels, no plain twin
        Assert.Equal("Open", Assert.Single(wheel, e => e.Kind == RadialKind.Hint && e.Button == ClickButton.Left && e.Modifiers == ClickModifiers.None).Label);
        Assert.DoesNotContain(wheel, e => e.Label is "Left click" or "Right click" or "Alt-click" or "Alt+right click");
        Assert.Contains(wheel, e => e.Label == "Pull"); // the wheel's Pull is the ctrl-click: no Ctrl-click beside it
        Assert.DoesNotContain(wheel, e => e.Label == "Ctrl-click");
        // tg's verb Toggle Open is offered once, as DV694's verb entry
        Assert.Single(wheel, e => e.Label == "Toggle Open");
        AssertOneEntryEach(wheel);

        // tg's Open is its left click, as the scene sends a click entry
        RadialEntry open = wheel.Single(e => e.Kind == RadialKind.Hint && e.Button == ClickButton.Left && e.Modifiers == ClickModifiers.None);
        Assert.False(In(w, () => Dm.truthy(closet.opened)));
        Assert.True(alice.Session.Click(On(closet), open.Button, open.Modifiers));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(closet.opened)), "the left click opens it");

        // the verb entry runs tg's verb (it closes the closet); a label the wheel does not offer, a click the closet does not handle, runs nothing
        Assert.True(alice.Session.ContextPick(On(closet), "Toggle Open"));
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(closet.opened)), "Toggle Open closes it");
        Assert.True(alice.Session.ContextPick(On(closet), "Ctrl+Shift-click"));
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(closet.opened)));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
