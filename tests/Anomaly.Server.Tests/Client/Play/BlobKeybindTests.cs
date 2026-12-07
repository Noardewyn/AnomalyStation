using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// DV918: the blob overmind's keys. Their defaults and group, the clash rule (a blob key shares its key with what only a body does, and clashes with
/// anything the overmind still uses or with another blob key), whose action a press is for the overmind and for anyone else, and the HUD button
/// each one presses.
/// </summary>
public class BlobKeybindTests
{
    private static readonly (PlayAction Action, string Key, string Title, string State)[] Layout =
    {
        // 1 to 6 along the HUD's bottom row from the left (tg's screen_locs CENTER-3 to CENTER+2)
        (PlayAction.BlobBlobbernaut, "Key1", "Blobbernaut", "ui_blobbernaut"),
        (PlayAction.BlobResource, "Key2", "Resource blob", "ui_resource"),
        (PlayAction.BlobFactory, "Key3", "Factory blob", "ui_factory"),
        (PlayAction.BlobNode, "Key4", "Node blob", "ui_node"),
        (PlayAction.BlobReadaptStrain, "Key5", "Readapt strain", "ui_chemswap"),
        (PlayAction.BlobRelocateCore, "Key6", "Relocate core", "ui_swap"),
        (PlayAction.BlobJumpToCore, "Q", "Jump to core", "ui_tocore"),
        (PlayAction.BlobJumpToNode, "E", "Jump to node", "ui_tonode"),
        (PlayAction.BlobPlaceCore, "R", "Place blob core", "ui_tocore"),
        (PlayAction.BlobHelp, "H", "Blob help (the blob's information window)", "round_end"),
    };

    [Fact]
    public void TheBlobKeysAreTheirOwnGroupOnOneToSixQERAndH()
    {
        KeyBindings keys = KeyBindings.Defaults();
        foreach ((PlayAction action, string key, string title, _) in Layout)
        {
            Assert.Equal(new[] { key }, keys.KeysOf(action));
            Assert.Equal(title, KeyBindings.TitleOf(action));
            Assert.True(KeyBindings.IsBlob(action), action.ToString());
            Assert.StartsWith("blob_", KeyBindings.IdOf(action), StringComparison.Ordinal);
        }
        // the group is these ten, together at the end of the list the Keybindings page shows
        PlayAction[] group = Enum.GetValues<PlayAction>().Where(KeyBindings.IsBlob).ToArray();
        Assert.Equal(Layout.Select(row => row.Action), group);
        Assert.Equal(Enum.GetValues<PlayAction>().TakeLast(group.Length), group);
        // the body's keys on the same keys keep them
        Assert.Equal(new[] { "Q" }, keys.KeysOf(PlayAction.DropItem));
        Assert.Equal(new[] { "E" }, keys.KeysOf(PlayAction.WorldInteract));
        Assert.Equal(new[] { "R" }, keys.KeysOf(PlayAction.QuickEquip));
        Assert.Equal(new[] { "H", "Delete" }, keys.KeysOf(PlayAction.StopPulling));
        Assert.Equal(new[] { "Key1", "Kp1" }, keys.KeysOf(PlayAction.Hotbar1));
        // and a saved file without the blob lines (one from before them) gets the defaults
        PlayOptions read = PlayOptions.Parse(string.Concat(new PlayOptions().ToText().Split('\n').Where(l => !l.StartsWith("bind.blob_", StringComparison.Ordinal)).Select(l => l + "\n")));
        foreach ((PlayAction action, string key, _, _) in Layout)
            Assert.Equal(new[] { key }, read.Bindings.KeysOf(action));
        Assert.Equal(new[] { "Q" }, read.Bindings.KeysOf(PlayAction.DropItem));
        // a file of today's version with a blob key cleared keeps it cleared (the upgrade is for files from before the blob keys only)
        var errors = new List<string>();
        PlayOptions cleared = PlayOptions.Parse("options_version=" + PlayOptions.FileVersion + "\nbind.blob_node=\n", errors);
        Assert.Empty(errors);
        Assert.Empty(cleared.Bindings.KeysOf(PlayAction.BlobNode));
        Assert.Equal(new[] { "Key3" }, cleared.Bindings.KeysOf(PlayAction.BlobFactory));
        Assert.Contains("bind.blob_node=\n", cleared.ToText());
        Assert.Empty(PlayOptions.Parse(cleared.ToText()).Bindings.KeysOf(PlayAction.BlobNode));
        // a file of version 7 (before them) with a live key on a blob default: that blob key stays without it, the others get theirs
        PlayOptions seven = PlayOptions.Parse("options_version=7\nbind.say=Key3\n", errors);
        Assert.Empty(seven.Bindings.KeysOf(PlayAction.BlobFactory));
        Assert.Equal(new[] { "Key1" }, seven.Bindings.KeysOf(PlayAction.BlobBlobbernaut));
    }

