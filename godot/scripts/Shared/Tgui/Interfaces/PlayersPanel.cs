using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// The port's own window (DV912) for tg's Player Panel list (code/modules/admin/player_panel.dm): the title line with Check antagonists
// and the lobby kicks, a search box that filters on the row's name, real name, key, job and old names (tg's filter_data), and one
// entry per mob with a key: "name - real name - key (job)", the details tg shows on hover, the Antagonist flag and the links
// PP N VV SP TP (BP for a cyborg) PM SM FLW LOGS.

public static class PlayersPanel
{
    public static UiNode Render(TguiContext c)
    {
        string search = c.UseState("search", "");
        var lines = new List<UiNode>
        {
            new UiNode(UiKind.Box) { Key = "title", Bold = true, FontSize = 1.5, Text = "Player panel" },
            new UiNode(UiKind.Stack) { Key = "top", Align = "center", Wrap = true }.With(
                new UiNode(UiKind.StackItem) { Key = "item-check" }.With(new UiNode(UiKind.Button)
                    { Key = "check", Text = "Check antagonists", OnClick = () => c.Act("check_antagonist") }),
                new UiNode(UiKind.StackItem) { Key = "item-kick-text" }.With(new UiNode(UiKind.Box) { Text = "Kick in lobby:" }),
                new UiNode(UiKind.StackItem) { Key = "item-kick-all" }.With(new UiNode(UiKind.Button)
                    { Key = "kick-all", Text = "everyone", OnClick = () => c.Act("kick_lobby", ("afkonly", 0)) }),
                new UiNode(UiKind.StackItem) { Key = "item-kick-afk" }.With(new UiNode(UiKind.Button)
                    { Key = "kick-afk", Text = "AFKers", OnClick = () => c.Act("kick_lobby", ("afkonly", 1)) })),
            new UiNode(UiKind.Input)
                { Key = "search", Fluid = true, Tooltip = "Search...", TextValue = search, OnInput = v => c.SetState("search", v) },
        };

        int shown = 0;
        foreach (UiValue p in c.Data.Arr("players"))
        {
            if (search.Length > 0 && !p.Str("filter").Contains(search, StringComparison.OrdinalIgnoreCase))
                continue;
            string id = p.Str("ref");
            UiNode Link(string key, string text, string action) =>
                new UiNode(UiKind.StackItem) { Key = "item-" + key + ":" + id }.With(new UiNode(UiKind.Button)
                    { Key = key + ":" + id, Text = text, OnClick = () => c.Act(action, ("ref", id)) });

            var links = new List<UiNode> { Link("pp", "PP", "pp"), Link("n", "N", "notes"), Link("vv", "VV", "vv"), Link("sp", "SP", "skill"), Link("tp", "TP", "traitor") };
            if (p.Truthy("borg"))
                links.Add(Link("bp", "BP", "borgpanel"));
            links.Add(Link("pm", "PM", "pm"));
            links.Add(Link("sm", "SM", "subtle"));
            links.Add(Link("flw", "FLW", "follow"));
            links.Add(Link("logs", "LOGS", "logs"));

            var entry = new List<UiNode>
            {
                new UiNode(UiKind.Box) { Key = "head:" + id, Bold = true, Text = p.Str("name") + " - " + p.Str("rname") + " - " + p.Str("key") + " (" + p.Str("job") + ")" },
                new UiNode(UiKind.Box) { Key = "detail:" + id, Text = "Real name " + p.Str("rname") + " | Played by " + p.Str("key") + " (" + p.Str("ip") + ") | Old names: " + p.Str("old_names") },
            };
            if (p.Truthy("antag"))
                entry.Add(new UiNode(UiKind.Box) { Key = "antag:" + id, Bold = true, Color = "red", Text = "Antagonist" });
            entry.Add(new UiNode(UiKind.Stack) { Key = "links:" + id, Wrap = true }.With(links));
            lines.Add(new UiNode(UiKind.Section) { Key = "player:" + id }.With(entry));
            shown++;
        }
        if (shown == 0)
            lines.Add(new UiNode(UiKind.Box) { Key = "none", Text = "No players." });

        return c.Window(600, 480, "Player Panel",
            new UiNode(UiKind.Section) { Key = "players", Fill = true, Scrollable = true }.With(lines));
    }
}
