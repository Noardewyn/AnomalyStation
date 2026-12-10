using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The midround wizard through the real server on MetaStation: it weighs nothing, so it runs only when a host executes it (the
/// Dynamic panel's Execute, tg's force_run_midround); the ghost who wants the midround wizard and signs up to its poll wakes as a wizard in the wizard den.
/// </summary>
public class MidroundWizardGameplayTests(ITestOutputHelper output)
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

    private static void RunUntil(RealHeadlessWorld w, Func<bool> done, int seconds)
    {
        for (int i = 0; i < seconds * 4 && !In(w, done); i++)
            w.Run(Second / 4);
    }

    [MetaServerFact]
    public void A_host_runs_the_midround_wizard_and_the_ghost_who_signs_up_wakes_in_the_den()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18191, TimeoutSteps = 60000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder(), noInterest: true), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player gina = w.Join("Gina");
        w.Run(2 * Second);

        // Dynamic never picks it by itself
        Assert.Equal(0f, In(w, () => Dm.num(Dm.@new<datum_dynamic_ruleset_midround_from_ghosts_wizard>().get_weight(100, DYNAMIC_TIER_HIGH))));

        // Gina wants the midround wizard and is a ghost
        client ginaClient = In(w, () => w.MobOf(gina).client);
        Do(w, () =>
        {
            Dm.append(ref ginaClient.prefs.be_special, ROLE_WIZARD_MIDROUND);
            ((mob)ginaClient.mob).ghostize(Dm.TRUE);
        });
        w.Run(2);
        var ghost = Assert.IsType<mob_dead_observer>(In(w, () => ginaClient.mob));

        // a host runs it, as the Dynamic panel's Execute does (tg's force_run_midround)
        Do(w, () => Waiting.Detach(SSdynamic.force_run_midround(typeof(datum_dynamic_ruleset_midround_from_ghosts_wizard))));

        // the poll: Gina signs up
        atom_movable_screen_alert_poll_alert alert = null;
        for (int i = 0; i < 20 && alert == null; i++)
        {
            w.Run(Second / 2);
            alert = In(w, () => Dm.each(ghost.alerts).Select(k => ghost.alerts[k]).OfType<atom_movable_screen_alert_poll_alert>().SingleOrDefault());
        }
        Assert.NotNull(alert);
        w.Run(2);
        Assert.True(gina.Session.Click(new ClickTarget(TargetKind.Screen, In(w, () => alert.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(4);
        Assert.True(In(w, () => alert.poll != null && Dm.@in(ghost, alert.poll.signed_up)), "Gina signed up");

        // the poll's end: Gina is a wizard in the den
        RunUntil(w, () => ginaClient.mob is mob_living_carbon_human human && Dm.truthy(human.mind?.has_antag_datum(typeof(datum_antagonist_wizard)))
            && Dm.@in(get_turf(human), GLOB.wizardstart), 60);
        output.WriteLine("server errors:\n" + string.Join("\n", w.Err.ToString().Split('\n').TakeLast(30)));
        var wizard = Assert.IsAssignableFrom<mob_living_carbon_human>(In(w, () => ginaClient.mob));
        Assert.NotNull(In(w, () => wizard.mind.has_antag_datum(typeof(datum_antagonist_wizard))));
        Assert.True(In(w, () => Dm.@in(get_turf(wizard), GLOB.wizardstart)));
        Assert.IsType<obj_item_clothing_suit_wizrobe>(In(w, () => wizard.wear_suit));
        Assert.Contains(In(w, () => Dm.each<datum_dynamic_ruleset>(SSdynamic.executed_rulesets).ToList()),
            r => r is datum_dynamic_ruleset_midround_from_ghosts_wizard);
    }
}
