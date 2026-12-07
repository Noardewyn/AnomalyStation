using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/CommandReport.tsx, the admin's Create Command Report window: the
// sender's name (a preset or a typed one), the announcement's colour and sound, the subheader, the report's text, the announce and print
// check boxes and the Submit Report button (which asks twice).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class CommandReport
{
    // tg: CommandReport.tsx:27
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        bool announce = d.Truthy("announce_contents");
        bool print = d.Truthy("print_report");
        string commandName = d.Str("command_name");
        // the typed texts are kept in the window until they are sent (tg's useState holds them and sends on blur)
        string report = c.UseState<string>("report", null) ?? d.Str("command_report_content");

        UiNode Titled(string key, string title, params UiNode[] content) => new UiNode(UiKind.Section) { Key = key, Title = title, TextAlign = "center" }.With(content);

        UiNode nameSection = Titled("name", "Set Central Command name",
            new UiNode(UiKind.Dropdown)
            {
                Key = "name-dropdown", Width = "100%", Options = d.Arr("command_name_presets").Select(v => v.Text).ToList(), TextValue = commandName,
                OnSelected = text => c.Act("update_command_name", ("updated_name", UiValue.Of(text))),
            });
        if (d.Truthy("custom_name"))
            nameSection.Children.Add(new UiNode(UiKind.Input)
            {
                Key = "name-input", Fluid = true, TextValue = commandName, ShowsServerAfterCommit = true,
                OnCommit = text => c.Act("update_command_name", ("updated_name", UiValue.Of(text))),
            });

        return c.Window(325, 685, "Create Command Report",
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "top" }.With(
                    nameSection,
                    Titled("color", "Set announcement color", new UiNode(UiKind.Dropdown)
                    {
                        Key = "color-dropdown", Width = "100%", Options = d.Arr("announcement_colors").Select(v => v.Text).ToList(), TextValue = d.Str("announcement_color"),
                        OnSelected = text => c.Act("update_announcement_color", ("updated_announcement_color", UiValue.Of(text))),
                    }),
                    Titled("sound", "Set announcement sound", new UiNode(UiKind.Dropdown)
                    {
                        Key = "sound-dropdown", Width = "100%", Options = d.Arr("announcer_sounds").Select(v => v.Text).ToList(), TextValue = d.Str("played_sound"),
                        OnSelected = text => c.Act("set_report_sound", ("picked_sound", UiValue.Of(text))),
                    })),
                new UiNode(UiKind.StackItem) { Key = "subheader" }.With(Titled("subheader-section", "Set report subheader", new UiNode(UiKind.Input)
                {
                    Key = "subheader-input", Fluid = true, Tooltip = "Keep blank to not include a subheader", TextValue = d.Str("subheader"), ShowsServerAfterCommit = true,
                    OnCommit = text => c.Act("set_subheader", ("new_subheader", UiValue.Of(text))),
                })),
                new UiNode(UiKind.StackItem) { Key = "report", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Title = "Set report text", TextAlign = "center" }.With(
                    new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                        new UiNode(UiKind.StackItem) { Key = "text", Grow = 1 }.With(new UiNode(UiKind.TextArea)
                        {
                            Key = "report-text", Height = "100%", Fluid = true, Wrap = true, Tooltip = "Enter report text here...", TextValue = report,
                            OnInput = text => c.SetState("report", text),
                        }),
                        new UiNode(UiKind.StackItem) { Key = "announce" }.With(new UiNode(UiKind.Button)
                        {
                            Key = "announce-box", Fluid = true, Text = "Announce Contents", Checkbox = announce, OnClick = () => c.Act("toggle_announce"),
                        }),
                        new UiNode(UiKind.StackItem) { Key = "print" }.With(new UiNode(UiKind.Button)
                        {
                            Key = "print-box", Fluid = true, Text = "Print Report", Checkbox = print || !announce, Disabled = !announce,
                            Tooltip = announce ? null : "Printing the report is required since we aren't announcing its contents.",
                            OnClick = () => c.Act("toggle_printing"),
                        }),
                        new UiNode(UiKind.StackItem) { Key = "submit" }.With(c.ButtonConfirm("submit_report", new UiNode(UiKind.Button)
                        {
                            Key = "submit_report", Fluid = true, Icon = "check", Text = "Submit Report", TextAlign = "center",
                            OnClick = () => c.Act("submit_report", ("report", UiValue.Of(report))),
                        })))))));
    }
}
