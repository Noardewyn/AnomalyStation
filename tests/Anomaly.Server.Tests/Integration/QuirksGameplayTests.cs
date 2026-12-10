using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The quirks through the real server and the wire, as a player uses them: the lobby's Character Setup has tg's Quirks page
/// (QuirksPage.tsx and the quirks middleware); a click on a quirk's card gives it, the balance refuses a positive quirk without a
/// negative one, a selected customizable quirk opens its own preferences under the Customize cog, and the round starts the character
/// with the quirks picked. A player who joins late gets his quirks too (tg's new_player.dm:247).
/// </summary>
public class QuirksGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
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

    // the card of a quirk (its sanitized name) in the available or the current list
    private static UiNode Card(TguiWindow prefs, string list, string quirkKey)
        => prefs.Content.Walk().Where(n => n.Kind == UiKind.Section && n.Key == list).SelectMany(n => n.Walk())
            .Where(n => n.Kind == UiKind.StackItem && n.Key == "quirk:" + quirkKey).SelectMany(n => n.Walk())
            .FirstOrDefault(n => n.Kind == UiKind.Button && n.Key == "card");

    // opens Character Setup from the lobby and goes to the Quirks page
    private TguiWindow QuirksPage(RealHeadlessWorld w, RealHeadlessWorld.Player p, TguiWindows windows)
    {
        Window(windows, p.Session.Replica, Limits.LobbyUiInterface).Context.Act("character_setup");
        w.Run(Second / 2);
        TguiWindow prefs = Window(windows, p.Session.Replica, "PreferencesMenu");
        Assert.NotNull(prefs);
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Quirks and Personality").OnClick();
        prefs = Window(windows, p.Session.Replica, "PreferencesMenu");
        Assert.Contains(prefs.Content.Walk(), n => n.Kind == UiKind.Box && n.Text == "Available Quirks");
        return prefs;
    }

    private static List<string> Selected(TguiWindow prefs) => prefs.Context.Data.Arr("selected_quirks").Select(v => v.AsStr()).ToList();

    [Fact]
    public void Alice_picks_her_quirks_in_the_quirks_page_and_starts_with_them_and_Bob_late_joins_with_his()
    {
        var config = new ServerConfig { Seed = 18370, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true, OpenJobs = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18370, TimeoutSteps = 8000 }, config, strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => GlobalProcs.SSticker.current_state) < Defines.GAME_STATE_PREGAME; i++)
            w.Run(1);
        // the lobby's test map has no job or late join spawn points: tg's last resort spawn crashes before it places the character
        // elsewhere; any other runtime fails the test
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { if (!e.ToString().Contains("Unable to find last resort spawn point", StringComparison.Ordinal)) runtimes.Add(e.ToString()); };

        RealHeadlessWorld.Player alice = w.Join("Alice");
        TguiWindows windows = WindowsOf(alice);
        w.Run(Second / 2);
        TguiWindow prefs = QuirksPage(w, alice, windows);
        Assert.Equal(0, w.Host.SessionOf(1).UiWindowsDropped); // the window still fits the wire's caps with the quirks' data

        // the page lists the live quirks with their values; nothing is picked on a new character
        UiValue quirkInfo = prefs.Context.Data.Get("constant_data")?.Get("quirks")?.Get("quirk_info");
        Assert.NotNull(quirkInfo);
        Assert.Equal("Phobia", quirkInfo.Get("Phobia")?.Str("name"));
        Assert.Equal(0, quirkInfo.Get("Phobia").Num("value", -1));
        Assert.Contains("phobia", quirkInfo.Get("Phobia").Arr("customization_options").Select(v => v.AsStr()));
        Assert.Empty(Selected(prefs));

        // a positive quirk needs a negative one to balance it: its card says so and a click gives nothing
        UiNode freerunning = Card(prefs, "available", "Freerunning");
        Assert.NotNull(freerunning);
        Assert.Equal("You need a negative quirk to balance this out!", freerunning.Tooltip);
        freerunning.OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Empty(Selected(prefs));

        // two neutral quirks: a click on each card gives it, and it moves to the current list
        Card(prefs, "available", "Phobia").OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Card(prefs, "available", "SmoothHeaded").OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Equal(["Phobia", "SmoothHeaded"], Selected(prefs).Order().ToList());
        Assert.NotNull(Card(prefs, "current", "Phobia"));
        Assert.Null(Card(prefs, "available", "Phobia"));

        // the phobia's Customize cog opens its preference, which takes a fear
        UiNode cog = Card(prefs, "current", "Phobia").Walk().Single(n => n.Kind == UiKind.Button && n.Tooltip == "Customize");
        cog.OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Contains(prefs.Content.Walk(), n => n.Kind == UiKind.LabeledItem && n.Label == "Phobia");
        prefs.Context.Act("set_preference", ("preference", "phobia"), ("value", "spiders"));
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Equal("spiders", prefs.Context.Data.Get("character_preferences")?.Get("manually_rendered_features")?.Str("phobia"));

        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => GlobalProcs.SSticker.current_state) != Defines.GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(Defines.GAME_STATE_PLAYING, In(w, () => GlobalProcs.SSticker.current_state));

        // the round started her with both quirks: the phobia of spiders and the bald head
        var human = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.True(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_phobia)))));
        Assert.True(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_item_quirk_bald)))));
        Assert.True(In(w, () => HAS_TRAIT(human, Defines.TRAIT_BALD)));
        Assert.Equal("spiders", In(w, () => Dm.str((human.has_trauma_type(typeof(datum_brain_trauma_mild_phobia)) as datum_brain_trauma_mild_phobia)?.phobia_type)));

        // Bob joins during the round, picks Shifty Eyes and joins late as an assistant
        RealHeadlessWorld.Player bob = w.Join("Bob");
        TguiWindows bobWindows = WindowsOf(bob);
        w.Run(Second / 2);
        TguiWindow bobPrefs = QuirksPage(w, bob, bobWindows);
        Card(bobPrefs, "available", "ShiftyEyes").OnClick();
        w.Run(Second / 2);
        bobPrefs = Window(bobWindows, bob.Session.Replica, "PreferencesMenu");
        Assert.Equal(["ShiftyEyes"], Selected(bobPrefs));
        bobWindows.Close(bobPrefs);
        w.Run(Second / 2);
        Window(bobWindows, bob.Session.Replica, Limits.LobbyUiInterface).Context.Act("join", ("ctrlClick", false));
        w.Run(Second / 2);
        Window(bobWindows, bob.Session.Replica, "JobSelection").Context.Act("select_job", ("job", "Assistant"));
        w.Run(2 * Second);
        var bobMob = Assert.IsType<mob_living_carbon_human>(w.MobOf(bob));
        Assert.True(In(w, () => Dm.truthy(bobMob.has_quirk(typeof(datum_quirk_shifty_eyes)))));
        Assert.True(In(w, () => HAS_TRAIT(bobMob, Defines.TRAIT_SHIFTY_EYES)));

        // the dev console's form of tg's admin Add/Remove Quirks: Monochromacy greys Alice's view, a second time takes it away
        alice.Session.DevCommand("quirk me /datum/quirk/monochromatic");
        w.Run(Second / 2);
        Assert.True(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_monochromatic)))));
        Assert.True(In(w, () => Dm.each(human.client_colours).Any(c => c is datum_client_colour_monochrome)));
        alice.Session.DevCommand("quirk me /datum/quirk/monochromatic");
        w.Run(Second / 2);
        Assert.False(In(w, () => Dm.truthy(human.has_quirk(typeof(datum_quirk_monochromatic)))));

        output.WriteLine(w.Err.ToString());
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }

    private static bool HAS_TRAIT(datum target, string trait) => GlobalProcs.HAS_TRAIT(target, trait);
}
