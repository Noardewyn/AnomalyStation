using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/BehaviorTreeViewer/ (index.tsx, types.ts), the admin's Behavior Tree
// Viewer: pick a mob with an AI controller by clicking it, then its tree of selectors, sequences, decorators and leaves with the node that
// is running, and its blackboard.
// DEVIATION(DV1043): the tree is an indented list, not boxes on a plane joined by wires (a node's priority is its number among its siblings);
// the leaves that fired since the last update are marked, not faded out over time.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class BehaviorTreeViewer
{
    // tg: types.ts:19  BT_NODE_*
    private static readonly string[] NodeTypes = { "Selector", "Sequence", "Parallel", "Decorator", "Leaf", "Subtree", "Subplan" };

    // tg: types.ts:36  BT_ABORT_*
    private static readonly string[] Aborts = { "", "abort self", "abort lower priority", "abort both" };

    // how deep the list goes (the server sends at most 2000 nodes of any tree)
    private const int MaxDepth = 40;

    // tg: index.tsx:560  BehaviorTreeViewer
    public static UiNode Render(TguiContext c)
    {
        string mob = c.Data.Str("mob_name");
        bool hasTarget = c.Data.Field("mob_name") is { Truthy: true };
        bool awaiting = c.Data.Truthy("awaiting_pick");
        double active = c.Data.Num("active_execution_index");
        var fired = new HashSet<double>(c.Data.Arr("fired_indices").Select(v => v.AsNum()));
        var nodes = c.Data.Arr("nodes").ToDictionary(n => n.Num("exec_index"), n => n);

        // the nodes that fired are remembered while the window is open: the server's list drains at each update
        var recent = c.UseState("recent", new HashSet<double>());
        recent.UnionWith(fired);
        c.Local.SetQuiet("recent", recent);

        var tree = new List<UiNode>();
        void Walk(double index, int depth)
        {
            if (depth > MaxDepth || !nodes.TryGetValue(index, out UiValue node))
                return;
            int type = (int)node.Num("node_type");
            double last = node.Truthy("last_exec_index") ? node.Num("last_exec_index") : index;
            bool running = active >= index && active <= last && active > 0;
            string text = new string(' ', depth * 4) + (depth > 0 ? "- " : "") + "#" + (int)node.Num("priority") + " " + node.Str("label")
                + " [" + (type >= 0 && type < NodeTypes.Length ? NodeTypes[type] : "?") + "]";
            int abort = (int)node.Num("observer_abort");
            if (abort > 0 && abort < Aborts.Length)
                text += " (" + Aborts[abort] + ")";
            if (node.Truthy("invert"))
                text += " (inverted)";
            tree.Add(new UiNode(UiKind.Box)
            {
                Key = "node:" + index.ToString(CultureInfo.InvariantCulture), Text = text, Bold = running,
                Color = running ? "good" : recent.Contains(index) ? "average" : null,
            });
            foreach (UiValue child in node.Arr("children"))
                Walk(child.AsNum(), depth + 1);
        }
        foreach (UiValue root in c.Data.Arr("roots"))
            Walk(root.AsNum(), 0);

        var blackboard = new UiNode(UiKind.LabeledList);
        foreach (UiValue entry in c.Data.Arr("blackboard"))
            blackboard.With(new UiNode(UiKind.LabeledItem) { Key = "bb:" + entry.Str("key"), Label = entry.Str("key") }.With(new UiNode(UiKind.Box) { Text = entry.Str("value") }));

        c.WindowTheme = "admin";
        return c.Window(900, 700, "Behavior Tree Viewer", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "top" }.With(new UiNode(UiKind.Section) { Title = hasTarget ? mob : "No target" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "pick" }.With(new UiNode(UiKind.Button) { Key = "pick-button", Icon = "crosshairs", Selected = awaiting, Text = awaiting ? "Click a mob..." : "Pick Target", OnClick = () => c.Act("pick_target") }),
                new UiNode(UiKind.StackItem) { Key = "clear" }.With(new UiNode(UiKind.Button) { Key = "clear-button", Icon = "times", Disabled = !hasTarget, Text = "Clear", OnClick = () => { recent.Clear(); c.Act("clear"); } }),
                new UiNode(UiKind.StackItem) { Key = "type", Color = "label", Text = c.Data.Str("controller_type") }))),
            new UiNode(UiKind.StackItem) { Key = "tree", Grow = 1 }.With(new UiNode(UiKind.Section) { Title = "Tree", Fill = true, Scrollable = true }.With(tree.Count > 0 ? tree : new List<UiNode> { new UiNode(UiKind.Box) { Key = "none", Color = "label", Text = "Pick a mob that has an AI controller." } })),
            new UiNode(UiKind.StackItem) { Key = "blackboard" }.With(new UiNode(UiKind.Section) { Title = "Blackboard", Height = "180px", Scrollable = true }.With(blackboard))));
    }
}
