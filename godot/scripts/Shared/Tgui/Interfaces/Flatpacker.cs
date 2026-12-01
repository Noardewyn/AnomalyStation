using Anomaly.Client.Shared.Tgui.Interfaces.Common;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Flatpacker.tsx. Engine-free (compiled into the
// tests too). The window shows the inserted board's machine with its print button and material cost, the stored materials with
// their eject buttons (the fabricators' material bar, Interfaces/Common) and a dimmer while the machine packs. The board's picture
// is the machine's icon and state, which the client draws from tg's sprite (DV851: tg sends a PNG the server renders).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Flatpacker
{
    // tg: Flatpacker.tsx:36
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        double sheetMaterialAmount = data.Num("SHEET_MATERIAL_AMOUNT", 100);
        IReadOnlyList<UiValue> materials = data.Arr("materials");
        UiValue design = data.Field("design");
        bool hasDesign = design is { Kind: not UiValueKind.Null };
        bool busy = data.Truthy("busy");

        var header = new UiNode(UiKind.Stack) { Key = "header" }.With(
            new UiNode(UiKind.StackItem) { Key = "name", Grow = 1 }.With(new UiNode(UiKind.Section) { Key = "nameSection" }.With(
                new UiNode(UiKind.Box)
                {
                    Key = "label",
                    FontSize = "18px",
                    Text = hasDesign ? TguiFormat.ToTitleCase(design.Str("name") ?? "") : "No Board!",
                })),
            new UiNode(UiKind.StackItem) { Key = "eject" }.With(new UiNode(UiKind.Button)
            {
                Key = "ejectBoard",
                Tooltip = "Eject Board",
                Icon = "eject",
                Width = "37px",
                Height = "37px",
                Disabled = !hasDesign,
                OnClick = () => c.Act("ejectBoard"),
            }));

        UiNode body = hasDesign
            ? new UiNode(UiKind.Stack) { Key = "design", Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "preview", Width = "15em" }.With(BoardPreview(c, design)),
                new UiNode(UiKind.StackItem) { Key = "cost", Grow = 1 }.With(CostPreview(design.Arr("requiredMaterials"), sheetMaterialAmount)))
            : new UiNode(UiKind.NoticeBox) { Key = "noboard", Text = "No circuit present!" };

        var content = new UiNode(UiKind.Stack) { Key = "root", Vertical = true, Fill = true, Align = "stretch" }.With(
            new UiNode(UiKind.StackItem) { Key = "header" }.With(header),
            new UiNode(UiKind.StackItem) { Key = "body", Grow = 1 }.With(body),
            new UiNode(UiKind.StackItem) { Key = "materials" }.With(new UiNode(UiKind.Section) { Key = "materialSection", Fill = true }.With(
                MaterialAccessBar.Render(materials, sheetMaterialAmount, (@ref, amount) => c.Act("eject", ("ref", @ref), ("amount", amount))))));

        // tg: Flatpacker.tsx:44  {!!busy && <Dimmer><Icon name="cog" spin />{' Flatpacking...'}</Dimmer>}
        UiNode window = busy
            ? new UiNode(UiKind.Dimmer) { Key = "busy", Fill = true }.With(content,
                new UiNode(UiKind.Box) { Key = "busyText", FontSize = "2em", TextAlign = "center", Icon = "cog", Spin = true, Text = " Flatpacking..." })
            : content;
        return c.Window(670, 400, "Flatpacker", window);
    }

    // tg: Flatpacker.tsx:127  BoardPreview
    private static UiNode BoardPreview(TguiContext c, UiValue design)
    {
        string disableReason = design.Str("disableReason") ?? "";
        return new UiNode(UiKind.Section) { Key = "board", Fill = true }.With(
            new UiNode(UiKind.Stack) { Key = "boardStack", Vertical = true, Fill = true, Justify = "space-between" }.With(
                new UiNode(UiKind.StackItem) { Key = "image", TextAlign = "center" }.With(
                    new UiNode(UiKind.Box) { Key = "icon", DmIcon = design.Str("icon"), DmIconState = design.Str("icon_state"), Width = "128px", Height = "128px" }),
                new UiNode(UiKind.StackItem) { Key = "print" }.With(new UiNode(UiKind.Button)
                {
                    Key = "printButton",
                    Bold = true,
                    Fluid = true,
                    Icon = "cog",
                    FontSize = "1.2em",
                    TextAlign = "center",
                    Text = "Print",
                    Disabled = disableReason != "",
                    Tooltip = disableReason,
                    OnClick = () => c.Act("build"),
                })));
    }

    // tg: Flatpacker.tsx:170  CostPreview
    private static UiNode CostPreview(IReadOnlyList<UiValue> materials, double sheetMaterialAmount)
    {
        var section = new UiNode(UiKind.Section) { Key = "costs", Fill = true, Scrollable = true };
        if (materials.Count == 0)
            return section.With(new UiNode(UiKind.NoticeBox) { Key = "nomats", Text = "No materials required!" });
        var table = new UiNode(UiKind.Table) { Key = "costTable" };
        foreach (UiValue material in materials)
        {
            string name = material.Str("name") ?? "";
            double sheets = material.Num("amount") / sheetMaterialAmount;
            table.With(new UiNode(UiKind.TableRow) { Key = "mat:" + name }.With(
                new UiNode(UiKind.TableCell) { Key = "icon", Width = "200px" }.With(MaterialAccessBar.MaterialIcon(name, sheets)),
                new UiNode(UiKind.TableCell) { Key = "name", Width = "200px", Text = TguiFormat.ToTitleCase(name) },
                new UiNode(UiKind.TableCell) { Key = "amount", Width = "200px", Text = "x" + sheets.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) }));
        }
        return section.With(table);
    }
}
