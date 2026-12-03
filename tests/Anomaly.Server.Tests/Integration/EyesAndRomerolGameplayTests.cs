using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Eye damage and romerol through the real server on the default test room, with headless clients. A hard flash burns a joined
/// player's eyes: past tg's ten points of damage its client's game plane carries the eye blur and, past the low threshold, the
/// nearsighted fullscreen. A player injected with romerol dies and, a minute later, rises as a zombie in front of another player,
/// who reads the convulsion line.
/// </summary>
public class EyesAndRomerolGameplayTests(ITestOutputHelper output)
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
    public void A_hard_flash_damages_the_eyes_and_blurs_the_players_view()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15851, TimeoutSteps = 20000 });
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(10);
        Assert.Empty(bob.Session.Replica.GamePlaneFilters);

        var eyes = In(w, () => (obj_item_organ_eyes)bobMob.get_organ_slot(ORGAN_SLOT_EYES));
        Do(w, () => Waiting.NoSleep(bobMob.flash_act(3)));
        w.Run(5);
        output.WriteLine($"the eyes' damage {In(w, () => eyes.damage)}");
        Assert.True(In(w, () => Dm.num(eyes.damage)) > 10);
        Assert.NotNull(In(w, () => bobMob.has_status_effect(typeof(datum_status_effect_eye_blur))));
        // the game plane carries tg's gaussian blur (beside the flash's own colour filter)
        Assert.Contains(bob.Session.Replica.GamePlaneFilters, f => f.Kind == FilterKind.Blur);

        // past the low threshold the eyes are nearsighted: tg's impaired fullscreen goes to the client's screen
        Do(w, () => Waiting.NoSleep(eyes.apply_organ_damage(10)));
        w.Run(5);
        Assert.True(In(w, () => Dm.truthy(bobMob.is_nearsighted_from(EYE_DAMAGE))));
        Assert.Contains(bob.Session.Replica.Screen.Values, e => In(w, () => w.World.Objects.TryGet(e.Id, out object o) && o is atom_movable_screen_fullscreen_impaired));
    }

    [Fact]
    public void A_body_dosed_with_romerol_rises_as_a_zombie_in_front_of_a_player()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 15852, TimeoutSteps = 40000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var aliceMob = (mob_living_carbon_human)w.MobOf(alice);
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var aliceTexts = new List<string>();
        alice.Client.ServerTextReceived += t => aliceTexts.Add(t.Html);
        w.Run(10);
        Do(w, () =>
        {
            Waiting.NoSleep(aliceMob.forceMove(locate(12, 12, 1)));
            Waiting.NoSleep(bobMob.forceMove(locate(13, 12, 1)));
            var holder = Dm.@new<datum_reagents>(10);
            Waiting.NoSleep(holder.add_reagent(typeof(datum_reagent_romerol), 1));
            Waiting.NoSleep(holder.trans_to(bobMob, 1, methods: INJECT));
        });
        Assert.IsType<obj_item_organ_zombie_infection_nodamage>(In(w, () => bobMob.get_organ_slot(ORGAN_SLOT_ZOMBIE)));

        Do(w, () => Waiting.NoSleep(bobMob.death()));
        w.Run(75 * Second);
        Assert.NotEqual(DEAD, In(w, () => bobMob.stat));
        Assert.NotNull(In(w, () => bobMob.has_status_effect(typeof(datum_status_effect_zombie))));
        Assert.Contains(aliceTexts, t => t.Contains("suddenly convulses", StringComparison.Ordinal));
    }
}
