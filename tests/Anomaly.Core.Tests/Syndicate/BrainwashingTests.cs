using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Syndicate;

/// <summary>
/// Brainwashing (antagonists/brainwashing/brainwashing.dm) in a toy room: brainwash() makes its victim the brainwashed antagonist with
/// each directive an objective, and a second brainwashing adds its directives; the info window lists them; the neural imprinter
/// brainwashes its occupant with Nanotrasen's directive; a lobotomy and brain surgery clear the brainwashing.
/// </summary>
public class BrainwashingTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob, mob_living_carbon_human Alice) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        mob_living_carbon_human alice = r.Join(5, 4, "Alice");
        r.In(() => ((area)get_area(bob)).requires_power = FALSE);
        r.Step(Second);
        return (r, feed, bob, alice);
    }

    private static datum_antagonist_brainwashed Datum(AudioRoom r, mob who) =>
        r.In(() => who.mind.has_antag_datum(typeof(datum_antagonist_brainwashed)) as datum_antagonist_brainwashed);

    private static List<string> Directives(AudioRoom r, mob who) =>
        r.In(() => Dm.each<datum_objective>(Datum(r, who).objectives).Select(o => o.explanation_text).ToList());

    [Fact]
    public void TheTypesAreLive()
    {
        foreach (Type type in new[] { typeof(datum_antagonist_brainwashed), typeof(datum_objective_brainwashing) })
            Assert.False(Attribute.IsDefined(type, typeof(DmInertAttribute), inherit: false), type.Name + " is inert");
    }

    [Fact]
    public void Each_directive_becomes_an_objective_and_a_lobotomy_clears_them()
    {
        var (r, feed, bob, alice) = Room(17111);
        r.Command(() => Waiting.Detach(brainwash(alice, "Hug the clown")));
        r.Step(2);
        Assert.NotNull(Datum(r, alice));
        Assert.Equal(new[] { "Hug the clown" }, Directives(r, alice));
        Assert.True(feed.Any("Brainwashed Victim"), "the greeting");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/music/antag/brainwashed.ogg");

        // a second brainwashing adds its directives to the same datum
        r.Command(() => Waiting.Detach(brainwash(alice, Dm.list("Praise the captain", "Avoid the bar"))));
        r.Step(2);
        Assert.Single(r.In(() => Dm.each<datum_antagonist_brainwashed>(alice.mind.antag_datums).ToList()));
        Assert.Equal(new[] { "Hug the clown", "Praise the captain", "Avoid the bar" }, Directives(r, alice));

        // the info window lists them
        DmList data = r.In(() => Waiting.NoSleep(Datum(r, alice).ui_static_data(alice)) as DmList);
        Assert.Equal(3, r.In(() => (data["objectives"] as DmList).len));

        // a lobotomy clears the brainwashing
        var brain = r.In(() => alice.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ_brain);
        var scalpel = r.In(() => Dm.@new<obj_item_scalpel>(bob.loc));
        r.Command(() => Waiting.Detach(Dm.@new<datum_surgery_operation_organ_lobotomy>().on_success(brain, bob, scalpel, Dm.list())));
        r.Step(2);
        Assert.Null(Datum(r, alice));
        Assert.True(feed.Any("Your mind suddenly clears..."), "the farewell");
        Assert.True(feed.Any("You no longer have to obey them."), "the farewell's directive line");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_neural_imprinter_brainwashes_its_occupant_and_brain_surgery_clears_it()
    {
        var (r, feed, bob, alice) = Room(17112);
        var chair = r.In(() => Dm.@new<obj_machinery_implantchair_brainwash>(locate(6, 4, 1)));
        r.Step(2);

        // a body with no mind takes no directive
        mob_living_carbon_human dummy = r.Dummy(7, 4);
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(chair.implant_action(dummy, bob)))));

        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(chair.implant_action(alice, bob)))));
        Assert.Equal(new[] { "Obey the law. Praise Nanotrasen." }, Directives(r, alice));

        var brain = r.In(() => alice.get_organ_slot(ORGAN_SLOT_BRAIN) as obj_item_organ_brain);
        var hemostat = r.In(() => Dm.@new<obj_item_hemostat>(bob.loc));
        r.Command(() => Waiting.Detach(Dm.@new<datum_surgery_operation_organ_repair_brain>().on_success(brain, bob, hemostat, Dm.list())));
        r.Step(2);
        Assert.Null(Datum(r, alice));
        Assert.True(feed.Any("Your mind suddenly clears..."), "the farewell");
        r.AssertNoRuntimes();
    }
}
