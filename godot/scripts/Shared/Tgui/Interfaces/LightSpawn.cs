using System.Globalization;
using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/LightSpawn.tsx and LightController.tsx, the admin's light debug windows:
// Spawn Light (pick a light template by its category, a direction and spawn it on the admin's tile) and the Light Controller (change a debugged
// light's colour, power, range, angle and direction, switch it on and off, isolate it, or turn it into another template).
// DEVIATION(DV1046): the templates' pictures are the template's own icon and state (tg sends a spritesheet class), the sliders are number
// fields, the angle knob is a number field, and the template's range and power are written out.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class LightSpawn
{
    // tg: LightSpawn.tsx  Direction
    internal static readonly (string Name, string Icon, int Dir)[] Directions = { ("north", "arrow-up", 1), ("south", "arrow-down", 2), ("west", "arrow-left", 8), ("east", "arrow-right", 4) };

    // tg: LightSpawn.tsx:44
    public static UiNode Render(TguiContext c)
    {
        var picker = TemplatePicker(c, "spawn-");
        string id = picker.Id;
        UiValue template = picker.Template;
        int dir = c.UseState("dir", 2);

        return c.Window(600, 400, "Light Spawn", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "templates", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(picker.Nodes)),
            new UiNode(UiKind.StackItem) { Key = "info" }.With(new UiNode(UiKind.Section).With(
                Info(template),
                new UiNode(UiKind.Stack) { Key = "dirs", Align = "center" }.With(
                    new UiNode[] { new UiNode(UiKind.StackItem) { Key = "dir-label", Text = "Direction" } }
                        .Concat(Directions.Select(d => new UiNode(UiKind.StackItem) { Key = "dir:" + d.Name }.With(new UiNode(UiKind.Button) { Key = "dir-button:" + d.Name, Icon = d.Icon, Selected = dir == d.Dir, OnClick = () => c.SetState("dir", d.Dir) })))
                        .Append(new UiNode(UiKind.StackItem) { Key = "spawn" }.With(new UiNode(UiKind.Button) { Key = "spawn-button", Icon = "wrench", Text = "Spawn", Tooltip = "Spawn template", Disabled = template == null, OnClick = () => c.Act("spawn_template", ("id", id), ("dir", dir)) }))
                        .ToList())))));
    }

    // the category tabs and the template tabs of both windows (tg: LightSpawn.tsx:57-95)
    internal static (string Id, UiValue Template, List<UiNode> Nodes) TemplatePicker(TguiContext c, string prefix)
    {
        UiValue d = c.Data;
        UiValue templates = d.Field("templates");
        UiValue categoryIds = d.Field("category_ids");
        string category = c.UseState<string>("category", null) ?? d.Str("default_category");
        string id = c.UseState<string>("template", null) ?? d.Str("default_id");

        var categories = new UiNode(UiKind.Tabs) { Key = prefix + "categories" };
        foreach (KeyValuePair<string, UiValue> entry in categoryIds?.Fields ?? Array.Empty<KeyValuePair<string, UiValue>>())
        {
            string name = entry.Key;
            categories.With(new UiNode(UiKind.Tab) { Key = prefix + "category:" + name, Selected = category == name, Text = name, OnClick = () => c.SetState("category", name) });
        }

        var tabs = new UiNode(UiKind.Tabs) { Key = prefix + "templates" };
        foreach (UiValue templateId in categoryIds?.Field(category)?.Items ?? Array.Empty<UiValue>())
        {
            string key = templateId.AsStr();
            UiValue info = templates?.Field(key);
            tabs.With(new UiNode(UiKind.Tab) { Key = prefix + "template:" + key, Selected = id == key, OnClick = () => c.SetState("template", key) }.With(
                new UiNode(UiKind.Box) { Key = prefix + "icon:" + key, DmIcon = info.Str("icon"), DmIconState = info.Str("icon_state") },
                new UiNode(UiKind.Box) { Key = prefix + "name:" + key, Text = info?.Field("light_info").Str("name") }));
        }
        return (id, templates?.Field(id), new List<UiNode> { categories, tabs });
    }

    // tg: LightSpawn.tsx:108  LightInfo
    internal static UiNode Info(UiValue template)
    {
        if (template == null)
            return new UiNode(UiKind.Box) { Key = "no-template", Color = "label", Text = "No light templates." };
        UiValue info = template.Field("light_info");
        string F(string key) => info.Num(key).ToString("0.##", CultureInfo.InvariantCulture);
        return new UiNode(UiKind.Stack) { Key = "template-info", Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "t-name", Text = "Template: " + info.Str("name") },
            new UiNode(UiKind.StackItem) { Key = "t-desc", Color = "label", Text = template.Str("description") },
            new UiNode(UiKind.StackItem) { Key = "t-numbers", Text = "Color " + info.Str("color") + ", range " + F("range") + " tiles, intensity " + F("power") + ", angle " + F("angle") });
    }
}

