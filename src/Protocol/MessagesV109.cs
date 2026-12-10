namespace Anomaly.Protocol;

// Version 109 (docs/ai/specs/protocol.md section 113): tg's keybinding datums pressed by name.
// - ActionKind.NamedKeybinding (client to server, Control): a datum of tg's GLOB.keybindings_by_name pressed or released, for the datums the
//   client has no action of its own for (the target keys, look up and down, the admin, robot and AI keys, the emotes...), with the turf under
//   the crosshair as tg's keyDown target when there is one.
// - ActionKind.KeyCombo (client to server, Control): a key pressed with its modifiers in tg's form ("ShiftF"), for the action buttons bound to a
//   key through tg's key-combo window (tgui_input_keycombo).
// - UiWindowMessage.Layout: tg's config.interface.layout, the window's grid or list layout preference ("grid", "list").

/// <summary>Version 109: the names an <see cref="ActionKind.NamedKeybinding"/> may carry.</summary>
public static class KeybindingNames
{
    /// <summary>A tg keybinding name: 1 to <see cref="Limits.MaxKeybindingNameBytes"/> ASCII letters, digits, underscores and spaces (tg's names are
    /// such words: "target_head", "look up", "Admin", an emote's key); the server's <c>GLOB.keybindings_by_name</c> answers an unknown one with nothing.</summary>
    public static bool IsValid(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > Limits.MaxKeybindingNameBytes)
            return false;
        foreach (char c in name)
        {
            if (c is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_' or ' '))
                return false;
        }
        return true;
    }

    /// <summary>A key in tg's <c>full_key</c> form: 1 to <see cref="Limits.MaxKeyComboBytes"/> ASCII letters, digits and the punctuation keys BYOND
    /// names by their character (tg's key names, "Numpad1", "North", "`", with "Alt", "Ctrl" and "Shift" before them; tg kicks a client whose key is
    /// longer, <c>MAX_KEYPRESS_COMMANDLENGTH</c>).</summary>
    public static bool IsValidKeyCombo(string combo)
    {
        if (string.IsNullOrEmpty(combo) || combo.Length > Limits.MaxKeyComboBytes)
            return false;
        foreach (char c in combo)
        {
            if (c is not ((>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-' or '=' or '[' or ']' or ';' or '\'' or ',' or '.' or '/' or '\\' or '`'))
                return false;
        }
        return true;
    }
}
