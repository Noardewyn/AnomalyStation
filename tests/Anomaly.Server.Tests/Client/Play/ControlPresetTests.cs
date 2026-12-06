using System.Collections.Generic;
using System.Linq;
using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV720, DV721: the control presets. Default is the port's own keys, untouched; Classic TG is loaded by choice.</summary>
public class ControlPresetTests
{
    private static Dictionary<string, string> KeysById(KeyBindings keys) =>
        Enum.GetValues<PlayAction>().ToDictionary(KeyBindings.IdOf, action => string.Join(',', keys.KeysOf(action)));

    [Fact]
    public void ANewPlayerHasTheDefaultKeysAndNoPresetLines()
    {
        var options = new PlayOptions();
        Assert.Equal(ControlPreset.Default, options.ControlPreset);
        Assert.False(options.FreeCursorHold);
        Assert.Equal(KeysById(KeyBindings.Defaults()), KeysById(options.Bindings));
        Assert.Equal(KeysById(KeyBindings.Defaults()), KeysById(KeyBindings.Preset(ControlPreset.Default)));
        Assert.Empty(options.Bindings.KeysOf(PlayAction.Point));
        string text = options.ToText();
        Assert.DoesNotContain("control_preset", text);
        Assert.DoesNotContain("free_cursor", text);
    }

    [Fact]
    public void AProfileSavedBeforeThePresetsKeepsItsKeysAndStaysDefault()
    {
        // such a file has every bind.* line of its time and no preset line; the player's own key is among them
        var before = new PlayOptions();
        before.Bindings.Bind(PlayAction.Rest, "Apostrophe");
        string saved = string.Concat(before.ToText().Split('\n').Where(line => line != "bind.point=").Select(line => line + "\n"));
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(saved, errors);
        Assert.Empty(errors);
        Assert.Equal(ControlPreset.Default, read.ControlPreset);
        Assert.Equal(KeysById(before.Bindings), KeysById(read.Bindings));
        Assert.Equal(before.ToText(), read.ToText());
    }

    // The keys of KeyBindings.Defaults() before the SS14-style defaults, written out for the actions that still exist.
    private const string EarlierKeys =
        "move_forward=W,Up;move_back=S,Down;move_left=A,Left;move_right=D,Right;rest=U;toggle_move_intent=C;toggle_combat_mode=F;"
        + "primary_click=MouseLeft;secondary_click=MouseRight;middle_click=MouseMiddle;drop_item=Q;throw_mode=R;swap_hand=X;"
        + "activate_in_hand=Z;quick_equip=E;hold_throw=;cursor_mode=Tab;examine=V;stop_pulling=Delete;pull=H;resist=B;say=T;radio=Y;"
        + "me=M;ooc=O;pray=P;emote_wheel=J;chat_window=Shift_T;view_pet_commands=Shift;close_windows=Shift_Escape;"
        + "inventory=I;push_to_talk=N;push_to_talk_typing=Alt;move_up_level=Space;move_down_level=Ctrl;"
        + "action_button1=Key1,Kp1;action_button2=Key2,Kp2;action_button3=Key3,Kp3;action_button4=Key4,Kp4;action_button5=Key5,Kp5;"
        + "action_button6=Key6,Kp6;action_button7=Key7,Kp7;action_button8=Key8,Kp8;action_button9=Key9,Kp9;console=Quoteleft;"
        + "options=F10;dev_menu=Backslash;camera_mode=F1;third_person_view=F5;ceiling=F2;names=F3;debug_hud=F4;hide_interface=F6;"
        + "flashlight=L;scoreboard=K;fullscreen=F12";

