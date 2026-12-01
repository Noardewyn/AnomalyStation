using Anomaly.Client.Shared;
using Anomaly.Client.Shared.World;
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
/// A ghost's toggles through the real server, with headless clients. Alice dies and ghosts: her replica holds Bob's health bar and status
/// (the ghost's data HUDs are on from the start). She clicks her HUD's settings button and works tg's ghost menu: the Data HUDs switch takes
/// the bars away and brings them back; the darkness level sets the lighting cutoff her client draws with; the Ghost Vision switch hides
/// Carol's ghost from her and shows it again.
/// </summary>
public class GhostTogglesGameplayTests(ITestOutputHelper output)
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

    // The icon states of the private images hanging on one body, as the replica of a session holds them.
    private static List<string> StatesOn(ReplicaWorld replica, long body)
    {
        var states = new List<string>();
        foreach (ImageEntry image in replica.Images.Values)
        {
            if (image.AttachedTo != body || !replica.TryGetAppearance(image.Appearance, out AppearanceEntry entry))
                continue;
            states.Add(replica.ResolveString(entry.IconState));
        }
        return states;
    }

    // A dead player who presses a movement key becomes a ghost (client/Move's ghostize).
    private static mob_dead_observer Ghostize(RealHeadlessWorld w, RealHeadlessWorld.Player p)
    {
        mob_living body = w.MobOf(p);
        Do(w, () => Waiting.NoSleep(body.death()));
        w.Run(5);
        p.Keys = MoveKeys.Forward;
        w.Run(4);
        p.Keys = MoveKeys.None;
        w.Run(Second);
        var ghost = In(w, () => body.mind?.get_ghost(TRUE) as mob_dead_observer);
        Assert.NotNull(ghost);
        return ghost;
    }

    private static UiValue Fields(string key, UiValue value) => UiValue.ObjectOf((key, value));

    [Fact]
    public void A_ghost_sees_the_data_huds_and_its_menu_switches_them_the_darkness_and_ghost_vision()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15150, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player carol = w.Join("Carol");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        int bootRuntimes = w.World.RuntimeErrorCount;
        Do(w, () =>
        {
            Waiting.NoSleep(w.MobOf(alice).forceMove(locate(10, 10, 1)));
            Waiting.NoSleep(bobMob.forceMove(locate(12, 10, 1)));
            Waiting.NoSleep(w.MobOf(carol).forceMove(locate(10, 13, 1)));
        });
        w.Run(Second);
        ReplicaWorld sees = alice.Session.Replica;
        long bobId = bobMob.dm_id;
        Assert.DoesNotContain(StatesOn(sees, bobId), s => s != null && s.StartsWith("hudhealth", StringComparison.Ordinal));

        // 1. Alice ghosts: her data HUDs are on, Bob's bar and status arrive
        mob_dead_observer ghost = Ghostize(w, alice);
        List<string> onBob = StatesOn(sees, bobId);
        output.WriteLine("the ghost sees on Bob: " + string.Join(", ", onBob));
        Assert.Contains("hudhealth100", onBob);
        Assert.Contains("hudhealthy", onBob);

        // 2. her HUD's settings button opens tg's ghost menu
        long settings = In(w, () => Dm.each<atom_movable_screen_ghost_settings>(ghost.client.screen).Single().dm_id);
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, settings, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        UiWindowState menu = sees.UiWindows.Values.Single(u => u.Interface == "GhostMenu");

        // 3. the Data HUDs switch takes the bars away and brings them back
        Assert.True(alice.Session.UiAct(menu.Window, "toggle_visibility", Fields("toggling", UiValue.Of(GHOST_DATA_HUDS))));
        w.Run(Second);
        Assert.False(In(w, () => HAS_TRAIT(ghost, TRAIT_MEDICAL_HUD)));
        Assert.DoesNotContain(StatesOn(sees, bobId), s => s != null && s.StartsWith("hudhealth", StringComparison.Ordinal));
        Assert.True(alice.Session.UiAct(menu.Window, "toggle_visibility", Fields("toggling", UiValue.Of(GHOST_DATA_HUDS))));
        w.Run(Second);
        Assert.Contains("hudhealth100", StatesOn(sees, bobId));

        // 4. the darkness level: fullbright, then normal, in the vision her client draws with
        Assert.True(alice.Session.UiAct(menu.Window, "darkness", Fields("darkness_level", UiValue.Of("Fullbright"))));
        w.Run(Second);
        Assert.Equal((float)LIGHTING_CUTOFF_FULLBRIGHT, sees.OwnVision.LightingCutoff);
        Assert.True(alice.Session.UiAct(menu.Window, "darkness", Fields("darkness_level", UiValue.Of("Normal"))));
        w.Run(Second);
        Assert.Equal((float)LIGHTING_CUTOFF_VISIBLE, sees.OwnVision.LightingCutoff);

        // 5. Carol ghosts too: Alice sees her ghost; the Ghost Vision switch hides it and shows it again
        mob_dead_observer carolGhost = Ghostize(w, carol);
        long carolGhostId = carolGhost.dm_id;
        Assert.True(sees.TryGet(carolGhostId, out _), "a ghost sees the other ghost");
        Assert.True(alice.Session.UiAct(menu.Window, "toggle_visibility", Fields("toggling", UiValue.Of(GHOST_VISION))));
        w.Run(3 * Second); // a thing a client no longer wants leaves it after the interest's hold (InterestOptions.HoldTicks)
        Assert.Equal((float)SEE_INVISIBLE_LIVING, In(w, () => ghost.see_invisible));
        Assert.False(sees.TryGet(carolGhostId, out _), "without ghost vision the other ghost is gone");
        Assert.True(alice.Session.UiAct(menu.Window, "toggle_visibility", Fields("toggling", UiValue.Of(GHOST_VISION))));
        w.Run(Second);
        Assert.True(sees.TryGet(carolGhostId, out _), "with it back the other ghost is seen again");
        Assert.True(bootRuntimes == w.World.RuntimeErrorCount, w.Err.ToString());
    }
}
