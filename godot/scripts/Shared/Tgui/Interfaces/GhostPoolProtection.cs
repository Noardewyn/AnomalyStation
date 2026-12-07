using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/GhostPoolProtection.jsx, the admin's Ghost Pool Protection window:
// a button for each way a ghost gets back into the round (green when allowed, red when not), Enable Everything, Disable Everything and
// Apply Changes.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class GhostPoolProtection
{
    // tg: GhostPoolProtection.jsx:36  one of the five toggles
    private static UiNode Toggle(TguiContext c, string key, bool on, string icon, string text) => new UiNode(UiKind.StackItem) { Key = key }.With(
        new UiNode(UiKind.Button)
        {
            Key = key + ":button", Fluid = true, TextAlign = "center", Color = on ? "good" : "bad", Icon = icon, Text = text,
            OnClick = () => c.Act("toggle_" + key),
        });

    // tg: GhostPoolProtection.jsx:6
    public static UiNode Render(TguiContext c)
    {
        UiNode options = new UiNode(UiKind.Section)
        {
            Key = "options", Title = "Options",
            Buttons = new UiNode(UiKind.Fragment).With(
                new UiNode(UiKind.Button) { Key = "all", Color = "good", Icon = "plus-circle", Text = "Enable Everything", OnClick = () => c.Act("all_roles") },
                new UiNode(UiKind.Button) { Key = "none", Color = "bad", Icon = "minus-circle", Text = "Disable Everything", OnClick = () => c.Act("no_roles") }),
        }.With(
            new UiNode(UiKind.NoticeBox)
            {
                Key = "notice", Color = "bad",
                Text = "For people creating a sneaky event: If you toggle Station Created Sentience, people may catch on that admins have disabled roles for your event...",
            },
            Toggle(c, "events_or_midrounds", c.Data.Truthy("events_or_midrounds"), "meteor", "Events and Midround Rulesets"),
            Toggle(c, "spawners", c.Data.Truthy("spawners"), "pastafarianism", "Ghost Role Spawners"),
            Toggle(c, "station_sentience", c.Data.Truthy("station_sentience"), "user-astronaut", "Station Created Sentience"),
            Toggle(c, "silicons", c.Data.Truthy("silicons"), "robot", "Silicons"),
            Toggle(c, "minigames", c.Data.Truthy("minigames"), "gamepad", "Minigames"),
            new UiNode(UiKind.StackItem) { Key = "apply" }.With(
                new UiNode(UiKind.Button) { Key = "apply:button", Fluid = true, TextAlign = "center", Color = "orange", Icon = "check", Text = "Apply Changes", OnClick = () => c.Act("apply_settings") }));

        return c.Window(400, 270, "Ghost Pool Protection", options);
    }
}
