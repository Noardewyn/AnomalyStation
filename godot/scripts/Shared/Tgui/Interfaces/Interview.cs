using System.Linq;
using System.Text.RegularExpressions;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Interview.tsx, the panic bunker's interview: the welcome
// message (or the interview's status once submitted), the questions with an answer field and a Save button each, Submit, and for an
// admin the Admin PM, Approve, Deny and Check Centcom buttons. The interviewee cannot close the window until the interview is approved.
// DEVIATION(DV1367): a markdown-style link of the welcome message or a question shows its text and its address; the client opens no web
// page from a server's text. tgui-core's BlockQuote is a box.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Interview
{
    private const string Approved = "interview_approved";
    private const string Denied = "interview_denied";
    private const string Pending = "interview_pending";

    // tg: Interview.tsx:36  a complete markdown-style link, and its display text and address
    private static readonly Regex LinkDecompose = new(@"\[([^[]+)\]\(([^)]+)\)", RegexOptions.CultureInvariant);

    // tg: Interview.tsx:41  linkifyText
    public static string LinkifyText(string text) => LinkDecompose.Replace(text ?? "", m => m.Groups[1].Value + " (" + m.Groups[2].Value + ")");

    // tg: Interview.tsx:58
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        bool connected = data.Truthy("connected");
        bool isAdmin = data.Truthy("is_admin");
        IReadOnlyList<UiValue> questions = data.Arr("questions");
        bool readOnly = data.Truthy("read_only");
        string status = data.Str("status");
        bool allAnswered = questions.All(q => q.Truthy("response"));
        int numAnswered = questions.Count(q => q.Truthy("response"));

        c.CanClose = isAdmin || status == Approved;

        UiNode top = !readOnly
            ? new UiNode(UiKind.Section) { Key = "welcome", Title = "Welcome!" }.With(
                new UiNode(UiKind.Box) { Key = "welcome-text", Wrap = true, Text = LinkifyText(data.Str("welcome_message")) })
            : RenderedStatus(status, data.Str("queue_pos"));

        UiNode buttons = new UiNode(UiKind.Stack) { Key = "buttons" }.With(
            new UiNode(UiKind.Button)
            {
                Key = "submit", Icon = "envelope", Text = readOnly ? "Submitted" : "Submit",
                Disabled = readOnly || !allAnswered || questions.Count == 0,
                Tooltip = !allAnswered ? "Please answer all questions.\n" + numAnswered + " / " + questions.Count : null,
                OnClick = () => c.Act("submit"),
            });
        if (isAdmin && status == Pending)
        {
            buttons.With(
                new UiNode(UiKind.Button) { Key = "adminpm", Text = "Admin PM", Disabled = !connected, OnClick = () => c.Act("adminpm") },
                new UiNode(UiKind.Button) { Key = "approve", Text = "Approve", Color = "good", OnClick = () => c.Act("approve") },
                new UiNode(UiKind.Button) { Key = "deny", Text = "Deny", Color = "bad", OnClick = () => c.Act("deny") });
            if (data.Truthy("centcom_connected"))
            {
                bool permabans = data.Truthy("has_permabans");
                buttons.With(new UiNode(UiKind.Button)
                {
                    Key = "centcom", Text = "Check Centcom", Color = permabans ? "bad" : "average",
                    Tooltip = permabans ? "This user has permabans in their history!" : null,
                    OnClick = () => c.Act("check_centcom"),
                });
            }
        }

        var questionnaire = new UiNode(UiKind.Section) { Key = "questionnaire", Title = "Questionnaire", Buttons = buttons };
        if (!readOnly)
        {
            questionnaire.With(
                new UiNode(UiKind.Box) { Key = "instructions", Color = "label", Wrap = true }.With(
                    new UiNode(UiKind.Box) { Key = "please", Text = "Please answer the following questions." },
                    new UiNode(UiKind.Box) { Key = "li-1", Text = "• You can press enter key or the save button to save an answer." },
                    new UiNode(UiKind.Box) { Key = "li-2", Text = "• You can edit your answers until you press the submit button." },
                    new UiNode(UiKind.Box) { Key = "li-3", Text = "• Press SUBMIT when you are done." }),
                new UiNode(UiKind.NoticeBox) { Key = "notice", Color = "info", TextAlign = "center", Text = "You will not be able to edit your answers after submitting." });
        }
        foreach (UiValue question in questions)
            questionnaire.With(QuestionArea(c, question, isAdmin, readOnly));

        return c.Window(550, 600, null, top, questionnaire);
    }

    // tg: Interview.tsx:153  RenderedStatus
    private static UiNode RenderedStatus(string status, string queuePos) => status switch
    {
        Approved => new UiNode(UiKind.NoticeBox) { Key = "status", Color = "good", Text = "This interview was approved." },
        Denied => new UiNode(UiKind.NoticeBox) { Key = "status", Color = "bad", Text = "This interview was denied." },
        _ => new UiNode(UiKind.NoticeBox) { Key = "status", Color = "info", Text = "Your answers have been submitted. You are position " + queuePos + " in queue." },
    };

    // tg: Interview.tsx:175  QuestionArea: the answer typed is the window's own until saved
    private static UiNode QuestionArea(TguiContext c, UiValue question, bool isAdmin, bool readOnly)
    {
        string qidx = question.Str("qidx");
        UiValue responseValue = question.Get("response");
        string response = responseValue != null && responseValue.Kind == UiValueKind.String ? responseValue.Text : null;
        string key = "answer:" + qidx;
        string userInput = c.UseState(key, response);

        void SaveResponse() => c.Act("update_answer", ("qidx", question.Get("qidx")), ("answer", c.UseState(key, response)));

        bool changedResponse = userInput != response;
        bool saveAvailable = !readOnly && !string.IsNullOrEmpty(userInput) && changedResponse;
        bool isSaved = !string.IsNullOrEmpty(response) && !changedResponse;

        var section = new UiNode(UiKind.Section)
        {
            Key = "question:" + qidx, Title = "Question " + qidx,
            Buttons = new UiNode(UiKind.Button)
            {
                Key = "save:" + qidx, Disabled = !saveAvailable, Icon = isSaved ? "check" : "save", Text = isSaved ? "Saved" : "Save",
                OnClick = SaveResponse,
            },
        };
        section.With(new UiNode(UiKind.Box) { Key = "text:" + qidx, Wrap = true, Text = LinkifyText(question.Str("question")) });
        if (readOnly || isAdmin)
            section.With(new UiNode(UiKind.Box) { Key = "quote:" + qidx, Color = "label", Wrap = true, Text = string.IsNullOrEmpty(response) ? "No response." : response });
        else
        {
            section.With(new UiNode(UiKind.TextArea)
            {
                Key = "input:" + qidx, Fluid = true, Height = "120px", Wrap = true, MaxLength = 500,
                Tooltip = "Write your response here, max of 500 characters. Press enter to submit.",
                TextValue = userInput ?? "",
                OnInput = v => c.SetState(key, v),
                OnEnter = SaveResponse,
            });
        }
        return section;
    }
}
