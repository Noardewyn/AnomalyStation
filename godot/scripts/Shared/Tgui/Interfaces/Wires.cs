// Port of tgstation's Wires.tsx: wire colors and cut/mend/pulse/attach actions.
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

public static class Wires
{
    public static UiNode Render(TguiContext c)
    {
        var rows = new UiNode(UiKind.LabeledList);
        var wires = c.Data.Arr("wires");
        foreach (UiValue wire in wires)
        {
            string color = wire.Str("color");
            string shown = wire.Str("shownColor", color);
            bool cut = wire.Truthy("cut");
            string purpose = wire.Str("wire");
            // tg: label={wire.shownColor} labelColor={wire.shownColor.replace(' ', '')}
            rows.With(new UiNode(UiKind.LabeledItem) { Key = color, Label = string.IsNullOrEmpty(purpose) ? shown : shown + " (" + purpose + ")", LabelColor = shown.Replace(" ", "") }.With(
                new UiNode(UiKind.Button) { Key = color + "-cut", Text = cut ? "Mend" : "Cut", Icon = "cut", OnClick = () => c.Act("cut", ("wire", color)) },
                new UiNode(UiKind.Button) { Key = color + "-pulse", Text = "Pulse", Icon = "bolt", Disabled = cut, OnClick = () => c.Act("pulse", ("wire", color)) },
                new UiNode(UiKind.Button) { Key = color + "-attach", Text = wire.Truthy("attached") ? "Detach" : "Attach", Icon = "link", OnClick = () => c.Act("attach", ("wire", color)) }));
        }
        var status = new UiNode(UiKind.Stack) { Vertical = true };
        var lines = c.Data.Arr("status");
        foreach (UiValue line in lines)
            status.With(new UiNode(UiKind.Box) { Text = line.AsStr() });
        // Sized to show every row without resizing: tg's 150 + 30 per wire fits tg's smaller font, not this one. The window's title names the
        // machine, so tg's "<name> Wire Configuration" notice is left out to keep the window small.
        return c.Window(400, 125 + 24 * wires.Count + 23 * lines.Count, null, new UiNode(UiKind.Section) { Title = "Wires" }.With(rows),
            new UiNode(UiKind.Section) { Title = "Status" }.With(status));
    }
}
