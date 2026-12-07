using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/BorgPanel.jsx, the admin's Borg Panel: the cyborg's name with
// Rename, its status toggles (emagged, locked down, scrambled codes), its cell (charge bar, Set, Change, Remove), radio channels, model,
// upgrades and master AI as toggles, and its laws with the Lawsync toggle.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class BorgPanel
{
    // a check box button: the square or the ticked square, selected when on
    private static UiNode Toggle(string key, bool on, string text, Action click) => new UiNode(UiKind.Button)
    {
        Key = key, Icon = on ? "check-square-o" : "square-o", Text = text, Selected = on, OnClick = click,
    };

    // tg: BorgPanel.jsx:13
    public static UiNode Render(TguiContext c)
    {
        UiValue borg = c.Data.Get("borg");
        UiValue cell = c.Data.Get("cell");
        string active = borg.Str("active_module");
        bool cellMissing = cell.Truthy("missing");

        UiNode chargeRow = new UiNode(UiKind.LabeledItem) { Key = "charge", Label = "Charge" }.With(
            !cellMissing
                ? new UiNode(UiKind.ProgressBar)
                {
                    Key = "cell", Value = cell.Num("charge") / cell.Num("maxcharge", 1),
                    Text = TguiFormat.JsNumber(cell.Num("charge")) + " / " + TguiFormat.JsNumber(cell.Num("maxcharge")),
                }
                : new UiNode(UiKind.Box) { Key = "nocell", Color = "bad", Text = "No cell installed" },
            new UiNode(UiKind.Box) { Key = "break", Rule = true },
            new UiNode(UiKind.Button) { Key = "set", Icon = "pencil-alt", Text = "Set", OnClick = () => c.Act("set_charge") },
            new UiNode(UiKind.Button) { Key = "change", Icon = "eject", Text = "Change", OnClick = () => c.Act("change_cell") },
            new UiNode(UiKind.Button) { Key = "remove", Icon = "trash", Color = "bad", Text = "Remove", OnClick = () => c.Act("remove_cell") });

        UiNode status = new UiNode(UiKind.LabeledItem) { Key = "status", Label = "Status" }.With(
            Toggle("emagged", borg.Truthy("emagged"), "Emagged", () => c.Act("toggle_emagged")),
            Toggle("lockdown", borg.Truthy("lockdown"), "Locked Down", () => c.Act("toggle_lockdown")),
            Toggle("scrambledcodes", borg.Truthy("scrambledcodes"), "Scrambled Codes", () => c.Act("toggle_scrambledcodes")));

        UiNode channels = new UiNode(UiKind.LabeledItem) { Key = "channels", Label = "Radio Channels" }.With(c.Data.Arr("channels").Select(channel =>
        {
            string name = channel.Str("name");
            return Toggle("channel:" + name, channel.Truthy("installed"), name, () => c.Act("toggle_radio", ("channel", name)));
        }));

        UiNode models = new UiNode(UiKind.LabeledItem) { Key = "models", Label = "Model" }.With(c.Data.Arr("modules").Select(module =>
        {
            string type = module.Str("type");
            return Toggle("module:" + type, active == type, module.Str("name"), () => c.Act("setmodule", ("module", type)));
        }));

        UiNode upgrades = new UiNode(UiKind.LabeledItem) { Key = "upgrades", Label = "Upgrades" }.With(c.Data.Arr("upgrades").Select(upgrade =>
        {
            string type = upgrade.Str("type");
            return Toggle("upgrade:" + type, upgrade.Truthy("installed"), upgrade.Str("name"), () => c.Act("toggle_upgrade", ("upgrade", type)));
        }));

        UiNode ais = new UiNode(UiKind.LabeledItem) { Key = "ais", Label = "Master AI" }.With(c.Data.Arr("ais").Select(ai =>
        {
            string aiRef = ai.Str("ref");
            return Toggle("ai:" + aiRef, ai.Truthy("connected"), ai.Str("name"), () => c.Act("slavetoai", ("slavetoai", aiRef)));
        }));

        // the content scrolls in the window's own area (<Window.Content scrollable>)
        return c.Window(700, 700, "Borg Panel",
            new UiNode(UiKind.Section)
            {
                Key = "borg", Title = borg.Str("name"),
                Buttons = new UiNode(UiKind.Button) { Key = "rename", Icon = "pencil-alt", Text = "Rename", OnClick = () => c.Act("rename") },
            }.With(new UiNode(UiKind.LabeledList) { Key = "list" }.With(status, chargeRow, channels, models, upgrades, ais)),
            new UiNode(UiKind.Section)
            {
                Key = "laws", Title = "Laws",
                Buttons = Toggle("lawsync", borg.Truthy("lawupdate"), "Lawsync", () => c.Act("toggle_lawupdate")),
            }.With(c.Data.Arr("laws").Select((law, i) => new UiNode(UiKind.Box) { Key = "law:" + i, Text = law.AsStr() })));
    }
}
