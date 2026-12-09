using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's window of the second half of the admin panels that tg backs with its database: the Achievements Admin Panel.</summary>
public class AdminSqlWindows2Tests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_window_is_registered()
        => Assert.NotNull(TguiInterfaces.Find("AchievementsAdminPanel"));

    [Fact]
    public void The_achievements_panel_lists_the_orphaned_and_the_archived_keys_and_asks_before_each_act()
    {
        const string data = "{\"orphaned_keys\":[\"Old Cheevo\",\"Older <b>Cheevo\"],\"archived_keys\":[\"Archived Cheevo\"]}";
        TguiContext context = Context("AchievementsAdminPanel", data);
        UiNode tree = AchievementsAdminPanel.Render(context);
        Assert.Equal("Achievements Admin Panel", context.WindowTitle);
        string text = tree.AllText();
        Assert.Contains("Orphaned achievements", text);
        Assert.Contains("Archived achievements", text);
        Assert.Contains("These achievements are present in the database but are missing definitions in code.", text);
        Assert.Contains("Old Cheevo", text);
        Assert.Contains("Older <b>Cheevo", text); // text, not markup
        Assert.Contains("Archived Cheevo", text);

        // Button.Confirm: the first click only asks, the second one acts
        ByKey(tree, "archive:Old Cheevo").OnClick();
        Assert.Empty(_acts);
        tree = AchievementsAdminPanel.Render(Context("AchievementsAdminPanel", data));
        Assert.Equal("Confirm?", ByKey(tree, "archive:Old Cheevo").Text);
        ByKey(tree, "archive:Old Cheevo").OnClick();
        Assert.Equal(("archive", "{\"key\":\"Old Cheevo\"}"), Assert.Single(_acts));

        ByKey(tree, "cleanup:Older <b>Cheevo").OnClick();
        tree = AchievementsAdminPanel.Render(Context("AchievementsAdminPanel", data));
        ByKey(tree, "cleanup:Older <b>Cheevo").OnClick();
        Assert.Equal(("cleanup_orphan", "{\"key\":\"Older \\u003Cb\\u003ECheevo\"}"), _acts[1]); // the key goes as JSON text

        // an archived key can only be cleaned up
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "archive:Archived Cheevo");
        ByKey(tree, "archived-cleanup:Archived Cheevo").OnClick();
        tree = AchievementsAdminPanel.Render(Context("AchievementsAdminPanel", data));
        ByKey(tree, "archived-cleanup:Archived Cheevo").OnClick();
        Assert.Equal(("cleanup_orphan", "{\"key\":\"Archived Cheevo\"}"), _acts[2]);
    }

    [Fact]
    public void The_achievements_panel_with_no_keys_shows_the_two_notices_only()
    {
        UiNode tree = AchievementsAdminPanel.Render(Context("AchievementsAdminPanel", "{\"orphaned_keys\":[],\"archived_keys\":[]}"));
        Assert.Contains("Archived achievements in the database.", tree.AllText());
        Assert.DoesNotContain(tree.Walk(), n => n.Kind == UiKind.Button);
    }
}
