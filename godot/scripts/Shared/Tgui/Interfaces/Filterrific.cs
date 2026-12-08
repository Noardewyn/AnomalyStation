using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Filterrific.jsx, the View Variables filter editor: the filters of an
// atom, each with its priority, a rename, a remove button and a field for each parameter of its type (numbers, texts, colours, flags, options,
// a transform and a colour matrix), a dropdown that adds a filter by its type and the hidden mass edit by path.
// DEVIATION(DV1047): a filter's icon is shown, not picked (BYOND's file prompt); the colour matrix has no resize dropdown (a matrix keeps its
// size); the mass edit is a row of the window (tg opens it by a double click on the name); a field's number inputs commit on Enter.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Filterrific
{
    // tg: Filterrific.jsx:352  filterEntryMap
    private static string KindOf(string name, string filterType) => name switch
    {
        "x" or "y" or "size" or "offset" or "falloff" or "factor" => "float",
        "icon" => "icon",
        "render_source" => "string",
        "flags" => "flags",
        "color" => filterType == "color" ? "matrix" : "color",
        "radius" or "density" or "alpha" or "repeat" => "int",
        "threshold" => filterType == "rays" ? "float" : "color",
        "space" or "blend_mode" => "options",
        "transform" => "transform",
        _ => "?",
    };

    private static string Num(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    // tg: Filterrific.jsx:479  Filterrific
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        UiValue info = d.Field("filter_info");
        string target = d.Str("target_name", "Unknown Object");
        IReadOnlyList<UiValue> filters = d.Arr("target_filter_data");
        string massPath = c.UseState("massPath", "");
        bool mass = c.UseState("mass", false);

        var list = new List<UiNode>();
        foreach (UiValue entry in filters)
            list.Add(FilterEntry(c, info, entry));
        if (list.Count == 0)
            list.Add(new UiNode(UiKind.Box) { Key = "none", Text = "No filters" });

        var addTypes = (info?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>()).Select(f => f.Key).ToList();
        var header = new UiNode(UiKind.Stack) { Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = "target", Grow = 1 }.With(new UiNode(UiKind.Button) { Key = "target-button", Fluid = true, Color = "transparent", Text = target, OnDoubleClick = () => c.SetState("mass", true) }),
            new UiNode(UiKind.StackItem) { Key = "add" }.With(new UiNode(UiKind.Dropdown)
            {
                Key = "add-dropdown", Icon = "plus", Tooltip = "Add Filter", Options = addTypes, TextValue = "Add Filter",
                OnSelected = type => c.Act("add_filter", ("name", "default"), ("priority", 10), ("type", type)),
            }));

        var body = new List<UiNode> { new UiNode(UiKind.NoticeBox) { Key = "warning", Text = "DO NOT MESS WITH EXISTING FILTERS IF YOU DO NOT KNOW THE CONSEQUENCES. YOU HAVE BEEN WARNED." }, header };
        if (mass)
            body.Add(new UiNode(UiKind.Stack) { Key = "mass", Align = "center" }.With(
                new UiNode(UiKind.StackItem) { Key = "mass-label", Text = "MASS EDIT:" },
                new UiNode(UiKind.StackItem) { Key = "mass-path" }.With(new UiNode(UiKind.Input) { Key = "mass-input", TextValue = massPath, OnInput = v => c.SetState("massPath", v) }),
                new UiNode(UiKind.StackItem) { Key = "mass-apply" }.With(new UiNode(UiKind.Button) { Key = "mass-button", Color = "bad", Text = "Apply", OnClick = () => c.Act("mass_apply", ("path", massPath)) })));
        body.AddRange(list);

        c.WindowTheme = "admin";
        return c.Window(500, 500, "Filterrific", new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(body));
    }

    // tg: Filterrific.jsx:431  FilterEntry
    private static UiNode FilterEntry(TguiContext c, UiValue info, UiValue entry)
    {
        string name = entry.Str("name");
        string type = entry.Str("type");
        UiValue typeInfo = info?.Field(type);
        UiValue defaults = typeInfo?.Field("defaults");

        var rows = new UiNode(UiKind.LabeledList) { Key = "list:" + name };
        foreach (KeyValuePair<string, UiValue> field in defaults?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>())
        {
            string key = field.Key;
            UiValue current = entry.Field(key);
            bool has = current != null && !current.IsNull;
            UiValue value = has ? current : field.Value;
            rows.With(new UiNode(UiKind.LabeledItem) { Key = "item:" + name + ":" + key, Label = key }.With(
                Field(c, typeInfo, name, key, KindOf(key, type), value),
                has ? null : new UiNode(UiKind.Box) { Key = "default:" + name + ":" + key, Color = "average", Text = "(Default)" }));
        }

        return new UiNode(UiKind.Collapsible)
        {
            Key = "filter:" + name, Title = name + " (" + type + ")",
            Buttons = new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "priority:" + name }.With(new UiNode(UiKind.NumberInput) { Key = "priority-number:" + name, Value = entry.Num("priority"), Step = 1, MinValue = -1000, MaxValue = 1000, CommitOnly = true, Width = "60px", OnChange = v => c.Act("change_priority", ("name", name), ("new_priority", v)) }),
                new UiNode(UiKind.StackItem) { Key = "rename:" + name }.With(new UiNode(UiKind.Input) { Key = "rename-input:" + name, TextValue = "", Tooltip = "Rename", Width = "90px", OnCommit = v => c.Act("rename_filter", ("name", name), ("new_name", v)) }),
                new UiNode(UiKind.StackItem) { Key = "remove:" + name }.With(new UiNode(UiKind.Button) { Key = "remove-button:" + name, Icon = "minus", Color = "bad", OnClick = () => c.Act("remove_filter", ("name", name)) })),
        }.With(new UiNode(UiKind.Section) { Key = "section:" + name }.With(rows));
    }

    // tg: Filterrific.jsx:342  FilterDataEntry
    private static UiNode Field(TguiContext c, UiValue typeInfo, string filter, string key, string kind, UiValue value)
    {
        string id = filter + ":" + key;
        void Set(string act, UiValue v) => c.Act(act, ("name", filter), ("new_data", UiValue.ObjectOf((key, v))));
        switch (kind)
        {
            case "int":
            case "float":
                return new UiNode(UiKind.NumberInput) { Key = "num:" + id, Value = value.AsNum(), Step = kind == "int" ? 1 : 0.01, MinValue = -500, MaxValue = 500, AllowFloats = kind == "float", CommitOnly = true, Width = "80px", OnChange = v => Set(kind == "int" ? "modify_filter_value" : "transition_filter_value", UiValue.Of(v)) };
            case "string":
                return new UiNode(UiKind.Input) { Key = "text:" + id, TextValue = value.AsStr(), Width = "250px", OnCommit = v => Set("modify_filter_value", UiValue.Of(v)) };
            case "color":
                return new UiNode(UiKind.Stack) { Key = "color:" + id, Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "color-pick:" + id }.With(new UiNode(UiKind.Button) { Key = "color-button:" + id, Icon = "pencil-alt", OnClick = () => c.Act("modify_color_value", ("name", filter)) }),
                    new UiNode(UiKind.StackItem) { Key = "color-box:" + id }.With(new UiNode(UiKind.ColorBox) { Key = "color-swatch:" + id, Color = value.AsStr() }),
                    new UiNode(UiKind.StackItem) { Key = "color-text:" + id }.With(new UiNode(UiKind.Input) { Key = "color-input:" + id, TextValue = value.AsStr(), Width = "90px", OnCommit = v => Set("transition_filter_value", UiValue.Of(v)) }));
            case "icon":
                return new UiNode(UiKind.Box) { Key = "icon:" + id, Text = value.AsStr() };
            case "flags":
            {
                double now = value.AsNum();
                var flags = new UiNode(UiKind.Stack) { Key = "flags:" + id, Wrap = true };
                foreach (KeyValuePair<string, UiValue> flag in typeInfo?.Field("flags")?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>())
                {
                    long bit = (long)flag.Value.AsNum();
                    bool on = ((long)now & bit) != 0;
                    flags.With(new UiNode(UiKind.StackItem) { Key = "flag:" + id + ":" + flag.Key }.With(new UiNode(UiKind.Button) { Key = "flag-button:" + id + ":" + flag.Key, Checkbox = on, Text = flag.Key, OnClick = () => Set("modify_filter_value", UiValue.Of((double)((long)now ^ bit))) }));
                }
                return flags;
            }
            case "options":
            {
                IReadOnlyList<KeyValuePair<string, UiValue>> options = typeInfo?.Field("options")?.Field(key)?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>();
                string selected = options.FirstOrDefault(o => o.Value.AsNum() == value.AsNum()).Key;
                return new UiNode(UiKind.Dropdown)
                {
                    Key = "options:" + id, Options = options.Select(o => o.Key).ToList(), TextValue = selected ?? "",
                    OnSelected = text => Set("modify_filter_value", options.First(o => o.Key == text).Value),
                };
            }
            case "transform":
            {
                var row = new UiNode(UiKind.Stack) { Key = "transform:" + id, Wrap = true };
                foreach (string letter in new[] { "a", "b", "c", "d", "e", "f" })
                {
                    string at = letter;
                    row.With(new UiNode(UiKind.StackItem) { Key = "t-label:" + id + at, Text = at + ":" });
                    row.With(new UiNode(UiKind.StackItem) { Key = "t-item:" + id + at }.With(new UiNode(UiKind.NumberInput)
                    {
                        Key = "t-num:" + id + at, Value = value.Num(at), Step = at is "c" or "f" ? 1 : 0.01, AllowFloats = true, MinValue = at is "c" or "f" ? -480 : -4, MaxValue = at is "c" or "f" ? 480 : 4, CommitOnly = true, Width = "60px",
                        OnChange = v => c.Act("modify_transform_value", ("name", filter), ("field_name", key), ("transform_key", at), ("transform_value", v)),
                    }));
                }
                return row;
            }
            case "matrix":
            {
                // a colour matrix: its numbers by row (the 3x3 as three, the others as four wide)
                var numbers = value.Items.Select(v => v.AsNum()).ToList();
                int width = numbers.Count > 9 ? 4 : 3;
                var grid = new UiNode(UiKind.Stack) { Key = "matrix:" + id, Vertical = true };
                for (int row = 0; row * width < numbers.Count; row++)
                {
                    var cells = new UiNode(UiKind.Stack) { Key = "m-row:" + id + row };
                    for (int col = 0; col < width && row * width + col < numbers.Count; col++)
                    {
                        int index = row * width + col;
                        cells.With(new UiNode(UiKind.StackItem) { Key = "m-cell:" + id + index }.With(new UiNode(UiKind.NumberInput)
                        {
                            Key = "m-num:" + id + index, Value = numbers[index], Step = 0.01, MinValue = -4, MaxValue = 4, AllowFloats = true, CommitOnly = true, Width = "60px",
                            OnChange = v =>
                            {
                                var next = numbers.ToList();
                                next[index] = v;
                                Set("transition_filter_value", UiValue.ListOf(next.Select(n => UiValue.Of(n))));
                            },
                        }));
                    }
                    grid.With(new UiNode(UiKind.StackItem) { Key = "m-line:" + id + row }.With(cells));
                }
                return grid;
            }
        }
        return new UiNode(UiKind.Box) { Key = "unknown:" + id, Text = "Not Found (This is an error)" };
    }
}
