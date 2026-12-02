using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Translated from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AntagInfoBrainwashed.tsx: the brainwashed and the
// hypnotized victims' info window, from /datum/antagonist/brainwashed's ui_static_data (brainwashing.dm:44) and the hypnotized
// datum's (the base's, antag_datum.dm:143). tg sets the first and last lines in Wingdings; a client without that font draws them as
// plain text, which is what the last line jokes about, and so does this one. Engine-free (compiled into the tests too).
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AntagInfoBrainwashed
{
    // tg: AntagInfoBrainwashed.tsx:11
    public static UiNode Render(TguiContext c)
    {
        IReadOnlyList<UiValue> objectives = c.Data.Arr("objectives");
        // tg: AntagInfoBrainwashed.tsx:15  <Window width={400} height={400} theme="abductor"><Window.Content backgroundColor="#722e7d">
        c.WindowTheme = "abductor";
        return c.Window(400, 400, null,
            new UiNode(UiKind.Box) { Key = "content", Background = "#722e7d", Fill = true }.With(
                // tg: AntagInfoBrainwashed.tsx:17  <Icon size={16} name="flushed" color="#3f1945" position="absolute" top="42%" left="26%" />
                new UiNode(UiKind.Icon) { Key = "flushed", Icon = "flushed", Color = "#3f1945", Size = 16 },
                new UiNode(UiKind.Section) { Key = "section", Fill = true }.With(
                    new UiNode(UiKind.Stack) { Key = "stack", Vertical = true, Fill = true, TextAlign = "center" }.With(
                        new UiNode(UiKind.StackItem) { Key = "wingdings_top", Text = "Hey, no! Stop translating this!" },
                        new UiNode(UiKind.StackItem) { Key = "reels", FontSize = "20px", Text = "Your mind reels..." },
                        new UiNode(UiKind.StackItem) { Key = "focusing", FontSize = "20px", Text = "It is focusing on a single purpose..." },
                        // tg: AntagInfoBrainwashed.tsx:34  <ObjectivePrintout fill objectives={data.objectives} objectiveFollowup={...} />
                        new UiNode(UiKind.StackItem) { Key = "printout", Grow = 1 }.With(
                            Objectives.ObjectivePrintout(objectives, fill: true,
                                objectiveFollowup: new UiNode(UiKind.Box) { Key = "followup", Bold = true, Color = "red", Text = "This Directive must be followed." })),
                        new UiNode(UiKind.StackItem) { Key = "follow", FontSize = "20px", Color = "#61e4b9", Text = "Follow the directives at any cost!" },
                        new UiNode(UiKind.StackItem) { Key = "wingdings_bottom", Text = "You ruined my cool font effect." }))));
    }
}
