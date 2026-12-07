using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's Ghost Pool Protection window, the admin's way to close the ghost roles.</summary>
public class AdminServerRoundWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string json)
        => new(1, "GhostPoolProtection", "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    // the innermost node of a key (a stack item and its button may share one)
    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_window_is_registered()
    {
        Assert.NotNull(TguiInterfaces.Find("GhostPoolProtection"));
    }

    [Fact]
    public void Each_way_is_green_when_allowed_and_red_when_not_and_each_button_sends_its_act()
    {
        const string json = "{\"events_or_midrounds\":1,\"spawners\":0,\"station_sentience\":4,\"silicons\":0,\"minigames\":16}";
        UiNode tree = GhostPoolProtection.Render(Context(json));

        Assert.Equal("good", ByKey(tree, "events_or_midrounds:button").Color);
        Assert.Equal("bad", ByKey(tree, "spawners:button").Color);
        Assert.Equal("good", ByKey(tree, "station_sentience:button").Color);
        Assert.Equal("bad", ByKey(tree, "silicons:button").Color);
        Assert.Equal("good", ByKey(tree, "minigames:button").Color);
        string text = tree.AllText();
        foreach (string label in new[] { "Events and Midround Rulesets", "Ghost Role Spawners", "Station Created Sentience", "Silicons", "Minigames", "Enable Everything", "Disable Everything", "Apply Changes" })
            Assert.Contains(label, text);

        foreach (string way in new[] { "events_or_midrounds", "spawners", "station_sentience", "silicons", "minigames" })
            ByKey(tree, way + ":button").OnClick();
        Assert.Equal(new[] { "toggle_events_or_midrounds", "toggle_spawners", "toggle_station_sentience", "toggle_silicons", "toggle_minigames" }, _acts.Select(a => a.Action));

        _acts.Clear();
        ByKey(tree, "all").OnClick();
        ByKey(tree, "none").OnClick();
        ByKey(tree, "apply:button").OnClick();
        Assert.Equal(new[] { "all_roles", "no_roles", "apply_settings" }, _acts.Select(a => a.Action));
    }
}
