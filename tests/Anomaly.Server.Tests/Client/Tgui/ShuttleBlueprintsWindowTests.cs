using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's ShuttleBlueprints window (tg's ShuttleBlueprints.tsx): with no shuttle linked it builds from a frame (the direction pad
/// sends the chosen direction, the problems bits fill the tooltip) or links to the custom shuttle the holder stands in; with one linked
/// it designates, renames, expands and releases areas and sends the area refs the server listed; a cyborg's database adds the
/// shuttle dropdown. It is registered under its name.
/// </summary>
public class ShuttleBlueprintsWindowTests
{
    private static (TguiContext Context, UiNode Tree, List<(string Action, string Params)> Acts, TguiLocalState Local) Render(string json, TguiLocalState local = null)
    {
        var acts = new List<(string Action, string Params)>();
        local ??= new TguiLocalState();
        var context = new TguiContext(1, "ShuttleBlueprints", "blueprints", 2, UiValue.FromJson(json), (a, p) => acts.Add((a, p?.ToJson())), local);
        return (context, ShuttleBlueprints.Render(context), acts, local);
    }

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().First(n => n.Key == key);

    private static bool Has(UiNode tree, string key) => tree.Walk().Any(n => n.Key == key);

    [Fact]
    public void WithNoShuttleLinkedTheWindowBuildsFromTheFrameInTheChosenDirection()
    {
        Assert.NotNull(TguiInterfaces.Find("ShuttleBlueprints"));
        var (context, tree, acts, local) = Render("{\"linkedShuttle\":0,\"visualizing\":0,\"onShuttleFrame\":1,\"maxShuttleSize\":250,\"size\":9,\"problems\":16,\"tooManyShuttles\":0,\"onCustomShuttle\":0}");
        Assert.Equal((450.0, 340.0), (context.WindowWidth, context.WindowHeight));
        Assert.True(Has(tree, "construction"));
        Assert.False(Has(tree, "configuration"));

        // the frame has a problem: the build button is off and its tooltip names the problem
        UiNode build = ByKey(tree, "build");
        Assert.True(build.Disabled);
        Assert.Contains("This frame encroaches on an area custom shuttles may not dock at.", build.Tooltip);
        Assert.DoesNotContain("too large", build.Tooltip);
        Assert.Equal("9/250", ByKey(tree, "size-bar").Text);

        // the direction pad keeps its choice, and the confirmed build sends it
        ByKey(tree, "east-button").OnClick();
        (context, tree, acts, _) = Render("{\"linkedShuttle\":0,\"visualizing\":0,\"onShuttleFrame\":1,\"maxShuttleSize\":250,\"size\":9,\"problems\":0,\"tooManyShuttles\":0,\"onCustomShuttle\":0}", local);
        Assert.True(ByKey(tree, "east-button").Selected);
        ByKey(tree, "build").OnClick();
        context = new TguiContext(1, "ShuttleBlueprints", "blueprints", 2, UiValue.FromJson("{\"linkedShuttle\":0,\"onShuttleFrame\":1,\"maxShuttleSize\":250,\"size\":9,\"problems\":0}"), (a, p) => acts.Add((a, p?.ToJson())), local);
        tree = ShuttleBlueprints.Render(context);
        ByKey(tree, "build").OnClick();
        Assert.Contains(acts, a => a.Action == "tryBuildShuttle" && a.Params.Contains("\"dir\":4"));
    }

    [Fact]
    public void WithAShuttleLinkedTheWindowSendsTheAreaRefsTheServerListed()
    {
        const string data = "{\"linkedShuttle\":\"[0x3]\",\"visualizing\":1,\"onShuttleFrame\":0,\"masterExists\":1,\"isMaster\":1,\"onShuttle\":1,\"inDefaultArea\":1,\"currentArea\":{\"name\":\"Cabin\",\"ref\":\"[0x9]\"},\"defaultApc\":0,\"apcs\":{\"[0x9]\":0},\"idle\":1,\"neighboringAreas\":{\"[0x7]\":\"Bunks\"},\"apcInMergeRegion\":0}";
        var (context, tree, acts, local) = Render(data);
        Assert.True(Has(tree, "configuration"));
        Assert.Equal("Default Area", ByKey(tree, "current-name").Text);
        Assert.False(ByKey(tree, "cleanup").Disabled);
        Assert.False(Has(tree, "promote")); // the master blueprints need no promotion

        // a new area's name, then the dropdown pick for the area to expand
        ByKey(tree, "area-name").OnInput("Galley");
        ByKey(tree, "merge-area").OnSelected("Bunks");
        (context, tree, acts, _) = Render(data, local);
        Assert.Equal("Galley", ByKey(tree, "area-name").TextValue);
        ByKey(tree, "designate").OnClick(); // a confirm button asks first
        ByKey(tree, "merge").OnClick();
        (context, tree, acts, _) = Render(data, local);
        ByKey(tree, "designate").OnClick();
        ByKey(tree, "merge").OnClick();
        Assert.Contains(acts, a => a.Action == "createNewArea" && a.Params.Contains("Galley"));
        Assert.Contains(acts, a => a.Action == "mergeIntoArea" && a.Params.Contains("[0x7]"));
        ByKey(tree, "visualization-toggle-button").OnClick();
        Assert.Contains(acts, a => a.Action == "toggleVisualization");
    }

    [Fact]
    public void ACyborgsDatabaseListsItsShuttlesAndSwitchesThroughTheirRefs()
    {
        var (context, tree, acts, _) = Render("{\"linkedShuttle\":0,\"shuttles\":{\"[0x3]\":\"Sea Cow\",\"[0x4]\":\"Tug\"},\"visualizing\":0,\"onShuttleFrame\":0,\"tooManyShuttles\":0,\"onCustomShuttle\":0}");
        UiNode dropdown = ByKey(tree, "shuttles");
        Assert.Equal(new[] { "None", "Sea Cow", "Tug" }, dropdown.Options);
        Assert.Equal("None", dropdown.TextValue);
        dropdown.OnSelected("Tug");
        dropdown.OnSelected("None");
        Assert.Contains(acts, a => a.Action == "switchShuttle" && a.Params.Contains("[0x4]"));
        Assert.Contains(acts, a => a.Action == "unsetShuttle");
    }
}
