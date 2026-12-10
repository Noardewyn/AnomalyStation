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
/// The negative quirks on a real server, as players meet them: a player who picks Paraplegic on the Quirks page (which now lets a
/// positive quirk in beside it) starts the round sitting in a wheelchair; an asthmatic's windpipe, opened by a surgeon on the
/// operating table, loses the inflammation the bronchial dilatation takes away.
/// </summary>
public class NegativeQuirksGameplayTests(ITestOutputHelper output)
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

    private static TguiWindow Window(TguiWindows windows, ReplicaWorld replica, string @interface)
    {
        windows.Sync(replica.UiWindows, 1280, 720, 1);
        return windows.Open.FirstOrDefault(x => x.Interface == @interface);
    }

    private static TguiWindows WindowsOf(RealHeadlessWorld.Player p) => new()
    {
        SendAct = (window, action, parameters) => p.Session.UiAct(window, action, parameters),
        SendClose = window => p.Session.UiClose(window),
    };

    private static UiNode Card(TguiWindow prefs, string list, string quirkKey)
        => prefs.Content.Walk().Where(n => n.Kind == UiKind.Section && n.Key == list).SelectMany(n => n.Walk())
            .Where(n => n.Kind == UiKind.StackItem && n.Key == "quirk:" + quirkKey).SelectMany(n => n.Walk())
            .FirstOrDefault(n => n.Kind == UiKind.Button && n.Key == "card");

    private static List<string> Selected(TguiWindow prefs) => prefs.Context.Data.Arr("selected_quirks").Select(v => v.AsStr()).ToList();

    private static bool Free(turf t) => t is turf_open open && open is not turf_open_space && !Dm.truthy(open.density) && !Dm.each<atom_movable>(open).Any(a => Dm.truthy(a.density));

    [Fact]
    public void A_paraplegic_picked_on_the_quirks_page_starts_the_round_in_a_wheelchair()
    {
        var config = new ServerConfig { Seed = 18460, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true, OpenJobs = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18460, TimeoutSteps = 8000 }, config, strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => SSticker.current_state) < GAME_STATE_PREGAME; i++)
            w.Run(1);
        // the lobby's test map has no job or late join spawn points: tg's last resort spawn crashes before it places the character
        // elsewhere; any other runtime fails the test
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { if (!e.ToString().Contains("Unable to find last resort spawn point", StringComparison.Ordinal)) runtimes.Add(e.ToString()); };

        RealHeadlessWorld.Player alice = w.Join("Alice");
        TguiWindows windows = WindowsOf(alice);
        w.Run(Second / 2);
        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("character_setup");
        w.Run(Second / 2);
        TguiWindow prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Quirks and Personality").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");

        // the negative quirk first; then a positive one balances against it
        Card(prefs, "available", "Paraplegic").OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        UiNode freerunning = Card(prefs, "available", "Freerunning");
        Assert.NotNull(freerunning);
        Assert.NotEqual("You need a negative quirk to balance this out!", freerunning.Tooltip);
        freerunning.OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Equal(["Freerunning", "Paraplegic"], Selected(prefs).Order().ToList());

        // the paraplegic's Customize cog opens tg's dropdown with its name
        Card(prefs, "current", "Paraplegic").Walk().Single(n => n.Kind == UiKind.Button && n.Tooltip == "Customize").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Contains(prefs.Content.Walk(), n => n.Kind == UiKind.LabeledItem && n.Label == "Paraplegic");
        Assert.DoesNotContain(prefs.Content.Walk(), n => n.Kind == UiKind.Box && (n.Text ?? "").StartsWith("Feature ", StringComparison.Ordinal));

        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => SSticker.current_state) != GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(GAME_STATE_PLAYING, In(w, () => SSticker.current_state));

        var human = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.True(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_paraplegic)))));
        Assert.True(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_freerunning)))));
        var chair = In(w, () => human.buckled as obj_vehicle_ridden_wheelchair);
        Assert.True(chair != null, "Alice sits in " + In(w, () => Dm.str(human.buckled)) + " at " + In(w, () => Dm.str(human.loc)));
        Assert.True(In(w, () => Dm.truthy(human.has_trauma_type(typeof(datum_brain_trauma_severe_paralysis_paraplegic)))));

        output.WriteLine(w.Err.ToString());
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }

    [Fact]
    public void A_bronchial_dilatation_takes_inflammation_off_an_asthmatics_windpipe()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18461, TimeoutSteps = 20000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var surgeon = (mob_living_carbon_human)w.MobOf(bob);
        var patient = (mob_living_carbon_human)w.MobOf(alice);
        w.Run(2 * Second);
        var bobTexts = new List<string>();
        bob.Client.ServerTextReceived += t => bobTexts.Add(t.Html);

        // the admin's Add Quirk gives Alice asthma; her windpipe is badly inflamed
        alice.Session.DevCommand("quirk me /datum/quirk/item_quirk/asthma");
        w.Run(Second / 2);
        var asthma = In(w, () => patient.get_quirk(typeof(datum_quirk_item_quirk_asthma)) as datum_quirk_item_quirk_asthma);
        Assert.NotNull(asthma);
        Do(w, () => asthma.adjust_inflammation(300, silent: TRUE));
        obj_item_organ_lungs lungs = In(w, () => patient.get_organ_slot(ORGAN_SLOT_LUNGS) as obj_item_organ_lungs);
        float pressureBefore = In(w, () => lungs.received_pressure_mult);
        Assert.True(pressureBefore < 0.5f, "inflamed lungs take " + pressureBefore);

        // an operating table beside Bob, Alice buckled to it
        var table = In(w, () =>
        {
            foreach (int dir in new[] { EAST, WEST, NORTH, SOUTH })
            {
                turf tableTurf = get_step(surgeon, dir);
                if (!Free(tableTurf))
                    continue;
                var t = Dm.@new<obj_structure_table_optable>(tableTurf);
                ((area)get_area(t)).requires_power = FALSE;
                return t;
            }
            return null;
        });
        Assert.NotNull(table);
        w.Run(Second);
        Do(w, () =>
        {
            // her clothes off: a jumpsuit covers the chest ("operation site is obstructed!")
            foreach (obj_item worn in Dm.each<obj_item>(patient.get_equipped_items()).ToList())
                qdel(worn);
            Waiting.NoSleep(patient.forceMove(table.loc));
            Waiting.NoSleep(table.buckle_mob(patient, force: TRUE));
        });
        w.Run(Second);
        Assert.True(In(w, () => HAS_TRAIT(patient, TRAIT_READY_TO_OPERATE)), "the table's patient is ready to operate on");

        void Hold<T>() where T : obj_item => Do(w, () =>
        {
            if (surgeon.get_active_held_item() is obj_item old)
                qdel(old);
            Assert.True(Dm.truthy(Waiting.NoSleep(surgeon.put_in_hands(Dm.@new<T>(surgeon.loc)))));
        });
        ClickTarget Chest() => new ClickTarget(TargetKind.Entity, In(w, () => patient.dm_id), 0, 0, 0, 16, 16, AimZone.Chest);
        string Diag() => "Bob: " + string.Join(" | ", bobTexts.TakeLast(6)) + "\n" + w.Err;
        // a click with the held tool; when it fits more than one operation, tg's radial asks which (the slice named pick)
        void Operate(float seconds, string pick = null)
        {
            Assert.True(bob.Session.Click(Chest(), ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
            RadialMenuMessage choice = bob.Session.Replica.TopRadial;
            if (pick != null && choice != null)
            {
                output.WriteLine("radial: " + string.Join(", ", choice.Elements.Select(e => e.Name)));
                int at = choice.Elements.FindIndex(e => (e.Name ?? "").Contains(pick, StringComparison.OrdinalIgnoreCase));
                Assert.True(at >= 0, "no " + pick + " slice; " + Diag());
                Assert.True(bob.Session.RadialPick(choice.MenuId, at + 1));
            }
            w.Run((int)(seconds * Second) + Second);
        }
        obj_item_bodypart chest = In(w, () => patient.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart);
        bool Has(float state) => In(w, () => LIMB_HAS_SURGERY_STATE(chest, state));

        // the chest opened and the organs cut into
        Hold<obj_item_scalpel>();
        Operate(1.6f);
        Hold<obj_item_retractor>();
        Operate(2.4f);
        Hold<obj_item_circular_saw>();
        Operate(5.4f);
        Hold<obj_item_scalpel>();
        Operate(2.4f, pick: "incise organs");
        Assert.True(Has(SURGERY_SKIN_OPEN) && Has(SURGERY_ORGANS_CUT), "the chest is not open: " + Diag());

        // the retractor forces the windpipe open: 75 inflammation less, success or failure, and the lungs take more air
        float before = In(w, () => asthma.inflammation);
        Hold<obj_item_retractor>();
        Operate(12f, pick: "windpipe");
        float after = In(w, () => asthma.inflammation);
        Assert.True(before - after >= 75, $"inflammation {before} -> {after}; " + Diag());
        Assert.True(In(w, () => lungs.received_pressure_mult) > pressureBefore);
        Assert.Contains(bobTexts, t => t.Contains("windpipe", StringComparison.Ordinal));

        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }
}
