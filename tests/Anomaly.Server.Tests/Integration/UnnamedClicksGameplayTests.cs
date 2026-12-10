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
/// DV760, through a real server and a headless client: a click upstream's screentip names nothing for, which DV694's entry labels by the click
/// ("Left click", "Alt-click"), is hidden in Basic and shown as "Use" on its own key in All, never under the radial's key; Classic is upstream's
/// answer (no Pick up). Each "Use", pressed, does that click. The subjects have no written name for those clicks in their state (DV764's rows name the
/// revolver's, a powered vending machine's, a detachable-magazine gun's and a flamethrower's with a tank).
/// </summary>
public class UnnamedClicksGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    // each mode as the game draws it: the answer readied for the mode as it arrives (KeyChips.Arrived), then the prompt or the wheel built from it
    private static ContextHintsMessage As(ContextHintsMessage hints, HintMode mode)
    {
        var copy = new ContextHintsMessage { TargetKind = hints.TargetKind, Target = hints.Target, Name = hints.Name, EmptyHand = hints.EmptyHand, HeldUse = hints.HeldUse };
        copy.Hints.AddRange(hints.Hints);
        KeyChips.Arrived(copy, mode);
        return copy;
    }

    private static string[] Lines(ContextHintsMessage hints, HintMode mode)
        => KeyChips.Prompts(As(hints, mode), KeyBindings.Defaults(), mode).Select(l => $"{l.Key} {l.Text}").ToArray();

    private static string[] Wheel(ContextHintsMessage hints, HintMode mode) => RadialModel.Build(As(hints, mode), 1, targetIsEntity: true).Select(e => $"{e.Label} {e.Chord}".TrimEnd()).ToArray();

    private static ContextHintsMessage Upstream(ContextHintsMessage hints) => As(hints, HintMode.Classic);

    private static bool Entry(ContextHintsMessage hints, string label) => hints.Hints.Contains(new ContextHint(ClickButton.Left, ClickModifiers.None, label, ContextHintAction.Extra));

    [Fact]
    public void A_click_upstream_labels_by_the_click_is_use_on_its_own_key_in_all_and_hidden_in_basic()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4606, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        (obj_item_flamethrower patch, obj_machinery_vending vendor) = In(w, () =>
        {
            for (int x = X - 1; x <= X + 1; x++)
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
            foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null)
                    qdel(item);
            Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
            var machine = Dm.@new<obj_machinery_vending_cigarette>(locate(X - 1, Y, z));
            machine.machine_stat = NOPOWER; // unpowered: no written "Browse"
            return (Dm.@new<obj_item_flamethrower>(locate(X + 1, Y, z)), (obj_machinery_vending)machine); // no tank: no written "Remove tank"
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived;
        ContextHintsMessage Look(ClickTarget target)
        {
            alice.Session.Rehover();
            Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X, Y - 1, z, 16, 16), w.Now));
            w.Run(4);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last(h => KeyChips.AnswerFor(h, target) != null);
        }
        ClickTarget On(atom thing) => new(TargetKind.Entity, In(w, () => thing.dm_id), 0, 0, 0, 16, 16);
        static void NoClickNames(ContextHintsMessage m)
        {
            foreach (HintMode mode in new[] { HintMode.Basic, HintMode.All })
                Assert.DoesNotContain(Lines(m, mode), l => l.EndsWith(" click") || l.EndsWith("-click"));
        }


        // the empty flamethrower on the floor: Pick up on the left click, its Alt click as Use in All, and tg's item verb Move To Top on the
        // wheel's key (DV694), which Basic shows before the pull
        ContextHintsMessage floor = Look(On(patch));
        NoClickNames(floor);
        Assert.Equal(new[] { "LMB Pick up", "Hold RMB Move To Top" }, Lines(floor, HintMode.Basic));
        Assert.Equal(new[] { "LMB Pick up", "Alt+E Use", "Ctrl+LMB Pull", "Shift+LMB Examine", "Hold RMB Move To Top" }, Lines(floor, HintMode.All));
        // Classic is upstream's: no Pick up; the wheel keeps upstream's entries labelled by the click, the left click's too
        Assert.DoesNotContain(Lines(floor, HintMode.Classic), l => l.EndsWith(" Pick up"));
        ContextHintsMessage floorUpstream = Upstream(floor);
        Assert.True(Entry(floorUpstream, "Alt-click"), string.Join(" | ", floorUpstream.Hints));
        // the wheel: the Alt click as Use (its chord beside it) in every mode; Basic and All offer Pick up, Classic does not
        foreach (HintMode mode in new[] { HintMode.Basic, HintMode.All })
        {
            string[] wheel = Wheel(floor, mode);
            Assert.True(wheel.Contains("Pick up LMB") && wheel.Contains("Use Alt-LMB") && !wheel.Contains("Alt-click Alt-LMB"), $"{mode}: {string.Join(" | ", wheel)}");
        }
        string[] classicWheel = Wheel(floor, HintMode.Classic);
        Assert.True(classicWheel.Contains("Use Alt-LMB") && !classicWheel.Contains("Pick up LMB"), string.Join(" | ", classicWheel));
        Assert.True(alice.Session.Click(On(patch), ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        // tg's click_alt with no tank returns NONE, so the click goes on to the default Alt click: it takes nothing and breaks nothing
        Assert.Null(In(w, () => patch.ptank));

        // the unpowered vending machine: the empty hand's click is Use in All, nothing in Basic; tg's interact refuses offline, so no vend window
        ContextHintsMessage shop = Look(On(vendor));
        NoClickNames(shop);
        Assert.DoesNotContain(Lines(shop, HintMode.Basic), l => l.StartsWith("LMB "));
        Assert.Contains("LMB Use", Lines(shop, HintMode.All));
        Assert.True(Entry(Upstream(shop), "Left click"), "Classic's answer keeps upstream's Left click");
        Assert.True(alice.Session.Click(On(vendor), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.DoesNotContain(alice.Session.Replica.UiWindows.Values, v => v.Interface == "Vending");

        // a shotgun (an internal magazine) in the other hand, this one empty: on the HUD the left click is Use in All and upstream's "Left click"
        // in Classic, and it takes the gun into the active hand (tg's attack_hand, ballistic.dm:704)
        var shotgun = In(w, () =>
        {
            qdel(patch);
            var gun = Dm.@new<obj_item_gun_ballistic_shotgun>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_inactive_hand(gun))));
            return gun;
        });
        w.Run(Second);
        ContextHintsMessage side = Look(InventoryRules.MenuTarget(In(w, () => shotgun.dm_id)));
        NoClickNames(side);
        Assert.Contains("LMB Use", Lines(side, HintMode.All));
        Assert.Contains("LMB Left click", Lines(side, HintMode.Classic));
        Assert.True(alice.Session.Click(InventoryRules.MenuTarget(In(w, () => shotgun.dm_id)), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(shotgun, In(w, () => body.get_active_held_item()));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}