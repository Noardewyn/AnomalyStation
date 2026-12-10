using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// D430, DV1321: tg's keybinding datums the client has no action of its own for are bindable actions of the Controls page: unbound in the default and
/// SS14 presets, on tg's keys in Classic TG (but the number row, Q and the console's key), saved by name, and an older file's Classic TG layout gives
/// them the tg keys no other action holds there.
/// </summary>
public class TgKeybindingKeysTests
{
    private static PlayAction Of(string name) => TgKeybindings.All.Single(kb => kb.Name == name).Action;

    [Fact]
    public void ClassicTgPutsTheDatumsOnTgsKeysAndTheOtherPresetsOnNone()
    {
        KeyBindings classic = KeyBindings.ClassicTg();
        Assert.Equal(new[] { "L" }, classic.KeysOf(Of("look up")));
        Assert.Equal(new[] { "Kp8" }, classic.KeysOf(Of("target_head_cycle")));
        Assert.Equal(new[] { "Alt" }, classic.KeysOf(Of("block_movement")));
        Assert.Equal(new[] { "F3" }, classic.KeysOf(Of("Admin")));
        Assert.Equal(new[] { "Ctrl_F8" }, classic.KeysOf(Of("stealth_mode")));
        Assert.Equal(Of("target_right_leg"), classic.ActionOfPress("Kp1", shift: false));
        Assert.Equal(Of("drop_item_specific"), classic.ActionOfPress("X", shift: false, ctrl: true));
        // the port's own keys on tg's keys give way; the number row, Q and ` stay the belt bar's, the drop key's and the console's
        Assert.Empty(classic.KeysOf(PlayAction.Flashlight));
        Assert.Empty(classic.KeysOf(PlayAction.Names));
        Assert.Equal(new[] { "Key1" }, classic.KeysOf(PlayAction.Hotbar1));
        Assert.Empty(classic.KeysOf(Of("module_one")));
        Assert.Empty(classic.KeysOf(Of("disable_combat_mode")));
        Assert.Equal(PlayAction.DropItem, classic.ActionOf("Q"));
        Assert.Equal(PlayAction.Console, classic.ActionOf("Quoteleft"));
        var seen = new Dictionary<string, PlayAction>();
        foreach (PlayAction action in KeyBindings.AllActions)
            foreach (string key in classic.KeysOf(action))
                Assert.True(seen.TryAdd(key, action) || KeyBindings.SharesKeys(seen[key], action), key + " is bound twice");
        foreach (KeyBindings other in new[] { KeyBindings.Defaults(), KeyBindings.Ss14() })
            Assert.All(TgKeybindings.All, kb => Assert.Empty(other.KeysOf(kb.Action)));
        Assert.All(TgKeybindings.All.Where(kb => kb.Category == TgKeybindings.EmoteCategory), kb => Assert.Empty(classic.KeysOf(kb.Action)));
    }

    [Fact]
    public void ADatumIsSavedByItsNameAndTitledByTgsFullName()
    {
        Assert.Equal("tg_look_up", KeyBindings.IdOf(Of("look up")));
        Assert.Equal(Of("look up"), KeyBindings.ActionOfId("tg_look_up"));
        Assert.Equal("Target: Cycle head", KeyBindings.TitleOf(Of("target_head_cycle")));
        Assert.Equal("Wave", KeyBindings.TitleOf(Of("wave")));
        Assert.Null(TgKeybindings.Of(PlayAction.Rest));
        Assert.Equal(TgKeybindings.All.Count, TgKeybindings.All.Select(kb => KeyBindings.IdOf(kb.Action)).Distinct().Count());

        var options = new PlayOptions();
        Assert.Equal(new[] { PlayAction.Say }, options.Bindings.Bind(Of("wave"), "T"));
        PlayOptions read = PlayOptions.Parse(options.ToText(), new List<string>());
        Assert.Equal(Of("wave"), read.Bindings.ActionOf("T"));
        Assert.Contains("bind.tg_wave=T\n", options.ToText());
    }

    [Fact]
    public void AnOlderClassicTgLayoutGivesTheDatumsTheTgKeysNoActionHoldsThere()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("options_version=9\ncontrol_preset=classic_tg\nclassic_tg_bind.names=F3\nclassic_tg_bind.hotbar8=Kp8\n", errors);
        Assert.Empty(errors);
        Assert.Equal(PlayAction.Names, options.Bindings.ActionOf("F3"));
        Assert.Empty(options.Bindings.KeysOf(Of("Admin")));
        Assert.Empty(options.Bindings.KeysOf(Of("target_head_cycle")));
        Assert.Equal(new[] { "L" }, options.Bindings.KeysOf(Of("look up")));
        Assert.Equal(PlayOptions.FileVersion, options.ReadVersion);
    }
}
