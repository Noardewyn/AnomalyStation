using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/MarkdownViewer.tsx (gaps J2, D298: a book's window).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class MarkdownViewer
{
    // tg: tgui/packages/tgui/interfaces/MarkdownViewer.tsx:13
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        c.WindowTheme = "paper";
        // tg: MarkdownViewer.tsx:16  <Window theme="paper" title={data.title} width={420} height={500}>
        //      <Window.Content scrollable backgroundColor={'#FFFFFF'}><MarkdownRenderer content={data.content} />
        // marked's html is drawn as the paper's page (its markdown subset, PaperSheet.MarkdownToHtml), so a book's <h3>, <p> and <li> break lines;
        // the paper theme's text is black (unstyled kit text would take the chat's light blue)
        return c.Window(420, 500, data.Str("title"),
            new UiNode(UiKind.Section) { Fill = true, Scrollable = true, Background = "#FFFFFF" }.With(Page(data.Str("content"))));
    }

    /// <summary>tg's MarkdownRenderer: the content's markdown and html as a white page.</summary>
    public static UiNode Page(string content) => new UiNode(UiKind.PaperPage)
    {
        Key = "page",
        TextValue = "<span style='color:#000000'>" + PaperSheet.MarkdownToHtml(content ?? "") + "</span>",
        Background = "#FFFFFF",
    };
}
