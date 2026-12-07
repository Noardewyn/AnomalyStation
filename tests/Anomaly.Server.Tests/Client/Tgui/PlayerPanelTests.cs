using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's PlayerPanel and PlayersPanel windows (the admin's individual player panel and the player list).</summary>
public class PlayerPanelTests
{
    private const string PanelJson =
        "{\"ref\":\"[0x1]\",\"title\":\"Options for bob\",\"name\":\"Bob\",\"key\":\"bob\",\"ckey\":\"bob\",\"has_client\":true,\"newplayer\":false,"
        + "\"mob_type\":\"/mob/living/carbon/human\",\"has_mind\":true,\"cyborg\":false,\"human_mind\":true,\"observer\":false,\"human\":true,\"monkey\":false,\"ai\":false,"
        + "\"client_name\":\"bob\",\"rank\":\"Player\",\"rank_action\":\"add\",\"exp\":\"12.5 h\",\"first_seen\":\"2026-01-01\",\"account_registered\":\"2020-01-01\","
        + "\"centcom\":false,\"byond_version\":\"516.1\",\"muted\":1,\"old_names\":\"Bob (3)\"}";

    private const string PlayersJson =
        "{\"players\":["
        + "{\"ref\":\"[0x1]\",\"name\":\"Bob\",\"rname\":\"Bob Ross\",\"key\":\"bob\",\"job\":\"Cyborg\",\"ip\":\"+localhost+\",\"antag\":true,\"old_names\":\"\",\"filter\":\"Bob Bob Ross bob Cyborg \",\"borg\":true},"
        + "{\"ref\":\"[0x2]\",\"name\":\"Ann\",\"rname\":\"Ann\",\"key\":\"ann\",\"job\":\"Ghost\",\"ip\":\"1.2.3.4\",\"antag\":false,\"old_names\":\"\",\"filter\":\"Ann Ann ann Ghost \",\"borg\":false}]}";

    private readonly TguiLocalState _local = new();
    private readonly List<(string Action, string Params)> _acts = new();

    private TguiContext Context(string @interface, string json)
        => new(1, @interface, "w", 2, UiValue.FromJson(json), (a, p) => _acts.Add((a, p?.ToJson())), _local);

    private static UiNode ByKey(UiNode tree, string key) => tree.Walk().First(n => n.Key == key);

    [Fact]
    public void PanelDrawsTgLinesAndTheLinksSendTheirNames()
    {
        Assert.NotNull(TguiInterfaces.Find("PlayerPanel"));
        UiNode tree = PlayerPanel.Render(Context("PlayerPanel", PanelJson));
        string text = tree.AllText();
        Assert.Contains("Options panel for", text);
        Assert.Contains("Mob type = /mob/living/carbon/human", text);
        Assert.Contains("Old names: Bob (3)", text);
        Assert.Contains("Disabled", text); // the CentCom database has no address
        Assert.Contains("Make Monkey", text);
        Assert.DoesNotContain("Make Human", text); // the mob already is one
        Assert.DoesNotContain("BP", text); // not a cyborg

        ByKey(tree, "revive").OnClick();
        ByKey(tree, "mute-IC").OnClick();
        ByKey(tree, "related-ip").OnClick();
        ByKey(tree, "make-ghost").OnClick();
        Assert.Equal("revive", _acts[0].Action);
        Assert.Equal(("mute", "{\"mute_type\":1}"), _acts[1]);
        Assert.Equal(("showrelatedacc", "{\"kind\":\"ip\"}"), _acts[2]);
        Assert.Equal(("simplemake", "{\"kind\":\"observer\"}"), _acts[3]);
    }

    [Fact]
    public void PanelOfAMobWithoutAClientKeepsOnlyTheMobLinks()
    {
        UiNode tree = PlayerPanel.Render(Context("PlayerPanel", "{\"ref\":\"[0x1]\",\"title\":\"t\",\"name\":\"Rat\",\"has_client\":false,\"newplayer\":false,\"mob_type\":\"/mob\"}"));
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "prison");
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "forcespeech");
        ByKey(tree, "kick");
        ByKey(tree, "initmind");
    }

    [Fact]
    public void ListSendsTheRowRefAndTheSearchFilters()
    {
        Assert.NotNull(TguiInterfaces.Find("PlayersPanel"));
        UiNode tree = PlayersPanel.Render(Context("PlayersPanel", PlayersJson));
        Assert.Contains("Bob - Bob Ross - bob (Cyborg)", tree.AllText());
        Assert.Contains("Antagonist", tree.AllText());
        ByKey(tree, "bp:[0x1]");
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "bp:[0x2]");

        ByKey(tree, "pp:[0x2]").OnClick();
        ByKey(tree, "kick-afk").OnClick();
        Assert.Equal(("pp", "{\"ref\":\"[0x2]\"}"), _acts[0]);
        Assert.Equal(("kick_lobby", "{\"afkonly\":1}"), _acts[1]);

        ByKey(tree, "search").OnInput("ghost");
        tree = PlayersPanel.Render(Context("PlayersPanel", PlayersJson));
        Assert.Contains(tree.Walk(), n => n.Key == "player:[0x2]");
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "player:[0x1]");
    }
}
