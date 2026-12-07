using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// tg's Box is a block whose inline children sit in a row and wrap: tgui-core's plain Buttons and its non-fluid ImageButtons with no text (the Techweb
/// window's design icons, TechNode.tsx). The decision is <see cref="UiNode.FlowsInline"/>; the Godot renderer flows the Box when it says so,
/// else stacks the children one under another (the R&amp;D console drew a node's designs one per line).
/// </summary>
public class BoxFlowTests
{
    private static UiNode Icon(string key, bool fluid = false) => new(UiKind.ImageButton) { Key = key, Fluid = fluid, DmIcon = "design32x32", DmIconState = key };

    [Fact]
    public void PictureOnlyImageButtonsFlowInARow()
    {
        Assert.True(UiNode.FlowsInline(new[] { Icon("a"), Icon("b") }));
        Assert.False(UiNode.FlowsInline(new[] { Icon("a") })); // one child: nothing to flow
        Assert.False(UiNode.FlowsInline(new[] { Icon("a"), Icon("b", fluid: true) }));
        Assert.False(UiNode.FlowsInline(new[] { Icon("a"), Icon("b").With(new UiNode(UiKind.Box) { Text = "name" }) })); // one with content is a wide button
        Assert.False(UiNode.FlowsInline(new[] { Icon("a"), new UiNode(UiKind.Button) { Key = "b" } })); // mixed kinds keep their own layout
        Assert.True(UiNode.FlowsInline(new[] { new UiNode(UiKind.Button) { Key = "a" }, new UiNode(UiKind.Button) { Key = "b" } })); // tg's plain buttons, as before
        Assert.False(UiNode.FlowsInline(new[] { new UiNode(UiKind.Button) { Key = "a" }, new UiNode(UiKind.Button) { Key = "b", Fluid = true } }));
    }

    [Fact]
    public void ANodesDesignIconsInTheTechwebWindowFlowInARow()
    {
        string json = ResearchWindowsTests.TechwebJson
            .Replace("\"/datum/techweb_node/robotics\"],", "\"/datum/techweb_node/robotics\",\"/datum/design/mech_part\"],")
            .Replace("\"unlocked_designs\":[3]", "\"unlocked_designs\":[3,5]")
            .Replace("\"design_cache\":{", "\"design_cache\":{\"5\":[\"Mech Part\",{\"iron\":1000},16,1,\"mech_part\"],");
        var context = new TguiContext(1, "Techweb", "device", 2, UiValue.FromJson(json), (_, _) => { }, new TguiLocalState());
        UiNode tree = Techweb.Render(context);
        UiNode designs = tree.Walk().First(n => n.Key == "node:/datum/techweb_node/robotics").Walk().First(n => n.Key == "designs");
        Assert.Equal(2, designs.Children.Count);
        Assert.True(UiNode.FlowsInline(designs.Children));
    }
}
