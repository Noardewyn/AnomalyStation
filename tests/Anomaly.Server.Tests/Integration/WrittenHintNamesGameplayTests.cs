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
/// DV764, through a real server and a headless client: a click tg's screentip names nothing for, which DV694 labels by the click ("Alt-click",
/// "Left click"), carries its written name on chosen types: it goes as that click, so the prompt lists it on its key and the wheel shows the name.
/// Each named key, pressed, does what its name says.
/// </summary>
public class WrittenHintNamesGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static string[] Lines(ContextHintsMessage hints) => KeyChips.Prompts(hints, KeyBindings.Defaults()).Select(l => $"{l.Key} {l.Text}").ToArray();

    private static bool Named(ContextHintsMessage hints, ClickButton button, ClickModifiers modifiers, string name)
        => hints.Hints.Contains(new ContextHint(button, modifiers, name));

    [Fact]
    public void Written_names_stand_for_the_clicks_and_do_what_they_say()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4606, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        (obj_item_gun_ballistic_revolver_russian russian, obj_machinery_vending vendor) = In(w, () =>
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
            machine.machine_stat = 0; // powered, as on the station
            return (Dm.@new<obj_item_gun_ballistic_revolver_russian>(locate(X + 1, Y, z)), (obj_machinery_vending)machine);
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

        // the Russian revolver on the floor: the Alt click is "Spin chamber" (on its key in the prompt, by name in the wheel); the trigger pause
        // works only held and off the hands only refuses, so its Alt+right click is no entry at all
        ContextHintsMessage floor = Look(On(russian));
        Assert.True(Named(floor, ClickButton.Left, ClickModifiers.Alt, "Spin chamber"), string.Join(" | ", floor.Hints));
        Assert.DoesNotContain(floor.Hints, h => h.Label is "Alt-click" or "Alt+right click");
        Assert.Contains("Alt+E Spin chamber", Lines(floor));
        long spun = In(w, () => (long)Dm.num(russian.recent_spin));
        Assert.True(alice.Session.Click(On(russian), ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        Assert.True(In(w, () => Dm.num(russian.recent_spin)) > spun, "the Alt click named Spin chamber spun the chamber");

        // the vending machine: the empty hand's click is "Browse", and it opens the vend window
        ContextHintsMessage shop = Look(On(vendor));
        Assert.True(Named(shop, ClickButton.Left, ClickModifiers.None, "Browse"), string.Join(" | ", shop.Hints));
        Assert.Contains("LMB Browse", Lines(shop));
        Assert.True(alice.Session.Click(On(vendor), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Contains(alice.Session.Replica.UiWindows.Values, v => v.Interface == "Vending");

        // the Russian revolver held: both its Alt clicks are named on the HUD
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(russian)));
        w.Run(Second);
        ContextHintsMessage held = Look(InventoryRules.MenuTarget(In(w, () => russian.dm_id)));
        Assert.True(Named(held, ClickButton.Left, ClickModifiers.Alt, "Spin chamber"), string.Join(" | ", held.Hints));
        Assert.True(Named(held, ClickButton.Right, ClickModifiers.Alt, "Set trigger pause"), string.Join(" | ", held.Hints));

        // a pistol in the other hand, this one empty: the left click is "Eject magazine", and it ejects it
        var pistol = In(w, () =>
        {
            qdel(russian);
            var gun = Dm.@new<obj_item_gun_ballistic_automatic_pistol>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_inactive_hand(gun))));
            return gun;
        });
        w.Run(Second);
        Assert.NotNull(In(w, () => pistol.magazine));
        ContextHintsMessage side = Look(InventoryRules.MenuTarget(In(w, () => pistol.dm_id)));
        Assert.True(Named(side, ClickButton.Left, ClickModifiers.None, "Eject magazine"), string.Join(" | ", side.Hints));
        Assert.Contains("LMB Eject magazine", Lines(side));
        Assert.True(alice.Session.Click(InventoryRules.MenuTarget(In(w, () => pistol.dm_id)), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Null(In(w, () => pistol.magazine));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    // a Makarov: tg's Alt click does nothing unless the gun is held and has a removable suppressor (ballistic.dm:666), so then no line or wheel
    // entry names it, on the floor or in hand; held and suppressed it is "Remove suppressor", in the hand's wheel and in the held item's strip
    [Fact]
    public void A_click_that_does_nothing_is_no_line_and_the_strip_uses_the_written_name()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4611, TimeoutSteps = 12000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        (obj_item_gun_ballistic_automatic_pistol plain, obj_item_gun_ballistic_automatic_pistol quiet) = In(w, () =>
        {
            for (int x = X; x <= X + 1; x++)
            {
                for (int y = Y; y <= Y + 1; y++)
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
            return (Dm.@new<obj_item_gun_ballistic_automatic_pistol>(locate(X + 1, Y, z)),
                (obj_item_gun_ballistic_automatic_pistol)Dm.@new<obj_item_gun_ballistic_automatic_pistol_suppressed>(locate(X, Y + 1, z)));
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        alice.Client.ContextHintsReceived += alice.Session.HintsArrived;
        ContextHintsMessage Look(ClickTarget target)
        {
            alice.Session.Rehover();
            Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X + 1, Y + 1, z, 16, 16), w.Now));
            w.Run(4);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last(h => KeyChips.AnswerFor(h, target) != null);
        }
        ClickTarget On(atom thing) => new(TargetKind.Entity, In(w, () => thing.dm_id), 0, 0, 0, 16, 16);
        ClickTarget Box(atom thing) => InventoryRules.MenuTarget(In(w, () => thing.dm_id));
        static bool AltEntry(ContextHintsMessage m) => m.Hints.Exists(h => h.Label == "Alt-click" || h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.Alt);

        // on the floor, plain and suppressed: no Alt line or entry (the key does nothing: tg blocks the click and opens no loot panel)
        foreach (obj_item_gun_ballistic_automatic_pistol gun in new[] { plain, quiet })
        {
            ContextHintsMessage m = Look(On(gun));
            Assert.False(AltEntry(m), string.Join(" | ", m.Hints));
        }
        Assert.True(alice.Session.Click(On(quiet), ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(quiet.suppressed)), "the floor gun's Alt click did nothing");

        // held and suppressed: "Remove suppressor" over its hand box and in the strip
        In(w, () => Waiting.NoSleep(body.put_in_active_hand(quiet)));
        w.Run(Second);
        ContextHintsMessage held = Look(Box(quiet));
        Assert.True(Named(held, ClickButton.Left, ClickModifiers.Alt, "Remove suppressor"), string.Join(" | ", held.Hints));
        Assert.Equal("Remove suppressor", held.HeldAlt);
        Assert.Equal("Remove suppressor", Look(On(plain)).HeldAlt); // the strip's line, whatever is looked at

        // held and plain: no Alt line in the strip or over the hand box
        In(w, () =>
        {
            qdel(quiet);
            return Waiting.NoSleep(body.put_in_active_hand(plain));
        });
        w.Run(Second);
        ContextHintsMessage bare = Look(Box(plain));
        Assert.False(AltEntry(bare), string.Join(" | ", bare.Hints));
        Assert.Null(bare.HeldAlt);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
