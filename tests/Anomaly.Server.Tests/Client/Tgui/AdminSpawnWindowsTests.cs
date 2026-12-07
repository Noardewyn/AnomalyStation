using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's admin spawning windows: the Spawn Panel, Spawn Search, Beaker Panel, Select Equipment, Outfit Manager and Outfit Editor.</summary>
public class AdminSpawnWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    // the innermost node of a key (a stack item and its button may share one)
    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_windows_are_registered()
    {
        foreach (string name in new[] { "SpawnPanel", "SpawnSearch", "BeakerPanel", "SelectEquipment", "OutfitManager", "OutfitEditor" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    [Fact]
    public void Spawn_search_lists_the_matches_and_a_double_click_spawns_with_the_typed_amount()
    {
        const string json = "{\"query\":\"/obj/item/bikehorn:3\",\"amount\":3,\"total\":250,\"invalid\":false,\"searchNames\":true,\"fancyTypes\":true,\"regexSearch\":false,\"includeAbstracts\":false,"
            + "\"results\":[{\"typepath\":\"/obj/item/bikehorn\",\"display\":\"/obj/item/bikehorn\",\"name\":\"bike horn\",\"abstract\":false},"
            + "{\"typepath\":\"/obj/item/food\",\"display\":\"/obj/item/food\",\"name\":\"food\",\"abstract\":true}]}";
        UiNode tree = SpawnSearch.Render(Context("SpawnSearch", json));
        string text = tree.AllText();
        Assert.Contains("bike horn", text);
        Assert.Contains("Abstract", text);
        Assert.Contains("Showing the first 2 of 250", text);

        ByKey(tree, "item:0").OnDoubleClick();
        Assert.Equal(("spawn", "{\"type\":\"/obj/item/bikehorn\",\"amount\":3}"), _acts[0]);
        ByKey(tree, "search-input").OnInput("horn");
        Assert.Equal(("search", "{\"query\":\"horn\"}"), _acts[1]);
        ByKey(tree, "names").Walk().First(n => n.Kind == UiKind.Button).OnClick();
        Assert.Equal(("setNameSearch", "{\"searchNames\":false}"), _acts[2]);
    }

    [Fact]
    public void Spawn_panel_sends_its_settings_before_it_creates_and_picks_from_the_results()
    {
        const string json = "{\"icon\":\"\",\"iconState\":\"\",\"iconSize\":100,\"iconStates\":[],\"apply_icon_override\":false,\"precise_mode\":\"Off\",\"selected_object\":\"\",\"selected_name\":\"\","
            + "\"selected_description\":\"\",\"total\":1,\"results\":[{\"type\":\"/obj/item/bikehorn\",\"name\":\"bike horn\",\"icon\":\"icons/obj/items.dmi\",\"icon_state\":\"horn\",\"mapping\":false}]}";
        _local.Set("query", "horn");
        UiNode tree = SpawnPanel.Render(Context("SpawnPanel", json));
        Assert.Contains("bike horn", tree.AllText());

        ByKey(tree, "obj:/obj/item/bikehorn").OnClick();
        Assert.Equal("selected-atom-changed", _acts[0].Action);
        ByKey(tree, "spawn-button").OnClick();
        Assert.Equal("update-settings", _acts[1].Action);
        Assert.Equal("create-atom-action", _acts[2].Action);
        Assert.Contains("\"where_target_type\":\"Current location\"", _acts[2].Params);
        Assert.Contains("\"offset\":[0,0,0]", _acts[2].Params);

        // the place dropdown to a targeted one makes SPAWN start the precise mode instead
        _acts.Clear();
        ByKey(tree, "place").OnSelected("Targeted location");
        Assert.Equal("update-settings", _acts[0].Action);
        UiNode targeted = SpawnPanel.Render(Context("SpawnPanel", json));
        _acts.Clear();
        ByKey(targeted, "spawn-button").OnClick();
        Assert.Equal("toggle-precise-mode", _acts[^1].Action);
        Assert.Contains("Target", _acts[^1].Params);

        _local.Set("advanced", true);
        UiNode advanced = SpawnPanel.Render(Context("SpawnPanel", json));
        Assert.Contains("Advanced settings", advanced.AllText());
    }

    [Fact]
    public void Beaker_panel_spawns_the_container_with_its_reagents_and_the_grenade_needs_two_beakers()
    {
        const string json = "{\"reagents\":[{\"id\":\"/datum/reagent/water\",\"text\":\"water\"},{\"id\":\"/datum/reagent/lube\",\"text\":\"space lube\"}],"
            + "\"containers\":[{\"id\":\"/obj/item/reagent_containers/cup/beaker\",\"text\":\"beaker\",\"volume\":50},{\"id\":\"/obj/item/reagent_containers/cup/glass\",\"text\":\"glass\",\"volume\":30}]}";
        UiNode tree = BeakerPanel.Render(Context("BeakerPanel", json));
        Assert.Contains("Container 1", tree.AllText());
        Assert.True(ByKey(tree, "grenade-button").Disabled == false); // both start as the first container sorted, a beaker

        ByKey(tree, "plus-1").OnClick();
        UiNode again = BeakerPanel.Render(Context("BeakerPanel", json));
        ByKey(again, "spawn-1").OnClick();
        Assert.Equal("spawn", _acts[0].Action);
        Assert.Contains("\"container\":\"/obj/item/reagent_containers/cup/beaker\"", _acts[0].Params);
        Assert.Contains("\"/datum/reagent/lube\":50", _acts[0].Params); // the first reagent sorted by name

        ByKey(again, "type-2").OnSelected("Glass (30u)");
        UiNode glass = BeakerPanel.Render(Context("BeakerPanel", json));
        Assert.True(ByKey(glass, "grenade-button").Disabled);
    }

    [Fact]
    public void Select_equipment_has_a_custom_tab_a_favourite_star_and_acts_by_path()
    {
        const string json = "{\"name\":\"Bob\",\"current_outfit\":\"/datum/outfit/job/janitor\",\"favorites\":[\"/datum/outfit/job/janitor\"],"
            + "\"outfits\":[{\"category\":\"General\",\"path\":\"/datum/outfit\",\"name\":\"Naked\",\"priority\":true},{\"category\":\"Jobs\",\"path\":\"/datum/outfit/job/janitor\",\"name\":\"Janitor\",\"priority\":false}],"
            + "\"custom_outfits\":[],\"items\":[{\"slot\":\"Uniform\",\"name\":\"janitor's jumpsuit\",\"path\":\"/obj/item/clothing/under/rank/civilian/janitor\",\"icon\":\"icons/obj/clothing/under/janitor.dmi\",\"icon_state\":\"janitor\"}]}";
        UiNode tree = SelectEquipment.Render(Context("SelectEquipment", json));
        Assert.Contains("Custom", tree.AllText());
        Assert.Contains("janitor's jumpsuit", tree.AllText());

        ByKey(tree, "favorite").OnClick();
        Assert.Equal(("togglefavorite", "{\"path\":\"/datum/outfit/job/janitor\"}"), _acts[0]);
        ByKey(tree, "confirm-button").OnClick();
        Assert.Equal(("applyoutfit", "{\"path\":\"/datum/outfit/job/janitor\"}"), _acts[1]);

        ByKey(tree, "tab:Jobs").OnClick();
        UiNode jobs = SelectEquipment.Render(Context("SelectEquipment", json));
        ByKey(jobs, "outfit:/datum/outfit/job/janitor").OnClick();
        Assert.Equal(("preview", "{\"path\":\"/datum/outfit/job/janitor\"}"), _acts[2]);

        _local.Set("tab", "Custom");
        UiNode custom = SelectEquipment.Render(Context("SelectEquipment", json));
        ByKey(custom, "custom").OnClick();
        Assert.Equal("customoutfit", _acts[3].Action);
    }

    [Fact]
    public void Outfit_manager_and_editor_send_their_buttons()
    {
        UiNode manager = OutfitManager.Render(Context("OutfitManager", "{\"outfits\":[{\"name\":\"Party fit \",\"ref\":\"[0x7]\"}]}"));
        Assert.Contains("Party fit", manager.AllText());
        ByKey(manager, "new").OnClick();
        ByKey(manager, "edit-button").OnClick();
        ByKey(manager, "delete-button").OnClick();
        Assert.Equal("new", _acts[0].Action);
        Assert.Equal(("edit", "{\"outfit\":\"[0x7]\"}"), _acts[1]);
        Assert.Equal(("delete", "{\"outfit\":\"[0x7]\"}"), _acts[2]);

        _acts.Clear();
        UiNode editor = OutfitEditor.Render(Context("OutfitEditor",
            "{\"saveable\":true,\"outfit\":{\"name\":\"Party fit\",\"head\":{\"path\":\"/obj/item/clothing/head/utility/hardhat\",\"name\":\"hard hat\",\"desc\":\"d\",\"icon\":\"icons/obj/clothing/head/utility.dmi\",\"icon_state\":\"hardhat0_yellow\"}}}"));
        Assert.Contains("Party fit", editor.AllText());
        Assert.Contains("hard hat", editor.AllText());
        Assert.Contains("Empty", editor.AllText());
        ByKey(editor, "button-head").OnClickWith(new UiClick(false, true, false, false));
        ByKey(editor, "clear-head").OnClick();
        ByKey(editor, "save").OnClick();
        Assert.Equal(("ctrlClick", "{\"slot\":\"head\"}"), _acts[0]);
        Assert.Equal(("clear", "{\"slot\":\"head\"}"), _acts[1]);
        Assert.Equal("save", _acts[2].Action);
    }
}
