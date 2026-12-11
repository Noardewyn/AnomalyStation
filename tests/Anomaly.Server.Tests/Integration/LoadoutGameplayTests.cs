using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The loadout through the real server and the wire, as a player picks it: the lobby's Character Setup has tg's Loadout page
/// (loadout/*.tsx and the loadout middleware); the search finds an item by its name, a click on its picture selects it, the selected
/// list shows it with its cogs, which open its modify panel, and the round starts the character wearing it over the job's outfit.
/// </summary>
public class LoadoutGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;
    private const string Beanie = "/obj/item/clothing/head/beanie";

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

    // the picture button of a catalog item (by its name)
    private static UiNode ItemButton(TguiWindow prefs, string name)
        => prefs.Content.Walk().Where(n => n.Kind == UiKind.StackItem && n.Key == "item:" + name).SelectMany(n => n.Walk())
            .FirstOrDefault(n => n.Kind == UiKind.ImageButton);

    private static List<string> Loadout(TguiWindow prefs)
        => prefs.Context.Data.Get("character_preferences")?.Get("misc")?.Obj("loadout_list").Select(f => f.Key).ToList() ?? [];

    [Fact]
    public void Alice_finds_a_beanie_in_the_loadout_and_starts_the_round_wearing_it()
    {
        var config = new ServerConfig { Seed = 18542, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, Lobby = true, OpenJobs = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18542, TimeoutSteps = 8000 }, config, strict: false);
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
        Assert.Equal(0, w.Host.SessionOf(1).UiWindowsDropped); // the window still fits the wire's caps with the loadout's catalog

        // the Loadout page: its eight tabs in their order, the first one (Head) selected with its catalog, and nothing selected yet
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Loadout").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        List<UiNode> tabs = prefs.Content.Walk().Where(n => n.Kind == UiKind.Tab).ToList();
        Assert.Equal(["Accessory", "Glasses", "Head", "Inhand", "Neck", "Other", "Shoes", "Suits"], tabs.Select(n => n.Text).Order().ToList());
        Assert.Equal("Head", tabs.Single(n => n.Selected).Text);
        Assert.Contains(prefs.Content.Walk(), n => n.Kind == UiKind.Section && n.Title == "Catalog");
        Assert.Empty(Loadout(prefs));

        // the search finds the beanie across the tabs; its picture is the item's own
        prefs.Content.Walk().Single(n => n.Kind == UiKind.Input && n.Key == "loadoutSearch").OnInput("beanie");
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Contains(prefs.Content.Walk(), n => n.Kind == UiKind.Section && n.Title == "Search results");
        Assert.DoesNotContain(prefs.Content.Walk(), n => n.Kind == UiKind.Tab && n.Selected);
        UiNode beanie = ItemButton(prefs, "Beanie (Colorable)");
        Assert.NotNull(beanie);
        Assert.False(string.IsNullOrEmpty(beanie.DmIcon));
        Assert.False(beanie.Selected);

        // a click selects it: green in the catalog, listed under Selected Items with its cogs (it can be recoloured)
        beanie.OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.Equal([Beanie], Loadout(prefs));
        Assert.True(ItemButton(prefs, "Beanie (Colorable)").Selected);
        UiNode row = prefs.Content.Walk().Single(n => n.Kind == UiKind.Stack && n.Key == "selected:" + Beanie);
        row.Walk().Single(n => n.Kind == UiKind.Button && n.Key == "cogs").OnClick();
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        UiNode panel = prefs.Content.Walk().Single(n => n.Key == "modifyPanel");
        Assert.Contains(panel.Walk(), n => n.Kind == UiKind.LabeledItem && n.Label == "Recolor");
        panel.Walk().Single(n => n.Kind == UiKind.Button && n.Text == "Done").OnClick();
        w.Run(Second / 2);
        prefs = Window(windows, alice.Session.Replica, "PreferencesMenu");
        Assert.DoesNotContain(prefs.Content.Walk(), n => n.Key == "modifyPanel");

        Window(windows, alice.Session.Replica, Limits.LobbyUiInterface).Context.Act("ready_toggle");
        w.Run(Second / 2);
        alice.Session.DevCommand("startnow");
        for (int i = 0; i < 20 * Second && In(w, () => GlobalProcs.SSticker.current_state) != Defines.GAME_STATE_PLAYING; i++)
            w.Run(1);
        w.Run(Second);
        Assert.Equal(Defines.GAME_STATE_PLAYING, In(w, () => GlobalProcs.SSticker.current_state));

        // the round dressed her in it, on her head
        var human = Assert.IsType<mob_living_carbon_human>(w.MobOf(alice));
        Assert.IsType<obj_item_clothing_head_beanie>(In(w, () => human.get_item_by_slot(Defines.ITEM_SLOT_HEAD)));

        output.WriteLine(w.Err.ToString());
        Assert.True(runtimes.Count == 0, string.Join("\n\n", runtimes.Take(3)));
    }
}
