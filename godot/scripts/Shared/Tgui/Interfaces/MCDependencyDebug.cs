using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/MCDependencyDebug.tsx, the Master Controller's subsystem dependency
// graph. DEVIATION(DV1043): the graph (a plane of boxes joined by wires, each box in the column of its longest chain of dependents) is a
// table: a row for each subsystem, in the order the server sent (the initialization order), with its column's number and the subsystems
// that depend on it.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class MCDependencyDebug
{
    // tg: MCDependencyDebug.tsx:130
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> subsystems = c.Data.Arr("subsystems");
        var byName = subsystems.GroupBy(s => s.Str("name")).ToDictionary(g => g.Key, g => g.First());

        // the column: 1 for a subsystem nobody depends on, else one more than the deepest of its dependents (tg's evaluateSubsystemLayer, MCDependencyDebug.tsx:111,
        // only walks from the subsystems without dependents, so the others have no column there)
        var layer = new Dictionary<string, int>();
        int Column(string name, int guard)
        {
            if (layer.TryGetValue(name, out int known))
                return known;
            if (guard > subsystems.Count || !byName.TryGetValue(name, out UiValue subsystem))
                return 1;
            int deepest = 0;
            foreach (string dependent in subsystem.Arr("dependents").Select(d => d.AsStr()))
                deepest = Math.Max(deepest, Column(dependent, guard + 1));
            return layer[name] = deepest + 1;
        }
        foreach (UiValue subsystem in subsystems)
            Column(subsystem.Str("name"), 0);

        var rows = new List<UiNode>
        {
            new UiNode(UiKind.TableRow) { Key = "header" }.With(
                new UiNode(UiKind.TableCell) { Key = "h-name", Bold = true, Text = "Subsystem" },
                new UiNode(UiKind.TableCell) { Key = "h-layer", Bold = true, Text = "Column" },
                new UiNode(UiKind.TableCell) { Key = "h-dependents", Bold = true, Text = "Dependents" }),
        };
        foreach (UiValue subsystem in subsystems)
        {
            string name = subsystem.Str("name");
            rows.Add(new UiNode(UiKind.TableRow) { Key = "row:" + name, Candystripe = true }.With(
                new UiNode(UiKind.TableCell) { Key = "name:" + name, Text = name },
                new UiNode(UiKind.TableCell) { Key = "layer:" + name, Text = layer.GetValueOrDefault(name).ToString() },
                new UiNode(UiKind.TableCell) { Key = "dependents:" + name, Text = string.Join(", ", subsystem.Arr("dependents").Select(d => d.AsStr())) }));
        }
        return c.Window(1200, 800, "Subsystem Dependency Graph", new UiNode(UiKind.Section) { Key = "graph", Fill = true, Scrollable = true }.With(new UiNode(UiKind.Table).With(rows)));
    }
}
