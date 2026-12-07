using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/BeakerPanel.tsx, Spawn a Reagent Container: two containers, each
// a type and a list of reagents with their amounts, a Spawn button for each, and Spawn Grenade (both containers must be beakers) with the
// detonation timer.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class BeakerPanel
{
    // tg: BeakerPanel.tsx:30  a container being built: its type and its reagents (type -> amount), in the order they were added
    private sealed record Container(string Type, IReadOnlyList<(string Reagent, double Volume)> Reagents)
    {
        public Container With(string reagent, double volume)
        {
            var list = Reagents.Where(r => r.Reagent != reagent).ToList();
            int at = Reagents.ToList().FindIndex(r => r.Reagent == reagent);
            if (at >= 0)
                list.Insert(at, (reagent, volume));
            else
                list.Add((reagent, volume));
            return this with { Reagents = list };
        }

        public Container Without(string reagent) => this with { Reagents = Reagents.Where(r => r.Reagent != reagent).ToList() };
    }

    private sealed record Option(string Id, string Text);

    private static string CapitalizeFirst(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // tg: BeakerPanel.tsx:73  the spawn_info the server takes
    private static UiValue SpawnInfo(Container container) => UiValue.ObjectOf(
        ("container", UiValue.Of(container.Type)),
        ("reagents", UiValue.ObjectOf(container.Reagents.Select(r => new KeyValuePair<string, UiValue>(r.Reagent, UiValue.Of(r.Volume))))));

    // tg: BeakerPanel.tsx:220
    public static UiNode Render(TguiContext c)
    {
        // the options sorted by their text; the dropdown speaks in texts, so a text two options share gets its type's last word
        List<Option> Options(string key, Func<UiValue, string> text)
        {
            var list = c.Data.Arr(key).Select(e => new Option(e.Str("id"), text(e))).OrderBy(o => o.Text, StringComparer.Ordinal).ToList();
            var seen = new HashSet<string>();
            return list.Select(o => seen.Add(o.Text) ? o : new Option(o.Id, o.Text + " [" + o.Id[(o.Id.LastIndexOf('/') + 1)..] + "]")).ToList();
        }
        List<Option> reagents = Options("reagents", e => CapitalizeFirst(e.Str("text")));
        List<Option> containers = Options("containers", e => CapitalizeFirst(e.Str("text") + " (" + e.Num("volume") + "u)"));
        if (reagents.Count == 0 || containers.Count == 0)
            return c.Window(750, 400, "Spawn a Reagent Container", new UiNode(UiKind.Box) { Key = "empty", Text = "Nothing to spawn." });

        Container one = c.UseState("one", new Container(containers[0].Id, new List<(string, double)>()));
        Container two = c.UseState("two", new Container(containers[0].Id, new List<(string, double)>()));
        double grenadeTimer = c.UseState("timer", 5.0);
        bool grenadeOk = one.Type.Contains("beaker") && two.Type.Contains("beaker");

        // tg: BeakerPanel.tsx:101 ContainerSection
        UiNode ContainerSection(int number, string stateKey, Container container)
        {
            string addingReagent = c.UseState("adding" + number, reagents[0].Id);
            double addingVolume = c.UseState("addingVolume" + number, 50.0);
            string containerText = containers.FirstOrDefault(o => o.Id == container.Type)?.Text ?? container.Type;
            string addingText = reagents.FirstOrDefault(o => o.Id == addingReagent)?.Text ?? addingReagent;
            void Update(Container next) => c.SetState(stateKey, next);

            var items = new List<UiNode>
            {
                new UiNode(UiKind.StackItem) { Key = "type" }.With(new UiNode(UiKind.Dropdown)
                {
                    Key = "type-" + number, Fluid = true, Tooltip = "Select Container Type", Options = containers.Select(o => o.Text).ToList(), TextValue = containerText,
                    OnSelected = text => Update(container with { Type = containers.First(o => o.Text == text).Id }),
                }),
            };
            foreach ((string reagent, double volume) in container.Reagents)
            {
                string id = reagent;
                items.Add(new UiNode(UiKind.StackItem) { Key = "reagent:" + id }.With(new UiNode(UiKind.Stack).With(
                    new UiNode(UiKind.StackItem) { Key = "name", Grow = 1 }.With(new UiNode(UiKind.Button) { Key = "name-" + id, Disabled = true, Fluid = true, Text = reagents.FirstOrDefault(o => o.Id == id)?.Text ?? id }),
                    new UiNode(UiKind.StackItem) { Key = "volume" }.With(new UiNode(UiKind.NumberInput)
                    {
                        Key = "volume-" + number + id, Step = 1, MinValue = 0, MaxValue = 1000, Unit = "u", Value = volume, CommitOnly = true, Width = "80px",
                        OnChange = v => Update(container.With(id, v)),
                    }),
                    new UiNode(UiKind.StackItem) { Key = "remove" }.With(new UiNode(UiKind.Button) { Key = "remove-" + id, Color = "red", Icon = "minus", OnClick = () => Update(container.Without(id)) }))));
            }
            items.Add(new UiNode(UiKind.StackItem) { Key = "add" }.With(new UiNode(UiKind.Stack).With(
                new UiNode(UiKind.StackItem) { Key = "which", Grow = 1 }.With(new UiNode(UiKind.Dropdown)
                {
                    Key = "which-" + number, Fluid = true, Tooltip = "Add Reagent", Options = reagents.Select(o => o.Text).ToList(), TextValue = addingText,
                    OnSelected = text => c.SetState("adding" + number, reagents.First(o => o.Text == text).Id),
                }),
                new UiNode(UiKind.StackItem) { Key = "amount" }.With(new UiNode(UiKind.NumberInput)
                {
                    Key = "amount-" + number, Step = 1, MinValue = 0, MaxValue = 1000, Unit = "u", Value = addingVolume, CommitOnly = true, Width = "80px",
                    OnChange = v => c.SetState("addingVolume" + number, v),
                }),
                new UiNode(UiKind.StackItem) { Key = "plus" }.With(new UiNode(UiKind.Button) { Key = "plus-" + number, Color = "green", Icon = "plus", OnClick = () => Update(container.With(addingReagent, addingVolume)) }))));

            return new UiNode(UiKind.Section)
            {
                Key = "container" + number, Fill = true, Scrollable = true, Title = "Container " + number,
                Buttons = new UiNode(UiKind.Button) { Key = "spawn-" + number, Icon = "cog", Text = "Spawn", OnClick = () => c.Act("spawn", ("spawn_info", SpawnInfo(container))) },
            }.With(new UiNode(UiKind.Stack) { Vertical = true }.With(items));
        }

        return c.Window(750, 400, "Spawn a Reagent Container",
            new UiNode(UiKind.Stack) { Vertical = true, Fill = true }.With(
                new UiNode(UiKind.StackItem) { Key = "top" }.With(new UiNode(UiKind.Section).With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                    new UiNode(UiKind.StackItem) { Key = "grenade" }.With(new UiNode(UiKind.Button)
                    {
                        Key = "grenade-button", Text = "Spawn Grenade", Disabled = !grenadeOk, Tooltip = grenadeOk ? "" : "Both containers must be beakers!",
                        OnClick = () => c.Act("spawngrenade",
                            ("spawn_info", UiValue.ListOf(new[] { SpawnInfo(one), SpawnInfo(two) })),
                            ("grenade_info", UiValue.ObjectOf(("detonation_type", UiValue.Of("normal")), ("detonation_timer", UiValue.Of(grenadeTimer))))),
                    }),
                    new UiNode(UiKind.StackItem) { Key = "timer", Grow = 1 }.With(new UiNode(UiKind.Stack) { Align = "center" }.With(
                        new UiNode(UiKind.StackItem) { Key = "timer-label" }.With(new UiNode(UiKind.Box) { Text = "Timer:" }),
                        new UiNode(UiKind.StackItem) { Key = "timer-input" }.With(new UiNode(UiKind.NumberInput)
                        {
                            Key = "timer-number", Step = 0.1, MinValue = 1.0, MaxValue = 10.0, Unit = "seconds", Value = grenadeTimer, AllowFloats = true, CommitOnly = true, Width = "100px",
                            OnChange = v => c.SetState("timer", v),
                        }))),
                    new UiNode(UiKind.StackItem) { Key = "note" }.With(new UiNode(UiKind.Box) { FontSize = 0.9, Color = "label", Text = "Spawned containers will grow to fit all listed reagents!" })))),
                new UiNode(UiKind.StackItem) { Key = "containers", Grow = 1 }.With(new UiNode(UiKind.Stack) { Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "one", Grow = 1 }.With(ContainerSection(1, "one", one)),
                    new UiNode(UiKind.StackItem) { Key = "two", Grow = 1 }.With(ContainerSection(2, "two", two))))));
    }
}
