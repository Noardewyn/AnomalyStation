using System.Globalization;
using System.Linq;
using Godot;
using Anomaly.Client.Shared.Guidebook;

namespace Anomaly.Client.Hud;

// The guidebook's Settings page (docs/ai/specs/guidebook.md): each row the window's helpers make (Slider, Check, Row, Level) is noted with its
// tab, its group and how to read its range, and listed in the order the window shows it.
public partial class OptionsPanel
{
    private readonly Dictionary<Control, (string Tab, string Group, string Name, Func<string> Range)> _described = new();
    private string _describeTab = "", _describeGroup = "";

    private void Describe(Control row, string name, Func<string> range) => _described[row] = (_describeTab, _describeGroup, name, range);

    // an OptionButton's choices, read when the page is made (some are filled after the row, the speech to text languages)
    private static Func<string> Choices(Control control) => () => control is OptionButton pick
        ? string.Join(" / ", Enumerable.Range(0, pick.ItemCount).Select(pick.GetItemText))
        : "";

    private static Func<string> SliderRange(double min, double max, double step, string unit) => () =>
    {
        string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        return Num(min) + unit + " to " + Num(max) + unit + ", in steps of " + Num(step);
    };

    /// <summary>Every row of the window with its range, in the order it shows them (tab by tab, top to bottom).</summary>
    public List<GuidebookSetting> DescribedSettings()
    {
        var rows = new List<GuidebookSetting>();
        void Walk(Node node)
        {
            if (node is Control control && _described.TryGetValue(control, out var row))
                rows.Add(new GuidebookSetting(row.Tab, row.Group, row.Name, row.Range()));
            foreach (Node child in node.GetChildren())
                Walk(child);
        }
        Walk(this);
        return rows;
    }
}
