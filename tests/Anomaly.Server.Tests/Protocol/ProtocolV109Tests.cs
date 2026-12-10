using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Protocol;

/// <summary>
/// Protocol version 109 (docs/ai/specs/protocol.md section 113): the NamedKeybinding action, a tg keybinding datum pressed or released by its
/// name with the turf under the crosshair or none; the KeyCombo action, a key in tg's form; a window's layout. Bytes, round trips, the rules.
/// </summary>
public class ProtocolV109Tests
{
    private static ActionMessage Named(string name, bool up = false, (int X, int Y, int Z)? turf = null)
        => new(7, ActionKind.NamedKeybinding, 0, ClickButton.None, ClickModifiers.None, name)
        {
            KeyUp = up,
            TargetKind = turf.HasValue ? TargetKind.Turf : TargetKind.None,
            TurfX = turf?.X ?? 0,
            TurfY = turf?.Y ?? 0,
            TurfZ = turf?.Z ?? 0,
        };

    [Fact]
    public void ThePressHasItsBytesAndRoundTripsWithAndWithoutATurf()
    {
        Assert.True(ProtocolVersion.Current >= 109); // version 110 keeps these bytes
        Assert.Equal(32, (int)ActionKind.NamedKeybinding);
        Assert.Equal(ActionKind.KeyCombo, ActionKinds.Last);
        // id 10, seq 7, kind 32, "look up" (length plus one), flags 0
        Assert.Equal(new byte[] { 10, 7, 32, 8, (byte)'l', (byte)'o', (byte)'o', (byte)'k', (byte)' ', (byte)'u', (byte)'p', 0 }, Codec.Encode(Named("look up")));
        Assert.True(Codec.TryDecode(Codec.Encode(Named("look up")), out ActionMessage back, out ProtocolError error), error.ToString());
        Assert.Equal(("look up", false, TargetKind.None), (back.Text, back.KeyUp, back.TargetKind));

        byte[] bytes = Codec.Encode(Named("drop_item_specific", up: true, turf: (12, 40, 2)));
        Assert.True(Codec.TryDecode(bytes, out back, out error), error.ToString());
        Assert.Equal(("drop_item_specific", true, TargetKind.Turf, 12, 40, 2), (back.Text, back.KeyUp, back.TargetKind, back.TurfX, back.TurfY, back.TurfZ));
    }

    [Fact]
    public void TheNameIsAShortWordOfLettersDigitsUnderscoresAndSpacesAndTheTargetATurf()
    {
        Assert.True(KeybindingNames.IsValid("Admin"));
        Assert.True(KeybindingNames.IsValid("target_body_chest"));
        Assert.False(KeybindingNames.IsValid(null));
        Assert.False(KeybindingNames.IsValid(""));
        Assert.False(KeybindingNames.IsValid("look-up"));
        Assert.False(KeybindingNames.IsValid(new string('a', Limits.MaxKeybindingNameBytes + 1)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(Named("look-up")));
        Assert.Throws<ProtocolException>(() => Codec.Encode(Named("look up") with { TargetKind = TargetKind.Entity, Target = 5 }));
        // a release belongs to a keybinding only
        Assert.Throws<ProtocolException>(() => Codec.Encode(new ActionMessage(7, ActionKind.Emote, 0, ClickButton.None, ClickModifiers.None, "wave") { KeyUp = true }));
        byte[] bytes = Codec.Encode(Named("look up"));
        bytes[^1] = 4; // an unknown flag
        Assert.False(Codec.TryDecode(bytes, out ActionMessage _, out _));
        bytes[^1] = 2; // a turf said to follow, and none there
        Assert.False(Codec.TryDecode(bytes, out ActionMessage _, out _));
    }

    [Fact]
    public void AKeyComboHasItsBytesAndIsTgsKeyName()
    {
        Assert.Equal(33, (int)ActionKind.KeyCombo);
        var combo = new ActionMessage(7, ActionKind.KeyCombo, 0, ClickButton.None, ClickModifiers.None, "ShiftF");
        // id 10, seq 7, kind 33, "ShiftF" (length plus one)
        Assert.Equal(new byte[] { 10, 7, 33, 7, (byte)'S', (byte)'h', (byte)'i', (byte)'f', (byte)'t', (byte)'F' }, Codec.Encode(combo));
        Assert.True(Codec.TryDecode(Codec.Encode(combo), out ActionMessage back, out ProtocolError error), error.ToString());
        Assert.Equal(combo, back);
        Assert.True(KeybindingNames.IsValidKeyCombo("CtrlNumpad1"));
        Assert.True(KeybindingNames.IsValidKeyCombo("`"));
        Assert.False(KeybindingNames.IsValidKeyCombo("Shift F"));
        Assert.False(KeybindingNames.IsValidKeyCombo(new string('A', Limits.MaxKeyComboBytes + 1)));
        Assert.Throws<ProtocolException>(() => Codec.Encode(combo with { Text = "Shift F" }));
        Assert.Throws<ProtocolException>(() => Codec.Encode(combo with { KeyUp = true })); // no release
        Assert.Throws<ProtocolException>(() => Codec.Encode(combo with { TargetKind = TargetKind.Turf, TurfX = 1, TurfY = 1, TurfZ = 1 })); // no target
    }

    [Fact]
    public void AWindowUpdateCarriesItsLayoutAfterTheFlags()
    {
        var update = new UiWindowMessage { Kind = UiWindowKind.Update, Window = 3, Interface = "Vending", Title = "", Status = 2, Layout = "list" };
        byte[] bytes = Codec.Encode(update);
        // id, update, window 3, "Vending", "", status 2 (+1), flags 8, "list"
        Assert.Equal(new byte[] { 8, 5, (byte)'l', (byte)'i', (byte)'s', (byte)'t' }, bytes[^6..]);
        Assert.True(Codec.TryDecode(bytes, out UiWindowMessage back, out ProtocolError error), error.ToString());
        Assert.Equal("list", back.Layout);
        Assert.True(Codec.TryDecode(Codec.Encode(new UiWindowMessage { Kind = UiWindowKind.Update, Window = 3, Interface = "Vending", Title = "" }), out back, out error), error.ToString());
        Assert.Null(back.Layout);
        Assert.Throws<ProtocolException>(() => Codec.Encode(new UiWindowMessage { Kind = UiWindowKind.Close, Window = 3, Layout = "grid" }));
    }
}
