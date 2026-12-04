using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/SentienceFunBalloon.jsx: the admins' window of a
// sentience fun balloon (modules/admin/fun_balloon.dm:50 ui_data): the group's name, the range, whether the group becomes
// antagonists, and the pop. Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class SentienceFunBalloon
{
    // tg: SentienceFunBalloon.jsx:13
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        bool antag = data.Num("antag") != 0;
        var config = new UiNode(UiKind.Section) { Key = "config", Title = "Configure balloon effect:" }.With(new UiNode(UiKind.LabeledList).With(
            new UiNode(UiKind.LabeledItem) { Key = "name", Label = "Group name" }.With(new UiNode(UiKind.Input)
            {
                Key = "group_name", Fluid = true, TextValue = data.Str("group_name"),
                OnCommit = v => c.Act("group_name", ("updated_name", v ?? "")),
            }),
            new UiNode(UiKind.LabeledItem) { Key = "range", Label = "Effect range" }.With(new UiNode(UiKind.NumberInput)
            {
                Key = "effect_range", Width = "84px", Value = data.Num("range"), MinValue = 1, MaxValue = 100, Step = 1, StepPixelSize = 15,
                OnChange = v => c.Act("effect_range", ("updated_range", v)),
            }),
            new UiNode(UiKind.LabeledItem) { Key = "antag", Label = "Make group into antagonists?" }.With(new UiNode(UiKind.Button)
            {
                Key = "select_antag", Checkbox = antag, Icon = antag ? "user-secret" : "times", Text = antag ? "Yes" : "No",
                Selected = antag, OnClick = () => c.Act("select_antag"),
            })));
        var pop = new UiNode(UiKind.Section) { Key = "pop" }.With(c.ButtonConfirm("pop", new UiNode(UiKind.Button)
        {
            Key = "pop", Fluid = true, Icon = "magic", Color = "good", TextAlign = "center", Text = "Pop Balloon",
            OnClick = () => c.Act("pop"),
        }));
        // tg: SentienceFunBalloon.jsx:17  <Window title={'Sentience Fun Balloon'} width={400} height={200}>
        return c.Window(400, 200, "Sentience Fun Balloon", new UiNode(UiKind.Stack) { Key = "body", Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "config" }.With(config),
            new UiNode(UiKind.StackItem) { Key = "pop" }.With(pop)));
    }
}
