using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// Silicons SI8 (D326) through the real server on MetaStation with a headless client: Mira, made the AI and then a malfunctioning one,
/// clicks her Malfunction Modules button, buys Blackout in tg's MalfunctionModulePicker and gets its action; she opens the core room's
/// APC from its window and hacks it, and the hack pays her processing time.
/// </summary>
public class MalfGameplayTests(ITestOutputHelper output)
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

    private static (RealHeadlessWorld.Player Player, mob_living_silicon_ai Ai) BuyFromHud(RealHeadlessWorld w, string module, Action<mob_living_silicon_ai> stage = null)
    {
        var player = w.Join("Mira");
        w.Run(4 * Second);
        var human = Assert.IsType<mob_living_carbon_human>(w.MobOf(player));
        Do(w, () => Waiting.Detach(human.AIize(human.client)));
        w.Run(4 * Second);
        var ai = Assert.IsType<mob_living_silicon_ai>(w.MobOf(player));
        Do(w, () => Waiting.Detach(ai.mind.add_antag_datum(typeof(datum_antagonist_malf_ai))));
        w.Run(4 * Second);

        Do(w, () => stage?.Invoke(ai));
        ClickAction<datum_action_innate_choose_modules>(w, player, ai);
        var picker = Assert.Single(player.Session.Replica.UiWindows.Values, v => v.Interface == "MalfunctionModulePicker");
        Assert.True(player.Session.UiAct(picker.Window, "buy", UiValue.ObjectOf(("name", UiValue.Of(module)))));
        w.Run(2 * Second);
        return (player, ai);
    }

    private static void ClickAction<T>(RealHeadlessWorld w, RealHeadlessWorld.Player player, mob_living_silicon_ai ai) where T : datum_action
    {
        long button = In(w, () => Dm.each<atom_movable_screen_movable_action_button>(ai.client.screen)
            .Single(b => b.linked_action is T).dm_id);
        Assert.Contains(button, player.Session.Replica.Screen.Keys);
        Assert.True(player.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
    }

    [MetaServerFact]
    public void Malf_doomsday_broadcasts_the_detonation_and_reports_the_round_result()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 84, TimeoutSteps = 40000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        var (player, ai) = BuyFromHud(w, "Doomsday Device", role =>
        {
            role.malf_picker.processing_time = 130;
            foreach (var apc in Dm.each<obj_machinery_power_apc>(SSmachines
                .get_machines_by_type_and_subtypes(typeof(obj_machinery_power_apc))).Take(10))
                role.hacked_apcs.Add(apc);
        });
        Assert.Equal(0f, In(w, () => ai.malf_picker.processing_time));

        var crew = w.Join("Crew");
        var crewMob = Assert.IsType<mob_living_carbon_human>(w.MobOf(crew));
        var aiText = new List<string>();
        var crewText = new List<string>();
        player.Client.ServerTextReceived += text => aiText.Add(text.Html);
        crew.Client.ServerTextReceived += text => crewText.Add(text.Html);
        Do(w, () => Waiting.NoSleep(crewMob.forceMove(get_turf(ai))));
        ClickAction<datum_action_innate_ai_nuke_station>(w, player, ai);
        var confirm = Assert.Single(player.Session.Replica.UiWindows.Values, v => v.Interface == "AlertModal");
        Assert.True(player.Session.UiAct(confirm.Window, "choose", UiValue.ObjectOf(("choice", UiValue.Of("confirm = TRUE;")))));
        w.Run(45 * Second);
        var device = In(w, () => ai.doomsday_device);
        Assert.NotNull(device);
        Assert.True(In(w, () => Dm.truthy(device.timing)));
        Assert.True(In(w, () => Dm.@in(device, SSshuttle.hostile_environments)));

        int secondsRemaining = (int)In(w, () => device.seconds_remaining());
        Assert.InRange(secondsRemaining, 1, 450);
        for (int i = 0; i < (secondsRemaining + 60) * Second; i++)
        {
            if (aiText.Any(line => line.Contains("Objective #", StringComparison.Ordinal)))
                break;
            w.Run(1);
        }
        // The blast dusts the crewman, who is deleted 1.3 s later (death.dm dust: QDEL_IN DUST_ANIMATION_TIME). The round
        // ends on SSticker's next fire after the blast, which can come first, depending on SSticker's random first-fire offset.
        for (int t = 0; t < 2 * Second && !In(w, () => QDELETED(crewMob)); t++)
            w.Run(1);

        const string detonation = "cleansed the station of life";
        Assert.True(In(w, () => QDELETED(crewMob)), "the dusted crewman is deleted within 2 s of the round-end report");
        Assert.Contains(crewText, line => line.Contains("blast wave", StringComparison.Ordinal));
        Assert.Contains(aiText, line => line.Contains(detonation, StringComparison.Ordinal));
        Assert.Contains(crewText, line => line.Contains(detonation, StringComparison.Ordinal));
        Assert.Contains(aiText, line => line.Contains("The round has ended.", StringComparison.Ordinal));
        Assert.Equal(GAME_STATE_FINISHED, In(w, () => Dm.num(SSticker.current_state)));
        var objectiveReport = Assert.Single(aiText, line => line.Contains("Objective #", StringComparison.Ordinal));
        Assert.Matches("Prevent your own deactivation[^<]*[.]? <span[^>]*>Success!", objectiveReport);
    }

    [MetaServerFact]
    public void Enhanced_surveillance_relays_covered_crew_speech_privately_to_the_AI()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 84, TimeoutSteps = 40000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        var (player, ai) = BuyFromHud(w, "Disable Emergency Lights");
        var crew = w.Join("Speaker");
        var witness = w.Join("Witness");
        var speaker = w.MobOf(crew);
        var aiText = new List<string>();
        var witnessText = new List<string>();
        player.Client.ServerTextReceived += text => aiText.Add(text.Html);
        witness.Client.ServerTextReceived += text => witnessText.Add(text.Html);
        Do(w, () =>
        {
            turf tile = Dm.each<obj_machinery_camera>(SScameras.cameras).Select(c => get_turf(c))
                .First(t => t != null && isfloorturf(t) && t.z == ai.z && get_dist(t, ai) > 12
                    && SScameras.is_visible_by_cameras(t));
            Waiting.NoSleep(speaker.forceMove(tile));
            Waiting.NoSleep(w.MobOf(witness).forceMove(tile));
            ai.eyeobj.setLoc(tile);
        });
        w.Run(4 * Second);
        Assert.True(In(w, () => SScameras.is_visible_by_cameras(speaker)));
        Assert.True(In(w, () => Dm.@in(ai.eyeobj, get_hearers_in_view(7, speaker))));

        void Speak(string phrase)
        {
            crew.Session.Say(new SayOut(SayTypes.Open, SayChannels.Say, null, false));
            w.Run(1);
            crew.Session.Say(new SayOut(SayTypes.Entry, SayChannels.Say, phrase, false));
            crew.Session.Say(new SayOut(SayTypes.Close, null, null, false));
            w.Run(2 * Second);
            Assert.Contains(witnessText, text => text.Contains(phrase, StringComparison.OrdinalIgnoreCase));
        }

        const string baseline = "baseline message near the remote camera";
        const string upgraded = "upgraded camera hears this sentence";
        const string relay = "Relayed Speech:";
        Assert.False(In(w, () => Dm.truthy(ai.eyeobj.relay_speech)));
        Speak(baseline);
        Assert.DoesNotContain(aiText, text => text.Contains(baseline, StringComparison.OrdinalIgnoreCase));

        var picker = Assert.Single(player.Session.Replica.UiWindows.Values, v => v.Interface == "MalfunctionModulePicker");
        Assert.True(player.Session.UiAct(picker.Window, "buy", UiValue.ObjectOf(("name", UiValue.Of("Enhanced Surveillance")))));
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.truthy(ai.eyeobj.relay_speech)));
        int runtimesBefore = w.World.RuntimeErrorCount;
        Speak(upgraded);
        Assert.Contains(aiText, text => text.Contains(relay, StringComparison.Ordinal) && text.Contains(upgraded, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(witnessText, text => text.Contains(relay, StringComparison.Ordinal));
        Assert.Equal(runtimesBefore, w.World.RuntimeErrorCount);
    }

    [MetaServerFact]
    public void Mira_the_malf_AI_buys_a_module_and_hacks_an_APC()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 84, TimeoutSteps = 40000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player mira = w.Join("Mira");
        w.Run(4 * Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        string Runtimes() => string.Join("\n----\n", runtimes);

        var human = (mob_living_carbon_human)w.MobOf(mira);
        Do(w, () => Waiting.Detach(human.AIize(human.client)));
        w.Run(4 * Second);
        var ai = Assert.IsType<mob_living_silicon_ai>(w.MobOf(mira));
        Do(w, () => Waiting.Detach(ai.mind.add_antag_datum(typeof(datum_antagonist_malf_ai))));
        w.Run(4 * Second);
        Assert.True(In(w, () => Dm.truthy(IS_MALF_AI(ai))), "Mira is malfunctioning; runtimes: " + Runtimes());

        // the Malfunction Modules button (tg's choose_modules action) opens the picker
        long button = In(w, () => Dm.each<atom_movable_screen_movable_action_button>(ai.client.screen).Single(b => b.linked_action is datum_action_innate_choose_modules).dm_id);
        Assert.True(mira.Session.Click(new ClickTarget(TargetKind.Screen, button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        UiWindowState picker = mira.Session.Replica.UiWindows.Values.Single(v => v.Interface == "MalfunctionModulePicker");
        Assert.True(mira.Session.UiAct(picker.Window, "buy", UiValue.ObjectOf(("name", UiValue.Of("Blackout")))));
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.each<datum_action_innate_ai_blackout>(ai.actions).Any()), "the Blackout ability; runtimes: " + Runtimes());
        output.WriteLine("Blackout bought; processing time " + In(w, () => ai.malf_picker.processing_time));
        float before = In(w, () => ai.malf_picker.processing_time);
        Assert.Equal(35f, before);

        // the core room's APC: its window's hack button
        var apc = In(w, () => Dm.each<obj_machinery_power_apc>(SSmachines.get_machines_by_type_and_subtypes(typeof(obj_machinery_power_apc))).Where(a => a.z == ai.z).OrderBy(a => get_dist(a, ai)).First());
        Do(w, () => Waiting.Detach(apc.ui_interact(ai)));
        w.Run(2 * Second);
        UiWindowState window = mira.Session.Replica.UiWindows.Values.Single(v => v.Interface == "Apc");
        Assert.True(mira.Session.UiAct(window.Window, "hack", UiValue.ObjectOf()));
        w.Run(35 * Second);
        Assert.True(In(w, () => Dm.@in(apc, ai.hacked_apcs)), "the APC is hacked; runtimes: " + Runtimes());
        Assert.Same(ai, In(w, () => apc.malfai));
        Assert.True(In(w, () => ai.malf_picker.processing_time) > before, "the hack pays processing time");
        Assert.True(runtimes.Count == 0, Runtimes());
    }
}
