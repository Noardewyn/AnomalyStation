using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/OutfitManager.jsx, the Outfit Manager: the custom outfits with
// their edit, save-to-file and delete buttons, and the load, copy and new buttons.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class OutfitManager
{
    // tg: OutfitManager.jsx:6
    public static UiNode Render(TguiContext c)
    {
        UiNode HeaderButton(string key, string icon, string tooltip, string action) => new UiNode(UiKind.Button)
        {
            Key = key, Icon = icon, Tooltip = tooltip, OnClick = () => c.Act(action),
        };

        var rows = new List<UiNode>();
        foreach (UiValue outfit in c.Data.Arr("outfits"))
        {
            string reference = outfit.Str("ref");
            rows.Add(new UiNode(UiKind.StackItem) { Key = "outfit:" + reference }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "edit", Grow = 1 }.With(new UiNode(UiKind.Button)
                {
                    Key = "edit-button", Fluid = true, Text = outfit.Str("name"), OnClick = () => c.Act("edit", ("outfit", reference)),
                }),
                new UiNode(UiKind.StackItem) { Key = "save" }.With(new UiNode(UiKind.Button)
                {
                    Key = "save-button", Icon = "save", Tooltip = "Save this outfit to a file", OnClick = () => c.Act("save", ("outfit", reference)),
                }),
                new UiNode(UiKind.StackItem) { Key = "delete" }.With(new UiNode(UiKind.Button)
                {
                    Key = "delete-button", Icon = "trash-alt", Color = "bad", Tooltip = "Delete this outfit", OnClick = () => c.Act("delete", ("outfit", reference)),
                }))));
        }

        return c.Window(300, 300, "Outfit Manager",
            new UiNode(UiKind.Section)
            {
                Key = "manager", Fill = true, Scrollable = true, Title = "Custom Outfit Manager",
                Buttons = new UiNode(UiKind.Fragment).With(
                    HeaderButton("load", "file-upload", "Load an outfit from its json text", "load"),
                    HeaderButton("copy", "copy", "Copy an already existing outfit", "copy"),
                    HeaderButton("new", "plus", "Create a new outfit", "new")),
            }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(rows)));
    }
}
