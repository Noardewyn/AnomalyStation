using Anomaly.Client.Shared;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.Integration;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 6, slice E, through a real server: the human HUD draws tg's crafting and language buttons under Tab only and its navigate
/// button never, and the G, L and M keys send the click of the button's screen entry (<see cref="LiveHud.ButtonEntry"/>; the scene sends a left
/// click on it, as for tg's action buttons). The crafting click opens tg's crafting window, the language click tg's language menu; the navigate
/// click runs tg's Navigate verb (with no destination on this map, its "no navigation signals!" and no window). tg's rest button stands in the bottom-right group and its click rests.
/// </summary>
public class HudButtonKeysTests
{
    private const int Second = 20;

    private static bool WindowOpen(RealHeadlessWorld.Player p, string @interface) => p.Session.Replica.UiWindows.Values.Any(v => v.Interface == @interface);

    [Fact]
    public void The_menu_keys_click_tgs_buttons_the_hud_draws_under_tab()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5895, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(2 * Second);
        int runtimes = w.World.RuntimeErrorCount;
        ReplicaWorld replica = alice.Session.Replica;
        // the human HUD: its inventory toggle on the screen, so the buttons are hidden (LiveHud.Placed)
        Assert.Contains(replica.Screen.Values, e => LiveHud.RoleOf(replica, e) == LiveHudRole.InventoryToggle);
        foreach ((PlayAction key, string @interface) in new[] { (PlayAction.CraftingMenu, "PersonalCrafting"), (PlayAction.LanguageMenu, "LanguageMenu") })
        {
            long entry = LiveHud.ButtonEntry(replica, key);
            Assert.True(entry != 0, $"{key}: the server sends tg's button");
            LiveHudRole placed = LiveHud.Placed(LiveHud.RoleOf(replica, replica.Screen[entry]), humanHud: true, vitals: true);
            Assert.True(LiveHud.Shown(placed, cursorMode: true) && !LiveHud.Shown(placed, cursorMode: false) && LiveHud.InCorner(placed), $"{key}: {placed}");
            Assert.False(WindowOpen(alice, @interface));
            Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, entry, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.True(WindowOpen(alice, @interface), $"{key}: tg's {@interface} window");
        }
        // tg's navigate button (human.dm:9): sent, never drawn on the human HUD; M clicks it and the Navigate verb runs
        long navigate = LiveHud.ButtonEntry(replica, PlayAction.Navigate);
        Assert.True(navigate != 0, "the server sends tg's navigate button");
        Assert.Equal(LiveHudRole.Hidden, LiveHud.Placed(LiveHud.RoleOf(replica, replica.Screen[navigate]), humanHud: true, vitals: true));
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, navigate, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.False(WindowOpen(alice, "ListInputWindow"));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_rest_and_resist_buttons_are_drawn_and_a_click_on_rest_lies_down()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5895, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(2 * Second);
        int runtimes = w.World.RuntimeErrorCount;
        ReplicaWorld replica = alice.Session.Replica;
        ScreenEntry Of(LiveHudRole role) => replica.Screen.Values.Single(e => LiveHud.RoleOf(replica, e) == role);
        string State(ScreenEntry e) => replica.TryGetAppearance(replica.Screen[e.Id].Appearance, out AppearanceEntry a) ? replica.ResolveString(a.IconState) : null;
        foreach (LiveHudRole role in new[] { LiveHudRole.Resist, LiveHudRole.Rest })
        {
            LiveHudRole placed = LiveHud.Placed(LiveHud.RoleOf(replica, Of(role)), humanHud: true, vitals: true);
            Assert.True(LiveHud.Shown(placed, cursorMode: false) && LiveHud.InCorner(placed), $"{role}: {placed}");
        }
        ScreenEntry rest = Of(LiveHudRole.Rest);
        Assert.Equal("act_rest", State(rest));
        Assert.True(alice.Session.Click(new ClickTarget(TargetKind.Screen, rest.Id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        Assert.Equal("act_rest_on", State(rest)); // tg's rest button shows the own body resting
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
