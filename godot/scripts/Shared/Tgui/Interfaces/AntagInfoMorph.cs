using System.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AntagInfoMorph.tsx: the morph's info window
// (/datum/antagonist/morph's ui_name, no data). The quote mixes coloured words into the text, so it is the chat's HTML text (UiKind.Html,
// which reads inline color), as AntagInfoBlob's lines. Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AntagInfoMorph
{
    // tg: AntagInfoMorph.tsx:5
    private const string GoodColor = "lightgreen";
    private const string BadColor = "red";
    private const string NoticeColor = "lightblue";

    private static string Span(string color, string text) => "<span style='color:" + color + "'>" + WebUtility.HtmlEncode(text) + "</span>";

    private static string Plain(string text) => WebUtility.HtmlEncode(text);

    // tg: AntagInfoMorph.tsx:17
    public static UiNode Render(TguiContext c)
    {
        // tg: AntagInfoMorph.tsx:24  <BlockQuote>...</BlockQuote>
        string quote = Plain("...a shapeshifting abomination that can eat almost anything. You may take the form of anything you can see by ")
            + Span(NoticeColor, "using your \"Assume Form\" ability on it. Shift-clicking the object in question will also work.") + " "
            + Span(BadColor, " This process will alert any nearby observers.") + " "
            + Plain("While morphed, you move faster, but are unable to attack creatures or eat anything. In addition,")
            + Span(BadColor, " anyone within three tiles will note an uncanny wrongness if examining you.") + " "
            + Plain("You can attack any item or dead creature to consume it -")
            + Span(GoodColor, " corpses will restore your health.") + " "
            + Plain("Finally, you can restore yourself to your original form while morphed by ")
            + Span(NoticeColor, "using the \"Assume Form\" ability on yourself. You can also shift-click yourself.");
        // The chat's HTML text does not size itself to its lines: about 85 characters a line of 13 px text in the 620 px window.
        int characters = WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(quote, "<[^>]*>", "")).Length;
        int lines = Math.Max(1, (characters + 84) / 85);
        // tg: AntagInfoMorph.tsx:19  <Window width={620} height={170} theme="abductor"><Window.Content><Stack vertical fill>
        c.WindowTheme = "abductor";
        return c.Window(620, 170, null,
            new UiNode(UiKind.Section) { Key = "content", Fill = true, Scrollable = true }.With(
                new UiNode(UiKind.Stack) { Key = "stack", Vertical = true, Fill = true }.With(
                    new UiNode(UiKind.StackItem) { Key = "title" }.With(
                        new UiNode(UiKind.Box) { Key = "title", FontSize = "25px", Text = "You are a morph..." }),
                    new UiNode(UiKind.StackItem) { Key = "quote" }.With(
                        new UiNode(UiKind.Html) { Key = "quote", TextValue = quote, Height = (lines * 21 + 4) + "px" }))));
    }
}