    [Fact]
    public void TheHelpKeysCapSitsInTheTopRightCornerOfTheActionButton()
    {
        var cell = new HudRect(100f, 200f, 64f, 64f);
        HudRect left = LiveHud.CellCap(cell, 2f, 20f), right = LiveHud.RightCap(cell, 2f, 20f);
        Assert.True(left.Width > 0f);
        Assert.Equal((left.Width, left.Height, left.Top), (right.Width, right.Height, right.Top));
        Assert.Equal(left.Left - cell.Left, cell.Right - right.Right, 3); // the same inset from the other side
        Assert.True(right.Left >= left.Right, "clear of the slot's own key in the top left");
    }

    [Fact]
    public void ABlobKeySharesOnlyWithWhatABodyDoes()
    {
        // the overmind has no hands, items, slots, belt bar, pulling, rest or combat mode: those keys share
        foreach (PlayAction body in new[] { PlayAction.DropItem, PlayAction.WorldInteract, PlayAction.QuickEquip, PlayAction.StopPulling, PlayAction.Hotbar1, PlayAction.Hotbar10,
            PlayAction.SlotSuitStorage, PlayAction.SlotRightPocket })
            Assert.True(KeyBindings.SharesKeys(PlayAction.BlobNode, body) && KeyBindings.SharesKeys(body, PlayAction.BlobHelp), body.ToString());
        // what stays live for the overmind does not: moving, the clicks, cursor mode, speech, the function keys, the action buttons, another blob key
        foreach (PlayAction live in new[] { PlayAction.MoveForward, PlayAction.PrimaryClick, PlayAction.Pull, PlayAction.AltInteract, PlayAction.CursorMode, PlayAction.Say,
            PlayAction.Options, PlayAction.CameraMode, PlayAction.ActionButton1, PlayAction.BlobFactory })
            Assert.False(KeyBindings.SharesKeys(PlayAction.BlobNode, live) || KeyBindings.SharesKeys(live, PlayAction.BlobNode), live.ToString());
        // two body keys still clash with each other
        Assert.False(KeyBindings.SharesKeys(PlayAction.DropItem, PlayAction.Hotbar1));
    }

    [Fact]
    public void TheDefaultsShareKeysOnlyWhereTheRuleAllows()
    {
        KeyBindings keys = KeyBindings.Defaults();
        PlayAction[] all = Enum.GetValues<PlayAction>();
        foreach (PlayAction a in all)
            foreach (PlayAction b in all.Where(b => b > a))
                foreach (string key in keys.KeysOf(a).Intersect(keys.KeysOf(b)))
                    Assert.True(KeyBindings.SharesKeys(a, b), $"{key}: {a} and {b}");
    }

