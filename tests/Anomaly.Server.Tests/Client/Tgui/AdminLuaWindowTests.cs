using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's Lua editor window: the states list, the script and its Run button, the log, the tasks, the global table and the call modal.</summary>
public class AdminLuaWindowTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private UiNode Render(string json)
        => LuaEditor.Render(new TguiContext(1, "LuaEditor", "Lua", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local));

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    private const string WithState = "{\"noStateYet\":false,\"showGlobalTable\":false,\"page\":0,\"pageCount\":1,\"states\":[\"first\",\"second\"],\"supressRuntimes\":false,"
        + "\"tasks\":{\"sleeps\":[{\"index\":1,\"name\":\"input\"}],\"yields\":[{\"index\":3,\"name\":\"input\"}]},\"callArguments\":[],\"stateLog\":[]}";

    [Fact]
    public void The_window_is_registered()
    {
        Assert.NotNull(TguiInterfaces.Find("LuaEditor"));
    }

    [Fact]
    public void Without_a_state_it_asks_for_one_and_the_modal_switches_or_makes_states()
    {
        const string json = "{\"noStateYet\":true,\"states\":[\"first\",\"second\"]}";
        UiNode tree = Render(json);
        Assert.Contains("Please select or create a lua state", tree.AllText());
        Assert.Contains("second", tree.AllText());

        ByKey(tree, "state:1").OnClick();
        Assert.Equal(("switchState", "{\"index\":2}"), _acts[0]);

        // the modal is closed by the pick; reopen it from the menu, type a name and add it
        tree = Render(json);
        ByKey(tree, "states-button").OnClick();
        tree = Render(json);
        ByKey(tree, "new-state-input").OnInput("scratch");
        tree = Render(json);
        ByKey(tree, "new-state-button").OnClick();
        Assert.Equal(("newState", "{\"name\":\"scratch\"}"), _acts[1]);
    }

    [Fact]
    public void Run_sends_the_text_of_the_script_and_the_last_error_is_shown()
    {
        string json = WithState.Replace("\"stateLog\":[]", "\"stateLog\":[],\"lastError\":\"input:1: boom\"");
        UiNode tree = Render(json);
        Assert.Contains("input:1: boom", tree.AllText());
        ByKey(tree, "script-input").OnInput("return 2");
        tree = Render(json);
        ByKey(tree, "run-button").OnClick();
        Assert.Equal(("runCode", "{\"code\":\"return 2\"}"), _acts[0]);
    }

    [Fact]
    public void The_log_shows_results_with_their_values_and_the_source_of_a_chunk()
    {
        string log = "[{\"status\":\"finished\",\"name\":\"input\",\"chunk\":\"return {1, 2}\",\"repeats\":2,\"return_values\":[[{\"key\":1,\"value\":1},{\"key\":2,\"value\":2}]],\"variants\":[[null,null]]},"
            + "{\"status\":\"error\",\"message\":\"input:1: attempt to index nil\"},{\"status\":\"print\",\"message\":\"hello\"},{\"status\":\"sleep\",\"name\":\"input\",\"chunk\":\"sleep()\"}]";
        string json = WithState.Replace("\"stateLog\":[]", "\"stateLog\":" + log);
        UiNode tree = Render(json);
        string text = tree.AllText();
        Assert.Contains("input returned 1 value.", text);
        Assert.Contains("attempt to index nil", text);
        Assert.Contains("hello", text);
        Assert.Contains("input slept.", text);
        Assert.Contains("x3", text);

        ByKey(tree, "log:0:source").OnClick();
        tree = Render(json);
        Assert.Contains("return {1, 2}", ByKey(tree, "chunk-text").Text);
        ByKey(tree, "chunk-close").OnClick();
        Assert.DoesNotContain("Chunk", Render(json).AllText().Replace("Chunk-text", ""));
    }

    [Fact]
    public void The_task_list_kills_a_sleep_and_calls_or_kills_a_yield()
    {
        UiNode tree = Render(WithState);
        ByKey(tree, "tab-tasks").OnClick();
        tree = Render(WithState);
        ByKey(tree, "kill-sleep:0").OnClick();
        Assert.Equal(("killTask", "{\"is_sleep\":true,\"index\":1}"), _acts[0]);
        ByKey(tree, "kill-yield:0").OnClick();
        Assert.Equal(("killTask", "{\"is_sleep\":false,\"index\":3}"), _acts[1]);

        // Call opens the arguments modal; its Call sends the resume
        ByKey(tree, "call-yield:0").OnClick();
        tree = Render(WithState);
        Assert.Contains("Call Function/Task", tree.AllText());
        ByKey(tree, "call-button").OnClick();
        Assert.Equal(("resumeTask", "{\"index\":3}"), _acts[2]);
        Assert.DoesNotContain("Call Function/Task", Render(WithState).AllText());
    }

    [Fact]
    public void A_function_of_the_global_table_is_called_from_the_arguments_modal_with_its_path()
    {
        const string json = "{\"noStateYet\":false,\"showGlobalTable\":true,\"page\":0,\"pageCount\":1,\"states\":[\"first\"],\"supressRuntimes\":false,\"tasks\":{\"sleeps\":[],\"yields\":[]},"
            + "\"callArguments\":[{\"key\":1,\"value\":\"x\"}],\"stateLog\":[],"
            + "\"globals\":{\"values\":[{\"key\":\"hello\",\"value\":\"function: 0x1\"},{\"key\":\"tools\",\"value\":[{\"key\":\"run\",\"value\":\"function: 0x2\"}]}],"
            + "\"variants\":[{\"value\":\"function\"},{\"value\":[\"list\",[{\"value\":\"function\"}]]}]}}";
        UiNode tree = Render(json);
        ByKey(tree, "tab-globals").OnClick();
        tree = Render(json);
        Assert.Contains("hello", tree.AllText());
        ByKey(tree, "globals:0:v").OnClick();
        tree = Render(json);
        Assert.Contains("Call Function/Task", tree.AllText());
        // the arguments the admin built are listed and editable
        ByKey(tree, "arguments:0:up").Walk().First().OnClick();
        Assert.Equal("moveArgUp", _acts[0].Action);
        ByKey(tree, "arguments:add").OnClick();
        Assert.Equal("addArg", _acts[1].Action);
        ByKey(tree, "call-button").OnClick();
        Assert.Equal(("callFunction", "{\"indices\":[1]}"), _acts[2]);

        // a function inside a table is reached through the table's position
        tree = Render(json);
        ByKey(tree, "globals:1:v:0:v").OnClick();
        tree = Render(json);
        ByKey(tree, "call-button").OnClick();
        Assert.Equal(("callFunction", "{\"indices\":[2,1]}"), _acts[3]);

        // the toggle of the table, turned off while the tab is shown, moves to the tasks
        tree = Render(json);
        ByKey(tree, "show-global-table").OnClick();
        Assert.Equal("toggleShowGlobalTable", _acts[4].Action);
    }

    [Fact]
    public void The_log_pages_and_deletes_with_a_confirmation()
    {
        string json = WithState.Replace("\"page\":0,\"pageCount\":1", "\"page\":1,\"pageCount\":3");
        UiNode tree = Render(json);
        ByKey(tree, "previous-page").OnClick();
        ByKey(tree, "next-page").OnClick();
        Assert.Equal("previousPage", _acts[0].Action);
        Assert.Equal("nextPage", _acts[1].Action);
        Assert.Contains("Page 2/3", tree.AllText());
        // the log's delete button asks once
        ByKey(tree, "nuke-log").OnClick();
        Assert.Equal(2, _acts.Count);
        tree = Render(json);
        ByKey(tree, "nuke-log").OnClick();
        Assert.Equal("nukeLog", _acts[2].Action);
        ByKey(tree, "supress-runtimes").OnClick();
        Assert.Equal("toggleSupressRuntimes", _acts[3].Action);
    }
}
