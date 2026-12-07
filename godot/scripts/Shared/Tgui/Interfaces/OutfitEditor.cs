using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/OutfitEditor.jsx, the Outfit-O-Tron 9000: the outfit's name
// with its rename, view-variables and save or delete buttons, and the slots of the outfit with the item in each (a click picks an item
// that fits the slot, Ctrl-click any item, the cross clears it). DEVIATION: the TSX draws the admin's dummy dimmed under the slots (a
// base64 picture); the client has none. An item's sprite is its icon file and state, drawn as a tg icon.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class OutfitEditor
{
    // tg: OutfitEditor.jsx:6
    public static UiNode Render(TguiContext c)
    {
        UiValue outfit = c.Data.Field("outfit");
        bool saveable = c.Data.Truthy("saveable");

        // tg: OutfitEditor.jsx:107 OutfitSlot
        UiNode OutfitSlot(string name, string icon, string slot)
        {
            UiValue currItem = outfit?.Field(slot);
            bool hasItem = currItem != null && currItem.Kind == UiValueKind.Object;
            return new UiNode(UiKind.StackItem) { Key = "slot:" + slot, Grow = 1, Width = "0px" }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "button" }.With(new UiNode(UiKind.Button)
                {
                    Key = "button-" + slot, Fluid = true, Bold = true, Icon = icon, Text = name,
                    Tooltip = "Click to pick an item for the slot; Ctrl-click to pick any item",
                    OnClickWith = click => c.Act(click.Ctrl ? "ctrlClick" : "click", ("slot", slot)),
                }),
                new UiNode(UiKind.StackItem) { Key = "sprite" }.With(new UiNode(UiKind.Stack) { Align = "center", Justify = "center" }.With(
                    hasItem ? new UiNode(UiKind.StackItem) { Key = "image" }.With(new UiNode(UiKind.Box)
                    {
                        Key = "image-" + slot, DmIcon = currItem.Str("icon"), DmIconState = currItem.Str("icon_state"), Tooltip = currItem.Str("desc"),
                    }) : new UiNode(UiKind.StackItem) { Key = "image" }.With(new UiNode(UiKind.Box) { Key = "no-image-" + slot, Height = "32px", Text = " " }),
                    hasItem ? new UiNode(UiKind.StackItem) { Key = "clear" }.With(new UiNode(UiKind.Button)
                    {
                        Key = "clear-" + slot, Icon = "times", Color = "transparent", Tooltip = "Clear the slot", OnClick = () => c.Act("clear", ("slot", slot)),
                    }) : null)),
                new UiNode(UiKind.StackItem) { Key = "label" }.With(new UiNode(UiKind.Box)
                {
                    Key = "label-" + slot, Color = "label", TextAlign = "center", Tooltip = hasItem ? currItem.Str("path") : null,
                    Text = hasItem && currItem.Str("name").Length > 0 ? currItem.Str("name") : "Empty",
                })));
        }

        UiNode SlotRow(string key, params UiNode[] slots) => new UiNode(UiKind.Stack) { Key = "row:" + key }.With(slots);

        // tg: OutfitEditor.jsx:19  the title: rename and the name, then the info, VV and save or delete buttons
        UiNode title = new UiNode(UiKind.Stack) { Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "rename", Grow = 1 }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "rename-button" }.With(new UiNode(UiKind.Button) { Key = "rename", Color = "transparent", Icon = "pencil-alt", Tooltip = "Rename this outfit", OnClick = () => c.Act("rename") }),
                new UiNode(UiKind.StackItem) { Key = "name" }.With(new UiNode(UiKind.Box) { Text = outfit?.Str("name") ?? "" }))),
            new UiNode(UiKind.StackItem) { Key = "tools" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "info" }.With(new UiNode(UiKind.Button) { Key = "info", Color = "transparent", Icon = "info", Tooltip = "Ctrl-click a button to select *any* item instead of what will probably fit in that slot." }),
                new UiNode(UiKind.StackItem) { Key = "vv" }.With(new UiNode(UiKind.Button) { Key = "vv", Icon = "code", Tooltip = "Edit this outfit on a VV window", OnClick = () => c.Act("vv") }),
                new UiNode(UiKind.StackItem) { Key = "save" }.With(new UiNode(UiKind.Button)
                {
                    Key = "save", Color = saveable ? null : "bad", Icon = saveable ? "save" : "trash-alt",
                    Tooltip = saveable ? "Save this outfit to the custom outfit list" : "Remove this outfit from the custom outfit list",
                    OnClick = () => c.Act(saveable ? "save" : "delete"),
                }))));

        return c.Window(380, 600, "Outfit-O-Tron 9000",
            new UiNode(UiKind.Section) { Key = "editor", Fill = true, Scrollable = true }.With(
                title,
                new UiNode(UiKind.Divider),
                new UiNode(UiKind.Stack) { Vertical = true }.With(
                    SlotRow("a", OutfitSlot("Headgear", "hard-hat", "head"), OutfitSlot("Glasses", "glasses", "glasses"), OutfitSlot("Ears", "headphones-alt", "ears")),
                    SlotRow("b", OutfitSlot("Neck", "stethoscope", "neck"), OutfitSlot("Mask", "theater-masks", "mask")),
                    SlotRow("c", OutfitSlot("Uniform", "tshirt", "uniform"), OutfitSlot("Suit", "user-tie", "suit"), OutfitSlot("Gloves", "mitten", "gloves")),
                    SlotRow("d", OutfitSlot("Suit Storage", "briefcase-medical", "suit_store"), OutfitSlot("Back", "shopping-bag", "back"), OutfitSlot("ID", "id-card-o", "id")),
                    SlotRow("e", OutfitSlot("Belt", "band-aid", "belt"), OutfitSlot("Left Hand", "hand-paper", "l_hand"), OutfitSlot("Right Hand", "hand-paper", "r_hand")),
                    SlotRow("f", OutfitSlot("Shoes", "socks", "shoes"), OutfitSlot("Left Pocket", "envelope-open-o", "l_pocket"), OutfitSlot("Right Pocket", "envelope-open-o", "r_pocket")))));
    }
}