public static class LightController
{
    // tg: LightController.tsx:61
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        UiValue info = d.Field("light_info");
        bool on = d.Truthy("on");
        double direction = d.Num("direction");
        var picker = LightSpawn.TemplatePicker(c, "ctl-");

        UiNode Number(string key, string label, double value, double min, double max, double step, string act) => new UiNode(UiKind.Stack) { Key = key, Align = "center" }.With(
            new UiNode(UiKind.StackItem) { Key = key + "-label", Text = label },
            new UiNode(UiKind.StackItem) { Key = key + "-input" }.With(new UiNode(UiKind.NumberInput) { Key = key + "-number", Value = value, MinValue = min, MaxValue = max, Step = step, AllowFloats = true, CommitOnly = true, Width = "80px", OnChange = v => c.Act(act, ("value", v)) }));

        var control = new UiNode(UiKind.Section) { Key = "control", Title = info.Str("name") }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(
            new UiNode(UiKind.StackItem) { Key = "buttons" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "color" }.With(new UiNode(UiKind.Button) { Key = "color-button", Icon = "brush", Tooltip = "Change light color", Text = info.Str("color"), OnClick = () => c.Act("change_color") }),
                new UiNode(UiKind.StackItem) { Key = "power" }.With(new UiNode(UiKind.Button) { Key = "power-button", Color = on ? "good" : "bad", Icon = "power-off", Tooltip = "Enable/Disable the light", OnClick = () => c.Act("set_on", ("value", !on)) }),
                new UiNode(UiKind.StackItem) { Key = "isolate" }.With(new UiNode(UiKind.Button) { Key = "isolate-button", Color = "purple", Icon = "handcuffs", Tooltip = "Isolate this light for a bit", OnClick = () => c.Act("isolate") }))),
            new UiNode(UiKind.StackItem) { Key = "dirs" }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                new UiNode[] { new UiNode(UiKind.StackItem) { Key = "dir-label", Text = "Direction" } }
                    .Concat(LightSpawn.Directions.Select(x => new UiNode(UiKind.StackItem) { Key = "dir:" + x.Name }.With(new UiNode(UiKind.Button) { Key = "dir-button:" + x.Name, Icon = x.Icon, Selected = ((int)direction & x.Dir) != 0, OnClick = () => c.Act("set_dir", ("value", x.Dir)) })))
                    .ToList())),
            new UiNode(UiKind.StackItem) { Key = "angle" }.With(Number("angle", "Angle", info.Num("angle"), 0, 360, 1, "set_angle")),
            new UiNode(UiKind.StackItem) { Key = "range" }.With(Number("range", "Range (tiles)", info.Num("range"), 0, 20, 0.1, "set_range")),
            new UiNode(UiKind.StackItem) { Key = "intensity" }.With(Number("intensity", "Intensity", info.Num("power"), -10, 10, 0.1, "set_power"))));

        var template = new UiNode(UiKind.Section) { Key = "template" }.With(
            LightSpawn.Info(picker.Template),
            new UiNode(UiKind.Button) { Key = "use-template", Icon = "upload", Text = "Use template", Tooltip = "Use template", Disabled = picker.Template == null, OnClick = () => c.Act("mirror_template", ("id", picker.Id)) });

        c.WindowTheme = "admin";
        return c.Window(600, 400, info.Str("name") + ": Lighting", new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
            new UiNode(UiKind.StackItem) { Key = "control-item" }.With(control),
            new UiNode(UiKind.StackItem) { Key = "templates", Grow = 1 }.With(new UiNode(UiKind.Section) { Fill = true, Scrollable = true }.With(picker.Nodes)),
            new UiNode(UiKind.StackItem) { Key = "template-item" }.With(template)));
    }
}
