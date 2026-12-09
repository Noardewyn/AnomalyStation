using System.Linq;
using Anomaly.Protocol;

namespace Anomaly.Client.Shared.Tgui.Interfaces;

// Ported from tgstation (snapshot 1d99bd7f): tgui/packages/tgui/interfaces/AchievementsAdminPanel.tsx, the admin's achievement metadata
// cleanup: the keys the database holds that no award in code has, to archive or clean up, and the archived ones, to clean up.
// Original copyright and license: tgstation, AGPL-3.0 (code). See ../tgstation/LICENSE.

public static class AchievementsAdminPanel
{
    // tg: AchievementsAdminPanel.tsx:12
    public static UiNode Render(TguiContext c)
    {
        UiValue d = c.Data;
        var orphaned = new UiNode(UiKind.LabeledList) { Key = "orphaned-list" };
        foreach (string key in d.Arr("orphaned_keys").Select(k => k.Text ?? ""))
            orphaned.With(new UiNode(UiKind.LabeledItem)
            {
                Key = "orphan:" + key, Label = "", Text = key,
                Buttons = new UiNode(UiKind.Box).With(
                    c.ButtonConfirm("archive:" + key, new UiNode(UiKind.Button) { Text = "Archive", OnClick = () => c.Act("archive", ("key", key)) }),
                    c.ButtonConfirm("cleanup:" + key, new UiNode(UiKind.Button) { Text = "Cleanup", OnClick = () => c.Act("cleanup_orphan", ("key", key)) })),
            });

        var archived = new UiNode(UiKind.LabeledList) { Key = "archived-list" };
        foreach (string key in d.Arr("archived_keys").Select(k => k.Text ?? ""))
            archived.With(new UiNode(UiKind.LabeledItem)
            {
                Key = "archived:" + key, Label = "", Text = key,
                Buttons = c.ButtonConfirm("archived-cleanup:" + key, new UiNode(UiKind.Button) { Text = "Cleanup", OnClick = () => c.Act("cleanup_orphan", ("key", key)) }),
            });

        return c.Window(540, 680, "Achievements Admin Panel", new UiNode(UiKind.Box) { Key = "content", Scrollable = true }.With(
            new UiNode(UiKind.Section) { Key = "orphaned", Title = "Orphaned achievements" }.With(
                new UiNode(UiKind.NoticeBox)
                {
                    Key = "orphaned-notice",
                    Text = "These achievements are present in the database but are missing definitions in code. Most likely these were removed and can be cleaned up safely. If you're sharing the same database on multiple servers it's possible these come from a server with later version of the code than this one.",
                },
                orphaned),
            new UiNode(UiKind.Section) { Key = "archived", Title = "Archived achievements" }.With(
                new UiNode(UiKind.NoticeBox) { Key = "archived-notice", Text = "Archived achievements in the database." },
                archived)));
    }
}
