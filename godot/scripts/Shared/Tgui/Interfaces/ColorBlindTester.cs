using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ColorBlindTester.tsx, the admin's colour blindness test: a section for each
// kind with its description and a button to put its colour matrix on the view, and the clear button of the selected one.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ColorBlindTester
{
    // tg: ColorBlindTester.tsx:10
    private static readonly string[] Warnings =
    {
        "These filters are based off VERY OLD and VERY FLAWED matrixes.",
        "There is NO GOOD WAY to do proper color blind simulation here, because the gamma of a pixel cannot be corrected for.",
        "Because of this, this simulation is very imperfect. You will notice things are much more bright then they should be.",
        "This tool exists so we have at least some form of baseline for accessability, it is nowhere near gospel.",
    };

    // tg: ColorBlindTester.tsx:33
    public static UiNode Render(TguiContext c)
    {
        string selected = c.Data.Str("selected");
        var notice = new UiNode(UiKind.NoticeBox) { Key = "warnings" };
        for (int i = 0; i < Warnings.Length; i++)
            notice.With(new UiNode(UiKind.Box) { Key = "warning:" + i, Text = Warnings[i] });

        var sections = new List<UiNode>();
        foreach (KeyValuePair<string, UiValue> detail in c.Data.Field("details")?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>())
        {
            string category = detail.Key;
            sections.Add(new UiNode(UiKind.Section)
            {
                Key = "category:" + category, Title = category,
                Buttons = category == selected
                    ? new UiNode(UiKind.Button) { Key = "clear:" + category, Icon = "times", Text = "Clear", Color = "bad", OnClick = () => c.Act("clear_matrix") }
                    : new UiNode(UiKind.Button) { Key = "select:" + category, Icon = "eye", Text = "Select", OnClick = () => c.Act("set_matrix", ("name", category)) },
            }.With(new UiNode(UiKind.Box) { Key = "details:" + category, Text = detail.Value.AsStr() }));
        }

        c.WindowTheme = "admin";
        return c.Window(600, 515, "Color Blindness Testing", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "notice" }.With(notice),
            new UiNode(UiKind.StackItem) { Key = "sections", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(sections))));
    }
}