    [Fact]
    public void BindingABlobKeyFlagsOnlyARealClash()
    {
        // onto a body key: nothing is unbound, both keep it
        KeyBindings keys = KeyBindings.Defaults();
        Assert.Empty(keys.Bind(PlayAction.BlobNode, "Z"));
        Assert.Equal(new[] { "Z" }, keys.KeysOf(PlayAction.ActivateInHand));
        Assert.Equal(new[] { "Z" }, keys.KeysOf(PlayAction.BlobNode));
        // a body key onto a blob key: the same
        Assert.Equal(new[] { PlayAction.Hotbar2, PlayAction.SlotId }, keys.Bind(PlayAction.DropItem, "Key2")); // the belt bar's and the ID slot's, body keys, are unbound as before
        Assert.Equal(new[] { "Key2" }, keys.KeysOf(PlayAction.BlobResource));
        // onto a key the overmind uses: that action loses it (the page says so)
        keys = KeyBindings.Defaults();
        Assert.Equal(new[] { PlayAction.Say }, keys.Bind(PlayAction.BlobNode, "T"));
        Assert.Empty(keys.KeysOf(PlayAction.Say));
        Assert.Equal(new[] { PlayAction.CursorMode }, keys.Bind(PlayAction.BlobHelp, "Tab"));
        Assert.Equal(new[] { "H", "Delete" }, keys.KeysOf(PlayAction.StopPulling)); // the old key's body action keeps it
        // onto another blob key: that one loses it
        keys = KeyBindings.Defaults();
        Assert.Equal(new[] { PlayAction.BlobFactory }, keys.Bind(PlayAction.BlobNode, "Key3"));
        Assert.Empty(keys.KeysOf(PlayAction.BlobFactory));
        // a live key onto a blob key takes it from the blob key and the body's key alike, and says so of both
        keys = KeyBindings.Defaults();
        IReadOnlyList<PlayAction> lost = keys.Bind(PlayAction.Say, "Q");
        Assert.Equal(new[] { PlayAction.DropItem, PlayAction.BlobJumpToCore }, lost);
        Assert.Empty(keys.KeysOf(PlayAction.BlobJumpToCore));
        Assert.Empty(keys.KeysOf(PlayAction.DropItem));
        Assert.Equal("Q now does 'Say'; 'Put the item in hand down at the crosshair' and 'Jump to core' are unbound.", KeyBindings.BoundMessage("Q", PlayAction.Say, lost));
        Assert.Equal("Q now does 'Say'; 'Say', 'Put the item in hand down at the crosshair' and 'Jump to core' are unbound.",
            KeyBindings.BoundMessage("Q", PlayAction.Say, new[] { PlayAction.Say, PlayAction.DropItem, PlayAction.BlobJumpToCore }));
        // the same on E, H and 1 (Classic TG's first action button takes 1 from the belt bar and the blobbernaut key)
        foreach ((string key, PlayAction[] body, PlayAction blob) in new[] { ("E", new[] { PlayAction.WorldInteract }, PlayAction.BlobJumpToNode),
            ("H", new[] { PlayAction.StopPulling }, PlayAction.BlobHelp), ("Key1", new[] { PlayAction.Hotbar1, PlayAction.SlotSuitStorage }, PlayAction.BlobBlobbernaut) })
        {
            keys = KeyBindings.Defaults();
            Assert.Equal(body.Append(blob), keys.Bind(PlayAction.ActionButton1, key));
            foreach (PlayAction lostBody in body)
                Assert.DoesNotContain(key, keys.KeysOf(lostBody));
            Assert.DoesNotContain(key, keys.KeysOf(blob));
        }
        Assert.Equal("Z bound.", KeyBindings.BoundMessage("Z", PlayAction.Say, Array.Empty<PlayAction>()));
        Assert.Equal("T now does 'Node blob'; 'Say' is unbound.", KeyBindings.BoundMessage("T", PlayAction.BlobNode, new[] { PlayAction.Say }));
        // and a saved file's line does the same through Claim, keeping a shared key
        var options = new PlayOptions();
        options.Bindings.Bind(PlayAction.BlobJumpToNode, "Key9");
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.Equal(new[] { "Key9" }, read.Bindings.KeysOf(PlayAction.BlobJumpToNode));
        Assert.Equal(new[] { "Key9", "Kp9" }, read.Bindings.KeysOf(PlayAction.Hotbar9));
        // Classic TG puts the action buttons (the overmind has one) on the digits and pull (a Ctrl click, the overmind's strong blob) on H: those
        // keys are live for the overmind, so the blob keys there lose them; drop, quick equip and throw share Q, E and R
        KeyBindings classic = KeyBindings.ClassicTg();
        for (PlayAction blob = PlayAction.BlobBlobbernaut; blob <= PlayAction.BlobRelocateCore; blob++)
            Assert.Empty(classic.KeysOf(blob));
        Assert.Empty(classic.KeysOf(PlayAction.BlobHelp));
        Assert.Equal(new[] { "Q" }, classic.KeysOf(PlayAction.BlobJumpToCore));
        Assert.Equal(new[] { "E" }, classic.KeysOf(PlayAction.BlobJumpToNode));
        Assert.Equal(new[] { "R" }, classic.KeysOf(PlayAction.BlobPlaceCore));
    }

