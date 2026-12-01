using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's cuffable items on a real server, through the players' clients: Bob right-clicks the briefcase in his other hand with a pair of
/// handcuffs and binds it to that wrist; his client shows the cuffed item alert with the briefcase and the cuffs drawn on it. A stun drops
/// it and Alice's shove knocks it out of his lying hand, but each time it stays chained to him; back in his hand, a click on the
/// alert takes the cuffs off and frees it.
/// </summary>
public class CuffedItemGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private static datum_status_effect_cuffed_item Effect(RealHeadlessWorld w, mob who)
        => In(w, () => who.has_status_effect(typeof(datum_status_effect_cuffed_item)) as datum_status_effect_cuffed_item);

    // The icon states the client holds on its screen object with this id, overlays included.
    private static List<string> ScreenStates(RealHeadlessWorld.Player p, long id)
        => p.Session.Replica.Screen.TryGetValue(id, out var e)
            ? CrewOutfitTests.Icons(p.Session.Replica, e.Appearance).Select(i => i.State).Where(s => s != null).ToList()
            : new List<string>();

    [Fact]
    public void A_briefcase_cuffed_to_the_wrist_shows_its_alert_stays_chained_when_dropped_and_the_alert_frees_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16051, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        Do(w, () => Waiting.NoSleep(bobMob.forceMove(get_step(aliceMob, EAST))));
        w.Run(Second);
        var bobTexts = new List<ServerText>();
        bob.Client.ServerTextReceived += bobTexts.Add;

        var (briefcase, cuffs) = In(w, () =>
        {
            foreach (obj_item held in Dm.each<obj_item>(bobMob.held_items))
                qdel(held);
            var c = Dm.@new<obj_item_restraints_handcuffs>(bobMob.loc);
            Waiting.NoSleep(bobMob.put_in_active_hand(c));
            var b = Dm.@new<obj_item_storage_briefcase>(bobMob.loc);
            Waiting.NoSleep(bobMob.put_in_inactive_hand(b));
            return (b, c);
        });
        w.Run(Second);
        Assert.Same(cuffs, In(w, () => bobMob.get_active_held_item()));

        // the right click with the cuffs on the briefcase in the other hand, then the cuffs' time
        // the held briefcase is one of the client's screen objects (tg's hand slots)
        Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Screen, briefcase.dm_id, 0, 0, 0, 16, 16), ClickButton.Right, ClickModifiers.None));
        w.Run((int)(In(w, () => cuffs.handcuff_time) / 10f * Second) + 2 * Second);
        var effect = Effect(w, bobMob);
        Assert.True(effect != null, "the briefcase was not cuffed: " + string.Join(" | ", bobTexts.Select(t => t.Html)));
        Assert.Same(bobMob, In(w, () => briefcase.loc));

        // Bob's client holds the alert, the briefcase and the cuffs drawn on it
        long alertId = In(w, () => effect.linked_alert.dm_id);
        List<string> states = ScreenStates(bob, alertId);
        output.WriteLine("the alert's states: " + string.Join(", ", states));
        Assert.Contains(In(w, () => Dm.str(briefcase.icon_state)), states);
        Assert.Contains(In(w, () => Dm.str(cuffs.icon_state)), states);
        Assert.Empty(ScreenStates(alice, alertId));

        // a stun drops what Bob holds (a fall drops the held items, as in tg), but the briefcase stays chained to his wrist
        Do(w, () => Waiting.NoSleep(bobMob.Paralyze(5 * SECONDS)));
        w.Run(Second);
        Assert.True(In(w, () => isturf(briefcase.loc)), "the stun drops what the hands hold, as in tg");
        Assert.Same(effect, Effect(w, bobMob));
        Assert.NotNull(In(w, () => briefcase.GetComponent(typeof(datum_component_chained_together))));

        // up again with it in hand, Bob lies down to rest; Alice's shove knocks it out of his lying hand: chained again
        w.Run(5 * Second);
        Do(w, () => Waiting.NoSleep(bobMob.put_in_hands(briefcase)));
        Do(w, () => Waiting.NoSleep(bobMob.set_resting(TRUE, silent: TRUE, instant: TRUE)));
        w.Run(2);
        Assert.Same(bobMob, In(w, () => briefcase.loc));
        Do(w, () => aliceMob.set_combat_mode(TRUE, silent: TRUE));
        Assert.True(alice.Session.Click(On(bobMob), ClickButton.Right, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(effect, Effect(w, bobMob));
        Assert.True(In(w, () => isturf(briefcase.loc)), "the shove did not knock the briefcase out of the lying hand");
        Assert.NotNull(In(w, () => briefcase.GetComponent(typeof(datum_component_chained_together))));

        Do(w, () => Waiting.NoSleep(bobMob.set_resting(FALSE, silent: TRUE, instant: TRUE)));
        // standing again with it in hand, Bob clicks the alert and takes the cuffs off after their time and a half
        w.Run(6 * Second);
        Do(w, () => Waiting.NoSleep(bobMob.put_in_hands(briefcase)));
        w.Run(Second);
        Assert.Same(bobMob, In(w, () => briefcase.loc));
        Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Screen, alertId, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run((int)(In(w, () => cuffs.handcuff_time) * 1.5f / 10f * Second) + 2 * Second);
        Assert.True(Effect(w, bobMob) == null, "the cuffs are still on: " + string.Join(" | ", bobTexts.Select(t => t.Html)));
        Assert.Contains(bobTexts, t => t.Html.Contains("You remove", StringComparison.Ordinal));
        Assert.Empty(ScreenStates(bob, alertId));
        Assert.Same(bobMob, In(w, () => cuffs.loc));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
