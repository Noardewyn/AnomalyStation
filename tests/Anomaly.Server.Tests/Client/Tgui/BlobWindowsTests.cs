using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The blob B3: the overmind's client without the engine. AntagInfoBlob (tg's AntagInfoBlob.tsx): the overview with the strain's name in
/// its colour, its description and effect, the four guides and the objectives in the strain's colour; an infected host who has not popped
/// yet gets tg's notice. ObserverVision.IsOvermind (DV917): the blob's overmind is told by its type path, a camera eye is not one.
/// </summary>
public class BlobWindowsTests
{
    private static (TguiContext Context, UiNode Tree) Render(string json)
    {
        var context = new TguiContext(1, "AntagInfoBlob", "AntagInfoBlob", 2, UiValue.FromJson(json), (_, _) => { }, new TguiLocalState());
        return (context, AntagInfoBlob.Render(context));
    }

    [Fact]
    public void The_info_window_shows_the_strain_in_its_colour_the_guides_and_the_objectives()
    {
        var (context, tree) = Render("{\"color\":\"#9ACD32\",\"name\":\"Networked Fibers\",\"description\":\"does high brute and burn damage.\",\"effects\":\"moves the core to where it is attacked.\","
            + "\"objectives\":[{\"count\":1,\"name\":\"Objective\",\"explanation\":\"Reach critical mass!\",\"complete\":0}]}");
        Assert.Equal((400.0, 550.0), (context.WindowWidth, context.WindowHeight));
        UiNode title = tree.Walk().Single(n => n.Text == "You are the Blob!");
        Assert.Equal(("#556b2f", true, "24px"), (title.Color, title.Bold, title.FontSize));
        Assert.Contains(tree.Walk(), n => n.Kind == UiKind.Html && n.TextValue == "Your blob reagent is: <span style='color:#9ACD32'>Networked Fibers</span>");
        Assert.Contains(tree.Walk(), n => n.Kind == UiKind.Html && n.TextValue == "The <span style='color:#9ACD32'>Networked Fibers</span> reagent does high brute and burn damage.");
        Assert.Contains(tree.Walk(), n => n.Kind == UiKind.Html && n.TextValue.EndsWith("reagent moves the core to where it is attacked.", StringComparison.Ordinal));
        Assert.Equal(new[] { "The Basics", "Structures", "Minions", "Objectives" }, tree.Walk().Where(n => n.Kind == UiKind.Collapsible).Select(n => n.Title));
        Assert.Contains(tree.Walk(), n => n.Kind == UiKind.LabeledItem && n.Label == "Shortcuts");
        Assert.Contains(tree.Walk(), n => n.Text == "Click = Expand Blob\nMiddle Mouse Click = Rally Spores\nCtrl Click = Create Shield Blob\nAlt Click = Remove Blob");
        UiNode objective = tree.Walk().Single(n => n.Kind == UiKind.LabeledItem && n.Label == "1");
        Assert.Equal("#9ACD32", objective.Color);
        Assert.Contains(objective.Walk(), n => n.Text == "Reach critical mass!");
        Assert.Contains("AntagInfoBlob", TguiInterfaces.Names);
    }

    [Fact]
    public void The_info_window_without_a_strain_tells_the_infected_to_pop_and_escapes_the_strain_text()
    {
        var (_, tree) = Render("{\"objectives\":[]}");
        Assert.Contains(tree.Walk(), n => n.Text == "You haven't revealed your true form yet!");
        Assert.DoesNotContain(tree.Walk(), n => n.Text == "You are the Blob!");
        Assert.DoesNotContain(tree.Walk(), n => n.Kind == UiKind.LabeledItem && n.Label == "1");

        // the server's strain text is shown as text, not markup
        var (_, escaped) = Render("{\"color\":\"red'><b\",\"name\":\"<i>x</i>\",\"description\":\"a & b\",\"objectives\":[]}");
        Assert.Contains(escaped.Walk(), n => n.Kind == UiKind.Html && n.TextValue == "Your blob reagent is: <span style='color:red&#39;&gt;&lt;b'>&lt;i&gt;x&lt;/i&gt;</span>");
        Assert.DoesNotContain(escaped.Walk(), n => n.Key == "effects");
    }

    [Fact]
    public void The_overmind_is_told_by_its_type_path()
    {
        Assert.True(ObserverVision.IsOvermind("/mob/eye/blob"));
        Assert.False(ObserverVision.IsOvermind("/mob/eye/camera/ai"));
        Assert.False(ObserverVision.IsOvermind("/mob/dead/observer"));
        Assert.False(ObserverVision.IsOvermind(null));
        Assert.False(ObserverVision.IsCameraEye("/mob/eye/blob"));
    }
}
