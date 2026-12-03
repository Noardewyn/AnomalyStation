using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/EcholocationFocus.tsx: the echolocation focus action's
// settings, a checkbox per kind of thing the echoes show (echolocation.dm ui_data). Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class EcholocationFocus
{
    // tg: EcholocationFocus.tsx:11
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        var selected = data.Arr("selected_options").Select(v => v.AsStr()).ToHashSet();
        var options = data.Arr("all_options").Select(v => v.AsStr()).Select(option =>
            new UiNode(UiKind.StackItem) { Key = "item:" + option }.With(new UiNode(UiKind.Button)
            {
                Key = "option:" + option, Checkbox = selected.Contains(option), Text = option,
                OnClick = () => c.Act("toggle", ("option", option)),
            })).ToArray();
        return c.Window(250, 300, null,
            new UiNode(UiKind.Section)
            {
                Key = "settings",
                Title = "Echolocation Settings",
                Buttons = new UiNode(UiKind.Button)
                {
                    Key = "info", Icon = "info", Disabled = true, Tooltip = "Determines what objects you see or ignore with your echolocation.",
                },
            }.With(new UiNode(UiKind.Stack) { Key = "options", Vertical = true }.With(options)));
    }
}
