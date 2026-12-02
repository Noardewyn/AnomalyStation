using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's ViewVariables window (tg's ViewVariables.tsx): the rows with their edit buttons, value links, flags and the search.</summary>
public class ViewVariablesTests
{
    private const string Json =
        "{\"title\":\"VV\",\"type\":\"/obj/item/crowbar\",\"ref_line\":\"@0x2000123\",\"header\":[\"Hello\"],\"marked\":true,\"tagged\":3,\"varedited\":false,\"deleted\":true,"
        + "\"dropdown\":[[\"\",\"---\"],[\"delete\",\"Delete\"]],"
        + "\"vars\":["
        + "{\"name\":\"force\",\"value\":\"10\",\"edit\":\"datum\"},"
        + "{\"name\":\"loc\",\"value\":\"the floor\",\"ref\":\"[0x9]\",\"special_varname\":\"loc\",\"edit\":\"datum\"},"
        + "{\"name\":\"contents\",\"value\":\"/list (1)\",\"ref\":\"[0xa]\",\"edit\":\"datum\",\"items\":[{\"name\":\"1\",\"value\":\"x\",\"ref\":\"[0xb]\"}]},"
        + "{\"name\":\"3\",\"value\":\"bar\",\"edit\":\"list\",\"index\":3}]}";

    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private UiNode Render()
    {
        var context = new TguiContext(1, "ViewVariables", "w", 2, UiValue.FromJson(Json), (a, p) => _acts.Add((a, p?.ToJson())), _local);
        return ViewVariables.Render(context);
    }

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().First(n => n.Key == key);

    [Fact]
    public void DatumRowHasEditChangeMassAndEditSendsTheVarName()
    {
        UiNode tree = Render();
        Assert.NotNull(TguiInterfaces.Find("ViewVariables"));
        Assert.Contains("force", tree.AllText());
        ByKey(tree, "C:0");
        ByKey(tree, "M:0");
        ByKey(tree, "E:0").OnClick();
        Assert.Equal(("datumedit", "{\"var\":\"force\"}"), _acts.Single());
    }

    [Fact]
    public void ListRowRemoveSendsItsIndex()
    {
        ByKey(Render(), "R:3").OnClick();
        Assert.Equal(("listremove", "{\"var\":3}"), _acts.Single());
    }

    [Fact]
    public void RefValueOpensItAndNestedItemsAreDrawn()
    {
        UiNode tree = Render();
        ByKey(tree, "value:1").OnClick();
        Assert.Equal(("vars", "{\"ref\":\"[0x9]\",\"special_varname\":\"loc\"}"), _acts.Single());
        ByKey(tree, "value:2.0").OnClick();
        Assert.Equal(("vars", "{\"ref\":\"[0xb]\"}"), _acts[1]);
    }

    [Fact]
    public void ShowsTheFlagsAndOnlyTheTrueOnes()
    {
        string text = Render().AllText();
        Assert.Contains("Marked Object", text);
        Assert.Contains("Tagged Datum #3", text);
        Assert.Contains("Deleted", text);
        Assert.DoesNotContain("Var Edited", text);
    }

    [Fact]
    public void SearchFiltersTopLevelRowsByName()
    {
        ByKey(Render(), "search").OnInput("FOR");
        UiNode tree = Render();
        Assert.Contains(tree.Walk(), n => n.Key == "row:0");
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "row:1");
    }

    [Fact]
    public void ActionsDropdownSendsTheKeyAndSkipsSeparators()
    {
        UiNode dd = ByKey(Render(), "actions");
        Assert.Equal(new[] { "Delete" }, dd.Options);
        dd.OnSelected("Delete");
        Assert.Equal(("option", "{\"key\":\"delete\"}"), _acts.Single());
    }
}
