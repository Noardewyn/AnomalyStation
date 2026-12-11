using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Protocol version 111: a held item's <c>flick</c> reaches its holder's hand box (tg's analyzer plays <c>"[icon_state]-scan"</c> on itself when
/// it scans, health_analyzer.dm:73). Through the real server: Alice scans Bob with an analyzer in her hand; her hand box's child carries the
/// flick (the analyzer drawn alone with the scan state, private, from the tick of the scan), the own hands read it for the view model, it
/// is carried on unchanged while the analyzer stays held, and Bob's screen never shows it.
/// </summary>
public class HeldFlickGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void An_analyzers_scan_flick_is_drawn_on_its_hand_box_child_and_read_by_the_own_hands()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19173, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        obj_item_healthanalyzer analyzer = In(w, () =>
        {
            Waiting.NoSleep(aliceMob.forceMove(locate(12, 12, 1)));
            Waiting.NoSleep(bobMob.forceMove(locate(13, 12, 1)));
            Waiting.NoSleep(aliceMob.dropItemToGround(aliceMob.get_active_held_item() as obj_item));
            var item = Dm.@new<obj_item_healthanalyzer>(aliceMob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(aliceMob.put_in_active_hand(item))));
            return item;
        });
        w.Run(Second);
        ReplicaWorld replica = alice.Session.Replica;
        ScreenEntry Hand() => replica.Screen.Values.Single(e => e.VisChildren != null && e.VisChildren.Contains(analyzer.dm_id));
        ScreenChild Child() => Hand().VisChildren.Items.Single(c => c.Id == analyzer.dm_id);
        Assert.True(Child().Flick.IsNone); // no flick before the scan
        int bootRuntimes = w.World.RuntimeErrorCount;

        long before = replica.Tick;
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Entity, bobMob.dm_id, 0, 0, 0, 16, 18, AimZone.Chest), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);

        ScreenChild child = Child();
        Assert.False(child.Flick.IsNone);
        Assert.True(child.Flick.Private);
        Assert.True(child.FlickTick > before && child.FlickTick <= replica.Tick, $"the flick started at {child.FlickTick}, between {before} and {replica.Tick}");
        Assert.True(replica.TryGetAppearance(child.Flick, out AppearanceEntry flicked));
        Assert.True(replica.TryGetAppearance(child.Appearance, out AppearanceEntry own));
        string state = In(w, () => (string)analyzer.icon_state);
        Assert.Equal(state + "-scan", replica.ResolveString(flicked.IconState));
        Assert.Equal(state, replica.ResolveString(own.IconState)); // the own look stays; the flick is drawn over it while it plays
        Assert.Equal(replica.ResolveResource(own.Icon), replica.ResolveResource(flicked.Icon));

        // the view model's hands read the active hand's flick
        HeldHandsView hands = HeldHands.Find(replica);
        (TableRef Look, long Tick) active = hands.LeftActive ? hands.LeftFlick : hands.RightFlick;
        Assert.Equal((child.Flick, child.FlickTick), active);
        Assert.Equal(child.Appearance, hands.LeftActive ? hands.Left : hands.Right);

        // held on, the flick is carried as it was (never replayed); nobody else's screen lists it
        w.Run(Second * 3);
        Assert.Equal(child.FlickTick, Child().FlickTick);
        Assert.DoesNotContain(bob.Session.Replica.Screen.Values, e => e.VisChildren != null && e.VisChildren.Contains(analyzer.dm_id));
        Assert.Equal(bootRuntimes, w.World.RuntimeErrorCount);
    }
}
