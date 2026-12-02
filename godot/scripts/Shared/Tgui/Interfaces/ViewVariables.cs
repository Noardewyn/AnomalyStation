using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/ViewVariables.tsx, the admin's View Variables window: the
// header, the type and ref, the flags, the Actions dropdown, the filterable variable rows with the E / C / M (datum), E / C / - (list)
// buttons, value links that open another datum or list, and the nested rows of lists.
// Left out: the icon preview (the atom's icon and state are shown as a caption).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class ViewVariables
{
    private const string Legend = "E - Edit, tries to determine the variable type by itself. C - Change, asks you for the var type first. "
        + "M - Mass modify: changes this variable for all objects of this type.";

    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        string search = c.UseState("search", "");

        var top = new List<UiNode>();
        foreach (UiValue line in d.Arr("header"))
            top.Add(HeaderLine(c, line, "header:" + top.Count));
        top.Add(new UiNode(UiKind.Box) { Key = "type", Bold = true, Text = d.Str("type") });
        top.Add(new UiNode(UiKind.Box) { Key = "ref_line", Color = "label", Text = d.Str("ref_line") });
        if (d.Str("icon").Length > 0)
            top.Add(new UiNode(UiKind.Box) { Key = "icon", Color = "label", Text = "icon: " + d.Str("icon") + ", state: " + d.Str("icon_state") });
        if (d.Truthy("marked"))
            top.Add(Flag("marked", "Marked Object"));
        if (d.Num("tagged") != 0)
            top.Add(Flag("tagged", "Tagged Datum #" + TguiFormat.JsNumber(d.Num("tagged"))));
        if (d.Truthy("varedited"))
            top.Add(Flag("varedited", "Var Edited"));
        if (d.Truthy("deleted"))
            top.Add(Flag("deleted", "Deleted"));

        // the Actions dropdown: names of the entries, mapped back to their href key; separators are left out
        var names = new List<string>();
        var keys = new List<string>();
        foreach (UiValue entry in d.Arr("dropdown"))
        {
            if (entry.Kind != UiValueKind.Array || entry.Items.Count < 2 || entry.Items[1].AsStr() == "---")
                continue;
            keys.Add(entry.Items[0].AsStr());
            names.Add(entry.Items[1].AsStr());
        }

        var rows = new List<UiNode>();
        int n = 0;
        foreach (UiValue row in d.Arr("vars"))
        {
            if (search.Length > 0 && !row.Str("name").Contains(search, StringComparison.OrdinalIgnoreCase))
                continue;
            AddRow(c, rows, row, (n++).ToString(), 0);
        }

        return c.Window(600, 600, d.Str("title"),
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "top" }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(top)),
                new UiNode(UiKind.StackItem) { Key = "controls" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "item-refresh" }.With(new UiNode(UiKind.Button) { Key = "refresh", Icon = "sync", Text = "Refresh", OnClick = () => c.Act("refresh") }),
                    new UiNode(UiKind.StackItem) { Key = "item-actions" }.With(new UiNode(UiKind.Dropdown)
                    {
                        Key = "actions", Width = "200px", Options = names, TextValue = "Actions",
                        OnSelected = name =>
                        {
                            int i = names.IndexOf(name);
                            if (i >= 0)
                                c.Act("option", ("key", keys[i]));
                        },
                    }),
                    new UiNode(UiKind.StackItem) { Key = "item-search", Grow = 1 }.With(new UiNode(UiKind.Input)
                    {
                        Key = "search", Fluid = true, Tooltip = "Search...", TextValue = search, OnInput = v => c.SetState("search", v),
                    }))),
                new UiNode(UiKind.StackItem) { Key = "legend" }.With(new UiNode(UiKind.Box) { Color = "label", Wrap = true, Text = Legend }),
                new UiNode(UiKind.StackItem) { Key = "item-rows", Grow = 1 }.With(new UiNode(UiKind.Section) { Key = "rows", Fill = true, Scrollable = true }.With(rows))));
    }

    // A header line is text, or a list of text parts and links [text, action, param, value] (the header HTML's <a href> links).
    private static UiNode HeaderLine(TguiContext c, UiValue line, string key)
    {
        if (line.Kind != UiValueKind.Array)
            return new UiNode(UiKind.Box) { Key = key, Text = line.AsStr() };
        var parts = new List<UiNode>();
        foreach (UiValue part in line.Items)
        {
            string partKey = key + ":" + parts.Count;
            if (part.Kind != UiValueKind.Array || part.Items.Count < 4)
            {
                parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + partKey }.With(new UiNode(UiKind.Box) { Text = part.AsStr() }));
                continue;
            }
            string action = part.Items[1].AsStr();
            string param = part.Items[2].AsStr();
            string value = part.Items[3].AsStr();
            parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + partKey }.With(new UiNode(UiKind.Button)
            {
                Key = partKey, Text = part.Items[0].AsStr(), Color = "transparent", OnClick = () => c.Act(action, (param, value)),
            }));
        }
        return new UiNode(UiKind.Stack) { Key = key, Align = "center" }.With(parts);
    }

    private static UiNode Flag(string key, string text) => new UiNode(UiKind.Box) { Key = "flag:" + key, Color = "bad", Text = text };

    private static void AddRow(TguiContext c, List<UiNode> into, UiValue row, string path, int depth)
    {
        string edit = row.Str("edit");
        string name = row.Str("name");
        string key = "row:" + path;
        var parts = new List<UiNode>();
        if (depth > 0)
            parts.Add(new UiNode(UiKind.StackItem) { Key = "indent" }.With(new UiNode(UiKind.Box) { Width = (depth * 16) + "px" }));

        UiNode Btn(string id, string text, string action, string tooltip, string paramName, object paramValue) =>
            new UiNode(UiKind.StackItem) { Key = "item-" + id + ":" + path }.With(new UiNode(UiKind.Button)
            {
                Key = id + ":" + path, Text = text, Tooltip = tooltip, OnClick = () => c.Act(action, (paramName, paramValue)),
            });

        if (edit == "datum")
        {
            parts.Add(Btn("E", "E", "datumedit", "Edit", "var", name));
            parts.Add(Btn("C", "C", "datumchange", "Change", "var", name));
            parts.Add(Btn("M", "M", "massedit", "Mass modify", "var", name));
        }
        else if (edit == "list")
        {
            double index = row.Num("index");
            parts.Add(Btn("E", "E", "listedit", "Edit", "var", index));
            parts.Add(Btn("C", "C", "listchange", "Change", "var", index));
            parts.Add(Btn("R", "-", "listremove", "Remove", "var", index));
        }
        else if (edit == "alist")
            parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + "ro:" + path }.With(new UiNode(UiKind.Box) { Color = "label", Text = "(READ ONLY)" }));

        // the name is a link when the key is itself a datum or list
        string nameRef = row.Str("name_ref");
        parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + "name:" + path }.With(nameRef.Length > 0
            ? new UiNode(UiKind.Button) { Key = "name:" + path, Text = name, Color = "transparent", OnClick = () => c.Act("vars", ("ref", nameRef)) }
            : new UiNode(UiKind.Box) { Text = name }));
        parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + "eq:" + path }.With(new UiNode(UiKind.Box) { Text = "=" }));

        string valueRef = row.Str("ref");
        string special = row.Str("special_varname");
        parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + "value:" + path }.With(valueRef.Length > 0
            ? new UiNode(UiKind.Button)
            {
                Key = "value:" + path, Text = row.Str("value"), Color = "transparent",
                OnClick = () =>
                {
                    if (special.Length > 0)
                        c.Act("vars", ("ref", valueRef), ("special_varname", special));
                    else
                        c.Act("vars", ("ref", valueRef));
                },
            }
            : new UiNode(UiKind.Box) { Text = row.Str("value") }));

        string resolve = row.Str("resolve");
        if (resolve.Length > 0)
            parts.Add(new UiNode(UiKind.StackItem) { Key = "item-" + "resolve:" + path }.With(new UiNode(UiKind.Button)
            {
                Key = "resolve:" + path, Text = "(Resolve)", Color = "transparent", OnClick = () => c.Act("vars", ("ref", resolve)),
            }));

        into.Add(new UiNode(UiKind.Stack) { Key = key, Align = "center" }.With(parts));

        int n = 0;
        foreach (UiValue child in row.Arr("items"))
            AddRow(c, into, child, path + "." + n++, depth + 1);
    }
}
