using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's Sleeper window (tg's Sleeper.jsx) without the engine; the payloads follow the sleeper's ui_data (sleepers.dm:166-233).
/// The window reads the keys the JSX reads, sorts the chems by name and sends tg's acts.
/// </summary>
public class SleeperWindowTests
{
    // ui_data of a closed first-tier sleeper with a hurt, stable man inside; morphine is at its cap
    private const string Occupied = "{\"occupied\":1,\"open\":0,\"chems\":["
        + "{\"name\":\"Epinephrine\",\"id\":\"/datum/reagent/medicine/epinephrine\",\"allowed\":1},"
        + "{\"name\":\"Morphine\",\"id\":\"/datum/reagent/medicine/morphine\",\"allowed\":0},"
        + "{\"name\":\"Convermol\",\"id\":\"/datum/reagent/medicine/c2/convermol\",\"allowed\":1},"
        + "{\"name\":\"Libital\",\"id\":\"/datum/reagent/medicine/c2/libital\",\"allowed\":1},"
        + "{\"name\":\"Aiuri\",\"id\":\"/datum/reagent/medicine/c2/aiuri\",\"allowed\":1}],"
        + "\"occupant\":{\"name\":\"Carl\",\"stat\":\"Stable\",\"statstate\":\"good\",\"health\":62,\"maxHealth\":100,\"minHealth\":-100,"
        + "\"bruteLoss\":30,\"oxyLoss\":0,\"toxLoss\":8,\"fireLoss\":0,\"brainLoss\":12,\"reagents\":[{\"name\":\"Morphine\",\"volume\":20}]}}";

    // ... open and empty: the occupant is an empty list and chem_allowed returns null
    private const string Empty = "{\"occupied\":0,\"open\":1,\"chems\":["
        + "{\"name\":\"Morphine\",\"id\":\"/datum/reagent/medicine/morphine\",\"allowed\":null},"
        + "{\"name\":\"Epinephrine\",\"id\":\"/datum/reagent/medicine/epinephrine\",\"allowed\":null}],\"occupant\":[]}";

    private static (TguiContext Context, UiNode Tree, List<(string Action, string Params)> Acts) Render(string json)
    {
        var acts = new List<(string, string)>();
        var context = new TguiContext(1, "Sleeper", "machine", 2, UiValue.FromJson(json), (a, p) => acts.Add((a, p?.ToJson())), new TguiLocalState());
        return (context, Sleeper.Render(context), acts);
    }

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Single(n => n.Key == key);

    [Fact]
    public void The_sleeper_window_shows_the_occupant_and_injects_the_chem_of_a_button()
    {
        var (context, tree, acts) = Render(Occupied);
        Assert.Equal((310.0, 465.0), (context.WindowWidth, context.WindowHeight));
        Assert.Equal(new[] { "Carl", "Medicines" }, tree.Walk().Where(n => n.Kind == UiKind.Section).Select(s => s.Title));
        UiNode stat = ByKey(tree, "stat");
        Assert.Equal(("Stable", "good", true), (stat.Text, stat.Color, stat.Bold));
        // the health bar runs from the dead threshold to the maximum, coloured by tg's ranges
        UiNode health = ByKey(tree, "health");
        Assert.Equal((62.0, -100.0, 100.0), (health.Value, health.MinValue, health.MaxValue));
        Assert.Contains(("good", 50.0, double.PositiveInfinity), health.Ranges);
        Assert.Equal(new[] { "Brute", "Burn", "Toxin", "Oxygen", "Brain" }, tree.Walk().Where(n => n.Kind == UiKind.LabeledItem).Select(n => n.Label));
        Assert.Equal((30.0, 0.0, 100.0, "bad"), (ByKey(tree, "bruteLoss").Value, ByKey(tree, "bruteLoss").MinValue, ByKey(tree, "bruteLoss").MaxValue, ByKey(tree, "bruteLoss").Color));
        Assert.Equal(8.0, ByKey(tree, "toxLoss").Value);
        Assert.Equal(("Abnormal", "bad"), (ByKey(tree, "brain").Text, ByKey(tree, "brain").Color));
        // the medicines: sorted by name, the one at its cap disabled
        UiNode medicines = tree.Walk().Single(n => n.Kind == UiKind.Section && n.Title == "Medicines");
        Assert.Equal(new[] { "Aiuri", "Convermol", "Epinephrine", "Libital", "Morphine" },
            medicines.Children.Where(n => n.Kind == UiKind.Button).Select(n => n.Text));
        Assert.True(ByKey(tree, "chem:Morphine").Disabled);
        Assert.False(ByKey(tree, "chem:Epinephrine").Disabled);
        Assert.Equal(("flask", "140px"), (ByKey(tree, "chem:Epinephrine").Icon, ByKey(tree, "chem:Epinephrine").Width));
        Assert.Equal(("door-closed", "Closed"), (medicines.Buttons.Icon, medicines.Buttons.Text));

        ByKey(tree, "chem:Epinephrine").OnClick();
        medicines.Buttons.OnClick();
        Assert.Equal(2, acts.Count);
        Assert.Equal("inject", acts[0].Action);
        Assert.Contains("/datum/reagent/medicine/epinephrine", acts[0].Params);
        Assert.Equal(("door", null), acts[1]);
    }

    [Fact]
    public void An_open_empty_sleeper_has_no_occupant_rows_and_its_buttons_are_off()
    {
        var (_, tree, _) = Render(Empty);
        UiNode occupant = tree.Walk().First(n => n.Kind == UiKind.Section);
        Assert.Equal("No Occupant", occupant.Title);
        Assert.Null(occupant.Buttons);
        Assert.DoesNotContain(tree.Walk(), n => n.Kind == UiKind.ProgressBar || n.Kind == UiKind.LabeledItem);
        Assert.All(tree.Walk().Where(n => n.Key?.StartsWith("chem:") == true), b => Assert.True(b.Disabled));
        Assert.Equal(new[] { "Epinephrine", "Morphine" }, tree.Walk().Where(n => n.Key?.StartsWith("chem:") == true).Select(n => n.Text));
        UiNode door = ByKey(tree, "door");
        Assert.Equal(("door-open", "Open"), (door.Icon, door.Text));
        // a critical occupant's state is coloured by the statstate the server sends; a healthy brain is good
        var (_, critical, _) = Render(Occupied.Replace("\"stat\":\"Stable\",\"statstate\":\"good\"", "\"stat\":\"Critical\",\"statstate\":\"bad\"").Replace("\"brainLoss\":12", "\"brainLoss\":0"));
        Assert.Equal(("Critical", "bad"), (ByKey(critical, "stat").Text, ByKey(critical, "stat").Color));
        Assert.Equal(("Healthy", "good"), (ByKey(critical, "brain").Text, ByKey(critical, "brain").Color));
    }

    [Fact]
    public void The_sleeper_window_is_registered_under_its_interface_name()
    {
        Assert.Equal((TguiInterface)Sleeper.Render, TguiInterfaces.Find("Sleeper"));
    }
}
