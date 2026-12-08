using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's admin debug windows: the Controller Overview, the dependency graph, the Atmos Control Panel, the Behavior Tree Viewer, the Event Logger, the light windows, the colour blindness test, Filterrific and the chemical reaction tester.</summary>
public class AdminDebugWindowsTests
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
        foreach (string name in new[] { "ControllerOverview", "MCDependencyDebug", "AtmosControlPanel", "BehaviorTreeViewer", "EventLogger", "LightSpawn", "LightController", "ColorBlindTester", "Filterrific", "ChemRecipeDebug" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    private const string Overview = "{\"world_time\":120.5,\"map_cpu\":0,\"fast_update\":0,\"rolling_length\":50,\"subsystems\":["
        + "{\"name\":\"Air\",\"ref\":\"[0x1]\",\"init_order\":-1,\"last_fire\":100,\"next_fire\":110,\"can_fire\":1,\"doesnt_fire\":0,\"cost_ms\":80.5,\"tick_usage\":12,\"usage_per_tick\":3.5,\"overtime\":0,\"initialized\":1,\"initialization_failure_message\":null},"
        + "{\"name\":\"Garbage\",\"ref\":\"[0x2]\",\"init_order\":5,\"last_fire\":90,\"next_fire\":95,\"can_fire\":0,\"doesnt_fire\":0,\"cost_ms\":0.2,\"tick_usage\":0.1,\"usage_per_tick\":0.1,\"overtime\":0,\"initialized\":1,\"initialization_failure_message\":null},"
        + "{\"name\":\"Machines\",\"ref\":\"[0x3]\",\"init_order\":2,\"last_fire\":0,\"next_fire\":0,\"can_fire\":1,\"doesnt_fire\":1,\"cost_ms\":0,\"tick_usage\":0,\"usage_per_tick\":0,\"overtime\":0,\"initialized\":0,\"initialization_failure_message\":\"it failed\"}]}";

    [Fact]
    public void The_controller_overview_lists_the_active_subsystems_and_sorts_and_filters_them()
    {
        UiNode tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        string text = tree.AllText();
        Assert.Contains("Master Overview", text);
        Assert.Contains("120.0", text.Replace("120.5", "120.0")); // the world time is shown
        Assert.Contains("Air", text);
        // the paused and non-firing ones are hidden by default (tg's Inactive filter): Garbage is paused, Machines does not fire
        Assert.DoesNotContain("Garbage", text);
        Assert.DoesNotContain("Machines", text);
        Assert.Contains("(1 / 3)", text);

        // showing them again lists all three, and the sort by name is ascending
        ByKey(tree, "inactive").OnClick();
        tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        Assert.Contains("(3 / 3)", tree.AllText());
        string[] order = tree.Walk().Where(n => n.Key?.StartsWith("name:", StringComparison.Ordinal) == true).Select(n => n.Key).ToArray();
        Assert.Equal(new[] { "name:[0x1]", "name:[0x2]", "name:[0x3]" }, order);

        // the name filter
        ByKey(tree, "query").OnInput("garb");
        tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        Assert.Contains("(1 / 3)", tree.AllText());
        Assert.Contains("Garbage", tree.AllText());
        Assert.DoesNotContain("Air", tree.AllText().Replace("Master Overview", ""));
    }

    [Fact]
    public void The_controller_overview_sends_its_acts()
    {
        UiNode tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        ByKey(tree, "fast-button").OnClick();
        Assert.Equal(("toggle_fast_update", null), _acts[0]);
        ByKey(tree, "rolling-length").OnCommit("3");
        Assert.Equal(("set_rolling_length", "{\"rolling_length\":\"3\"}"), _acts[1]);
        ByKey(tree, "vv-button:[0x1]").OnClick();
        Assert.Equal(("view_variables", "{\"ref\":\"[0x1]\"}"), _acts[2]);

        // a subsystem's page opens on a click of its name, with its numbers and its failure message, and closes
        ByKey(tree, "name:[0x1]").OnClick();
        tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        Assert.Contains("80.50ms", tree.AllText());
        Assert.Contains("Init Order", tree.AllText());
        ByKey(tree, "close").OnClick();
        tree = ControllerOverview.Render(Context("ControllerOverview", Overview));
        Assert.DoesNotContain("Init Order", tree.AllText());
        ByKey(tree, "inactive").OnClick();
        ByKey(tree = ControllerOverview.Render(Context("ControllerOverview", Overview)), "name:[0x3]").OnClick();
        Assert.Contains("it failed", ControllerOverview.Render(Context("ControllerOverview", Overview)).AllText());
    }

    [Fact]
    public void The_dependency_graph_puts_each_subsystem_in_the_column_of_its_longest_chain()
    {
        const string json = "{\"subsystems\":[{\"name\":\"Mapping\",\"dependents\":[\"Atoms\"]},{\"name\":\"Atoms\",\"dependents\":[\"Machines\"]},{\"name\":\"Machines\",\"dependents\":[]}]}";
        UiNode tree = MCDependencyDebug.Render(Context("MCDependencyDebug", json));
        UiNode Row(string name) => ByKey(tree, "row:" + name);
        Assert.Equal("3", Row("Mapping").Walk().First(n => n.Key == "layer:Mapping").Text);
        Assert.Equal("2", Row("Atoms").Walk().First(n => n.Key == "layer:Atoms").Text);
        Assert.Equal("1", Row("Machines").Walk().First(n => n.Key == "layer:Machines").Text);
        Assert.Equal("Atoms", Row("Mapping").Walk().First(n => n.Key == "dependents:Mapping").Text);

        // a cycle cannot hang it
        const string cycle = "{\"subsystems\":[{\"name\":\"A\",\"dependents\":[\"B\"]},{\"name\":\"B\",\"dependents\":[\"A\"]}]}";
        Assert.Contains("A", MCDependencyDebug.Render(Context("MCDependencyDebug", cycle)).AllText());
    }

    [Fact]
    public void The_atmos_control_panel_lists_the_excited_groups_and_sends_its_acts()
    {
        const string json = "{\"frozen\":1,\"fire_count\":42,\"active_size\":7,\"excited_size\":2,\"hotspots_size\":1,\"conducting_size\":0,\"show_all\":0,\"showing_user\":0,\"display_max\":0,"
            + "\"excited_groups\":[{\"jump_to\":\"[0xa]\",\"group\":\"[0xb]\",\"area\":\"Bridge\",\"breakdown\":10,\"dismantle\":5,\"size\":12,\"should_show\":0,\"max_share\":0},"
            + "{\"jump_to\":\"[0xc]\",\"group\":\"[0xd]\",\"area\":\"Atmospherics\",\"breakdown\":3,\"dismantle\":2,\"size\":4,\"should_show\":1,\"max_share\":0}]}";
        UiNode tree = AtmosControlPanel.Render(Context("AtmosControlPanel", json));
        string text = tree.AllText();
        Assert.Contains("Fire Cnt: 42", text);
        Assert.Contains("Active Turfs: 7", text);
        Assert.Contains("Excited Groups: 2", text);
        Assert.Contains("Freeze Subsystem", text);
        Assert.Contains("Bridge", text);
        Assert.Contains("Atmospherics", text);

        ByKey(tree, "freeze-button").OnClick();
        Assert.Equal(("toggle-freeze", null), _acts[0]);
        ByKey(tree, "jump:Atmospherics1").OnClick(); // the group's id is its area and its index in the list the server sent
        Assert.Equal(("move-to-target", "{\"spot\":\"[0xc]\"}"), _acts[1]);
        string[] order = tree.Walk().Where(n => n.Key?.StartsWith("jump:", StringComparison.Ordinal) == true).Select(n => n.Key).ToArray();
        Assert.Equal(new[] { "jump:Atmospherics1", "jump:Bridge0" }, order); // sorted by that id
    }

    [Fact]
    public void The_atmos_control_panel_acts_name_the_group_and_the_spot()
    {
        const string json = "{\"frozen\":0,\"fire_count\":1,\"active_size\":0,\"excited_size\":1,\"hotspots_size\":0,\"conducting_size\":0,\"show_all\":1,\"showing_user\":1,\"display_max\":0,"
            + "\"excited_groups\":[{\"jump_to\":\"[0xa]\",\"group\":\"[0xb]\",\"area\":\"Bridge\",\"breakdown\":10,\"dismantle\":5,\"size\":12,\"should_show\":1,\"max_share\":0}]}";
        UiNode tree = AtmosControlPanel.Render(Context("AtmosControlPanel", json));
        Assert.Contains("Unfreeze Subsystem", tree.AllText());
        ByKey(tree, "jump:Bridge0").OnClick();
        Assert.Equal(("move-to-target", "{\"spot\":\"[0xa]\"}"), _acts[0]);
        ByKey(tree, "show-button:Bridge0").OnClick();
        Assert.Equal(("toggle_show_group", "{\"group\":\"[0xb]\"}"), _acts[1]);
        ByKey(tree, "all-button").OnClick();
        Assert.Equal(("toggle_show_all", null), _acts[2]);
        ByKey(tree, "personal-button").OnClick();
        Assert.Equal(("toggle_user_display", null), _acts[3]);
    }

    [Fact]
    public void The_behavior_tree_viewer_draws_the_tree_with_the_running_node_and_the_blackboard()
    {
        const string json = "{\"mob_name\":\"mouse\",\"controller_type\":\"/datum/ai_controller/basic_controller/mouse\",\"active_execution_index\":3,\"fired_indices\":[2],\"awaiting_pick\":0,"
            + "\"roots\":[1],\"nodes\":["
            + "{\"exec_index\":1,\"label\":\"Root\",\"node_type\":0,\"priority\":1,\"last_exec_index\":3,\"children\":[2,3]},"
            + "{\"exec_index\":2,\"label\":\"Flee\",\"node_type\":4,\"priority\":1},"
            + "{\"exec_index\":3,\"label\":\"Eat\",\"node_type\":3,\"priority\":2,\"observer_abort\":1,\"invert\":true}],"
            + "\"blackboard\":[{\"key\":\"BB_TARGET\",\"value\":\"null\"}]}";
        UiNode tree = BehaviorTreeViewer.Render(Context("BehaviorTreeViewer", json));
        string text = tree.AllText();
        Assert.Contains("mouse", text);
        Assert.Contains("Root", text);
        Assert.Contains("[Selector]", text);
        Assert.Contains("Flee", text);
        Assert.Contains("[Decorator] (abort self) (inverted)", text);
        Assert.Contains("BB_TARGET", text);
        Assert.Equal("good", ByKey(tree, "node:1").Color); // the running node: the active index lies in its range
        Assert.Equal("good", ByKey(tree, "node:3").Color);
        Assert.Equal("average", ByKey(tree, "node:2").Color); // fired since the last update

        ByKey(tree, "pick-button").OnClick();
        Assert.Equal(("pick_target", null), _acts[0]);
        ByKey(tree, "clear-button").OnClick();
        Assert.Equal(("clear", null), _acts[1]);
    }

    [Fact]
    public void The_behavior_tree_viewer_without_a_target_asks_for_one_and_a_loop_in_its_nodes_ends()
    {
        const string none = "{\"mob_name\":null,\"controller_type\":null,\"active_execution_index\":0,\"fired_indices\":[],\"awaiting_pick\":1,\"roots\":[],\"nodes\":[],\"blackboard\":[]}";
        UiNode tree = BehaviorTreeViewer.Render(Context("BehaviorTreeViewer", none));
        Assert.Contains("Pick a mob that has an AI controller.", tree.AllText());
        Assert.Contains("Click a mob...", tree.AllText());
        Assert.True(ByKey(tree, "clear-button").Disabled);

        // a node that is its own child cannot make the list endless
        const string loop = "{\"mob_name\":\"x\",\"controller_type\":\"t\",\"active_execution_index\":0,\"fired_indices\":[],\"awaiting_pick\":0,\"roots\":[1],"
            + "\"nodes\":[{\"exec_index\":1,\"label\":\"Loop\",\"node_type\":1,\"priority\":1,\"children\":[1]}],\"blackboard\":[]}";
        Assert.Contains("Loop", BehaviorTreeViewer.Render(Context("BehaviorTreeViewer", loop)).AllText());
    }

    private const string Events = "{\"running\":1,\"time_start\":100,\"time_current\":250,\"selected_ref\":\"[0x1]\",\"awaiting_pick\":0,"
        + "\"categories\":[{\"name\":\"Moveloops\",\"enabled\":1},{\"name\":\"JPS\",\"enabled\":0}],"
        + "\"tracks\":[{\"name\":\"[0x1] mouse\",\"ref\":\"[0x1]\",\"info\":[{\"title\":\"Health\",\"entry\":\"10\"}],\"events\":["
        + "{\"id\":1,\"tick\":120,\"category\":\"Moveloops\",\"log_type\":\"text\",\"info\":\"stopped\"},"
        + "{\"id\":2,\"tick\":150,\"category\":\"Moveloops\",\"log_type\":\"location\",\"info\":\"a place\",\"x\":3,\"y\":4,\"z\":1,\"track_info\":[{\"category\":\"Blackboard\",\"title\":\"BB_TARGET\",\"entry\":\"null\"}]},"
        + "{\"id\":3,\"tick\":160,\"category\":\"JPS\",\"log_type\":\"path\",\"info\":\"hidden category\",\"coords\":[]}]},"
        + "{\"name\":\"[0x2] horn\",\"ref\":\"[0x2]\",\"info\":[],\"events\":[]}]}";

    [Fact]
    public void The_event_logger_shows_the_enabled_events_of_the_selected_track_and_sends_its_acts()
    {
        UiNode tree = EventLogger.Render(Context("EventLogger", Events));
        string text = tree.AllText();
        Assert.Contains("Recording for 15.0s", text);
        Assert.Contains("Stop", text);
        Assert.Contains("stopped", text);
        Assert.Contains("a place", text);
        Assert.DoesNotContain("hidden category", text); // its category is off
        Assert.Contains("Health: 10", text);
        Assert.Contains("BB_TARGET", text); // the snapshot an event carries
        Assert.Contains("LOC", text);

        ByKey(tree, "run-button").OnClick();
        Assert.Equal(("toggle_running", null), _acts[0]);
        ByKey(tree, "clear-button").OnClick();
        Assert.Equal(("clear", null), _acts[1]);
        ByKey(tree, "pick-button").OnClick();
        Assert.Equal(("start_pick_target", null), _acts[2]);
        ByKey(tree, "cat-button:JPS").OnClick();
        Assert.Equal(("toggle_category", "{\"name\":\"JPS\"}"), _acts[3]);
        ByKey(tree, "track:[0x2]").OnClick();
        Assert.Equal(("select_track", "{\"ref\":\"[0x2]\"}"), _acts[4]);
        ByKey(tree, "show-button:2").OnClick();
        Assert.Equal(("select_events", "{\"ids\":[2]}"), _acts[5]);
        ByKey(tree, "go-button:2").OnClick();
        Assert.Equal(("teleport_to_event", "{\"id\":2}"), _acts[6]);
        Assert.True(ByKey(tree, "show-button:1").Disabled); // a text event has no place
        ByKey(tree, "show-all-button").OnClick();
        Assert.Equal(("select_events", "{\"ids\":[1,2]}"), _acts[7]); // the enabled categories' events
        ByKey(tree, "hide-button").OnClick();
        Assert.Equal(("select_events", "{\"ids\":[]}"), _acts[8]);
        ByKey(tree, "disable-button").OnClick();
        Assert.Equal(("disable_evlogging", "{\"ref\":\"[0x1]\"}"), _acts[9]);
        ByKey(tree, "remove-button").OnClick();
        Assert.Equal(("remove_track", "{\"ref\":\"[0x1]\"}"), _acts[10]);
    }

    [Fact]
    public void The_event_logger_without_tracks_says_so_and_a_long_list_is_cut()
    {
        UiNode empty = EventLogger.Render(Context("EventLogger", "{\"running\":0,\"time_start\":null,\"time_current\":0,\"selected_ref\":null,\"awaiting_pick\":1,\"categories\":[],\"tracks\":[]}"));
        Assert.Contains("Not started", empty.AllText());
        Assert.Contains("Pick a target and start recording.", empty.AllText());
        Assert.Contains("Click a thing...", empty.AllText());

        string many = string.Join(",", Enumerable.Range(1, 1000).Select(i => "{\"id\":" + i + ",\"tick\":" + i + ",\"category\":\"A\",\"log_type\":\"text\",\"info\":\"e" + i + "\"}"));
        UiNode tree = EventLogger.Render(Context("EventLogger", "{\"running\":1,\"time_start\":0,\"time_current\":5,\"selected_ref\":\"[0x1]\",\"awaiting_pick\":0,\"categories\":[{\"name\":\"A\",\"enabled\":1}],"
            + "\"tracks\":[{\"name\":\"t\",\"ref\":\"[0x1]\",\"info\":[],\"events\":[" + many + "]}]}"));
        Assert.Equal(400, tree.Walk().Count(n => n.Key?.StartsWith("evt:", StringComparison.Ordinal) == true));
        Assert.NotNull(tree.Walk().FirstOrDefault(n => n.Key == "evt:1000")); // the newest
    }

    private const string Templates = "\"templates\":{\"-a\":{\"id\":\"-a\",\"category\":\"Bar\",\"description\":\"a bar\",\"icon\":\"icons/obj/lighting.dmi\",\"icon_state\":\"tube\",\"light_info\":{\"name\":\"Light Bar\",\"power\":1,\"range\":8,\"color\":\"#fff\",\"angle\":360}},"
        + "\"-b\":{\"id\":\"-b\",\"category\":\"Bulb\",\"description\":\"a bulb\",\"icon\":\"icons/obj/lighting.dmi\",\"icon_state\":\"bulb\",\"light_info\":{\"name\":\"Light Bulb\",\"power\":0.5,\"range\":4,\"color\":\"#fa0\",\"angle\":360}}},"
        + "\"category_ids\":{\"Bar\":[\"-a\"],\"Bulb\":[\"-b\"]},\"default_id\":\"-a\",\"default_category\":\"Bar\"";

    [Fact]
    public void The_spawn_light_window_lists_the_templates_by_category_and_spawns_the_picked_one_with_its_direction()
    {
        UiNode tree = LightSpawn.Render(Context("LightSpawn", "{" + Templates + "}"));
        string text = tree.AllText();
        Assert.Contains("Light Bar", text);
        Assert.DoesNotContain("Light Bulb", text); // its category is not the open one
        Assert.Contains("a bar", text);
        Assert.Contains("range 8 tiles", text);

        ByKey(tree, "dir-button:east").OnClick();
        tree = LightSpawn.Render(Context("LightSpawn", "{" + Templates + "}"));
        ByKey(tree, "spawn-button").OnClick();
        Assert.Equal(("spawn_template", "{\"id\":\"-a\",\"dir\":4}"), _acts[0]);

        ByKey(tree, "spawn-category:Bulb").OnClick();
        tree = LightSpawn.Render(Context("LightSpawn", "{" + Templates + "}"));
        Assert.Contains("Light Bulb", tree.AllText());
        ByKey(tree, "spawn-template:-b").OnClick();
        tree = LightSpawn.Render(Context("LightSpawn", "{" + Templates + "}"));
        Assert.Contains("a bulb", tree.AllText());
        ByKey(tree, "spawn-button").OnClick();
        Assert.Equal(("spawn_template", "{\"id\":\"-b\",\"dir\":4}"), _acts[1]);
    }

    [Fact]
    public void The_light_controller_sends_the_changes_of_a_light_and_mirrors_a_template()
    {
        string json = "{\"on\":1,\"direction\":4,\"light_info\":{\"name\":\"Light\",\"on\":1,\"power\":1,\"range\":6,\"color\":\"#fff\",\"angle\":360}," + Templates + "}";
        UiNode tree = LightController.Render(Context("LightController", json));
        Assert.Contains("Light", tree.AllText());

        ByKey(tree, "color-button").OnClick();
        Assert.Equal(("change_color", null), _acts[0]);
        ByKey(tree, "power-button").OnClick();
        Assert.Equal(("set_on", "{\"value\":false}"), _acts[1]);
        ByKey(tree, "isolate-button").OnClick();
        Assert.Equal(("isolate", null), _acts[2]);
        ByKey(tree, "dir-button:north").OnClick();
        Assert.Equal(("set_dir", "{\"value\":1}"), _acts[3]);
        Assert.True(ByKey(tree, "dir-button:east").Selected); // the light faces east
        ByKey(tree, "range-number").OnChange(9);
        Assert.Equal(("set_range", "{\"value\":9}"), _acts[4]);
        ByKey(tree, "intensity-number").OnChange(2);
        Assert.Equal(("set_power", "{\"value\":2}"), _acts[5]);
        ByKey(tree, "angle-number").OnChange(90);
        Assert.Equal(("set_angle", "{\"value\":90}"), _acts[6]);
        ByKey(tree, "use-template").OnClick();
        Assert.Equal(("mirror_template", "{\"id\":\"-a\"}"), _acts[7]);
    }

    [Fact]
    public void The_colour_blind_tester_offers_each_kind_and_clears_the_selected_one()
    {
        const string json = "{\"details\":{\"Protanopia\":\"No long cones\",\"Tritanopia\":\"No short cones\"},\"selected\":\"Tritanopia\"}";
        UiNode tree = ColorBlindTester.Render(Context("ColorBlindTester", json));
        Assert.Contains("No long cones", tree.AllText());
        ByKey(tree, "select:Protanopia").OnClick();
        Assert.Equal(("set_matrix", "{\"name\":\"Protanopia\"}"), _acts[0]);
        ByKey(tree, "clear:Tritanopia").OnClick();
        Assert.Equal(("clear_matrix", null), _acts[1]);
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "select:Tritanopia");
    }

    private const string FilterInfo = "\"filter_info\":{\"blur\":{\"defaults\":{\"size\":1}},\"alpha\":{\"defaults\":{\"x\":0,\"icon\":\"\",\"flags\":0},\"flags\":{\"MASK_INVERSE\":1,\"MASK_SWAP\":2}},"
        + "\"color\":{\"defaults\":{\"color\":{\"a\":1,\"b\":0,\"c\":0,\"d\":0,\"e\":1,\"f\":0},\"space\":0},\"options\":{\"space\":{\"FILTER_COLOR_RGB\":0,\"FILTER_COLOR_HSV\":1}}}}";

    [Fact]
    public void Filterrific_lists_the_filters_with_a_field_for_each_parameter_and_sends_its_edits()
    {
        string json = "{\"target_name\":\"Bike horn\"," + FilterInfo + ",\"target_filter_data\":["
            + "{\"name\":\"soft\",\"type\":\"blur\",\"priority\":3,\"size\":2},"
            + "{\"name\":\"mask\",\"type\":\"alpha\",\"priority\":1,\"flags\":1}]}";
        UiNode tree = Filterrific.Render(Context("Filterrific", json));
        string text = tree.AllText();
        Assert.Contains("soft (blur)", text);
        Assert.Contains("mask (alpha)", text);

        ByKey(tree, "num:soft:size").OnChange(5);
        Assert.Equal(("transition_filter_value", "{\"name\":\"soft\",\"new_data\":{\"size\":5}}"), _acts[0]);
        ByKey(tree, "priority-number:soft").OnChange(7);
        Assert.Equal(("change_priority", "{\"name\":\"soft\",\"new_priority\":7}"), _acts[1]);
        ByKey(tree, "rename-input:soft").OnCommit("hard");
        Assert.Equal(("rename_filter", "{\"name\":\"soft\",\"new_name\":\"hard\"}"), _acts[2]);
        ByKey(tree, "remove-button:soft").OnClick();
        Assert.Equal(("remove_filter", "{\"name\":\"soft\"}"), _acts[3]);
        // the flag that is on is checked; toggling the other sets both
        Assert.True(ByKey(tree, "flag-button:mask:flags:MASK_INVERSE").Checkbox);
        ByKey(tree, "flag-button:mask:flags:MASK_SWAP").OnClick();
        Assert.Equal(("modify_filter_value", "{\"name\":\"mask\",\"new_data\":{\"flags\":3}}"), _acts[4]);
        ByKey(tree, "add-dropdown").OnSelected("blur");
        Assert.Equal(("add_filter", "{\"name\":\"default\",\"priority\":10,\"type\":\"blur\"}"), _acts[5]);
        // the icon is shown, not picked
        Assert.Contains("mask", text);
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "icon-button:mask:icon");
    }

    [Fact]
    public void Filterrific_edits_a_colour_filters_matrix_and_option_and_opens_the_mass_edit_on_a_double_click()
    {
        string json = "{\"target_name\":\"Horn\"," + FilterInfo + ",\"target_filter_data\":[{\"name\":\"tint\",\"type\":\"color\",\"priority\":1,\"color\":[1,0,0,0,1,0,0,0,1],\"space\":1}]}";
        UiNode tree = Filterrific.Render(Context("Filterrific", json));
        ByKey(tree, "m-num:tint:color4").OnChange(0.5);
        Assert.Equal("transition_filter_value", _acts[0].Action);
        Assert.Contains("[1,0,0,0,0.5,0,0,0,1]", _acts[0].Params);
        Assert.Equal("FILTER_COLOR_HSV", ByKey(tree, "options:tint:space").TextValue);
        ByKey(tree, "options:tint:space").OnSelected("FILTER_COLOR_RGB");
        Assert.Equal(("modify_filter_value", "{\"name\":\"tint\",\"new_data\":{\"space\":0}}"), _acts[1]);

        Assert.DoesNotContain(tree.Walk(), n => n.Key == "mass-button");
        ByKey(tree, "target-button").OnDoubleClick();
        tree = Filterrific.Render(Context("Filterrific", json));
        ByKey(tree, "mass-input").OnInput("/obj/item/bikehorn");
        tree = Filterrific.Render(Context("Filterrific", json));
        ByKey(tree, "mass-button").OnClick();
        Assert.Equal(("mass_apply", "{\"path\":\"/obj/item/bikehorn\"}"), _acts[2]);
    }

    [Fact]
    public void The_chem_recipe_tester_has_three_tabs_and_sends_the_acts_of_each()
    {
        const string json = "{\"forced_temp\":300,\"temp_mode\":0,\"forced_ph\":7,\"use_forced_ph\":0,\"forced_purity\":1,\"use_forced_purity\":1,\"volume_multiplier\":1,"
            + "\"current_reaction_name\":\"Cryoxadone\",\"current_reaction_mode\":0,\"isFlashing\":14,\"isReacting\":1,"
            + "\"activeReactions\":[{\"name\":\"Cryoxadone\",\"danger\":1,\"overheat\":1,\"purityAlert\":2,\"quality\":0.9,\"inverse\":0.25,\"minPure\":0.15,\"reactedVol\":4,\"targetVol\":10}],"
            + "\"editReaction\":{\"name\":\"Cryoxadone\",\"editVar\":\"Optimal Temp\",\"editValue\":450},"
            + "\"beaker\":{\"maxVolume\":9000,\"pH\":7,\"currentVolume\":50,\"currentTemp\":300,\"purity\":1,\"contents\":[{\"name\":\"Water\",\"volume\":50}]}}";
        UiNode tree = ChemRecipeDebug.Render(Context("ChemRecipeDebug", json));
        string text = tree.AllText();
        Assert.Contains("Cryoxadone: 4 / 10u", text);
        Assert.Contains("OVERHEATING", text);
        Assert.Contains("Water: 50", text);
        Assert.Contains("Temperature 300K", text);

        ByKey(tree, "forced-temp").OnChange(350);
        Assert.Equal(("forced_temp", "{\"target\":350}"), _acts[0]);
        ByKey(tree, "temp-mode").OnSelected("Forced Temp");
        Assert.Equal(("temp_mode", "{\"target\":\"Forced Temp\"}"), _acts[1]);
        ByKey(tree, "toggle-ph").OnClick();
        Assert.Equal(("toggle_forced_ph", null), _acts[2]);
        ByKey(tree, "toggle-purity").OnClick();
        Assert.Equal(("toggle_forced_purity", null), _acts[3]);
        ByKey(tree, "volume-multiplier").OnChange(3);
        Assert.Equal(("volume_multiplier", "{\"target\":3}"), _acts[4]);
        ByKey(tree, "eject").OnClick();
        Assert.Equal(("eject", null), _acts[5]);

        ByKey(tree, "tab:Reactions").OnClick();
        tree = ChemRecipeDebug.Render(Context("ChemRecipeDebug", json));
        ByKey(tree, "pick-reaction").OnClick();
        Assert.Equal(("pick_reaction", null), _acts[6]);
        ByKey(tree, "reaction-mode").OnSelected("Previous Reaction");
        Assert.Equal(("reaction_mode", "{\"target\":\"Previous Reaction\"}"), _acts[7]);
        ByKey(tree, "start").OnClick();
        Assert.Equal(("start_reaction", null), _acts[8]);

        ByKey(tree, "tab:Editing").OnClick();
        tree = ChemRecipeDebug.Render(Context("ChemRecipeDebug", json));
        ByKey(tree, "edit-reaction").OnClick();
        Assert.Equal(("edit_reaction", null), _acts[9]);
        ByKey(tree, "edit-var").OnSelected("Purity Min");
        Assert.Equal(("edit_var", "{\"target\":\"Purity Min\"}"), _acts[10]);
        ByKey(tree, "edit-value").OnChange(500);
        Assert.Equal(("edit_value", "{\"target\":500}"), _acts[11]);
        ByKey(tree, "reset-value").OnClick();
        Assert.Equal(("reset_value", null), _acts[12]);
        ByKey(tree, "export").OnClick();
        Assert.Equal(("export", null), _acts[13]);

        // nothing to edit: the edit buttons are off
        UiNode bare = ChemRecipeDebug.Render(Context("ChemRecipeDebug", "{\"current_reaction_name\":\"N/A\",\"activeReactions\":[],\"editReaction\":null,\"beaker\":null}"));
        Assert.Contains("The buffer is empty.", bare.AllText());
        Assert.Contains("No reaction is running.", bare.AllText());
        Assert.True(ByKey(bare, "export").Disabled);
    }
}
