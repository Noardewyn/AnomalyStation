using System.Collections.Generic;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/KeyComboModal.tsx, the window of tgui_input_keycombo
// (code/modules/tgui_input/keycombo.dm), which an alt-click on an action button opens to bind a key to it. The window waits for a key
// (the game hands it the keys while OnKeyCombo is set) and shows it in tg's form, "ShiftF"; Enter submits it, Esc while waiting puts the
// old key back. Engine-free: the game turns its key event into tg's form with Format.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class KeyComboModal
{
    // tg: :26  KEY_CODE_TO_BYOND, keyed here by Godot's key names; the other keys tg sends as event.key upper-cased (letters, digits, F1...)
    private static readonly Dictionary<string, string> GodotToByond = new()
    {
        ["Delete"] = "Delete", ["Down"] = "South", ["End"] = "Southwest", ["Home"] = "Northwest", ["Insert"] = "Insert", ["Left"] = "West",
        ["Pagedown"] = "Southeast", ["Pageup"] = "Northeast", ["Right"] = "East", ["Space"] = "Space", ["Up"] = "North",
        ["Enter"] = "Return", ["Backspace"] = "Back", ["Tab"] = "Tab",
        ["Minus"] = "-", ["Equal"] = "=", ["Bracketleft"] = "[", ["Bracketright"] = "]", ["Semicolon"] = ";", ["Apostrophe"] = "'",
        ["Comma"] = ",", ["Period"] = ".", ["Slash"] = "/", ["Backslash"] = "\\", ["Quoteleft"] = "`",
    };

    /// <summary>
    /// tg's <c>formatKeyboardEvent</c> (:41): the key <paramref name="godotKey"/> (Godot's physical key name: "F", "Key1", "Kp1", "Up") with its
    /// modifiers in tg's form ("Alt", "Ctrl", "Shift", "Numpad", then the key: "ShiftF", "Numpad1", "North"); null for a modifier alone, Esc
    /// (tg's <c>isStandardKey</c>) or a key tg has no name for.
    /// </summary>
    public static string Format(string godotKey, bool alt, bool ctrl, bool shift)
    {
        if (string.IsNullOrEmpty(godotKey) || godotKey is "Alt" or "Ctrl" or "Shift" or "Meta" or "Escape")
            return null;
        string key;
        string numpad = "";
        if (godotKey.Length == 1 && godotKey[0] is >= 'A' and <= 'Z')
            key = godotKey;
        else if (godotKey.Length == 4 && godotKey.StartsWith("Key") && char.IsDigit(godotKey[3]))
            key = godotKey.Substring(3);
        else if (godotKey.Length == 3 && godotKey.StartsWith("Kp") && char.IsDigit(godotKey[2]))
        {
            numpad = "Numpad";
            key = godotKey.Substring(2);
        }
        else if (godotKey.Length is 2 or 3 && godotKey[0] == 'F' && int.TryParse(godotKey.Substring(1), out int f) && f is >= 1 and <= 24)
            key = godotKey;
        else if (!GodotToByond.TryGetValue(godotKey, out key))
            return null;
        string text = (alt ? "Alt" : "") + (ctrl ? "Ctrl" : "") + (shift ? "Shift" : "") + numpad + key;
        return KeybindingNames.IsValidKeyCombo(text) ? text : null;
    }

    // tg: :67
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        string init_value = data.Get("init_value") is { Kind: UiValueKind.String } v ? v.Text : "";
        bool large_buttons = data.Truthy("large_buttons");
        string message = data.Str("message");
        string title = data.Str("title");
        double timeout = data.Num("timeout");

        // tg: :70  const [input, setInput] = useState(init_value); const [binding, setBinding] = useState(true);
        string input = c.UseState("input", init_value);
        bool binding = c.UseState("binding", true);

        // tg: :82  handleKeyDown: while binding, the next key (Esc puts the old one back); after it, Enter submits (Escape closes the window)
        c.OnKeyCombo = binding
            ? combo =>
            {
                c.SetState("input", combo == "Escape" ? init_value : combo);
                c.SetState("binding", false);
            }
            : null;
        c.OnEnter = binding ? null : () => c.Act("submit", ("entry", c.UseState("input", init_value)));

        // Dynamically changes the window height based on the message.
        double windowHeight =
            130 +
            (message.Length > 30 ? System.Math.Ceiling(message.Length / 3.0) : 0) +
            (message.Length > 0 && large_buttons ? 5 : 0);

        // tg: :120
        return c.Window(240, windowHeight, title,
            timeout != 0 ? Loader.Render(timeout) : null,
            new UiNode(UiKind.Section) { Fill = true }.With(
                new UiNode(UiKind.Stack) { Fill = true, Vertical = true }.With(
                    new UiNode(UiKind.StackItem) { Grow = 1 }.With(
                        new UiNode(UiKind.Box) { Color = "label", Text = message }),
                    new UiNode(UiKind.StackItem).With(new UiNode(UiKind.Button)
                    {
                        Key = "key",
                        Disabled = binding,
                        Fluid = true,
                        TextAlign = "center",
                        OnClick = () =>
                        {
                            c.SetState("input", init_value);
                            c.SetState("binding", true);
                        },
                        Text = binding ? "Awaiting input..." : input,
                    }),
                    new UiNode(UiKind.StackItem).With(
                        InputButtons.Render(c, () => c.UseState("input", init_value))))));
    }
}
