using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AdminBookViewer.tsx: an archived book's text for the
// admins, raw or through the markdown renderer (PaperSheet.MarkdownToHtml) in the window's own colours. Engine-free.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AdminBookViewer
{
    // tg: AdminBookViewer.tsx:12
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        return c.Window(400, 400, "Reading: " + data.Str("title"),
            new UiNode(UiKind.Section) { Key = "content", Fill = true, Scrollable = true }.With(
                data.Truthy("view_raw") ? new UiNode(UiKind.Box) { Key = "raw", Wrap = true, Text = data.Str("content") } : new UiNode(UiKind.Html) { Key = "markdown", TextValue = PaperSheet.MarkdownToHtml(data.Str("content") ?? "") }));
    }
}
