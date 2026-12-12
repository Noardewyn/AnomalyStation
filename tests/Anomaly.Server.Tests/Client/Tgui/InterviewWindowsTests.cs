using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's interview windows: the panic bunker's questionnaire and the admins' Interview Manager.</summary>
public class InterviewWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    private const string Questions = "\"questions\":[{\"qidx\":1,\"question\":\"Have you read our [rules](https://example.org/rules)?\",\"response\":null},"
        + "{\"qidx\":2,\"question\":\"Why?\",\"response\":\"fun\"}]";

    [Fact]
    public void The_windows_are_registered()
    {
        Assert.NotNull(TguiInterfaces.Find("Interview"));
        Assert.NotNull(TguiInterfaces.Find("InterviewManager"));
    }

    [Fact]
    public void The_interviewee_answers_saves_and_cannot_close_the_window_or_submit_before_every_answer()
    {
        string json = "{\"welcome_message\":\"Hello, see [our rules](https://example.org/rules).\"," + Questions
            + ",\"read_only\":0,\"queue_pos\":null,\"is_admin\":0,\"status\":\"interview_pending\",\"connected\":1,\"centcom_connected\":0,\"has_permabans\":0}";
        TguiContext c = Context("Interview", json);
        UiNode tree = Interview.Render(c);
        Assert.False(c.CanClose);
        string text = tree.AllText();
        Assert.Contains("Hello, see our rules (https://example.org/rules).", text);
        Assert.Contains("Have you read our rules (https://example.org/rules)?", text);
        Assert.Contains("You will not be able to edit your answers after submitting.", text);
        Assert.True(ByKey(tree, "submit").Disabled); // one question has no answer
        Assert.Null(tree.Walk().FirstOrDefault(n => n.Key == "approve"));

        // the second answer is saved; the first is typed, then saved with its button and with Enter
        Assert.Equal("Saved", ByKey(tree, "save:2").Text);
        Assert.True(ByKey(tree, "save:1").Disabled);
        ByKey(tree, "input:1").OnInput("I have");
        UiNode typed = Interview.Render(Context("Interview", json));
        Assert.False(ByKey(typed, "save:1").Disabled);
        ByKey(typed, "save:1").OnClick();
        Assert.Equal("update_answer", _acts[0].Action);
        Assert.Contains("\"answer\":\"I have\"", _acts[0].Params);
        Assert.Contains("\"qidx\":1", _acts[0].Params);
        ByKey(typed, "input:1").OnEnter();
        Assert.Equal(2, _acts.Count);
    }

    [Fact]
    public void A_submitted_interview_shows_its_queue_place_and_the_admin_gets_the_buttons()
    {
        string json = "{\"welcome_message\":\"Hello\"," + Questions.Replace("\"response\":null", "\"response\":\"yes\"")
            + ",\"read_only\":1,\"queue_pos\":2,\"is_admin\":1,\"status\":\"interview_pending\",\"connected\":0,\"centcom_connected\":1,\"has_permabans\":1}";
        TguiContext c = Context("Interview", json);
        UiNode tree = Interview.Render(c);
        Assert.True(c.CanClose);
        string text = tree.AllText();
        Assert.Contains("Your answers have been submitted. You are position 2 in queue.", text);
        Assert.DoesNotContain("Welcome!", text);
        Assert.Equal("Submitted", ByKey(tree, "submit").Text);
        Assert.True(ByKey(tree, "adminpm").Disabled); // the player is not connected
        Assert.Equal("bad", ByKey(tree, "centcom").Color);
        ByKey(tree, "approve").OnClick();
        ByKey(tree, "deny").OnClick();
        Assert.Equal(new[] { "approve", "deny" }, _acts.Select(a => a.Action));
        Assert.Null(tree.Walk().FirstOrDefault(n => n.Kind == UiKind.TextArea));

        string approved = json.Replace("interview_pending", "interview_approved").Replace("\"is_admin\":1", "\"is_admin\":0");
        TguiContext done = Context("Interview", approved);
        Assert.Contains("This interview was approved.", Interview.Render(done).AllText());
        Assert.True(done.CanClose);
    }

    [Fact]
    public void The_manager_lists_the_interviews_by_status_and_opens_one()
    {
        string json = "{\"open_interviews\":[{\"id\":3,\"ckey\":\"newbie\",\"status\":\"interview_pending\",\"queued\":1,\"disconnected\":0},"
            + "{\"id\":4,\"ckey\":\"gone\",\"status\":\"interview_pending\",\"queued\":0,\"disconnected\":1}],"
            + "\"closed_interviews\":[{\"id\":1,\"ckey\":\"old\",\"status\":\"interview_denied\",\"disconnected\":0}]}";
        TguiContext c = Context("InterviewManager", json);
        UiNode tree = InterviewManager.Render(c);
        Assert.Equal("admin", c.WindowTheme);
        Assert.Null(ByKey(tree, "interview:3").Color);
        Assert.Equal("gone (DC)", ByKey(tree, "interview:4").Text);
        Assert.Equal("average", ByKey(tree, "interview:4").Color);
        Assert.Equal("bad", ByKey(tree, "interview:1").Color);
        ByKey(tree, "interview:1").OnClick();
        Assert.Equal("open", _acts[0].Action);
        Assert.Contains("\"id\":1", _acts[0].Params);
    }
}
