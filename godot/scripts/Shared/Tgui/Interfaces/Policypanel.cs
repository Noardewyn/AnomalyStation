using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Policypanel.tsx, the admin's Policy Panel: a dropdown of the
// server's policies, a search that picks the policy when exactly one name matches, and the chosen policy's text.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Policypanel
{
    // tg: Policypanel.tsx:22
    public static UiNode Render(TguiContext c)
    {
        List<string> names = c.Data.Obj("policy").Select(kv => kv.Key).ToList();
        string current = c.UseState("currentPolicy", "");

        // tg: :46  Enter in the search picks the policy when exactly one name contains the text
        void HandleSearch(string value)
        {
            List<string> results = names.Where(key => key.Contains(value ?? "", StringComparison.OrdinalIgnoreCase)).ToList();
            if (results.Count == 1)
                c.SetState("currentPolicy", results[0]);
        }

        string text = current.Length > 0 ? c.Data.Field("policy")?.Field(current)?.AsStr("") ?? "" : "";
        c.WindowTheme = "admin";
        return c.Window(400, 300, "Policy Panel", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "top" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "dropdown", Width = "50%" }.With(new UiNode(UiKind.Dropdown)
                {
                    Key = "policy-dropdown", Options = names, TextValue = current, OnSelected = v => c.SetState("currentPolicy", v),
                }),
                new UiNode(UiKind.StackItem) { Key = "search", Width = "50%" }.With(new UiNode(UiKind.Input)
                {
                    Key = "policy-search", Fluid = true, Tooltip = "Search...", OnInput = v => c.Local.SetQuiet("typed", v ?? ""), OnEnter = () => HandleSearch(c.UseState("typed", "")),
                }))),
            new UiNode(UiKind.StackItem) { Key = "text", Height = "100%" }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(
                new UiNode(UiKind.Box) { Key = "quote", FontSize = "16px", Text = text.Length > 0 ? text : "Select a policy to view. These policies are displayed to players upon gaining the relevant role." }))));
    }
}
