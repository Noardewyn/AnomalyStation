using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The personalities through the real server and the wire, as a player picks them: the lobby's Character Setup has tg's Personality
/// page (PersonalityPage.tsx and the personality middleware) beside the quirks; the trash button clears the personalities, a click on
/// a card selects it, a personality of the same group can't be picked with it, and the round starts the character with the
/// personality, which changes its mood.
/// </summary>
public class PersonalitiesGameplayTests(ITestOutputHelper output)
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

    // the card of a personality (by its name)
    private static UiNode Card(TguiWindow prefs, string name)
        => prefs.Content.Walk().Where(n => n.Kind == UiKind.StackItem && n.Key == "personality:" + name).SelectMany(n => n.Walk())
            .FirstOrDefault(n => n.Kind == UiKind.Button && n.Key == "card");

    private static List<string> Selected(TguiWindow prefs) => prefs.Context.Data.Arr("selected_personalities").Select(v => v.AsStr()).ToList();

    private static bool Shows(TguiWindow prefs, string text) => prefs.Content.Walk().Any(n => n.Kind == UiKind.Box && n.Text == text);

    [Fact]
    public void Alice_clears_her_random_personalities_picks_Apathetic_and_starts_the_round_with_its_dulled_mood()
    {
        var config = new ServerConfig { Seed = 18500, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true, OpenJobs = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18500, TimeoutSteps = 8000 }, config, strict: false);
        for (int i = 0; i < 10 * Second && In(w, () => GlobalProcs.SSticker.current_state) < Defines.GAME_STATE_PREGAME; i++)
            w.Run(1);
        // the lobby's test map has no job or late join spawn points: tg's last resort spawn crashes before it places the character
        // elsewhere; any other runtime fails the test
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { if (!e.ToString().Contains("Unable to find last resort spawn point", StringComparison.Ordinal)) runtimes.Add(e.ToString()); };

        RealHeadlessWorld.Player alice = w.Join("Alice");
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters),
            SendClose = window => alice.Session.UiClose(window),
        };
        w.Run(Second / 2);
        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("character_setup");
        w.Run(Second / 2);
        TguiWindow prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.NotNull(prefs);
        Assert.Equal(0, w.Host.SessionOf(1).UiWindowsDropped); // the window still fits the wire's caps with the personalities' data

        // the Quirks and Personality page opens on the quirks; its Personality button shows the personalities
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Quirks and Personality").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Personality").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.NotNull(Card(prefs, "Apathetic"));
        Assert.NotNull(Card(prefs, "Sensitive"));

        // a new character's personalities are random: the trash button clears them
        UiNode trash = prefs.Content.Walk().Single(n => n.Kind == UiKind.Section && n.Key == "personalities").Walk()
            .Single(n => n.Kind == UiKind.Button && n.Icon == "trash");
        if (!trash.Disabled)
        {
            trash.OnClick();
            w.Run(Second / 2);
            prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        }
        Assert.Empty(Selected(prefs));
        Assert.True(Shows(prefs, "You have no personality."));

        // a click on Apathetic's card selects it; Sensitive, of the same mood power group, now can't be picked
        Card(prefs, "Apathetic").OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Equal(["/datum/personality/apathetic"], Selected(prefs));
        Assert.True(Shows(prefs, "You are Apathetic."));
        UiNode sensitive = Card(prefs, "Sensitive");
        Assert.Equal("You cannot select this personality with Apathetic.", sensitive.Tooltip);
        Assert.Null(sensitive.OnClick);

        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => GlobalProcs.SSticker.current_state) != Defines.GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(Defines.GAME_STATE_PLAYING, In(w, () => GlobalProcs.SSticker.current_state));

        // the round started her apathetic: her moods weigh a fifth less (reaction_generic.dm:8)
        var human = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.True(In(w, () => Dm.@in(typeof(datum_personality_apathetic), human.personalities)));
        Assert.False(In(w, () => Dm.@in(typeof(datum_personality_sensitive), human.personalities)));
        Assert.Equal(0.8f, In(w, () => human.mob_mood.mood_modifier), 3);

        output.WriteLine(w.Err.ToString());
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }
}
