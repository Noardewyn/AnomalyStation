using System.Net;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/TrophyAdminPanel.jsx, the admin's Trophies Admin Panel: a table
// of the saved trophies (item path, plaque message, placer key) with a button to edit the path, one to edit the message and one to
// delete the trophy; a path of no type is shown dim red.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class TrophyAdminPanel
{
    // tg: TrophyAdminPanel.jsx:6
    public static UiNode Render(TguiContext c)
    {
        UiNode table = new UiNode(UiKind.Table) { Key = "trophies" }.With(new UiNode(UiKind.TableRow) { Key = "header" }.With(
            new UiNode(UiKind.TableCell) { Key = "h-path", Color = "label", Text = "Path" },
            new UiNode(UiKind.TableCell) { Key = "h-1", Color = "label" },
            new UiNode(UiKind.TableCell) { Key = "h-message", Color = "label", Text = "Message" },
            new UiNode(UiKind.TableCell) { Key = "h-2", Color = "label" },
            new UiNode(UiKind.TableCell) { Key = "h-key", Color = "label", Text = "Placer Key" },
            new UiNode(UiKind.TableCell) { Key = "h-3", Color = "label" }));

        foreach (UiValue trophy in c.Data.Arr("trophies"))
        {
            string r = trophy.Str("ref");
            table.With(new UiNode(UiKind.TableRow) { Key = "row:" + r, Candystripe = true }.With(
                new UiNode(UiKind.TableCell) { Key = "path:" + r, Color = trophy.Truthy("is_valid") ? null : "bad", Text = WebUtility.HtmlDecode(trophy.Str("path")) },
                new UiNode(UiKind.TableCell) { Key = "edit-path:" + r }.With(new UiNode(UiKind.Button) { Key = "edit-path-button:" + r, Icon = "edit", Tooltip = "Edit path", OnClick = () => c.Act("edit_path", ("ref", r)) }),
                new UiNode(UiKind.TableCell) { Key = "message:" + r, Text = WebUtility.HtmlDecode(trophy.Str("message")) },
                new UiNode(UiKind.TableCell) { Key = "edit-message:" + r }.With(new UiNode(UiKind.Button) { Key = "edit-message-button:" + r, Icon = "edit", Tooltip = "Edit message", OnClick = () => c.Act("edit_message", ("ref", r)) }),
                new UiNode(UiKind.TableCell) { Key = "placer:" + r, Text = WebUtility.HtmlDecode(trophy.Str("placer_key")) },
                new UiNode(UiKind.TableCell) { Key = "delete:" + r }.With(new UiNode(UiKind.Button) { Key = "delete-button:" + r, Icon = "trash", Tooltip = "Delete trophy", OnClick = () => c.Act("delete", ("ref", r)) })));
        }

        return c.Window(800, 600, "Trophies Admin Panel", table);
    }
}