    [Fact]
    public void ClassicTgIsTheEarlierKeySetAndNoKeyServesTwoActions()
    {
        KeyBindings classic = KeyBindings.ClassicTg();
        Dictionary<string, string> keys = KeysById(classic);
        foreach (string[] pair in EarlierKeys.Split(';').Select(pair => pair.Split('=')))
            Assert.True(pair[1] == keys[pair[0]], $"{pair[0]}: expected '{pair[1]}', got '{keys[pair[0]]}'");
        // the newer actions whose default key an earlier action takes back are left unbound
        foreach (PlayAction freed in new[] { PlayAction.WorldInteract, PlayAction.LanguageMenu, PlayAction.Navigate, PlayAction.ActionsMenu, PlayAction.Hotbar1, PlayAction.Hotbar9, PlayAction.SlotSuitStorage, PlayAction.SlotRightPocket })
            Assert.Empty(classic.KeysOf(freed));
        // the others keep the default: the belt hotbar's cell 0 keeps its key (the slot keys have none on 7 to 0)
        Assert.Equal(new[] { "Key0", "Kp0" }, classic.KeysOf(PlayAction.Hotbar10));
        classic.SlotKeysLive = true;
        Assert.Null(classic.LiveActionOf("Key0"));
        Assert.Equal(new[] { "Alt_E" }, classic.KeysOf(PlayAction.AltInteract));
        Assert.Equal(new[] { "Shift_E" }, classic.KeysOf(PlayAction.QuickEquipBelt));
        Assert.Equal(new[] { "Ctrl_MouseLeft" }, classic.KeysOf(PlayAction.QuickTransfer));
        var seen = new HashSet<string>();
        foreach (PlayAction action in Enum.GetValues<PlayAction>())
            foreach (string key in classic.KeysOf(action))
                Assert.True(seen.Add(key) || KeyBindings.SharesKeys(action, classic.ActionOf(key).Value), key + " is bound twice");
        Assert.Equal(PlayAction.Examine, classic.ActionOfPress("V", shift: false));
        Assert.Equal(PlayAction.PrimaryClick, classic.ActionOfPress("MouseLeft", shift: true)); // Shift held to run still clicks
    }

    // DV722
    [Fact]
    public void PointIsItsOwnKeyAndTakesTheMiddleButtonFromTheSwapOfHandsWhenBoundThere()
    {
        KeyBindings keys = KeyBindings.Defaults();
        Assert.Empty(keys.KeysOf(PlayAction.Point));
        Assert.Equal(PlayAction.MiddleClick, keys.ActionOf("MouseMiddle"));
        Assert.Equal(PlayAction.MiddleClick, keys.Bind(PlayAction.Point, "MouseMiddle"));
        Assert.Equal(PlayAction.Point, keys.ActionOf("MouseMiddle"));
        Assert.Equal(new[] { "X" }, keys.KeysOf(PlayAction.SwapHand));
        Assert.Equal("point", KeyBindings.IdOf(PlayAction.Point));
        var options = new PlayOptions();
        options.Bindings.Bind(PlayAction.Point, "MouseMiddle");
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.Equal(PlayAction.Point, read.Bindings.ActionOf("MouseMiddle"));
        Assert.Empty(read.Bindings.KeysOf(PlayAction.MiddleClick));
    }

    // DV722: the Settings capture's rule (what OptionsPanel asks of a mouse press, not Bind): Point takes the plain middle button, never the left
    // or right one, which are the primary and secondary clicks, nor a modified middle press (Shift with the middle click already points)
    [Fact]
    public void TheCaptureTakesThePlainMiddleButtonForPointAndNoOtherButton()
    {
        Assert.Equal("MouseMiddle", KeyBindings.MouseBindingName(PlayAction.Point, "MouseMiddle", shift: false, ctrl: false));
        Assert.Null(KeyBindings.MouseBindingName(PlayAction.Point, "MouseLeft", shift: false, ctrl: false));
        Assert.Null(KeyBindings.MouseBindingName(PlayAction.Point, "MouseRight", shift: false, ctrl: false));
        Assert.Null(KeyBindings.MouseBindingName(PlayAction.Point, "MouseMiddle", shift: true, ctrl: false));
        Assert.Null(KeyBindings.MouseBindingName(PlayAction.Point, "MouseMiddle", shift: false, ctrl: true));
        Assert.Equal("MouseMiddle", KeyBindings.MouseBindingName(PlayAction.MiddleClick, "MouseMiddle", shift: false, ctrl: false)); // as before
        Assert.Empty(KeyBindings.Defaults().KeysOf(PlayAction.Point)); // still unbound by default
    }

