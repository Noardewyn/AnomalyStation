using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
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
/// The sleeper through the real server (sleepers.dm): a doctor drags a hurt patient onto an open sleeper, which shuts on him with its
/// -anim flick; both clients see it go from sleeper-open to sleeper. The doctor opens the Sleeper window with a click, reads the
/// patient's state in it, injects morphine with its button, and lets the patient out with the door button.
/// </summary>
public class SleeperGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget On(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    private static turf Free(mob me, params turf[] taken) => new[] { EAST, WEST, NORTH, SOUTH, NORTHEAST, NORTHWEST, SOUTHEAST, SOUTHWEST }
        .Select(d => get_step(me, d) as turf)
        .First(t => t is turf_open && !Dm.truthy(t.density) && !taken.Contains(t) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) || a is mob));

    [Fact]
    public void A_doctor_puts_a_patient_in_a_sleeper_and_injects_morphine_through_its_window()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17510, TimeoutSteps = 6000 });
        RealHeadlessWorld.Player doctor = w.Join("Doctor");
        RealHeadlessWorld.Player patient = w.Join("Patient");
        var doctorMob = (mob_living_carbon_human)w.MobOf(doctor);
        var patientMob = (mob_living_carbon_human)w.MobOf(patient);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        ReplicaWorld seenByDoctor = doctor.Session.Replica;
        ReplicaWorld seenByPatient = patient.Session.Replica;
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => doctor.Session.UiAct(window, action, parameters),
            SendClose = window => doctor.Session.UiClose(window),
        };
        w.Run(10);
        var sleeper = In(w, () =>
        {
            (get_area(doctorMob) as area).requires_power = FALSE;
            turf bed = Free(doctorMob);
            Waiting.NoSleep(patientMob.forceMove(Free(doctorMob, bed)));
            Waiting.NoSleep(patientMob.adjust_brute_loss(30));
            return Dm.@new<obj_machinery_sleeper>(bed);
        });
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(sleeper.state_open)), "a built sleeper starts open");
        Assert.Equal("sleeper-open", CryoGameplayTests.StateOf(seenByDoctor, sleeper.dm_id));

        // the doctor drags the patient onto it: it shuts on him with its flick
        Assert.True(doctor.Session.Drop(new DragRelease(On(patientMob.dm_id), On(sleeper.dm_id), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(Second);
        Assert.Same(patientMob, In(w, () => sleeper.occupant));
        Assert.Same(sleeper, In(w, () => patientMob.loc));
        foreach (ReplicaWorld replica in new[] { seenByDoctor, seenByPatient })
        {
            Assert.Equal("sleeper", CryoGameplayTests.StateOf(replica, sleeper.dm_id));
            Assert.True(replica.TryGet(sleeper.dm_id, out ReplicaEntity seen));
            Assert.Contains("sleeper-anim", CryoGameplayTests.States(replica, seen.State.FlickAppearance));
        }

        // the window: the patient's name, his state and his damage; morphine's button injects it
        Assert.True(doctor.Session.Click(On(sleeper.dm_id), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        UiWindowState window = seenByDoctor.UiWindows.Tgui().SingleOrDefault(win => win.Interface == "Sleeper");
        Assert.True(window != null, "the Sleeper window: " + string.Join(", ", seenByDoctor.UiWindows.Tgui().Select(win => win.Interface)));
        UiNode shown = CryoGameplayTests.Shown(windows, seenByDoctor, window.Window);
        Assert.NotNull(shown);
        string name = In(w, () => Dm.str(patientMob.name));
        Assert.Contains(shown.Walk(), n => n.Kind == UiKind.Section && n.Title == name);
        Assert.Equal("Stable", CryoGameplayTests.ByKey(shown, "stat").Text);
        Assert.InRange(CryoGameplayTests.ByKey(shown, "bruteLoss").Value, 29.0, 30.0);
        UiNode morphine = CryoGameplayTests.ByKey(shown, "chem:Morphine");
        Assert.False(morphine.Disabled);
        morphine.OnClick();
        w.Run(Second / 2);
        float dose = In(w, () => Dm.num((patientMob.reagents as datum_reagents).get_reagent_amount(typeof(datum_reagent_medicine_morphine))));
        output.WriteLine($"morphine in the patient: {dose}");
        Assert.InRange(dose, 8f, 10f);

        // the door button lets him out
        shown = CryoGameplayTests.Shown(windows, seenByDoctor, window.Window);
        Assert.Equal("Closed", CryoGameplayTests.ByKey(shown, "door").Text);
        CryoGameplayTests.ByKey(shown, "door").OnClick();
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(sleeper.state_open)), "the door opened");
        Assert.Null(In(w, () => sleeper.occupant));
        Assert.Same(In(w, () => sleeper.loc), In(w, () => patientMob.loc));
        Assert.Equal("sleeper-open", CryoGameplayTests.StateOf(seenByDoctor, sleeper.dm_id));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
