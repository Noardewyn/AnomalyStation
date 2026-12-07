using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/SpawnPanel/ (index.tsx, CreateObject.tsx, CreateObjectSettings.tsx,
// CreateObjectAdvancedSettings.tsx, constants.tsx): the amount, direction, offset and name, the SPAWN button with the place to spawn at,
// the precise-mode buttons, the object search with its preview and the advanced settings (icon, icon state, scale). DEVIATIONS: the
// TSX fetches the JSON asset of every obj, turf and mob and fuzzy-searches it; the types are too many for a window's data, so the
// server searches and sends the first matches (the search settings go to it as the "search" act). The settings the TSX keeps in the
// browser's storage (the last search, place and offset) are kept only while the window is open. The hover icon tooltips of the list
// are the Icons toggle's small pictures before each entry.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class SpawnPanel
{
    // tg: constants.tsx
    private static readonly string[] SpawnLocationOptions =
    {
        "Current location", "Current location (droppod)", "In own mob's hand", "At a marked object", "In the marked object",
        "Targeted location", "Targeted location (droppod)", "In targeted mob's hand",
    };

    private static readonly Dictionary<string, string> SpawnLocationIcons = new()
    {
        ["Current location"] = "map-marker", ["Current location (droppod)"] = "parachute-box", ["In own mob's hand"] = "hand-holding",
        ["At a marked object"] = "floppy-disk", ["In the marked object"] = "floppy-disk", ["Targeted location"] = "crosshairs",
        ["Targeted location (droppod)"] = "crosshairs", ["In targeted mob's hand"] = "crosshairs",
    };

    private static readonly int[] DirValues = { 1, 5, 4, 6, 2, 10, 8, 9 };
    private static readonly Dictionary<int, int> DirectionRotation = new() { [1] = 0, [5] = 45, [4] = 90, [6] = 135, [2] = 180, [10] = 225, [8] = 270, [9] = 315 };
    private static readonly Dictionary<int, string> DirectionNames = new()
    {
        [1] = "NORTH", [2] = "SOUTH", [4] = "EAST", [8] = "WEST", [5] = "NORTHEAST", [6] = "SOUTHEAST", [9] = "NORTHWEST", [10] = "SOUTHWEST",
    };

    private static readonly string[] Kinds = { "Objects", "Turfs", "Mobs" };
    private static readonly Dictionary<string, string> KindNames = new() { ["Objects"] = "Search objects", ["Turfs"] = "Search turfs", ["Mobs"] = "Search mobs" };

    // tg: CreateObjectSettings.tsx:60  parseOffset: "x, y, z" as three whole numbers
    private static double[] ParseOffset(string text)
    {
        var parts = new List<double>();
        if (text.Trim().Length > 0)
            foreach (string part in text.Split(','))
                parts.Add(int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : double.NaN);
        while (parts.Count < 3)
            parts.Add(0);
        return parts.Take(3).Select(p => double.IsNaN(p) ? 0 : p).ToArray();
    }

    // tg: index.tsx:21
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        string preciseMode = d.Str("precise_mode", "Off");
        bool anyPrecise = preciseMode != "Off";
        bool targetPrecise = preciseMode == "Target";
        bool markPrecise = preciseMode == "Mark";
        bool copyPrecise = preciseMode == "Copy";

        // CreateObjectSettings.tsx:40  the settings the window keeps
        int amount = c.UseState("amount", 1);
        int cordsType = c.UseState("cordsType", 0);
        string spawnLocation = c.UseState("spawnLocation", "Current location");
        int direction = c.UseState("direction", 0);
        string objectName = c.UseState("objectName", "");
        string offset = c.UseState("offset", "");
        // CreateObject.tsx:39  the search settings
        string query = c.UseState("query", "");
        string kind = c.UseState("kind", "Objects");
        bool searchByType = c.UseState("searchBy", false);
        bool hideMapping = c.UseState("hideMapping", false);
        bool showIcons = c.UseState("showIcons", false);
        bool showPreview = c.UseState("showPreview", false);
        bool advanced = c.UseState("advanced", false);

        double iconSize = d.Num("iconSize", 100);
        bool applyIcon = d.Truthy("apply_icon_override");
        string selectedObj = d.Str("selected_object");

        bool isTargetMode = spawnLocation is "Targeted location" or "Targeted location (droppod)" or "In targeted mob's hand";
        bool isMarkLocation = spawnLocation is "At a marked object" or "In the marked object";

        // CreateObjectSettings.tsx:78  sendUpdatedSettings: every setting, with the changed ones over it
        (string, object)[] Settings(Dictionary<string, object> changed = null)
        {
            var settings = new Dictionary<string, object>
            {
                ["atom_amount"] = (double)amount,
                ["offset_type"] = cordsType != 0 ? "Absolute offset" : "Relative offset",
                ["where_target_type"] = spawnLocation,
                ["atom_dir"] = (double)DirValues[direction],
                ["offset"] = UiValue.ListOf(ParseOffset(offset).Select(UiValue.Of)),
                ["atom_name"] = objectName,
                ["atom_icon_size"] = iconSize,
                ["apply_icon_override"] = applyIcon,
            };
            if (changed != null)
                foreach (KeyValuePair<string, object> kv in changed)
                    settings[kv.Key] = kv.Value;
            return settings.Select(kv => (kv.Key, kv.Value)).ToArray();
        }
        void Send(string key, object value) => c.Act("update-settings", Settings(new Dictionary<string, object> { [key] = value }));
        void SendSearch(string newQuery = null, string newKind = null, bool? newByType = null, bool? newHide = null) =>
            c.Act("search", ("query", newQuery ?? query), ("kind", newKind ?? kind), ("by_type", newByType ?? searchByType), ("hide_mapping", newHide ?? hideMapping));
        void DisablePreciseMode()
        {
            if (targetPrecise)
                c.Act("toggle-precise-mode", ("newPreciseType", "Off"));
        }

        // CreateObjectSettings.tsx:226  handleSpawn
        void HandleSpawn()
        {
            c.Act("update-settings", Settings());
            if (!isTargetMode)
                c.Act("create-atom-action", Settings());
            else if (targetPrecise)
                c.Act("toggle-precise-mode", ("newPreciseType", "Off"));
            else
                c.Act("toggle-precise-mode", ("newPreciseType", "Target"), ("where_target_type", spawnLocation));
        }

        UiNode Cell(string key, UiNode content, string width = null) => new UiNode(UiKind.StackItem) { Key = key, Width = width }.With(content);
        UiNode Label(string key, string text) => new UiNode(UiKind.StackItem) { Key = key, Width = "56px" }.With(new UiNode(UiKind.Box) { Text = text });

        // CreateObjectSettings.tsx:288  the amount and direction row
        UiNode amountRow = new UiNode(UiKind.Stack) { Key = "amount-row", Align = "center" }.With(
            Label("label", "Amnt.:"),
            Cell("amount", new UiNode(UiKind.NumberInput)
            {
                Key = "amount", Width = "45px", MinValue = 1, MaxValue = 100, Step = 1, Value = amount, Disabled = anyPrecise, CommitOnly = true,
                OnChange = v =>
                {
                    c.SetState("amount", (int)v);
                    Send("atom_amount", v);
                },
            }),
            Cell("dir-label", new UiNode(UiKind.Box) { Text = "Dir:" }),
            Cell("dir", new UiNode(UiKind.Button)
            {
                Key = "dir", Tooltip = DirectionNames[DirValues[direction]], Disabled = anyPrecise,
                Text = DirectionNames[DirValues[direction]][0].ToString(),
                OnClick = () =>
                {
                    int next = (direction + 1) % DirValues.Length;
                    c.SetState("direction", next);
                    Send("atom_dir", (double)DirValues[next]);
                },
            }),
            new UiNode(UiKind.StackItem) { Key = "dir-slider", Grow = 1 }.With(new UiNode(UiKind.Slider)
            {
                Key = "dir-slider", MinValue = 0, MaxValue = 7, Step = 1, StepPixelSize = 25, Value = direction, Disabled = anyPrecise,
                Format = v => DirValues[(int)Math.Clamp(v, 0, 7)].ToString(CultureInfo.InvariantCulture),
                OnChange = v =>
                {
                    c.SetState("direction", (int)v);
                    Send("atom_dir", (double)DirValues[(int)Math.Clamp(v, 0, 7)]);
                },
            }));

        // :349  the offset row
        bool offsetDisabled = isTargetMode || isMarkLocation || anyPrecise;
        UiNode offsetRow = new UiNode(UiKind.Stack) { Key = "offset-row", Align = "center" }.With(
            Label("label", "Offset:"),
            Cell("type", new UiNode(UiKind.Button)
            {
                Key = "offset-type", Text = cordsType != 0 ? "A" : "R", Tooltip = cordsType != 0 ? "Absolute" : "Relative", Disabled = offsetDisabled,
                OnClick = () =>
                {
                    int next = cordsType != 0 ? 0 : 1;
                    c.SetState("cordsType", next);
                    Send("offset_type", next != 0 ? "Absolute offset" : "Relative offset");
                    DisablePreciseMode();
                },
            }),
            new UiNode(UiKind.StackItem) { Key = "offset", Grow = 1 }.With(new UiNode(UiKind.Input)
            {
                Key = "offset", Fluid = true, Tooltip = "x, y, z", TextValue = offset, Disabled = offsetDisabled,
                OnInput = v =>
                {
                    c.Local.SetQuiet("offset", v);
                    Send("offset", UiValue.ListOf(ParseOffset(v).Select(UiValue.Of)));
                },
            }));

        // :393  the name row
        UiNode nameRow = new UiNode(UiKind.Stack) { Key = "name-row", Align = "center" }.With(
            Label("label", "Name:"),
            new UiNode(UiKind.StackItem) { Key = "name", Grow = 1 }.With(new UiNode(UiKind.Input)
            {
                Key = "name", Fluid = true, Tooltip = "leave empty for initial", TextValue = objectName, Disabled = anyPrecise,
                OnInput = v =>
                {
                    c.Local.SetQuiet("objectName", v);
                    Send("atom_name", v);
                },
            }));

        // :414  the small buttons: advanced settings, reset them, mark or copy
        UiNode Small(string key, string icon, string tooltip, Action click, bool disabled = false, bool selected = false) => new UiNode(UiKind.StackItem) { Key = key }.With(new UiNode(UiKind.Button)
        {
            Key = key, Icon = icon, Tooltip = tooltip, OnClick = click, Disabled = disabled, Selected = selected,
        });
        UiNode smallButtons = new UiNode(UiKind.Stack) { Key = "small", Vertical = true }.With(
            Small("advanced", "gear", "Advanced settings", () =>
            {
                c.SetState("advanced", true);
                c.Act("get-icon-states");
            }, anyPrecise),
            Small("reset", "trash", "Reset advanced settings", () =>
            {
                c.SetState("amount", 1);
                c.SetState("cordsType", 0);
                c.SetState("spawnLocation", "Current location");
                c.SetState("direction", 0);
                c.SetState("objectName", "");
                c.SetState("offset", "");
                c.Act("update-settings", new (string, object)[]
                {
                    ("atom_amount", 1.0), ("offset_type", "Relative offset"), ("where_target_type", "Current location"), ("atom_dir", (double)DirValues[0]),
                    ("offset", UiValue.ListOf(new[] { UiValue.Of(0), UiValue.Of(0), UiValue.Of(0) })), ("atom_name", ""),
                });
            }, anyPrecise),
            Small("pick", isMarkLocation ? "thumbtack" : "eye-dropper", isMarkLocation ? "Mark atom" : "Copy atom path",
                () => c.Act("toggle-precise-mode", ("newPreciseType", markPrecise || copyPrecise ? "Off" : isMarkLocation ? "Mark" : "Copy")),
                anyPrecise && !markPrecise, markPrecise || copyPrecise));

        // :466  SPAWN and the place
        UiNode spawnColumn = new UiNode(UiKind.Stack) { Key = "spawn", Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "spawn-button", Grow = 1 }.With(new UiNode(UiKind.Button)
            {
                Key = "spawn-button", Fluid = true, Height = "100%", TextAlign = "center", FontSize = 1.6, Icon = SpawnLocationIcons[spawnLocation], Text = "SPAWN",
                Selected = isTargetMode && targetPrecise, OnClick = HandleSpawn,
            }),
            new UiNode(UiKind.StackItem) { Key = "place" }.With(new UiNode(UiKind.Dropdown)
            {
                Key = "place", Fluid = true, Options = SpawnLocationOptions, TextValue = spawnLocation,
                OnSelected = v =>
                {
                    if (anyPrecise)
                        c.Act("toggle-precise-mode", ("newPreciseType", "Off"));
                    c.SetState("spawnLocation", v);
                    Send("where_target_type", v);
                },
            }));

        UiNode settings = new UiNode(UiKind.Section) { Key = "settings" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "rows", Grow = 1 }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
                new UiNode(UiKind.StackItem) { Key = "a" }.With(amountRow),
                new UiNode(UiKind.StackItem) { Key = "b" }.With(offsetRow),
                new UiNode(UiKind.StackItem) { Key = "c" }.With(nameRow))),
            new UiNode(UiKind.StackItem) { Key = "small-buttons" }.With(smallButtons),
            new UiNode(UiKind.StackItem) { Key = "spawn-column", Grow = 1 }.With(spawnColumn)));

        // :213  the large preview of the selected object
        UiNode preview = null;
        if (showPreview && selectedObj.Length > 0)
        {
            preview = new UiNode(UiKind.Section) { Key = "preview" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "icon" }.With(new UiNode(UiKind.Box) { DmIcon = d.Str("icon"), DmIconState = d.Str("iconState"), Size = 1.5 }),
                new UiNode(UiKind.StackItem) { Key = "text", Grow = 1 }.With(
                    new UiNode(UiKind.Box) { Bold = true, Text = d.Str("selected_name") },
                    new UiNode(UiKind.Box) { Color = "label", Text = d.Str("selected_description").Length > 0 ? d.Str("selected_description") : "no description" })));
        }

        // :272  the search buttons and bar
        UiNode searchBar = new UiNode(UiKind.Section) { Key = "search" }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "buttons" }.With(new UiNode(UiKind.Stack) { Wrap = true }.With(
                new UiNode(UiKind.StackItem) { Key = "kind" }.With(new UiNode(UiKind.Button)
                {
                    Key = "kind", Icon = kind == "Objects" ? "cube" : kind == "Turfs" ? "map" : "cat", Text = KindNames[kind],
                    Tooltip = "Cycle the searching target (objects, mobs, turfs)",
                    OnClick = () =>
                    {
                        string next = Kinds[(Array.IndexOf(Kinds, kind) + 1) % Kinds.Length];
                        c.SetState("kind", next);
                        SendSearch(newKind: next);
                    },
                }),
                new UiNode(UiKind.StackItem) { Key = "by" }.With(new UiNode(UiKind.Button)
                {
                    Key = "by", Icon = searchByType ? "code" : "font", Text = searchByType ? "By type" : "By name", Tooltip = "Cycle the search method (by name, by type)",
                    OnClick = () =>
                    {
                        c.SetState("searchBy", !searchByType);
                        SendSearch(newByType: !searchByType);
                    },
                }),
                new UiNode(UiKind.StackItem) { Key = "mapping" }.With(new UiNode(UiKind.Button)
                {
                    Key = "mapping", Checkbox = !hideMapping, Color = hideMapping ? null : "good", Text = "Mapping", Tooltip = "Toggle mapping objects visibility",
                    OnClick = () =>
                    {
                        c.SetState("hideMapping", !hideMapping);
                        SendSearch(newHide: !hideMapping);
                    },
                }),
                new UiNode(UiKind.StackItem) { Key = "icons" }.With(new UiNode(UiKind.Button)
                {
                    Key = "icons", Checkbox = showIcons, Color = showIcons ? "good" : null, Text = "Icons", Tooltip = "Toggle preview icons",
                    OnClick = () => c.SetState("showIcons", !showIcons),
                }),
                new UiNode(UiKind.StackItem) { Key = "preview" }.With(new UiNode(UiKind.Button)
                {
                    Key = "preview", Checkbox = showPreview, Color = showPreview ? "good" : null, Text = "Preview", Tooltip = "Toggle the large object preview panel",
                    OnClick = () => c.SetState("showPreview", !showPreview),
                }),
                new UiNode(UiKind.StackItem) { Key = "clear" }.With(new UiNode(UiKind.Button)
                {
                    Key = "clear", Icon = "close", Color = "transparent",
                    OnClick = () =>
                    {
                        c.SetState("query", "");
                        SendSearch(newQuery: "");
                    },
                }))),
            new UiNode(UiKind.StackItem) { Key = "input" }.With(new UiNode(UiKind.Input)
            {
                Key = "search-input", Fluid = true, Tooltip = "Search here...", TextValue = query,
                OnInput = v =>
                {
                    c.Local.SetQuiet("query", v);
                    SendSearch(newQuery: v);
                },
            })));

        // :337  the matches
        IReadOnlyList<UiValue> results = d.Arr("results");
        UiNode list;
        if (query.Length == 0)
            list = new UiNode(UiKind.NoticeBox) { Key = "notice", TextAlign = "center", Text = "Begin typing to search..." };
        else if (results.Count == 0)
            list = new UiNode(UiKind.NoticeBox) { Key = "notice", TextAlign = "center", Text = "Nothing found" };
        else
        {
            var rows = new List<UiNode>();
            foreach (UiValue obj in results)
            {
                string type = obj.Str("type");
                UiNode button = new UiNode(UiKind.Button)
                {
                    Key = "obj:" + type, Fluid = true, Color = "transparent", Selected = selectedObj == type,
                    Text = searchByType ? type : obj.Str("name") + "   " + type,
                    OnClick = () => c.Act("selected-atom-changed", ("newObj", type)),
                    OnDoubleClick = () =>
                    {
                        c.Act("selected-atom-changed", ("newObj", type));
                        c.Act("update-settings", Settings());
                        c.Act("create-atom-action", Settings());
                    },
                };
                rows.Add(showIcons
                    ? new UiNode(UiKind.Stack) { Key = "row:" + type, Align = "center" }.With(
                        new UiNode(UiKind.StackItem) { Key = "icon", Width = "24px" }.With(new UiNode(UiKind.Box) { DmIcon = obj.Str("icon"), DmIconState = obj.Str("icon_state"), Size = 0.7 }),
                        new UiNode(UiKind.StackItem) { Key = "button", Grow = 1 }.With(button))
                    : button);
            }
            double total = d.Num("total");
            if (total > results.Count)
                rows.Add(new UiNode(UiKind.Box) { Key = "more", Color = "label", TextAlign = "center", Text = "Showing the first " + results.Count + " of " + (int)total + " matches: refine the search." });
            list = new UiNode(UiKind.Stack) { Vertical = true }.With(rows);
        }

        UiNode content = new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "settings" }.With(settings),
            preview == null ? null : new UiNode(UiKind.StackItem) { Key = "preview" }.With(preview),
            new UiNode(UiKind.StackItem) { Key = "search" }.With(searchBar),
            new UiNode(UiKind.StackItem) { Key = "list", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(list)));

        UiNode window = c.Window(500, 550, "Spawn Panel", content);
        return advanced ? new UiNode(UiKind.Fragment).With(window, AdvancedSettings(c, d, iconSize, applyIcon)) : window;
    }

    // tg: CreateObjectAdvancedSettings.tsx:20  the modal of the icon settings
    private static UiNode AdvancedSettings(TguiContext c, UiValue d, double iconSize, bool applyIcon)
    {
        string icon = d.Str("icon");
        string iconState = d.Str("iconState");
        List<string> states = d.Arr("iconStates").Select(s => s.AsStr()).ToList();

        UiNode Row(string key, string label, UiNode control, UiNode reset) => new UiNode(UiKind.Stack) { Key = "row:" + key, Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "label", Width = "110px" }.With(new UiNode(UiKind.Box) { Text = label }),
            new UiNode(UiKind.StackItem) { Key = "control", Grow = 1 }.With(control),
            new UiNode(UiKind.StackItem) { Key = "reset" }.With(reset));
        UiNode ResetButton(string key, Action click) => new UiNode(UiKind.Button) { Key = key, Icon = "arrow-rotate-right", Color = "transparent", OnClick = click };

        return new UiNode(UiKind.Modal).With(new UiNode(UiKind.Section)
        {
            Key = "advanced", Title = "Advanced settings",
            Buttons = new UiNode(UiKind.Button) { Key = "close", Color = "transparent", Icon = "close", OnClick = () => c.SetState("advanced", false) },
        }.With(new UiNode(UiKind.Stack) { Vertical = true, Width = "420px" }.With(
            new UiNode(UiKind.StackItem) { Key = "icon" }.With(Row("icon", "Icon:",
                new UiNode(UiKind.Button) { Key = "icon-button", Fluid = true, Text = icon.Length > 0 ? icon : "Default", OnClick = () => c.Act("select-new-DMI") },
                ResetButton("icon-reset", () => c.Act("reset-DMI-icon")))),
            new UiNode(UiKind.StackItem) { Key = "state" }.With(Row("state", "Icon state:",
                new UiNode(UiKind.Dropdown)
                {
                    Key = "state-dropdown", Fluid = true, Options = states, TextValue = iconState.Length > 0 ? iconState : "Default",
                    OnSelected = v => c.Act("select-new-icon-state", ("new_state", v), ("current_icon", icon)),
                },
                ResetButton("state-reset", () => c.Act("reset-icon-state")))),
            new UiNode(UiKind.StackItem) { Key = "override" }.With(Row("override", "Explicitly set icon:",
                new UiNode(UiKind.Button) { Key = "override-button", Checkbox = applyIcon, Text = "Enabled", OnClick = () => c.Act("set-apply-icon-override", ("value", !applyIcon)) },
                new UiNode(UiKind.Box) { Text = " " })),
            new UiNode(UiKind.StackItem) { Key = "scale" }.With(Row("scale", "Icon scale:",
                new UiNode(UiKind.Slider)
                {
                    Key = "scale-slider", MinValue = 25, MaxValue = 500, Step = 25, StepPixelSize = 20, Value = iconSize,
                    OnChange = v => c.Act("set-icon-size", ("size", v)),
                },
                ResetButton("scale-reset", () => c.Act("reset-icon-size")))))));
    }
}
