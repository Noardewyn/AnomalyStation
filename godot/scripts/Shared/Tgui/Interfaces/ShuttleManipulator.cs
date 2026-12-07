using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ShuttleManipulator.jsx, the admin's Shuttle Manipulator: the Status
// tab (every mobile docking port with its jump, fly and fast travel buttons), the Templates tab (the shuttle templates by docking port, each
// with a Select button) and the Modification tab (the selected template, the existing shuttle it would replace, and the Load, Preview and
// Replace buttons). The window's theme is tgui's admin theme (the kit's default here).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ShuttleManipulator
{
    // tg: ShuttleManipulator.jsx:15
    public static UiNode Render(TguiContext c)
    {
        int tab = c.UseState("tab", 1);

        UiNode TabButton(int index, string text) => new UiNode(UiKind.Tab) { Key = "tab" + index, Text = text, Selected = tab == index, OnClick = () => c.SetState("tab", index) };

        return c.Window(800, 600, "Shuttle Manipulator",
            new UiNode(UiKind.Box) { Key = "content", Scrollable = true, Fill = true }.With(
                new UiNode(UiKind.Tabs) { Key = "tabs" }.With(TabButton(1, "Status"), TabButton(2, "Templates"), TabButton(3, "Modification")),
                tab == 1 ? Status(c) : tab == 2 ? Templates(c) : Modification(c)));
    }

    // tg: ShuttleManipulator.jsx:45
    private static UiNode Status(TguiContext c)
    {
        var rows = new List<UiNode>();
        foreach (UiValue shuttle in c.Data.Arr("shuttles"))
        {
            string id = shuttle.Str("id");
            UiNode Cell(params UiNode[] content) => new UiNode(UiKind.TableCell).With(content);
            UiNode Text(string text) => new UiNode(UiKind.TableCell) { Text = text };

            var mode = new List<UiNode> { new UiNode(UiKind.Box) { Text = shuttle.Str("mode") } };
            if (shuttle.Truthy("timer"))
            {
                mode.Add(new UiNode(UiKind.Box) { Text = "(" + shuttle.Str("timeleft") + ")" });
                mode.Add(new UiNode(UiKind.Button)
                {
                    Key = "fast_travel:" + id, Text = "Fast Travel", Disabled = !shuttle.Truthy("can_fast_travel"),
                    OnClick = () => c.Act("fast_travel", ("id", UiValue.Of(id))),
                });
            }

            rows.Add(new UiNode(UiKind.TableRow) { Key = "shuttle:" + id }.With(
                Cell(new UiNode(UiKind.Button) { Key = "jump:" + id, Text = "JMP", OnClick = () => c.Act("jump_to", ("type", UiValue.Of("mobile")), ("id", UiValue.Of(id))) }),
                Cell(new UiNode(UiKind.Button) { Key = "fly:" + id, Text = "Fly", Disabled = !shuttle.Truthy("can_fly"), OnClick = () => c.Act("fly", ("id", UiValue.Of(id))) }),
                Text(shuttle.Str("name")),
                Text(id),
                Text(shuttle.Str("status")),
                Cell(mode.ToArray())));
        }
        return new UiNode(UiKind.Section) { Key = "status" }.With(new UiNode(UiKind.Table).With(rows));
    }

    // the template's description and admin notes, when it has them
    private static UiNode Notes(UiValue template, string key) => template.Truthy("description") || template.Truthy("admin_notes")
        ? new UiNode(UiKind.LabeledList) { Key = key }.With(
            template.Truthy("description") ? new UiNode(UiKind.LabeledItem) { Label = "Description" }.With(new UiNode(UiKind.Box) { Text = template.Str("description") }) : null,
            template.Truthy("admin_notes") ? new UiNode(UiKind.LabeledItem) { Label = "Admin Notes" }.With(new UiNode(UiKind.Box) { Text = template.Str("admin_notes") }) : null)
        : null;

    // tg: ShuttleManipulator.jsx:104
    private static UiNode Templates(TguiContext c)
    {
        // the templates by docking port: the server sends them keyed by the port id
        var ports = c.Data.Obj("templates").ToList();
        string selectedPort = c.UseState<string>("templatePort", null);
        if (selectedPort == null || ports.All(p => p.Key != selectedPort))
            selectedPort = ports.Count > 0 ? ports[0].Key : null;
        string selectedId = c.Data.Get("selected")?.Str("shuttle_id");

        UiNode tabs = new UiNode(UiKind.Tabs) { Key = "ports", Vertical = true }.With(ports.Select(p => new UiNode(UiKind.Tab)
        {
            Key = "port:" + p.Key, Text = p.Value.Str("port_id"), Selected = selectedPort == p.Key, OnClick = () => c.SetState("templatePort", p.Key),
        }));

        var cards = new List<UiNode>();
        UiValue port = ports.FirstOrDefault(p => p.Key == selectedPort).Value;
        foreach (UiValue template in port?.Arr("templates") ?? Array.Empty<UiValue>())
        {
            string id = template.Str("shuttle_id");
            bool isSelected = id == selectedId;
            cards.Add(new UiNode(UiKind.Section)
            {
                Key = "template:" + id,
                Title = template.Str("name"),
                Buttons = new UiNode(UiKind.Button)
                {
                    Key = "select:" + id, Text = isSelected ? "Selected" : "Select", Selected = isSelected,
                    OnClick = () => c.Act("select_template", ("shuttle_id", UiValue.Of(id))),
                },
            }.With(Notes(template, "notes:" + id)));
        }

        return new UiNode(UiKind.Section) { Key = "templates" }.With(
            new UiNode(UiKind.Stack) { Key = "templates-row" }.With(
                new UiNode(UiKind.StackItem) { Key = "ports" }.With(tabs),
                new UiNode(UiKind.StackItem) { Key = "cards", Grow = 1 }.With(cards)));
    }

    // tg: ShuttleManipulator.jsx:166
    private static UiNode Modification(TguiContext c)
    {
        UiValue selected = c.Data.Get("selected");
        UiValue existing = c.Data.Get("existing_shuttle");
        bool hasSelected = selected != null && selected.Truthy("shuttle_id");
        if (!hasSelected)
            return new UiNode(UiKind.Section) { Key = "modification" }.With(new UiNode(UiKind.Box) { Text = "No shuttle selected" });

        string id = selected.Str("shuttle_id");
        UiNode existingSection;
        if (existing != null && existing.Truthy("id"))
        {
            string existingId = existing.Str("id");
            existingSection = new UiNode(UiKind.Section) { Key = "existing", Title = "Existing Shuttle: " + existing.Str("name") }.With(
                new UiNode(UiKind.LabeledList).With(new UiNode(UiKind.LabeledItem)
                {
                    Label = "Status",
                    Buttons = new UiNode(UiKind.Button) { Key = "jump_existing", Text = "Jump To", OnClick = () => c.Act("jump_to", ("type", UiValue.Of("mobile")), ("id", UiValue.Of(existingId))) },
                }.With(new UiNode(UiKind.Box) { Text = existing.Str("status") + (existing.Truthy("timer") ? "(" + existing.Str("timeleft") + ")" : "") })));
        }
        else
            existingSection = new UiNode(UiKind.Section) { Key = "existing", Title = "Existing Shuttle: None" };

        return new UiNode(UiKind.Section) { Key = "modification" }.With(
            new UiNode(UiKind.Section) { Key = "selected", Title = selected.Str("name") }.With(Notes(selected, "selected-notes")),
            existingSection,
            new UiNode(UiKind.Section) { Key = "status", Title = "Status" }.With(
                new UiNode(UiKind.Button) { Key = "load", Text = "Load", Color = "good", OnClick = () => c.Act("load", ("shuttle_id", UiValue.Of(id))) },
                new UiNode(UiKind.Button) { Key = "preview", Text = "Preview", OnClick = () => c.Act("preview", ("shuttle_id", UiValue.Of(id))) },
                new UiNode(UiKind.Button) { Key = "replace", Text = "Replace", Color = "bad", OnClick = () => c.Act("replace", ("shuttle_id", UiValue.Of(id))) }));
    }
}