    [Theory]
    [InlineData(ControlPreset.ClassicTg, "classic_tg")]
    public void AChosenPresetLoadsItsKeysAndSurvivesTheFile(ControlPreset preset, string id)
    {
        var options = new PlayOptions();
        options.Bindings.Bind(PlayAction.Say, "Apostrophe"); // loading a preset replaces the player's keys, as "Default keys" does
        options.LoadControlPreset(preset);
        Assert.Equal(KeysById(KeyBindings.Preset(preset)), KeysById(options.Bindings));
        string text = options.ToText();
        Assert.Contains("control_preset=" + id + "\n", text);
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(text, errors);
        Assert.Empty(errors);
        Assert.Equal(preset, read.ControlPreset);
        Assert.Equal(KeysById(options.Bindings), KeysById(read.Bindings));
        Assert.Equal(text, read.ToText());
    }

    [Fact]
    public void ThePlayersOwnChangesOnTopOfAPresetSurviveTheFile()
    {
        var options = new PlayOptions();
        options.LoadControlPreset(ControlPreset.ClassicTg);
        options.Bindings.Bind(PlayAction.Rest, "Apostrophe");
        options.FreeCursorHold = true;
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.Equal(ControlPreset.ClassicTg, read.ControlPreset);
        Assert.Equal(new[] { "Apostrophe" }, read.Bindings.KeysOf(PlayAction.Rest));
        Assert.Equal(new[] { "V" }, read.Bindings.KeysOf(PlayAction.Examine));
        Assert.True(read.FreeCursorHold);
    }

    // DV721
    [Fact]
    public void TheFreeCursorTogglesUnlessThePlayerPicksHold()
    {
        var options = new PlayOptions { FreeCursorHold = true };
        Assert.Contains("free_cursor=hold\n", options.ToText());
        var errors = new List<string>();
        Assert.True(PlayOptions.Parse(options.ToText(), errors).FreeCursorHold);
        Assert.False(PlayOptions.Parse("free_cursor=toggle\n", errors).FreeCursorHold);
        Assert.Empty(errors);
        PlayOptions.Parse("free_cursor=sticky\n", errors);
        Assert.Single(errors);
    }

