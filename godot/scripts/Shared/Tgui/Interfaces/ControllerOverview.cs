using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ControllerOverview/ (index.tsx, OverviewSection.tsx, SubsystemViews.tsx,
// SubsystemRow.tsx, SubsystemDialog.tsx, contants.ts, filters.ts): the Master Controller's overview, its subsystems with a name filter, a
// sort, bars for the timings, a page of each one's numbers and a View Variables button.
// DEVIATION(DV1043): the bars use the kit's progress bar and a row's tooltip is its icon's text under the name.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ControllerOverview
{
    // tg: contants.ts:8  SORTING_TYPES
    private static readonly (string Label, string Prop, bool InDeciseconds)[] Sorting =
    {
        ("Alphabetical", "name", false),
        ("Cost", "cost_ms", true),
        ("Init Order", "init_order", false),
        ("Last Fire", "last_fire", false),
        ("Next Fire", "next_fire", false),
        ("Tick Usage", "tick_usage", true),
        ("Avg Usage Per Tick", "usage_per_tick", true),
        ("Subsystem Overtime", "overtime", true),
    };

    // tg: index.tsx:13
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> subsystems = c.Data.Arr("subsystems");
        bool ascending = c.UseState("ascending", true);
        bool inactive = c.UseState("inactive", true);
        string query = c.UseState("query", "");
        bool smallValues = c.UseState("small", false);
        int sortType = Math.Clamp(c.UseState("sort", 0), 0, Sorting.Length - 1);
        (string label, string propName, bool inDeciseconds) = Sorting[sortType];
        bool bars = c.UseState("bars", inDeciseconds) && inDeciseconds;
        string selected = c.UseState("selected", "");

        // tg: index.tsx:34  onSelectionHandler
        void OnSort(string value)
        {
            int at = Array.FindIndex(Sorting, t => t.Label == value);
            if (at < 0)
                return;
            c.SetState("sort", at);
            c.SetState("ascending", !Sorting[at].InDeciseconds);
            c.SetState("small", Sorting[at].InDeciseconds);
            c.SetState("bars", Sorting[at].InDeciseconds);
        }

        // tg: SubsystemViews.tsx:24  the filtered, sorted subsystems
        double Value(UiValue s) => s.Num(propName);
        List<UiValue> sorted = subsystems
            .Where(s => s.Str("name").Contains(query ?? "", StringComparison.OrdinalIgnoreCase)
                && !(inactive && (s.Truthy("doesnt_fire") || !s.Truthy("can_fire")))
                && !(smallValues && inDeciseconds && Value(s) < 1))
            .ToList();
        sorted = (propName == "name"
            ? (ascending ? sorted.OrderBy(s => s.Str("name"), StringComparer.Ordinal) : sorted.OrderByDescending(s => s.Str("name"), StringComparer.Ordinal))
            : (ascending ? sorted.OrderBy(Value) : sorted.OrderByDescending(Value))).ToList();
        double currentMax = inDeciseconds && sorted.Count > 0 ? sorted.Max(Value) : 0;

        UiNode dialog = null;
        UiValue chosen = selected.Length > 0 ? subsystems.FirstOrDefault(s => s.Str("ref") == selected) : null;
        if (chosen != null)
            dialog = Dialog(c, chosen);

        var rows = new List<UiNode>();
        foreach (UiValue subsystem in sorted)
            rows.Add(Row(c, subsystem, propName, sortType, bars, currentMax));

        UiNode content = new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "overview" }.With(Overview(c, subsystems)),
            new UiNode(UiKind.StackItem) { Key = "filters" }.With(new UiNode(UiKind.Section).With(new UiNode(UiKind.Stack) { Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "search" }.With(new UiNode(UiKind.Input)
                {
                    Key = "query", Tooltip = "By name", TextValue = query, OnInput = v => c.SetState("query", v ?? ""), Width = "85%",
                }),
                new UiNode(UiKind.StackItem) { Key = "toggles" }.With(
                    new UiNode(UiKind.Button) { Key = "small", Disabled = !inDeciseconds, Selected = smallValues, Tooltip = "Hide values under 1", Icon = smallValues ? "eye-slash" : "eye", Text = "Small", OnClick = () => c.SetState("small", !smallValues) },
                    new UiNode(UiKind.Button) { Key = "inactive", Selected = inactive, Tooltip = "Hide offline/paused", Icon = inactive ? "eye-slash" : "eye", Text = "Inactive", OnClick = () => c.SetState("inactive", !inactive) }),
                new UiNode(UiKind.StackItem) { Key = "sorting" }.With(
                    new UiNode(UiKind.Dropdown) { Key = "sort", Options = Sorting.Select(t => t.Label).ToList(), TextValue = label, OnSelected = OnSort },
                    new UiNode(UiKind.Button) { Key = "ascending", Selected = ascending, Text = "Ascending", OnClick = () => c.SetState("ascending", true) },
                    new UiNode(UiKind.Button) { Key = "descending", Selected = !ascending, Text = "Descending", OnClick = () => c.SetState("ascending", false) })))),
            new UiNode(UiKind.StackItem) { Key = "views", Grow = 1 }.With(new UiNode(UiKind.Section)
            {
                Key = "subsystems", Fill = true, Scrollable = true, Title = "Subsystem Overview",
                Buttons = new UiNode(UiKind.Stack) { Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "count", Color = "label", Text = "(" + sorted.Count + " / " + subsystems.Count + ")" },
                    new UiNode(UiKind.StackItem) { Key = "bars" }.With(new UiNode(UiKind.Button) { Key = "bars-button", Disabled = !inDeciseconds, Icon = "bars", Selected = bars, Text = "Bars", OnClick = () => c.SetState("bars", !bars) })),
            }.With(new UiNode(UiKind.Table).With(rows))));

        if (dialog != null)
            content.With(dialog);
        return c.Window(500, 600, "Controller Overview", content);
    }

    // tg: OverviewSection.tsx:7
    private static UiNode Overview(TguiContext c, IReadOnlyList<UiValue> subsystems)
    {
        bool fast = c.Data.Truthy("fast_update");
        double rolling = c.Data.Num("rolling_length");
        double avgUsage = subsystems.Sum(s => s.Num("usage_per_tick"));
        double overallOverrun = subsystems.Sum(s => s.Num("overtime"));
        string seconds = (rolling / 10).ToString("0.00", CultureInfo.InvariantCulture);
        return new UiNode(UiKind.Section)
        {
            Key = "master", Fill = true, Title = "Master Overview",
            Buttons = new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "fast" }.With(new UiNode(UiKind.Button) { Key = "fast-button", Tooltip = "Fast Update", Checkbox = fast, Color = fast ? "average" : null, Text = "Fast", OnClick = () => c.Act("toggle_fast_update") }),
                new UiNode(UiKind.StackItem) { Key = "length-label", Text = "Average (s):" },
                new UiNode(UiKind.StackItem) { Key = "length" }.With(new UiNode(UiKind.Input)
                {
                    Key = "rolling-length", Tooltip = "Average: " + seconds + " Second(s)", TextValue = seconds, CommitOnly = true, Width = "70px",
                    OnCommit = v => c.Act("set_rolling_length", ("rolling_length", v ?? "")),
                })),
        }.With(new UiNode(UiKind.Stack) { Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "left", Grow = 1 }.With(new UiNode(UiKind.LabeledList).With(
                new UiNode(UiKind.LabeledItem) { Key = "world-time", Label = "World Time" }.With(new UiNode(UiKind.Box) { Text = c.Data.Num("world_time").ToString("0.0", CultureInfo.InvariantCulture) }),
                new UiNode(UiKind.LabeledItem) { Key = "map-cpu", Label = "Map CPU" }.With(new UiNode(UiKind.Box) { Text = c.Data.Num("map_cpu").ToString("0.00", CultureInfo.InvariantCulture) + "%" }))),
            new UiNode(UiKind.StackItem) { Key = "right", Grow = 1 }.With(new UiNode(UiKind.LabeledList).With(
                new UiNode(UiKind.LabeledItem) { Key = "avg", Label = "Overall Avg Usage" }.With(new UiNode(UiKind.Box) { Text = avgUsage.ToString("0.00", CultureInfo.InvariantCulture) + "%" }),
                new UiNode(UiKind.LabeledItem) { Key = "overrun", Label = "Overall Overrun" }.With(new UiNode(UiKind.Box) { Text = overallOverrun.ToString("0.00", CultureInfo.InvariantCulture) + "%" })))));
    }

    // tg: SubsystemRow.tsx:22
    private static UiNode Row(TguiContext c, UiValue subsystem, string propName, int sortType, bool showBars, double max)
    {
        string name = subsystem.Str("name");
        string id = subsystem.Str("ref");
        string icon = "play";
        string color = "good";
        string tooltip = "Operational";
        if (!subsystem.Truthy("initialized"))
        {
            icon = "circle-exclamation";
            color = "darkgreen";
            tooltip = "Not initialized";
        }
        else if (subsystem.Truthy("doesnt_fire"))
        {
            icon = "check";
            color = "grey";
            tooltip = "Does not fire";
        }
        else if (!subsystem.Truthy("can_fire"))
        {
            icon = "pause";
            color = "grey";
            tooltip = "Paused";
        }

        double value = subsystem.Num(propName);
        string valueDisplay;
        IReadOnlyList<(string Color, double From, double To)> ranges = null;
        if (showBars)
        {
            if (sortType == 1) // Cost
            {
                valueDisplay = value.ToString("0.00", CultureInfo.InvariantCulture) + "ms";
                ranges = new[] { ("average", 75.0, 124.99), ("bad", 125.0, double.PositiveInfinity) };
            }
            else
            {
                valueDisplay = value.ToString("0.00", CultureInfo.InvariantCulture) + "%";
                ranges = new[] { ("average", 10.0, 24.99), ("bad", 25.0, double.PositiveInfinity) };
            }
        }
        else
            valueDisplay = propName == "name" ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);

        UiNode pick = showBars
            ? new UiNode(UiKind.ProgressBar) { Key = "bar:" + id, Value = value, MaxValue = Math.Max(max, 1e-9), Ranges = ranges, Text = name + " " + valueDisplay, OnClick = () => c.SetState("selected", id) }
            : new UiNode(UiKind.Button) { Key = "name:" + id, Fluid = true, Text = sortType == 0 ? name : name + "  " + valueDisplay, OnClick = () => c.SetState("selected", id) };
        return new UiNode(UiKind.TableRow) { Key = "row:" + id }.With(
            new UiNode(UiKind.TableCell) { Key = "icon:" + id }.With(new UiNode(UiKind.Icon) { Key = "state:" + id, Icon = icon, Color = color, Tooltip = tooltip }),
            new UiNode(UiKind.TableCell) { Key = "name-cell:" + id }.With(pick),
            new UiNode(UiKind.TableCell) { Key = "vv:" + id }.With(new UiNode(UiKind.Button) { Key = "vv-button:" + id, Icon = "wrench", Tooltip = "View Variables", OnClick = () => c.Act("view_variables", ("ref", id)) }));
    }

    // tg: SubsystemDialog.tsx:20
    private static UiNode Dialog(TguiContext c, UiValue subsystem)
    {
        static string F(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        var list = new UiNode(UiKind.LabeledList).With(
            new UiNode(UiKind.LabeledItem) { Key = "init", Label = "Init Order" }.With(new UiNode(UiKind.Box) { Text = subsystem.Num("init_order").ToString("0.##", CultureInfo.InvariantCulture) }),
            new UiNode(UiKind.LabeledItem) { Key = "last", Label = "Last Fire" }.With(new UiNode(UiKind.Box) { Text = subsystem.Num("last_fire").ToString("0.##", CultureInfo.InvariantCulture) }),
            new UiNode(UiKind.LabeledItem) { Key = "next", Label = "Next Fire" }.With(new UiNode(UiKind.Box) { Text = subsystem.Num("next_fire").ToString("0.##", CultureInfo.InvariantCulture) }),
            new UiNode(UiKind.LabeledItem) { Key = "cost", Label = "Cost" }.With(new UiNode(UiKind.Box) { Text = F(subsystem.Num("cost_ms")) + "ms" }),
            new UiNode(UiKind.LabeledItem) { Key = "tick", Label = "Tick Usage" }.With(new UiNode(UiKind.Box) { Text = F(subsystem.Num("tick_usage")) + "%" }),
            new UiNode(UiKind.LabeledItem) { Key = "avg", Label = "Avg Usage Per Tick" }.With(new UiNode(UiKind.Box) { Text = F(subsystem.Num("usage_per_tick")) + "%" }),
            new UiNode(UiKind.LabeledItem) { Key = "over", Label = "Tick Overrun" }.With(new UiNode(UiKind.Box) { Text = F(subsystem.Num("overtime")) + "%" }));
        string failure = subsystem.Str("initialization_failure_message");
        if (failure.Length > 0)
            list.With(new UiNode(UiKind.LabeledItem) { Key = "failure", Label = "", LabelColor = "bad" }.With(new UiNode(UiKind.Box) { Color = "bad", Text = failure }));
        void Close() => c.SetState("selected", "");
        return new UiNode(UiKind.Modal) { Key = "dialog" }.With(
            new UiNode(UiKind.Stack) { Key = "title" }.With(
                new UiNode(UiKind.StackItem) { Key = "name", Grow = 1, FontSize = "22px", Text = subsystem.Str("name") },
                new UiNode(UiKind.StackItem) { Key = "x" }.With(new UiNode(UiKind.Button) { Key = "x-button", Color = "bad", Icon = "times", OnClick = Close })),
            new UiNode(UiKind.Divider) { Key = "divider" },
            new UiNode(UiKind.Box) { Key = "numbers" }.With(list),
            new UiNode(UiKind.Button) { Key = "close", Color = "good", Text = "Close", OnClick = Close });
    }
}
