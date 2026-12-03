using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The suicide through the real server on the default test room, with headless clients. Bob holds a wrench and presses the escape
/// menu's Suicide (tg's leave-body page), says Yes in tg's alert, and the wrench's own suicide act runs: Alice, beside him, reads
/// that he beats himself to death with the wrench and hears it, and Bob's body dies of it.
/// </summary>
public class SuicideGameplayTests(ITestOutputHelper output)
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

    [Fact]
    public void A_player_holding_a_wrench_suicides_by_the_escape_menu_and_a_bystander_reads_the_wrenchs_message()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15911, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var aliceTexts = new List<string>();
        alice.Client.ServerTextReceived += t => aliceTexts.Add(t.Html);
        w.Run(4 * Second); // tg's initialize_escape_menu sleeps 3 s before the menu's window exists
        Do(w, () =>
        {
            Waiting.NoSleep(aliceMob.forceMove(locate(12, 12, 1)));
            Waiting.NoSleep(bobMob.forceMove(locate(13, 12, 1)));
            var wrench = Dm.@new<obj_item_wrench>(bobMob.loc);
            Waiting.NoSleep(bobMob.put_in_hands(wrench));
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        Assert.IsType<obj_item_wrench>(In(w, () => bobMob.get_active_held_item()));

        // the leave-body page's Suicide, then tg's confirmation
        Assert.True(bob.Session.UiAct(Limits.EscapeMenuUiWindow, "suicide", null));
        w.Run(Second);
        UiWindowState alert = Assert.Single(bob.Session.Replica.UiWindows.Values, v => v.Interface == "AlertModal");
        Assert.Contains("Are you sure you want to commit suicide?", alert.Merged.Str("message"));
        Assert.True(bob.Session.UiAct(alert.Window, "choose", UiValue.ObjectOf(new[] { new KeyValuePair<string, UiValue>("choice", UiValue.Of("Yes")) })));
        w.Run(2 * Second);

        output.WriteLine(string.Join("\n", aliceTexts.Where(t => t.Contains("suicide", StringComparison.Ordinal))));
        Assert.Contains(aliceTexts, t => t.Contains("self to death with the wrench!", StringComparison.Ordinal));
        Assert.Equal(DEAD, In(w, () => bobMob.stat));
        Assert.True(In(w, () => HAS_TRAIT(bobMob, TRAIT_SUICIDED)));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