    [Fact]
    public void AKeyIsTheBlobsOnlyForTheOvermindAndComesFirstThere()
    {
        KeyBindings keys = KeyBindings.Defaults();
        foreach ((PlayAction action, string key, _, _) in Layout)
        {
            Assert.Equal(action, keys.ActionOf(key, overmind: true));
            Assert.Equal(action, keys.MatchPress(key, shift: false, overmind: true).Action);
            Assert.False(KeyBindings.IsBlob(keys.ActionOf(key) ?? PlayAction.MoveForward), key + " does nothing of the blob's for another mob");
        }
        Assert.Equal(PlayAction.DropItem, keys.ActionOfPress("Q", shift: false));
        Assert.Equal(PlayAction.WorldInteract, keys.ActionOf("E"));
        Assert.Equal(PlayAction.Hotbar1, keys.MatchPress("Key1", shift: false).Action);
        // the overmind's other keys are as before: moving, Shift and a digit, Ctrl+Q, the keypad
        Assert.Equal(PlayAction.MoveForward, keys.ActionOf("W", overmind: true));
        Assert.Equal(PlayAction.ActionButton1, keys.MatchPress("Key1", shift: true, overmind: true).Action);
        Assert.Equal(PlayAction.ThrowMode, keys.MatchPress("Q", shift: false, ctrl: true, overmind: true).Action);
        Assert.Equal(PlayAction.Hotbar1, keys.ActionOf("Kp1", overmind: true));
        // on a slot keys server the digits are the bottom slots' for another mob, and still the blob's for the overmind
        keys.SlotKeysLive = true;
        Assert.Equal(PlayAction.SlotSuitStorage, keys.MatchPress("Key1", shift: false).Action);
        Assert.Equal(PlayAction.BlobBlobbernaut, keys.MatchPress("Key1", shift: false, overmind: true).Action);
        Assert.Equal(PlayAction.SlotSuitStorage, keys.MatchPress("Kp1", shift: false, overmind: true).Action);
        keys.SlotKeysLive = false;
        // an unbound blob key leaves its key to the body's action, for the overmind too
        keys.Set(PlayAction.BlobJumpToCore);
        Assert.Equal(PlayAction.DropItem, keys.ActionOf("Q", overmind: true));
    }

    [Fact]
    public void EachBlobKeyPressesTgsHudButton()
    {
        foreach ((PlayAction action, _, _, string state) in Layout)
        {
            (string Icon, string State)? button = LiveHud.BlobButtonOf(action);
            Assert.NotNull(button);
            Assert.Equal(state, button.Value.State);
            Assert.Equal(action == PlayAction.BlobHelp ? "icons/hud/actions.dmi" : "icons/hud/blob.dmi", button.Value.Icon);
        }
        Assert.Null(LiveHud.BlobButtonOf(PlayAction.DropItem));
        Assert.Null(LiveHud.BlobButtonOf(PlayAction.CraftingMenu));
    }
}
