using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// The port's own window (DV799) for tg's View Tags page (code/modules/admin/tag.dm:57): Refresh, then one line per tagged datum:
// index: name | health (carbon: brute fire toxin oxygen in tg's colours) | area and coordinates | VV | UNTAG | MARK or Marked, and
// the type. "No datums tagged :(" when there are none.

public static class ViewTags
{
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        var lines = new List<UiNode>
        {
            new UiNode(UiKind.Button) { Key = "refresh", Icon = "sync", Text = "Refresh", OnClick = () => c.Act("refresh") },
        };

        IReadOnlyList<UiValue> tags = d.Arr("tags");
        if (tags.Count == 0)
            lines.Add(new UiNode(UiKind.Box) { Key = "none", Text = "No datums tagged :(" });

        foreach (UiValue tag in tags)
        {
            string index = TguiFormat.JsNumber(tag.Num("index"));
            string key = "tag:" + index;
            if (tag.Truthy("null"))
            {
                lines.Add(new UiNode(UiKind.Box) { Key = key, Text = index + ": Null reference - Check runtime logs!" });
                continue;
            }

            string target = tag.Str("ref");
            var parts = new List<UiNode>();
            void Text(string id, string text, string color = null) =>
                parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + id }.With(new UiNode(UiKind.Box) { Text = text, Color = color }));
            void Link(string id, string text, string action) =>
                parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + id }.With(new UiNode(UiKind.Button)
                {
                    Key = id + ":" + index, Text = text, OnClick = () => c.Act(action, ("ref", target)),
                }));

            Text("name", index + ": " + tag.Str("name") + " |");
            if (!(tag.Get("health")?.IsNull ?? true))
            {
                Text("health", "Health: " + TguiFormat.JsNumber(tag.Num("health")), "#ff0000");
                IReadOnlyList<UiValue> losses = tag.Arr("losses");
                string[] colors = { "#ff3333", "#ff9933", "#00cc66", "#00cccc" };
                for (int i = 0; i < losses.Count && i < colors.Length; i++)
                    Text("loss" + i, TguiFormat.JsNumber(losses[i].AsNum()), colors[i]);
                Text("health-end", "|");
            }
            if (tag.Str("coords").Length > 0)
                Text("coords", tag.Str("coords") + " |");
            if (tag.Str("info").Length > 0)
                Text("info", tag.Str("info") + " |");
            Link("vv", "VV", "vv");
            Link("untag", "UNTAG", "untag");
            if (tag.Truthy("marked"))
                parts.Add(new UiNode(UiKind.StackItem) { Key = "item-marked" }.With(new UiNode(UiKind.Box) { Bold = true, Text = "Marked" }));
            else
                Link("mark", "MARK", "mark");
            parts.Add(new UiNode(UiKind.StackItem) { Key = "item-type" }.With(new UiNode(UiKind.Box) { Bold = true, Text = "(" + tag.Str("type") + ")" }));

            lines.Add(new UiNode(UiKind.Stack) { Key = key, Align = "center", Wrap = true }.With(parts));
        }

        return c.Window(800, 480, "Tag Menu",
            new UiNode(UiKind.Section) { Key = "tags", Fill = true, Scrollable = true }.With(lines));
    }
}
