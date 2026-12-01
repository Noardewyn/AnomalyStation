using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/NtosRestock.tsx and RestockTracker.jsx: the NT Restock
// Tracker app, the vending machines that need a restock or hold credits, the emptiest first. Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class NtosRestock
{
    // tg: NtosRestock.tsx:4
    public static UiNode Render(TguiContext c) =>
        NtosWindow.Render(c, 575, 560, null, new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Grow = 1, Scrollable = true }.With(Tracker(c))));

    // tg: RestockTracker.jsx:18  RestockTracker
    public static UiNode Tracker(TguiContext c)
    {
        IEnumerable<UiValue> vendors = (c.Data.Get("vending_list")?.Items ?? Array.Empty<UiValue>()).OrderBy(v => v.Num("percentage"));
        var rows = new List<UiNode>
        {
            new UiNode(UiKind.Stack) { Key = "head", Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "name", Bold = true, Width = "35%", Text = "Vending Name" },
                new UiNode(UiKind.StackItem) { Key = "location", Bold = true, Width = "25%", Text = "Location" },
                new UiNode(UiKind.StackItem) { Key = "stock", Bold = true, Width = "20%", Text = "Stock %" },
                new UiNode(UiKind.StackItem) { Key = "credits", Bold = true, Width = "20%", Text = "Credits stored" }),
            new UiNode(UiKind.Divider) { Key = "hr", Rule = true },
        };
        foreach (UiValue vend in vendors)
        {
            double percentage = vend.Num("percentage");
            double credits = vend.Num("credits");
            string creditColor = credits > 50 ? "good" : "bad";
            rows.Add(new UiNode(UiKind.Stack) { Key = "vend:" + TguiFormat.JsNumber(vend.Num("id")), Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "name", Wrap = true, Width = "35%", Text = vend.Str("name") },
                new UiNode(UiKind.StackItem) { Key = "location", Wrap = true, Width = "25%", Text = vend.Str("location") },
                new UiNode(UiKind.StackItem) { Key = "stock", Wrap = true, Width = "20%" }.With(new UiNode(UiKind.ProgressBar)
                {
                    Value = percentage,
                    MinValue = 0,
                    MaxValue = 100,
                    Ranges = new[] { ("good", 75.0, 100.0), ("average", 45.0, 75.0), ("bad", 0.0, 45.0) },
                    Text = TguiFormat.JsNumber(TguiFormat.Round(percentage, 0.01)),
                }),
                new UiNode(UiKind.StackItem) { Key = "credits", Wrap = true, Width = "20%", Color = creditColor }.With(
                    new UiNode(UiKind.Stack).With(
                        new UiNode(UiKind.StackItem) { Key = "box" }.With(new UiNode(UiKind.ColorBox) { Color = creditColor }),
                        new UiNode(UiKind.StackItem) { Key = "amount", Text = TguiFormat.JsNumber(credits) }))));
        }
        if (!vendors.Any())
            rows.Add(new UiNode(UiKind.Section) { Key = "full" }.With(
                new UiNode(UiKind.Box) { Bold = true, TextAlign = "center", Text = "All vending machines stocked!" })); // tg: RestockTrackerFull
        return new UiNode(UiKind.Section) { Key = "tracker", Title = "Vendor Stocking Status", Fill = true }.With(
            new UiNode(UiKind.Stack) { Vertical = true }.With(rows));
    }
}
