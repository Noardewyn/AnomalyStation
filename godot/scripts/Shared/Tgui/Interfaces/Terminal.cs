using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/Terminal.tsx: the ruins' lore terminal
// (game/machinery/computer/terminal.dm ui_static_data): a notice box with the upper text over the terminal's messages, which are
// HTML (dangerouslySetInnerHTML), so each is a page drawn as the paper's page is, on the colours of the terminal's theme.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class Terminal
{
    // tg: Terminal.tsx:14
    public static UiNode Render(TguiContext c)
    {
        UiValue data = c.Data;
        string theme = data.Str("tguitheme");
        // tg: Terminal.tsx:18  <Window theme={data.tguitheme} title="Terminal" width={480} height={520}><Window.Content scrollable>
        c.WindowTheme = theme;
        // the page is not transparent, so it takes its theme's window colour and text colour (Hud/Tgui/TguiTheme.cs), for the
        // themes tg's terminals use
        (string background, string text) = theme switch
        {
            "hackerman" => ("#000000", "#00ff00"),
            "ntos" => ("#1f2b39", "#ffffff"),
            "abductor" => ("#2c1c3d", "#ffffff"),
            "syndicate" => ("#2b0e0e", "#ffffff"),
            _ => ("#252525", "#ffffff"),
        };
        var content = new UiNode(UiKind.Stack) { Key = "terminal", Vertical = true };
        content.With(new UiNode(UiKind.StackItem) { Key = "uppertext" }.With(
            new UiNode(UiKind.NoticeBox) { Key = "uppertext", TextAlign = "left", Text = data.Str("uppertext") }));
        int index = 0;
        foreach (UiValue message in data.Arr("messages"))
        {
            content.With(new UiNode(UiKind.StackItem) { Key = "message" + index }.With(new UiNode(UiKind.PaperPage)
            {
                Key = "message" + index,
                TextValue = "<span style='color:" + text + "'>" + message.Text + "</span>",
                Background = background,
            }));
            index++;
        }
        return c.Window(480, 520, "Terminal", new UiNode(UiKind.Section) { Key = "content", Fill = true, Scrollable = true }.With(content));
    }
}
