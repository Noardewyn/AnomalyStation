using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's EcholocationFocus window (tg's EcholocationFocus.tsx): a checkbox per kind of thing the echoes can show, ticked for the
/// selected ones, each sending tg's "toggle" with its option; registered under its name.
/// </summary>
public class EcholocationFocusWindowTests
{
    [Fact]
    public void TheFocusWindowTicksTheSelectedOptionsAndTogglesOne()
    {
        Assert.NotNull(TguiInterfaces.Find("EcholocationFocus"));
        var acts = new List<(string, string)>();
        var context = new TguiContext(1, "EcholocationFocus", "w", 2,
            UiValue.FromJson("{\"selected_options\":[\"Blood\",\"Items\"],\"all_options\":[\"Blood\",\"Items\",\"Floor Objects\"]}"),
            (a, p) => acts.Add((a, p?.ToJson())), new TguiLocalState());
        UiNode tree = EcholocationFocus.Render(context);
        Assert.Equal((250.0, 300.0), (context.WindowWidth, context.WindowHeight));
        UiNode ByKey(string key) => tree.Walk().First(n => n.Key == key);

        Assert.Equal("Echolocation Settings", ByKey("settings").Title);
        Assert.True(ByKey("option:Blood").Checkbox);
        Assert.True(ByKey("option:Items").Checkbox);
        Assert.False(ByKey("option:Floor Objects").Checkbox);
        Assert.Equal("Floor Objects", ByKey("option:Floor Objects").Text);
        Assert.Equal(3, tree.Walk().Count(n => n.Key?.StartsWith("option:", StringComparison.Ordinal) == true));

        ByKey("option:Floor Objects").OnClick();
        ByKey("option:Items").OnClick();
        Assert.Equal(new[] { ("toggle", "{\"option\":\"Floor Objects\"}"), ("toggle", "{\"option\":\"Items\"}") }, acts);
    }
}
