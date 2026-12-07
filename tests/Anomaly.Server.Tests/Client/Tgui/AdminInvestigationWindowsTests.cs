using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's investigation windows: the log viewer, the Requests Manager, the Policy Panel, the Trophy and Paintings managers.</summary>
public class AdminInvestigationWindowsTests
{
    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    // the innermost node of a key (a stack item and its button may share one)
    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().Last(n => n.Key == key);

    [Fact]
    public void The_windows_are_registered()
    {
        foreach (string name in new[] { "LogViewer", "RequestManager", "Policypanel", "TrophyAdminPanel", "PaintingAdminPanel" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    [Fact]
    public void The_log_viewer_lists_the_categories_and_an_entry_and_filters_by_text_and_regex()
    {
        const string json = "{\"round_id\":1,\"tree\":{\"enabled\":[\"game\",\"attack\"],\"disabled\":[]},\"categories\":{"
            + "\"game\":{\"entry_count\":2,\"entries\":[{\"id\":1,\"message\":\"Bob entered\",\"timestamp\":\"t\",\"data\":null,\"semver\":null},{\"id\":3,\"message\":\"Alice left\",\"timestamp\":\"t\",\"data\":{\"x\":1},\"semver\":null}]},"
            + "\"attack\":{\"entry_count\":1,\"entries\":[{\"id\":2,\"message\":\"Bob hit Alice\",\"timestamp\":\"t\",\"data\":null,\"semver\":null}]}}}";
        UiNode none = LogViewer.Render(Context("LogViewer", json));
        Assert.Contains("Select a category", none.AllText());
        Assert.NotNull(ByKey(none, "category:game"));
        ByKey(none, "refresh-button").OnClick();
        Assert.Equal("refresh", _acts[0].Action);

        ByKey(none, "category:game").OnClick();
        UiNode game = LogViewer.Render(Context("LogViewer", json));
        Assert.Contains("game[2]", game.AllText());
        Assert.Contains("[1] - Bob entered", game.AllText());
        Assert.DoesNotContain("Bob hit Alice", game.AllText());
        Assert.NotNull(ByKey(game, "data-json:3")); // the entry with data shows it

        // all, by id, then a text search and a RegEx one (one invalid)
        ByKey(game, "category-all").OnClick();
        UiNode all = LogViewer.Render(Context("LogViewer", json));
        string text = all.AllText();
        Assert.True(text.IndexOf("Bob entered", StringComparison.Ordinal) < text.IndexOf("Bob hit Alice", StringComparison.Ordinal));
        ByKey(all, "search").OnInput("alice");
        UiNode found = LogViewer.Render(Context("LogViewer", json));
        Assert.Contains("Alice left", found.AllText());
        Assert.DoesNotContain("Bob entered", found.AllText());
        ByKey(found, "case").OnClick();
        Assert.DoesNotContain("Alice left", LogViewer.Render(Context("LogViewer", json)).AllText());
        ByKey(found, "case").OnClick();
        ByKey(found, "regex").OnClick();
        ByKey(found, "search").OnInput("^Bob");
        Assert.DoesNotContain("Alice left", LogViewer.Render(Context("LogViewer", json)).AllText());
        ByKey(found, "search").OnInput("(");
        Assert.Contains("Invalid RegEx", LogViewer.Render(Context("LogViewer", json)).AllText());
    }

    [Fact]
    public void The_requests_manager_shows_the_rows_filters_them_and_sends_the_buttons_of_the_requests_type()
    {
        const string json = "{\"fax_autoprinting\":false,\"requests\":["
            + "{\"id\":1,\"req_type\":\"request_prayer\",\"owner\":\"[0x1]\",\"owner_ckey\":\"bob\",\"owner_name\":\"bob/Bob\",\"message\":\"help me\",\"timestamp\":10,\"timestamp_str\":\"00:00:01\"},"
            + "{\"id\":2,\"req_type\":\"request_fax\",\"owner\":\"[0x1]\",\"owner_ckey\":\"bob\",\"owner_name\":\"bob/Bob\",\"message\":\"sent a fax\",\"timestamp\":20,\"timestamp_str\":\"00:00:02\"},"
            + "{\"id\":3,\"req_type\":\"request_nuke\",\"owner\":null,\"owner_ckey\":\"amy\",\"owner_name\":\"amy/Amy\",\"message\":\"codes&#39;\",\"timestamp\":30,\"timestamp_str\":\"00:00:03\"}]}";
        UiNode tree = RequestManager.Render(Context("RequestManager", json));
        string text = tree.AllText();
        Assert.Contains("help me", text);
        Assert.Contains("PRAYER", text);
        Assert.Contains("amy/Amy [DC]", text); // a player who left
        Assert.Contains("codes'", text); // html entities decoded

        // a prayer has no reply, a fax SHOW and PRINT, and a player who left has no buttons at all
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "1:rply");
        ByKey(tree, "2:show").OnClick();
        ByKey(tree, "2:print").OnClick();
        ByKey(tree, "1:pp").OnClick();
        Assert.Equal(("show", "{\"id\":\"2\"}"), _acts[0]);
        Assert.Equal(("print", "{\"id\":\"2\"}"), _acts[1]);
        Assert.Equal(("pp", "{\"id\":\"1\"}"), _acts[2]);
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "3:pp" || n.Key == "3:setcode");
        ByKey(tree, "toggleprint").OnClick();
        Assert.Equal("toggleprint", _acts[3].Action);

        // the filter and the search
        ByKey(tree, "filter:request_prayer").OnClick();
        UiNode filtered = RequestManager.Render(Context("RequestManager", json));
        Assert.DoesNotContain("help me", filtered.AllText());
        Assert.Contains("sent a fax", filtered.AllText());
        ByKey(filtered, "search").OnInput("amy");
        Assert.DoesNotContain("sent a fax", RequestManager.Render(Context("RequestManager", json)).AllText());
    }

    [Fact]
    public void The_policy_panel_picks_a_policy_by_the_dropdown_and_by_a_unique_search()
    {
        const string json = "{\"policy\":{\"antag_traitor\":\"Be a good traitor\",\"antag_changeling\":\"Be a good changeling\"}}";
        UiNode empty = Policypanel.Render(Context("Policypanel", json));
        Assert.Contains("Select a policy to view", empty.AllText());
        ByKey(empty, "policy-dropdown").OnSelected("antag_traitor");
        Assert.Contains("Be a good traitor", Policypanel.Render(Context("Policypanel", json)).AllText());

        UiNode again = Policypanel.Render(Context("Policypanel", json));
        ByKey(again, "policy-search").OnInput("change");
        ByKey(again, "policy-search").OnEnter();
        Assert.Contains("Be a good changeling", Policypanel.Render(Context("Policypanel", json)).AllText());
    }

    [Fact]
    public void The_trophy_panel_lists_the_trophies_and_sends_its_buttons()
    {
        const string json = "{\"trophies\":[{\"ref\":\"[0x9]\",\"path\":\"/obj/item/bikehorn\",\"message\":\"Honk\",\"placer_key\":\"bob\",\"is_valid\":true}]}";
        UiNode tree = TrophyAdminPanel.Render(Context("TrophyAdminPanel", json));
        Assert.Contains("/obj/item/bikehorn", tree.AllText());
        Assert.Contains("Honk", tree.AllText());
        ByKey(tree, "edit-path-button:[0x9]").OnClick();
        ByKey(tree, "edit-message-button:[0x9]").OnClick();
        ByKey(tree, "delete-button:[0x9]").OnClick();
        Assert.Equal(("edit_path", "{\"ref\":\"[0x9]\"}"), _acts[0]);
        Assert.Equal(("edit_message", "{\"ref\":\"[0x9]\"}"), _acts[1]);
        Assert.Equal(("delete", "{\"ref\":\"[0x9]\"}"), _acts[2]);
    }

    [Fact]
    public void The_painting_panel_lists_the_paintings_and_the_chosen_one_has_its_actions()
    {
        const string json = "{\"paintings\":[{\"ref\":\"[0x5]\",\"md5\":\"abc\",\"title\":\"Starry\",\"creator_ckey\":\"bob\",\"creator_name\":\"Bob\",\"creation_date\":\"d\",\"creation_round_id\":4,\"medium\":\"oil\",\"tags\":[\"night\"],"
            + "\"patron_ckey\":\"\",\"patron_name\":\"\",\"credit_value\":0,\"width\":24,\"height\":24}]}";
        UiNode list = PaintingAdminPanel.Render(Context("PaintingAdminPanel", json));
        Assert.Contains("Starry", list.AllText());
        ByKey(list, "edit-button:[0x5]").OnClick();

        UiNode chosen = PaintingAdminPanel.Render(Context("PaintingAdminPanel", json));
        Assert.Contains("Painting Information", chosen.AllText());
        ByKey(chosen, "rename").OnClick();
        ByKey(chosen, "rename-author").OnClick();
        ByKey(chosen, "tag:night").OnClick();
        ByKey(chosen, "add-tag").OnClick();
        ByKey(chosen, "dumpit").OnClick();
        Assert.Equal(("rename", "{\"ref\":\"[0x5]\"}"), _acts[0]);
        Assert.Equal(("rename_author", "{\"ref\":\"[0x5]\"}"), _acts[1]);
        Assert.Equal(("remove_tag", "{\"tag\":\"night\",\"ref\":\"[0x5]\"}"), _acts[2]);
        Assert.Equal(("add_tag", "{\"ref\":\"[0x5]\"}"), _acts[3]);
        Assert.Equal(("dumpit", "{\"ref\":\"[0x5]\"}"), _acts[4]);

        // Delete asks twice
        ByKey(chosen, "delete").OnClick();
        Assert.Equal(5, _acts.Count);
        UiNode confirm = PaintingAdminPanel.Render(Context("PaintingAdminPanel", json));
        ByKey(confirm, "delete").OnClick();
        Assert.Equal(("delete", "{\"ref\":\"[0x5]\"}"), _acts[5]);
        Assert.Contains("Starry", PaintingAdminPanel.Render(Context("PaintingAdminPanel", json)).AllText()); // back to the table
    }
}
