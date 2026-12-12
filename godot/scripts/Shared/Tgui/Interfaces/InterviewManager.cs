using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/InterviewManager.jsx, the admins' list of the round's
// interviews: a button per active interview (coloured by its status, plain while it waits in the queue) and per closed one, each opening
// the interview's window.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class InterviewManager
{
    // tg: InterviewManager.jsx:9  colorMap
    private static string ColorOf(string status) => status switch
    {
        "interview_approved" => "good",
        "interview_denied" => "bad",
        "interview_pending" => "average",
        _ => null,
    };

    // tg: InterviewManager.jsx:6
    public static UiNode Render(TguiContext c)
    {
        var active = new UiNode(UiKind.Section) { Key = "active", Title = "Active Interviews" };
        foreach (UiValue interview in c.Data.Arr("open_interviews"))
            active.With(Entry(c, interview, interview.Truthy("queued") ? null : ColorOf(interview.Str("status"))));
        var closed = new UiNode(UiKind.Section) { Key = "closed", Title = "Closed Interviews" };
        foreach (UiValue interview in c.Data.Arr("closed_interviews"))
            closed.With(Entry(c, interview, ColorOf(interview.Str("status"))));
        c.WindowTheme = "admin";
        return c.Window(500, 600, null, active, closed);
    }

    private static UiNode Entry(TguiContext c, UiValue interview, string color)
    {
        UiValue id = interview.Get("id");
        return new UiNode(UiKind.Button)
        {
            Key = "interview:" + interview.Str("id"), Color = color,
            Text = interview.Str("ckey") + (interview.Truthy("disconnected") ? " (DC)" : ""),
            OnClick = () => c.Act("open", ("id", id)),
        };
    }
}
