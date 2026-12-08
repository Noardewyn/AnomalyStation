using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's admin debug windows: the Controller Overview, the dependency graph, the Atmos Control Panel and the Behavior Tree Viewer.</summary>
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
        foreach (string name in new[] { "ControllerOverview", "MCDependencyDebug", "AtmosControlPanel", "BehaviorTreeViewer" })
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
}
