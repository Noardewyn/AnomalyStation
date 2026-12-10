using System.Collections.Generic;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Achievements.tsx, the Check achievements window: a tab per
// category of awards (each with its icon, locked or unlocked, or how many times a score was earned), the high scores and the progress
// scores (the Fishdex, the PDA themes). The icons come as their .dmi file and state, not tg's sprite sheet class (DV1300).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Achievements
{
    // tg: Achievements.tsx:61
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        List<string> categories = data.Arr("categories").Select(x => x.Text ?? "").ToList();
        // useState(categories[0])
        string selected = c.Local.Get<string>("selectedCategory", null) ?? categories.FirstOrDefault() ?? "High Scores";

        var tabs = new UiNode(UiKind.Tabs) { Key = "tabs" };
        foreach (string category in categories.Append("High Scores").Append("Progress"))
            tabs.With(new UiNode(UiKind.Tab)
            {
                Key = "tab:" + category,
                Text = category,
                Selected = selected == category,
                OnClick = () => c.SetState("selectedCategory", category),
            });

        UiNode body = selected switch
        {
            "High Scores" => HighScoreTable(c),
            "Progress" => ProgressTable(c),
            _ => AchievementTable(c, selected),
        };
        return c.Window(540, 680, "Achievements", new UiNode(UiKind.Box) { Key = "content", Scrollable = true }.With(tabs, body));
    }

    // tg: Achievements.tsx:106
    private static UiNode AchievementTable(TguiContext c, string category)
    {
        var table = new UiNode(UiKind.Table) { Key = "achievements" };
        foreach (UiValue achievement in c.Data.Arr("achievements").Where(x => x.Str("category") == category))
        {
            double value = achievement.Num("value");
            string status = achievement.Truthy("score")
                ? (value > 0 ? $"Earned {TguiFormat.JsNumber(value)} times" : "Locked")
                : (achievement.Truthy("value") ? "Unlocked" : "Locked");
            bool good = achievement.Truthy("score") ? value > 0 : achievement.Truthy("value");
            var text = new UiNode(UiKind.TableCell) { Key = "text" }.With(
                new UiNode(UiKind.Box) { Key = "name", Text = achievement.Str("name"), Bold = true, FontSize = "20px" },
                new UiNode(UiKind.Box) { Key = "desc", Text = achievement.Str("desc"), Wrap = true },
                new UiNode(UiKind.Box) { Key = "status", Text = status, Color = good ? "good" : "bad" });
            if (!string.IsNullOrEmpty(achievement.Str("achieve_info")))
                text.With(new UiNode(UiKind.Box)
                {
                    Key = "info",
                    Text = achievement.Str("achieve_info"),
                    Tooltip = achievement.Str("achieve_tooltip"),
                    FontSize = "90%",
                    Opacity = 0.8,
                });
            table.With(new UiNode(UiKind.TableRow) { Key = "award:" + achievement.Str("name") }.With(
                new UiNode(UiKind.TableCell) { Key = "icon" }.With(new UiNode(UiKind.Box)
                {
                    Key = "picture",
                    DmIcon = achievement.Str("icon"),
                    DmIconState = achievement.Str("icon_state"),
                    Width = "76px",
                    Height = "76px",
                }),
                text));
        }
        return table;
    }

    // tg: Achievements.tsx:146
    private static UiNode ProgressTable(TguiContext c)
    {
        IReadOnlyList<UiValue> progresses = c.Data.Arr("progresses");
        if (progresses.Count == 0)
            return new UiNode(UiKind.Fragment) { Key = "progress" };
        int index = System.Math.Clamp(c.Local.Get("progressIndex", 0), 0, progresses.Count - 1);
        UiValue progress = progresses[index];
        double percent = progress.Num("percent");

        var tabs = new UiNode(UiKind.Tabs) { Key = "progress-tabs", Vertical = true };
        for (int i = 0; i < progresses.Count; i++)
        {
            int tab = i;
            tabs.With(new UiNode(UiKind.Tab)
            {
                Key = "progress-tab:" + progresses[i].Str("name"),
                Text = progresses[i].Str("name"),
                Selected = index == i,
                OnClick = () => c.SetState("progressIndex", tab),
            });
        }

        var entries = new UiNode(UiKind.Table) { Key = "entries" };
        foreach (UiValue entry in progress.Arr("entries"))
            entries.With(new UiNode(UiKind.TableRow) { Key = "entry:" + entry.Str("name"), Candystripe = true }.With(
                new UiNode(UiKind.TableCell) { Key = "picture", Width = "128px" }.With(new UiNode(UiKind.Box)
                {
                    Key = "icon",
                    DmIcon = entry.Str("icon"),
                    DmIconState = entry.Str("icon_state"),
                    Width = TguiFormat.JsNumber(entry.Num("width")) + "px",
                    Height = TguiFormat.JsNumber(entry.Num("height")) + "px",
                    Color = entry.Truthy("known") ? null : "#000000", // tg's unknown fish icon: the fish's dark outline
                }),
                new UiNode(UiKind.TableCell) { Key = "name" }.With(
                    new UiNode(UiKind.Box) { Key = "text", Text = entry.Str("name"), Bold = true, FontSize = "16px" })));

        return new UiNode(UiKind.Stack) { Key = "progress" }.With(
            new UiNode(UiKind.StackItem) { Key = "tabs" }.With(tabs),
            new UiNode(UiKind.StackItem) { Key = "bar", Grow = 1 }.With(
                new UiNode(UiKind.ProgressBar)
                {
                    Key = "percent",
                    Value = percent,
                    MinValue = 0,
                    MaxValue = 1,
                    // tgui-core's gold: yellow here
                    Ranges = new[] { ("yellow", 0.97, double.PositiveInfinity), ("good", double.NegativeInfinity, 0.97) },
                    Text = progress.Str("value_text"),
                    FontSize = "15px",
                },
                entries));
    }

    // tg: Achievements.tsx:208
    private static UiNode HighScoreTable(TguiContext c)
    {
        IReadOnlyList<UiValue> highscores = c.Data.Arr("highscores");
        if (highscores.Count == 0)
            return new UiNode(UiKind.Fragment) { Key = "highscores" };
        string userKey = c.Data.Str("user_key");
        int index = System.Math.Clamp(c.Local.Get("highScoreIndex", 0), 0, highscores.Count - 1);

        var tabs = new UiNode(UiKind.Tabs) { Key = "score-tabs", Vertical = true };
        for (int i = 0; i < highscores.Count; i++)
        {
            int tab = i;
            tabs.With(new UiNode(UiKind.Tab)
            {
                Key = "score-tab:" + highscores[i].Str("name"),
                Text = highscores[i].Str("name"),
                Selected = index == i,
                OnClick = () => c.SetState("highScoreIndex", tab),
            });
        }

        var table = new UiNode(UiKind.Table) { Key = "scores" }.With(
            new UiNode(UiKind.TableRow) { Key = "header", Bold = true }.With(
                new UiNode(UiKind.TableCell) { Key = "h-rank", Text = "#", TextAlign = "center" },
                new UiNode(UiKind.TableCell) { Key = "h-key", Text = "Key", TextAlign = "center" },
                new UiNode(UiKind.TableCell) { Key = "h-score", Text = "Score", TextAlign = "center" }));
        int rank = 0;
        foreach (UiValue score in highscores[index].Arr("scores"))
        {
            string ckey = score.Str("ckey");
            var keyCell = new UiNode(UiKind.TableCell) { Key = "key", TextAlign = "center", Color = ckey == userKey ? "green" : null };
            if (rank == 0)
                keyCell.With(new UiNode(UiKind.Icon) { Key = "crown-l", Icon = "crown", Color = "yellow" });
            keyCell.With(new UiNode(UiKind.Box) { Key = "ckey", Text = ckey, Color = ckey == userKey ? "green" : null });
            if (rank == 0)
                keyCell.With(new UiNode(UiKind.Icon) { Key = "crown-r", Icon = "crown", Color = "yellow" });
            table.With(new UiNode(UiKind.TableRow) { Key = "score:" + ckey, Candystripe = true }.With(
                new UiNode(UiKind.TableCell) { Key = "rank", Text = (rank + 1).ToString(), Color = "label", TextAlign = "center" },
                keyCell,
                new UiNode(UiKind.TableCell) { Key = "value", Text = TguiFormat.JsNumber(score.Num("value")), TextAlign = "center" }));
            rank++;
        }

        return new UiNode(UiKind.Stack) { Key = "highscores" }.With(
            new UiNode(UiKind.StackItem) { Key = "tabs" }.With(tabs),
            new UiNode(UiKind.StackItem) { Key = "table", Grow = 1 }.With(table));
    }
}
