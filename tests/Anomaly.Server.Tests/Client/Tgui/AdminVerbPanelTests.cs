using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>
/// The client's AdminVerbPanel window (tg's AdminVerbPanel.tsx): the verbs of the selected category, the search, selecting a verb
/// (select_verb), the argument form and the invoke button (invoke with the verb type and the filled arguments).
/// </summary>
public class AdminVerbPanelTests
{
    private const string Json =
        "{\"categories\":[\"Admin\",\"Fun\"],"
        + "\"verbs\":["
        + "{\"type\":\"/datum/admin_verb/kick\",\"name\":\"Kick\",\"description\":\"Remove a player.\",\"category\":\"Admin\",\"arguments\":["
        + "{\"name\":\"target\",\"arg_type\":32,\"type_path\":\"/mob\",\"source\":\"world\"},{\"name\":\"reason\",\"arg_type\":1,\"type_path\":\"\",\"source\":\"input\"}]},"
        + "{\"type\":\"/datum/admin_verb/ban\",\"name\":\"Ban\",\"description\":\"Ban for a while.\",\"category\":\"Admin\",\"arguments\":[]},"
        + "{\"type\":\"/datum/admin_verb/smite\",\"name\":\"Smite\",\"description\":\"Punish.\",\"category\":\"Fun\",\"arguments\":["
        + "{\"name\":\"how\",\"arg_type\":1,\"type_path\":\"\",\"source\":\"list\",\"options\":[\"Lightning\",\"Gib\"]}]}],"
        + "\"targets\":[{\"ref\":\"[0x1]\",\"name\":\"Bob\",\"ckey\":\"bobby\",\"job\":\"Clown\"}]}";

    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    // Each call renders again with the same local state, as the window host does after a state change.
    private UiNode Render()
    {
        var context = new TguiContext(1, "AdminVerbPanel", "w", 2, UiValue.FromJson(Json), (a, p) => _acts.Add((a, p?.ToJson())), _local);
        return AdminVerbPanel.Render(context);
    }

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().First(n => n.Key == key);

    private static string[] VerbKeys(UiNode tree) => tree.Walk().Select(n => n.Key).Where(k => k != null && k.StartsWith("verb:")).ToArray();

    [Fact]
    public void ShowsTheFirstCategoryAndSwitchesCategory()
    {
        Assert.NotNull(TguiInterfaces.Find("AdminVerbPanel"));
        UiNode tree = Render();
        Assert.Equal(new[] { "verb:/datum/admin_verb/kick", "verb:/datum/admin_verb/ban" }, VerbKeys(tree));
        ByKey(tree, "cat:Fun").OnClick();
        Assert.Equal(new[] { "verb:/datum/admin_verb/smite" }, VerbKeys(Render()));
    }

    [Fact]
    public void SearchFiltersByNameAndDescriptionAcrossCategories()
    {
        ByKey(Render(), "search").OnInput("pun");
        UiNode tree = Render();
        Assert.Equal(new[] { "verb:/datum/admin_verb/smite" }, VerbKeys(tree));
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "cat:Admin");
        ByKey(tree, "search").OnInput("kick");
        Assert.Equal(new[] { "verb:/datum/admin_verb/kick" }, VerbKeys(Render()));
    }

    [Fact]
    public void ClickingAVerbSendsSelectVerbAndInvokeSendsTheArguments()
    {
        ByKey(Render(), "verb:/datum/admin_verb/kick").OnClick();
        Assert.Equal(("select_verb", "{\"verb_type\":\"/datum/admin_verb/kick\"}"), _acts.Single());

        UiNode tree = Render();
        Assert.Contains("Remove a player.", tree.AllText());
        Assert.Contains("Bob", tree.AllText());
        ByKey(tree, "target:[0x1]").OnClick();
        ByKey(Render(), "arg:reason").OnInput("rude");
        ByKey(Render(), "invoke").OnClick();
        Assert.Equal(("invoke", "{\"verb_type\":\"/datum/admin_verb/kick\",\"args\":{\"reason\":\"rude\",\"target\":\"[0x1]\"}}"), _acts[1]);
    }

    [Fact]
    public void AListArgumentIsADropdownOfItsOptions()
    {
        ByKey(Render(), "cat:Fun").OnClick();
        ByKey(Render(), "verb:/datum/admin_verb/smite").OnClick();
        UiNode dropdown = ByKey(Render(), "arg:how");
        Assert.Equal(new[] { "Lightning", "Gib" }, dropdown.Options);
        dropdown.OnSelected("Gib");
        ByKey(Render(), "invoke").OnClick();
        Assert.Equal(("invoke", "{\"verb_type\":\"/datum/admin_verb/smite\",\"args\":{\"how\":\"Gib\"}}"), _acts[^1]);
    }
}