    // DV724: interact to sit comes with the SS14-style preset and goes with Classic TG; DV723: use in hand stays on with both; a player's own change is kept
    [Fact]
    public void TheFillInsFollowThePresetAndThePlayersOwnChangeIsKept()
    {
        var options = new PlayOptions();
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, options.UseInHandOnSelf);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, options.InteractToSit);
        Assert.DoesNotContain("\nuse_in_hand=", options.ToText());
        Assert.DoesNotContain("interact_to_sit", options.ToText());
        options.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, options.UseInHandOnSelf);
        Assert.False(options.InteractToSit);
        options.InteractToSit = true; // the player's own choice on top of Classic TG
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(ControlPreset.ClassicTg, read.ControlPreset);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, read.UseInHandOnSelf); // not set by hand: on with Classic TG too
        Assert.True(read.InteractToSit);
        read.LoadControlPreset(ControlPreset.Default);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, read.UseInHandOnSelf);
        Assert.True(read.InteractToSit); // set by hand (true): it stays as the player set it
        Assert.False(PlayOptions.Parse("use_in_hand=item\n", errors).UseInHandOnSelf);
        Assert.Empty(errors);
        PlayOptions.Parse("use_in_hand=bite\n", errors);
        Assert.Single(errors);
    }

    // a profile saved before this update reads with every setting it had; only the documented new defaults (the fill-ins) are new
    [Fact]
    public void AnExistingProfileChangesOnlyByTheDocumentedFillInDefault()
    {
        var before = new PlayOptions();
        before.Bindings.Bind(PlayAction.Rest, "Apostrophe");
        before.MouseSensitivity = 0.004f;
        string saved = string.Concat(before.ToText().Split('\n').Where(line => line != "bind.point=").Select(line => line + "\n"));
        PlayOptions read = PlayOptions.Parse(saved);
        Assert.Equal(before.ToText(), read.ToText());
        Assert.Equal(ControlPreset.Default, read.ControlPreset);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, read.UseInHandOnSelf);
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, read.InteractToSit);
        Assert.False(read.FreeCursorHold); // independent of the preset
    }

    // DV724: interact to sit is on with the SS14-style preset, which a new player has, and off with Classic TG; DV723: use in hand is on with both
    [Fact]
    public void TheFillInsAreOnForSs14StyleAndANewPlayerAndUseInHandAlsoForClassicTg()
    {
        Assert.True(PlayOptions.FillInsOf(ControlPreset.Default));
        Assert.False(PlayOptions.FillInsOf(ControlPreset.ClassicTg));
        var player = new PlayOptions();
        Assert.True(player.UseInHandOnSelf && player.InteractToSit);
        player.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.True(player.UseInHandOnSelf);
        Assert.False(player.InteractToSit);
    }

    // DV720: each preset keeps the player's own keys; switching never throws them away
    [Fact]
    public void ARebindOnOnePresetSurvivesASwitchToTheOtherAndBack()
    {
        var options = new PlayOptions();
        options.Bindings.Bind(PlayAction.Point, "MouseMiddle"); // on SS14-style (the default)
        options.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.Equal(KeysById(KeyBindings.ClassicTg()), KeysById(options.Bindings)); // Classic TG's own stock keys the first time
        options.Bindings.Bind(PlayAction.Rest, "Apostrophe"); // on Classic TG
        options.LoadControlPreset(ControlPreset.Default);
        Assert.Equal(new[] { "MouseMiddle" }, options.Bindings.KeysOf(PlayAction.Point));
        Assert.Equal(new[] { "C" }, options.Bindings.KeysOf(PlayAction.Rest)); // Classic TG's rebind stays on Classic TG
        options.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.Equal(new[] { "Apostrophe" }, options.Bindings.KeysOf(PlayAction.Rest));
        Assert.Empty(options.Bindings.KeysOf(PlayAction.Point));
    }

    [Fact]
    public void BothPresetsRebindsSurviveARestartAndDefaultKeysResetsOnlyOne()
    {
        var options = new PlayOptions();
        options.Bindings.Bind(PlayAction.Point, "MouseMiddle");
        options.LoadControlPreset(ControlPreset.ClassicTg);
        options.Bindings.Bind(PlayAction.Rest, "Apostrophe");
        string text = options.ToText();
        Assert.Contains("bind.point=MouseMiddle\n", text); // the default preset's layout: the bind.* lines, as before the presets
        Assert.Contains("classic_tg_bind.rest=Apostrophe\n", text);
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse(text, errors);
        Assert.Empty(errors);
        Assert.Equal(ControlPreset.ClassicTg, read.ControlPreset);
        Assert.Equal(new[] { "Apostrophe" }, read.Bindings.KeysOf(PlayAction.Rest));
        read.Bindings = KeyBindings.Preset(read.ControlPreset); // "Default keys", on Classic TG
        Assert.Equal(new[] { "U" }, read.Bindings.KeysOf(PlayAction.Rest));
        read.LoadControlPreset(ControlPreset.Default);
        Assert.Equal(new[] { "MouseMiddle" }, read.Bindings.KeysOf(PlayAction.Point)); // the other preset untouched
        Assert.Equal(text.Replace("classic_tg_bind.rest=Apostrophe", "classic_tg_bind.rest=U").Replace("control_preset=classic_tg\n", ""), read.ToText());
    }

    // DV723, DV724: a switch set by hand stays as the player set it across preset changes; one not touched follows the preset
    [Fact]
    public void ASwitchSetByHandStaysAcrossPresetChanges()
    {
        var options = new PlayOptions();
        options.UseInHandOnSelf = false; // by hand, on SS14-style
        options.LoadControlPreset(ControlPreset.ClassicTg);
        Assert.False(options.UseInHandOnSelf);
        Assert.False(options.InteractToSit); // follows Classic TG
        options.LoadControlPreset(ControlPreset.Default);
        Assert.False(options.UseInHandOnSelf); // still the player's
        Assert.Equal(PlayOptions.Ss14FillInsByDefault, options.InteractToSit); // follows SS14-style again
        PlayOptions read = PlayOptions.Parse(options.ToText());
        Assert.False(read.UseInHandOnSelf);
        read.LoadControlPreset(ControlPreset.ClassicTg);
        read.LoadControlPreset(ControlPreset.Default);
        Assert.False(read.UseInHandOnSelf); // the hand-set value came back from the file as the player's
    }

    [Fact]
    public void AnUnknownPresetIsAnErrorAndLeavesTheKeysAlone()
    {
        var errors = new List<string>();
        PlayOptions read = PlayOptions.Parse("bind.rest=Apostrophe\ncontrol_preset=goon\n", errors);
        Assert.Single(errors);
        Assert.Equal(ControlPreset.Default, read.ControlPreset);
        Assert.Equal(new[] { "Apostrophe" }, read.Bindings.KeysOf(PlayAction.Rest));
    }
}
