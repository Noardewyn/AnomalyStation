using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AdminFax.tsx, the admin's Fax Panel: the fax machine to answer (with
// Follow), the paper (its name, the name on the fax log, the text and an optional stamp with its place and angle, and Preview), and the
// Send, Save and Create paper buttons.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AdminFax
{
    private static readonly string[] PaperNameOptions = { "Nanotrasen Official Report", "Syndicate Report" };
    private static readonly string[] FromWhoOptions = { "Nanotrasen", "Syndicate" };

    // tg: AdminFax.tsx:241  SourceButtons
    private static UiNode SourceButtons(string key, Action<string> setter, string[] options, string tooltip) => new UiNode(UiKind.Stack) { Key = key, Tooltip = tooltip }.With(
        new UiNode(UiKind.StackItem) { Key = "n", Grow = 1 }.With(new UiNode(UiKind.Button) { Key = key + ":n", Fluid = true, Icon = "n", Text = "Nanotrasen", OnClick = () => setter(options[0]) }),
        new UiNode(UiKind.StackItem) { Key = "s", Grow = 1 }.With(new UiNode(UiKind.Button) { Key = key + ":s", Fluid = true, Icon = "s", Text = "Syndicate", OnClick = () => setter(options[1]) }));

    // tg: AdminFax.tsx:28
    public static UiNode Render(TguiContext c)
    {
        List<string> faxes = c.Data.Arr("faxes").Select(f => f.AsStr()).ToList();
        List<string> stamps = c.Data.Arr("stamps").Select(s => s.AsStr()).ToList();

        string fax = c.UseState("fax", "");
        bool saved = c.UseState("saved", false);
        string paperName = c.UseState("paperName", "");
        string fromWho = c.UseState("fromWho", "");
        string rawText = c.UseState("rawText", "");
        string stamp = c.UseState("stamp", "");
        double stampX = c.UseState("stampX", 0.0);
        double stampY = c.UseState("stampY", 0.0);
        double stampAngle = c.UseState("stampAngle", 0.0);

        // tg: AdminFax.tsx:46  a chosen stamp adds "None" to the options, to take it back
        if (stamp.Length > 0)
            stamps.Insert(0, "None");

        UiNode stampControls = new UiNode(UiKind.StackItem) { Key = "stamp-controls", TextAlign = "center" };
        if (stamp.Length > 0)
            stampControls.With(
                new UiNode(UiKind.Box) { Key = "x", Bold = true, Text = "X Coordinate:" }.With(new UiNode(UiKind.NumberInput)
                {
                    Key = "x-input", Step = 1, Width = "45px", MinValue = 0, MaxValue = 300, Value = stampX, OnChange = v => c.SetState("stampX", v),
                }),
                new UiNode(UiKind.Box) { Key = "y", Bold = true, Text = "Y Coordinate:" }.With(new UiNode(UiKind.NumberInput)
                {
                    Key = "y-input", Step = 1, Width = "45px", MinValue = 0, MaxValue = 400, Value = stampY, OnChange = v => c.SetState("stampY", v),
                }),
                new UiNode(UiKind.Box) { Key = "angle", TextAlign = "center" }.With(
                    new UiNode(UiKind.Box) { Key = "angle-title", Bold = true, Text = "Rotation Angle" },
                    new UiNode(UiKind.Knob) { Key = "angle-knob", Size = 1.5, Value = stampAngle, MinValue = 0, MaxValue = 360, OnChange = v => c.SetState("stampAngle", v) }));

        UiNode faxMenu = new UiNode(UiKind.Section)
        {
            Key = "fax", Title = "Fax Menu",
            Buttons = new UiNode(UiKind.Button) { Key = "follow", Icon = "arrow-up", Text = "Follow", Disabled = fax.Length == 0, OnClick = () => c.Act("follow", ("faxName", fax)) },
        }.With(new UiNode(UiKind.Dropdown)
        {
            Key = "fax-dropdown", Fluid = true, Options = faxes, TextValue = fax.Length > 0 ? fax : "Choose fax machine...", OnSelected = text => c.SetState("fax", text),
        });

        UiNode paper = new UiNode(UiKind.Section)
        {
            Key = "paper", Title = "Paper",
            Buttons = new UiNode(UiKind.Button) { Key = "preview", Icon = "eye", Text = "Preview", Disabled = !saved, OnClick = () => c.Act("preview", ("faxName", fax)) },
        }.With(new UiNode(UiKind.Stack) { Key = "paper-stack", Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "name" }.With(new UiNode(UiKind.Input) { Key = "name-input", Fluid = true, Tooltip = "Paper name...", TextValue = paperName, OnInput = v => c.SetState("paperName", v) }),
            new UiNode(UiKind.StackItem) { Key = "name-sources" }.With(SourceButtons("name-source", v => c.SetState("paperName", v), PaperNameOptions, "What is written on the top of the fax paper?")),
            new UiNode(UiKind.Divider) { Key = "d1" },
            new UiNode(UiKind.StackItem) { Key = "from" }.With(new UiNode(UiKind.Input) { Key = "from-input", Fluid = true, Tooltip = "From who...", TextValue = fromWho, OnInput = v => c.SetState("fromWho", v) }),
            new UiNode(UiKind.StackItem) { Key = "from-sources" }.With(SourceButtons("from-source", v => c.SetState("fromWho", v), FromWhoOptions, "What was written in fax log?")),
            new UiNode(UiKind.Divider) { Key = "d2" },
            new UiNode(UiKind.StackItem) { Key = "text" }.With(new UiNode(UiKind.TextArea) { Key = "text-input", Fluid = true, Height = "200px", Wrap = true, Tooltip = "Your message here...", TextValue = rawText, OnInput = v => c.SetState("rawText", v) }),
            new UiNode(UiKind.Divider) { Key = "d3" },
            new UiNode(UiKind.StackItem) { Key = "stamp" }.With(new UiNode(UiKind.Dropdown)
            {
                Key = "stamp-dropdown", Fluid = true, Options = stamps, TextValue = stamp.Length > 0 ? stamp : "Choose stamp(optional)",
                OnSelected = v => c.SetState("stamp", v == "None" ? "" : v),
            }),
            stampControls));

        UiNode actions = new UiNode(UiKind.Section) { Key = "actions", Title = "Actions" }.With(
            new UiNode(UiKind.Button) { Key = "send", Icon = "paper-plane", Text = "Send", Disabled = !saved || fax.Length == 0, OnClick = () => c.Act("send", ("faxName", fax)) },
            new UiNode(UiKind.Button)
            {
                Key = "save", Icon = "floppy-disk", Color = "green", Text = "Save",
                OnClick = () =>
                {
                    c.SetState("saved", true);
                    c.Act("save", ("faxName", fax), ("paperName", paperName), ("rawText", rawText), ("stamp", stamp), ("stampX", stampX), ("stampY", stampY), ("stampAngle", stampAngle), ("fromWho", fromWho));
                },
            },
            new UiNode(UiKind.Button) { Key = "create", Icon = "circle-plus", Text = "Create paper", Disabled = !saved, OnClick = () => c.Act("createPaper", ("faxName", fax)) });

        // the content scrolls in the window's own area (<Window.Content scrollable>)
        return c.Window(400, 675, "Admin Fax Panel", faxMenu, paper, actions);
    }
}
