using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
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
/// The brainwashing surgery on a real server: Bob loads the brainwashing disk into an operating computer, opens Alice's skull on its
/// table with the scalpel, the retractor and the saw, cuts into the brain, picks "brainwash" from the hemostat's radial and types the
/// directive into tg's text input. When the operation ends, Alice is a brainwashed victim with the directive as her objective: her chat
/// says the new thought, her client hears the brainwashed stinger and shows the brainwashed info window with the directive in it.
/// </summary>
public class BrainwashSurgeryGameplayTests(ITestOutputHelper output)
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

    private static bool Free(turf t) => t is turf_open open && open is not turf_open_space && !Dm.truthy(open.density) && !Dm.each<atom_movable>(open).Any(a => Dm.truthy(a.density));

    [Fact]
    public void A_brainwashing_surgery_gives_the_patient_the_directive_as_her_objective()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17113, TimeoutSteps = 20000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var surgeon = (mob_living_carbon_human)w.MobOf(bob);
        var patient = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(2 * Second);
        var bobTexts = new List<string>();
        var aliceTexts = new List<string>();
        bob.Client.ServerTextReceived += t => bobTexts.Add(t.Html);
        alice.Client.ServerTextReceived += t => aliceTexts.Add(t.Html);
        var aliceHeard = new List<SoundEvent>();
        alice.Session.Replica.SoundsReceived += events => aliceHeard.AddRange(events);

        // an operating table beside Bob with its computer beside both; Alice buckled to the table
        var (table, computer) = In(w, () =>
        {
            foreach (var (dir, side) in new[] { (EAST, NORTH), (WEST, NORTH), (NORTH, EAST), (SOUTH, EAST) })
            {
                turf tableTurf = get_step(surgeon, dir);
                turf computerTurf = get_step(tableTurf, side);
                if (!Free(tableTurf) || !Free(computerTurf))
                    continue;
                var t = Dm.@new<obj_structure_table_optable>(tableTurf);
                var c = Dm.@new<obj_machinery_computer_operating>(computerTurf);
                ((area)get_area(t)).requires_power = FALSE;
                return (t, c);
            }
            return ((obj_structure_table_optable)null, (obj_machinery_computer_operating)null);
        });
        Assert.NotNull(table);
        w.Run(Second);
        Do(w, () =>
        {
            Waiting.NoSleep(patient.forceMove(table.loc));
            Waiting.NoSleep(table.buckle_mob(patient, force: TRUE));
        });
        w.Run(Second);
        Assert.Same(table, In(w, () => computer.table));
        Assert.True(In(w, () => HAS_TRAIT(patient, TRAIT_READY_TO_OPERATE)), "the table's patient is ready to operate on");

        void Hold<T>() where T : obj_item => Do(w, () =>
        {
            if (surgeon.get_active_held_item() is obj_item old)
                qdel(old);
            Assert.True(Dm.truthy(Waiting.NoSleep(surgeon.put_in_hands(Dm.@new<T>(surgeon.loc)))));
        });
        ClickTarget Head() => new ClickTarget(TargetKind.Entity, In(w, () => patient.dm_id), 0, 0, 0, 16, 16, AimZone.Head);
        string Diag() => "Bob: " + string.Join(" | ", bobTexts.TakeLast(6)) + "\n" + w.Err;
        // a click with the held tool; when it fits more than one operation, tg's radial asks which (the slice named pick)
        void Operate(float seconds, string pick = null)
        {
            Assert.True(bob.Session.Click(Head(), ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
            RadialMenuMessage choice = bob.Session.Replica.TopRadial;
            if (pick != null && choice != null)
            {
                output.WriteLine("radial: " + string.Join(", ", choice.Elements.Select(e => e.Name)));
                int at = choice.Elements.FindIndex(e => (e.Name ?? "").Contains(pick, StringComparison.OrdinalIgnoreCase));
                Assert.True(at >= 0, "no " + pick + " slice");
                Assert.True(bob.Session.RadialPick(choice.MenuId, at + 1));
            }
            w.Run((int)(seconds * Second) + Second);
        }
        obj_item_bodypart head = In(w, () => patient.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart);
        bool Has(float state) => In(w, () => LIMB_HAS_SURGERY_STATE(head, state));

        // the disk into the computer: the brainwashing is unlocked
        Hold<obj_item_disk_surgery_brainwashing>();
        Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Entity, In(w, () => computer.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        Assert.Contains(typeof(datum_surgery_operation_organ_brainwash), In(w, () => Dm.each(computer.advanced_surgeries).ToList()));

        // the skull opened and the brain cut into
        Hold<obj_item_scalpel>();
        Operate(1.6f);
        Hold<obj_item_retractor>();
        Operate(2.4f);
        Hold<obj_item_circular_saw>();
        Operate(5.4f);
        Hold<obj_item_scalpel>();
        Operate(2.4f, pick: "incise organs");
        Assert.True(Has(SURGERY_SKIN_OPEN) && Has(SURGERY_BONE_SAWED) && Has(SURGERY_ORGANS_CUT), "the head is not open: " + Diag());

        // the hemostat's radial: "brainwash", then the directive typed into tg's text input
        Hold<obj_item_hemostat>();
        Assert.True(bob.Session.Click(Head(), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        RadialMenuMessage menu = bob.Session.Replica.TopRadial;
        Assert.True(menu != null, "no radial; " + Diag());
        output.WriteLine("radial: " + string.Join(", ", menu.Elements.Select(e => e.Name)));
        int slice = menu.Elements.FindIndex(e => (e.Name ?? "").Contains("brainwash", StringComparison.OrdinalIgnoreCase));
        Assert.True(slice >= 0, "no brainwash slice");
        Assert.True(bob.Session.RadialPick(menu.MenuId, slice + 1));
        w.Run(Second);
        UiWindowState input = bob.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "TextInputModal");
        Assert.True(input != null, "no text input; " + Diag());
        Assert.True(bob.Session.UiAct(input.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Hug the clown")))));
        w.Run(30 * Second);

        // Alice is brainwashed with the directive
        Assert.Contains(bobTexts, t => t.Contains("You successfully brainwash", StringComparison.Ordinal));
        Assert.Contains(aliceTexts, t => t.Contains("A new thought forms in your mind: 'Hug the clown'", StringComparison.Ordinal));
        var victim = In(w, () => patient.mind.has_antag_datum(typeof(datum_antagonist_brainwashed)) as datum_antagonist_brainwashed);
        Assert.NotNull(victim);
        Assert.Equal(new[] { "Hug the clown" }, In(w, () => Dm.each<datum_objective>(victim.objectives).Select(o => o.explanation_text).ToList()));
        Assert.Contains(aliceHeard, h => h.File == "sound/music/antag/brainwashed.ogg");

        // her client shows tg's brainwashed info window with the directive
        UiWindowState info = alice.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "AntagInfoBrainwashed");
        Assert.True(info != null, "no AntagInfoBrainwashed: " + string.Join(", ", alice.Session.Replica.UiWindows.Values.Select(v => v.Interface)));
        var context = new TguiContext(info.Window, info.Interface, info.Title, 2, info.Merged, (_, _) => { }, new TguiLocalState());
        string shown = Anomaly.Client.Shared.Tgui.Interfaces.AntagInfoBrainwashed.Render(context).AllText();
        Assert.Contains("Hug the clown", shown);
        Assert.Contains("This Directive must be followed.", shown);
    }
}
