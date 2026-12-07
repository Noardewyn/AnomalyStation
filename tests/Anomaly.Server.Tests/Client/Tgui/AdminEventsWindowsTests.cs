using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's round-event admin windows: Trigger Event (ForceEvent), Create Command Report and the Secrets Panel.</summary>
public class AdminEventsWindowsTests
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
        foreach (string name in new[] { "ForceEvent", "CommandReport", "Secrets" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    private const string ForceEventJson = "{\"categories\":[{\"name\":\"AI issues\",\"icon\":\"fa-robot\"},{\"name\":\"Wizard\",\"icon\":\"fa-hat-wizard\"}],"
        + "\"events\":[{\"name\":\"Ion Storm\",\"description\":\"Ions.\",\"type\":\"/datum/round_event_control/ion_storm\",\"category\":\"AI issues\",\"disabled\":0,\"has_customization\":0},"
        + "{\"name\":\"Magicarp\",\"description\":\"Carp.\",\"type\":\"/datum/round_event_control/wizard/magicarp\",\"category\":\"Wizard\",\"disabled\":1,\"has_customization\":1}]}";

    [Fact]
    public void Force_event_lists_the_events_of_a_category_runs_one_and_blocks_one()
    {
        UiNode tree = ForceEvent.Render(Context("ForceEvent", ForceEventJson));
        string text = tree.AllText();
        Assert.Contains("AI issues Events", text);
        Assert.Contains("Ion Storm", text);
        Assert.DoesNotContain("Magicarp", text);

        ByKey(tree, "run-/datum/round_event_control/ion_storm").OnClick();
        Assert.Equal(("forceevent", "{\"type\":\"/datum/round_event_control/ion_storm\",\"announce\":true}"), _acts[0]);
        ByKey(tree, "block-/datum/round_event_control/ion_storm").OnClick();
        Assert.Equal(("toggleevent", "{\"type\":\"/datum/round_event_control/ion_storm\"}"), _acts[1]);

        // the announce box is kept in the window and goes with the next run
        ByKey(tree, "announce-box").OnClick();
        UiNode again = ForceEvent.Render(Context("ForceEvent", ForceEventJson));
        ByKey(again, "run-/datum/round_event_control/ion_storm").OnClick();
        Assert.Contains("\"announce\":false", _acts[^1].Params);

        // a search looks through every category
        ByKey(again, "search-input").OnInput("magic");
        UiNode searched = ForceEvent.Render(Context("ForceEvent", ForceEventJson));
        Assert.Contains("Searching...", searched.AllText());
        Assert.Contains("Magicarp", searched.AllText());
        Assert.DoesNotContain("Ion Storm", searched.AllText());
        Assert.False(ByKey(searched, "block-/datum/round_event_control/wizard/magicarp").Checkbox);
    }

    private const string ReportJson = "{\"command_name\":\"Central Command\",\"custom_name\":false,\"command_report_content\":\"\",\"announce_contents\":1,\"print_report\":1,"
        + "\"played_sound\":\"default_announcement\",\"announcement_color\":\"default\",\"subheader\":\"\","
        + "\"command_name_presets\":[\"Central Command\",\"The Syndicate\",\"Custom Command Name\"],\"announcer_sounds\":[\"default_announcement\",\"Custom Sound\"],"
        + "\"announcement_colors\":[\"default\",\"red\"]}";

    [Fact]
    public void Command_report_sends_its_settings_and_the_typed_text_on_submit()
    {
        UiNode tree = CommandReport.Render(Context("CommandReport", ReportJson));
        ByKey(tree, "name-dropdown").OnSelected("The Syndicate");
        Assert.Equal(("update_command_name", "{\"updated_name\":\"The Syndicate\"}"), _acts[0]);
        ByKey(tree, "color-dropdown").OnSelected("red");
        Assert.Equal(("update_announcement_color", "{\"updated_announcement_color\":\"red\"}"), _acts[1]);
        ByKey(tree, "sound-dropdown").OnSelected("Custom Sound");
        Assert.Equal("set_report_sound", _acts[2].Action);
        ByKey(tree, "subheader-input").OnCommit("Head");
        Assert.Equal(("set_subheader", "{\"new_subheader\":\"Head\"}"), _acts[3]);
        ByKey(tree, "announce-box").OnClick();
        Assert.Equal("toggle_announce", _acts[4].Action);
        ByKey(tree, "print-box").OnClick();
        Assert.Equal("toggle_printing", _acts[5].Action);

        // the report text is sent with the submit, which asks a second click
        ByKey(tree, "report-text").OnInput("The report");
        UiNode typed = CommandReport.Render(Context("CommandReport", ReportJson));
        ByKey(typed, "submit_report").OnClick();
        ByKey(CommandReport.Render(Context("CommandReport", ReportJson)), "submit_report").OnClick();
        Assert.Equal(("submit_report", "{\"report\":\"The report\"}"), _acts[^1]);

        // with the contents not announced the printing is on and cannot be switched
        UiNode quiet = CommandReport.Render(Context("CommandReport", ReportJson.Replace("\"announce_contents\":1", "\"announce_contents\":0")));
        Assert.True(ByKey(quiet, "print-box").Disabled);
        Assert.True(ByKey(quiet, "print-box").Checkbox);

        // a custom name has its own text field
        UiNode custom = CommandReport.Render(Context("CommandReport", ReportJson.Replace("\"custom_name\":false", "\"custom_name\":true")));
        ByKey(custom, "name-input").OnCommit("My Command");
        Assert.Equal(("update_command_name", "{\"updated_name\":\"My Command\"}"), _acts[^1]);
    }

    [Fact]
    public void Secrets_shows_the_tabs_the_rights_allow_and_sends_the_buttons_of_each()
    {
        UiNode locked = Secrets.Render(Context("Secrets", "{\"is_debugger\":0,\"is_funmin\":0}"));
        Assert.True(ByKey(locked, "Debugging").Disabled);
        Assert.True(ByKey(locked, "Fun").Disabled);
        Assert.True(ByKey(locked, "Only Fun For You").Disabled);
        Assert.False(ByKey(locked, "Helpful").Disabled);
        ByKey(locked, "set_name").OnClick();
        ByKey(locked, "admin_log").OnClick();
        Assert.Equal(new[] { "set_name", "admin_log" }, _acts.Select(a => a.Action));

        _acts.Clear();
        _local.Set("tabIndex", 3);
        UiNode fun = Secrets.Render(Context("Secrets", "{\"is_debugger\":1,\"is_funmin\":1}"));
        ByKey(fun, "changebombcap").OnClick();
        ByKey(fun, "send_shuttle_back").OnClick();
        Assert.Equal(new[] { "changebombcap", "send_shuttle_back" }, _acts.Select(a => a.Action));

        _acts.Clear();
        _local.Set("tabIndex", 4);
        UiNode forYou = Secrets.Render(Context("Secrets", "{\"is_debugger\":1,\"is_funmin\":1}"));
        ByKey(forYou, "massbraindamage").OnClick();
        Assert.Equal("massbraindamage", _acts[0].Action);

        _acts.Clear();
        _local.Set("tabIndex", 1);
        UiNode debug = Secrets.Render(Context("Secrets", "{\"is_debugger\":1,\"is_funmin\":1}"));
        ByKey(debug, "maint_access_brig").OnClick();
        Assert.Equal("maint_access_brig", _acts[0].Action);
    }
}
