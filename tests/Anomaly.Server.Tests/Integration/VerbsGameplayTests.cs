using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's verbs through the real server, sent as the client sends them: Bob flips the cap in his hand from the inventory wheel (the
/// object verb Flip cap, soft_caps.dm:24) and again as a typed command, and renames the photo in his other hand from the wheel (Rename
/// photo, photo.dm:115) through its text prompt. At the round's end the report opens in tg's "roundend" window; closed, it opens again
/// from the Show roundend report action button, and in the next round from the Your Last Round verb of the stat panel's OOC tab.
/// </summary>
public class VerbsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void RunUntil(RealHeadlessWorld w, Func<bool> until, int maxTicks, string what)
    {
        for (int i = 0; i < maxTicks && !until(); i++)
            w.Run(1);
        Assert.True(until(), what);
    }

    // the inventory wheel's entries on a held item: the hover the scene sends and the server's answer (InventoryWheelGameplayTests)
    private static List<RadialEntry> Wheel(RealHeadlessWorld w, RealHeadlessWorld.Player p, obj_item item, bool activeHand)
    {
        ClickTarget target = InventoryRules.MenuTarget(item.dm_id);
        var answers = new List<ContextHintsMessage>();
        p.Client.ContextHintsReceived += answers.Add;
        p.Session.Rehover();
        Assert.True(p.Session.Hover(target, w.Now));
        w.Run(Second);
        p.Client.ContextHintsReceived -= answers.Add;
        ContextHintsMessage hints = answers.LastOrDefault(h => KeyChips.AnswerFor(h, target) != null);
        Assert.True(hints != null, "no hints for " + item.name);
        List<RadialEntry> entries = InventoryRules.MenuEntries(hints, activeHand);
        p.Session.Hover(ClickTarget.None, w.Now + 1);
        w.Run(Second);
        return entries;
    }

    private static void PickOnWheel(RealHeadlessWorld w, RealHeadlessWorld.Player p, obj_item item, bool activeHand, string label)
    {
        List<RadialEntry> wheel = Wheel(w, p, item, activeHand);
        RadialEntry entry = Assert.Single(wheel, e => e.Label == label);
        Assert.Equal(RadialKind.Extra, entry.Kind);
        Assert.True(p.Session.ContextPick(InventoryRules.MenuTarget(item.dm_id), entry.Label));
        w.Run(Second);
    }

    // the player's report window: tg's "roundend" browser window, 800 wide (roundend.dm:422)
    private static UiWindowState ReportWindow(RealHeadlessWorld.Player p) =>
        p.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == Limits.BrowseUiInterface && v.Merged.Get("width")?.Number == 800);

    private static string Html(UiWindowState window) => string.Concat(window.Merged.Get("html").Items.Select(i => i.Text));

    [Fact]
    public void A_player_flips_a_cap_and_renames_a_photo_from_the_wheel_and_the_command_line()
    {
        var config = new ServerConfig { Seed = 19078, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19078, TimeoutSteps = 4000 }, config, strict: false);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        (obj_item_clothing_head_soft cap, obj_item_photo photo) = In(w, () =>
        {
            foreach (obj_item held in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (held != null)
                    qdel(held);
            var soft = Dm.@new<obj_item_clothing_head_soft>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(soft))));
            var picture = Dm.@new<obj_item_photo>(get_turf(body));
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_inactive_hand(picture))));
            return (soft, picture);
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        string plain = In(w, () => cap.icon_state);

        // Flip cap on the wheel of the cap in his hand: the verb runs through SSverbs, the cap's sprite turns
        PickOnWheel(w, bob, cap, activeHand: true, "Flip cap");
        Assert.True(In(w, () => Dm.truthy(cap.flipped)));
        Assert.Equal(plain + "_flipped", In(w, () => cap.icon_state));
        // the same verb typed as a command (BYOND's name with dashes) flips it back
        bob.Session.RunVerb("flip-cap");
        w.Run(Second);
        Assert.False(In(w, () => Dm.truthy(cap.flipped)));
        Assert.Equal(plain, In(w, () => cap.icon_state));

        // Rename photo on the wheel of the photo in his other hand: tg's text prompt, the answer names the photo
        PickOnWheel(w, bob, photo, activeHand: false, "Rename photo");
        UiWindowState prompt = bob.Session.Replica.UiWindows.Values.SingleOrDefault(v => v.Interface == "TextInputModal");
        Assert.True(prompt != null, "no text prompt: " + string.Join(", ", bob.Session.Replica.UiWindows.Values.Select(v => v.Interface)));
        Assert.True(bob.Session.UiAct(prompt.Window, "submit", UiValue.ObjectOf(("entry", UiValue.Of("Holiday")))));
        w.Run(Second);
        Assert.Equal("photo- 'Holiday'", In(w, () => photo.name));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void The_round_end_report_reopens_from_its_button_and_from_Your_Last_Round_in_the_next_round()
    {
        var config = new ServerConfig { Seed = 19079, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19079, TimeoutSteps = 6000 }, config, strict: false);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var chat = new List<string>();
        bob.Client.ServerTextReceived += t => chat.Add(t.Html ?? "");
        w.Run(Second);

        // the round ends: tg's ticker shows each player the report in its window and gives the button
        In(w, () => SSticker.force_ending = Dm.TRUE);
        RunUntil(w, () => In(w, () => Dm.num(SSticker.current_state)) == GAME_STATE_FINISHED, 20 * Second, "the round ends");
        RunUntil(w, () => ReportWindow(bob) != null, 10 * Second, "the report window opens");
        string report = Html(ReportWindow(bob));
        Assert.Contains("The round has ended.", string.Concat(chat), StringComparison.Ordinal);
        Assert.Contains(chat, t => t.Contains("Show roundend report again", StringComparison.Ordinal));

        // closed, it opens again from the action button
        Assert.True(bob.Session.UiClose(ReportWindow(bob).Window));
        w.Run(Second);
        Assert.Null(ReportWindow(bob));
        ActionButtonState button = Assert.Single(bob.Session.Replica.Actions.Buttons, b => b.Name == "Show roundend report");
        Assert.True(bob.Session.Click(new ClickTarget(TargetKind.Screen, button.Button, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Equal(report, Html(Assert.IsType<UiWindowState>(ReportWindow(bob))));

        // the next round: the player's last report is kept, client/New gives him the verbs, the OOC tab lists them
        bob.Session.DevCommand("reboot now");
        RunUntil(w, () => w.Host.Restarts == 1, 10 * Second, "a new round");
        RunUntil(w, () => bob.Client.Phase == FeedPhase.Playing && w.MobOf(bob) != null, 2000, "Bob plays the next round");
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        Assert.Null(ReportWindow(bob));
        Assert.True(bob.Session.UiAct(Limits.StatPanelUiWindow, "Set-Tab", UiValue.ObjectOf(("tab", UiValue.Of("Status")))));
        Assert.True(bob.Session.UiAct(Limits.StatPanelUiWindow, "Update-Verbs"));
        w.Run(2 * Second);
        List<string> verbs = bob.Session.Replica.UiWindows[Limits.StatPanelUiWindow].Merged.Get("verbs").Items
            .Select(r => string.Join("|", r.Items.Select(i => i.Text ?? ""))).ToList();
        Assert.Contains("OOC|Your Last Round", verbs);
        Assert.Contains("OOC|Server's Last Round", verbs);

        // the verb's button on the OOC tab sends its name with dashes for spaces
        bob.Session.RunVerb("Your-Last-Round");
        w.Run(Second);
        Assert.Equal(report, Html(Assert.IsType<UiWindowState>(ReportWindow(bob))));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
