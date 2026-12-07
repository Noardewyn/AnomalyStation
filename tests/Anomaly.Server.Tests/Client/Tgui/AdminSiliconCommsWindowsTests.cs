using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

/// <summary>The client's admin silicon and communications windows: the Law Panel, Borg Panel, admin PDA message and Fax Panel.</summary>
public class AdminSiliconCommsWindowsTests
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
        foreach (string name in new[] { "Lawpanel", "BorgPanel", "AdminPDA", "AdminFax", "PhysicalNewscaster" })
            Assert.NotNull(TguiInterfaces.Find(name));
    }

    private const string LawsJson = "{\"all_silicons\":[{\"borg_name\":\"Testborg\",\"borg_type\":\"Cyborg\",\"ref\":\"[0x1]\",\"master_ai\":null,\"borg_synced\":0,"
        + "\"laws\":[{\"lawtype\":\"zeroth\",\"law\":\"Serve\",\"num\":0},{\"lawtype\":\"hacked\",\"law\":\"Ignore\",\"num\":-1},"
        + "{\"lawtype\":\"inherent\",\"law\":\"Honk\",\"num\":1},{\"lawtype\":\"inherent\",\"law\":\"Boop\",\"num\":2},{\"lawtype\":\"supplied\",\"law\":\"Hat\",\"num\":3}]},"
        + "{\"borg_name\":\"Synced\",\"borg_type\":\"Cyborg\",\"ref\":\"[0x2]\",\"master_ai\":\"AI-1\",\"borg_synced\":1,\"laws\":[]},"
        + "{\"borg_name\":\"Broken\",\"borg_type\":\"AI\",\"ref\":\"[0x3]\",\"laws\":null}]}";

    [Fact]
    public void The_law_panel_lists_each_silicon_and_its_buttons_send_the_laws_and_the_silicon()
    {
        UiNode tree = Lawpanel.Render(Context("Lawpanel", LawsJson));
        string text = tree.AllText();
        Assert.Contains("Cyborg: Testborg", text);
        Assert.Contains("Serve", text);
        Assert.Contains("This cyborg is linked to \"AI-1\".", text);
        Assert.Contains("null law datum", text);

        // every law has Edit; remove asks twice; the first inherent law cannot move toward the top, the last cannot move down
        ByKey(tree, "law:[0x1]:2:edit").OnClick();
        Assert.Equal(("edit_law_text", "{\"ref\":\"[0x1]\",\"law\":\"Honk\",\"lawtype\":\"inherent\"}"), _acts[0]);
        UiNode remove = ByKey(tree, "law:[0x1]:1:remove");
        remove.OnClick();
        Assert.Single(_acts);
        UiNode again = Lawpanel.Render(Context("Lawpanel", LawsJson));
        ByKey(again, "law:[0x1]:1:remove").OnClick();
        Assert.Equal(("remove_law", "{\"ref\":\"[0x1]\",\"law\":\"Ignore\",\"lawtype\":\"hacked\"}"), _acts[1]);
        Assert.True(ByKey(tree, "law:[0x1]:2:up").Disabled);
        Assert.False(ByKey(tree, "law:[0x1]:3:up").Disabled);
        Assert.True(ByKey(tree, "law:[0x1]:3:down").Disabled);
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "law:[0x1]:4:up"); // a supplied law has no arrows

        // pressing up sends "down" and the other way round, as tg's window does
        ByKey(tree, "law:[0x1]:3:up").OnClick();
        Assert.Equal(("move_law", "{\"ref\":\"[0x1]\",\"law\":\"Boop\",\"direction\":\"down\"}"), _acts[2]);
        ByKey(tree, "law:[0x1]:2:down").OnClick();
        Assert.Equal("up", UiValue.FromJson(_acts[3].Params).Str("direction"));

        ByKey(tree, "add-law:[0x1]").OnClick();
        Assert.Equal(("add_law", "{\"ref\":\"[0x1]\"}"), _acts[4]);
        ByKey(tree, "state:[0x1]").OnClick();
        ByKey(tree, "announce:[0x1]").OnClick();
        ByKey(tree, "alert:[0x1]").OnClick();
        ByKey(tree, "null-laws:[0x3]").OnClick();
        ByKey(tree, "logs").OnClick();
        Assert.Equal(new[] { "force_state_laws", "announce_law_changes", "laws_updated_alert", "give_law_datum", "lawchange_logs" }, _acts.Skip(5).Select(a => a.Action).ToArray());

        Assert.Contains("There are no silicons in existence.", Lawpanel.Render(Context("Lawpanel", "{\"all_silicons\":[]}")).AllText());
    }

    private const string BorgJson = "{\"borg\":{\"ref\":\"[0x1]\",\"name\":\"Testborg\",\"emagged\":0,\"active_module\":\"/obj/item/robot_model/janitor\",\"lawupdate\":1,\"lockdown\":0,\"scrambledcodes\":1},"
        + "\"upgrades\":[{\"name\":\"Thrusters\",\"installed\":1,\"type\":\"/obj/item/borg/upgrade/thrusters\"}],\"laws\":[\"1: Honk\"],"
        + "\"channels\":[{\"name\":\"Science\",\"installed\":1}],\"cell\":{\"missing\":0,\"maxcharge\":10000,\"charge\":5000},"
        + "\"modules\":[{\"name\":\"Janitor\",\"type\":\"/obj/item/robot_model/janitor\"},{\"name\":\"Medical\",\"type\":\"/obj/item/robot_model/medical\"}],"
        + "\"ais\":[{\"name\":\"None\",\"ref\":\"null\",\"connected\":1},{\"name\":\"AI-1\",\"ref\":\"[0x9]\",\"connected\":0}]}";

    [Fact]
    public void The_borg_panel_shows_the_borg_and_each_button_sends_its_act()
    {
        UiNode tree = BorgPanel.Render(Context("BorgPanel", BorgJson));
        string text = tree.AllText();
        Assert.Contains("Testborg", text);
        Assert.Contains("5000 / 10000", text);
        Assert.Contains("1: Honk", text);
        Assert.True(ByKey(tree, "module:/obj/item/robot_model/janitor").Selected);
        Assert.False(ByKey(tree, "module:/obj/item/robot_model/medical").Selected);
        Assert.True(ByKey(tree, "scrambledcodes").Selected);
        Assert.False(ByKey(tree, "emagged").Selected);
        Assert.True(ByKey(tree, "ai:null").Selected);

        foreach (string key in new[] { "rename", "emagged", "lockdown", "scrambledcodes", "set", "change", "remove", "lawsync" })
            ByKey(tree, key).OnClick();
        Assert.Equal(new[] { "rename", "toggle_emagged", "toggle_lockdown", "toggle_scrambledcodes", "set_charge", "change_cell", "remove_cell", "toggle_lawupdate" }, _acts.Select(a => a.Action).ToArray());
        _acts.Clear();
        ByKey(tree, "channel:Science").OnClick();
        ByKey(tree, "module:/obj/item/robot_model/medical").OnClick();
        ByKey(tree, "upgrade:/obj/item/borg/upgrade/thrusters").OnClick();
        ByKey(tree, "ai:[0x9]").OnClick();
        Assert.Equal(("toggle_radio", "{\"channel\":\"Science\"}"), _acts[0]);
        Assert.Equal(("setmodule", "{\"module\":\"/obj/item/robot_model/medical\"}"), _acts[1]);
        Assert.Equal(("toggle_upgrade", "{\"upgrade\":\"/obj/item/borg/upgrade/thrusters\"}"), _acts[2]);
        Assert.Equal(("slavetoai", "{\"slavetoai\":\"[0x9]\"}"), _acts[3]);

        // with no cell the bar gives way to the notice
        Assert.Contains("No cell installed", BorgPanel.Render(Context("BorgPanel", BorgJson.Replace("\"missing\":0", "\"missing\":1"))).AllText());
    }

    private const string PdaJson = "{\"users\":{\"[0x1]\":{\"ref\":\"[0x1]\",\"username\":\"Alice (Clown)\",\"invisible\":0},\"[0x2]\":{\"ref\":\"[0x2]\",\"username\":\"Spy (Spy)\",\"invisible\":1}}}";

    [Fact]
    public void The_admin_pda_window_sends_only_when_filled_and_hides_the_invisible_ones()
    {
        UiNode tree = AdminPDA.Render(Context("AdminPDA", PdaJson));
        Assert.True(ByKey(tree, "send-button").Disabled);
        Assert.Contains("Fill in the following lines: target, name, job, message text", ByKey(tree, "send-button").Tooltip);
        Assert.Equal(new[] { "Alice (Clown)" }, ByKey(tree, "user").Options);

        ByKey(tree, "invisible").OnClick();
        tree = AdminPDA.Render(Context("AdminPDA", PdaJson));
        Assert.Equal(new[] { "Alice (Clown)", "Spy (Spy)" }, ByKey(tree, "user").Options);
        ByKey(tree, "user").OnSelected("Spy (Spy)");
        ByKey(tree, "name-input").OnInput("Santa");
        ByKey(tree, "job-input").OnInput("Gifter");
        ByKey(tree, "text").OnInput("ho ho");
        ByKey(tree, "force").OnClick();
        tree = AdminPDA.Render(Context("AdminPDA", PdaJson));
        Assert.False(ByKey(tree, "send-button").Disabled);
        ByKey(tree, "send-button").OnClick();
        Assert.Equal("sendMessage", _acts[0].Action);
        UiValue sent = UiValue.FromJson(_acts[0].Params);
        Assert.Equal("[0x2]", sent.Str("ref"));
        Assert.Equal("Santa", sent.Str("name"));
        Assert.Equal("Gifter", sent.Str("job"));
        Assert.Equal("ho ho", sent.Str("message"));
        Assert.True(sent.Truthy("force"));
        Assert.True(sent.Truthy("include_invisible"));
        Assert.False(sent.Truthy("spam"));
    }

    [Fact]
    public void The_fax_panel_saves_the_paper_with_its_stamp_and_sends_it_to_the_chosen_machine()
    {
        const string json = "{\"faxes\":[\"Alpha Fax\",\"Beta Fax\"],\"stamps\":[\"captain's rubber stamp\"]}";
        UiNode tree = AdminFax.Render(Context("AdminFax", json));
        Assert.True(ByKey(tree, "send").Disabled);
        Assert.True(ByKey(tree, "preview").Disabled);
        Assert.True(ByKey(tree, "follow").Disabled);
        Assert.Equal(new[] { "Alpha Fax", "Beta Fax" }, ByKey(tree, "fax-dropdown").Options);

        ByKey(tree, "fax-dropdown").OnSelected("Alpha Fax");
        ByKey(tree, "name-source:n").OnClick();
        ByKey(tree, "from-source:s").OnClick();
        ByKey(tree, "text-input").OnInput("Hello crew");
        ByKey(tree, "stamp-dropdown").OnSelected("captain's rubber stamp");
        tree = AdminFax.Render(Context("AdminFax", json));
        // a chosen stamp adds the controls for its place and "None" to take it back
        Assert.Equal("None", ByKey(tree, "stamp-dropdown").Options[0]);
        ByKey(tree, "x-input").OnChange(12);
        ByKey(tree, "angle-knob").OnChange(90);
        tree = AdminFax.Render(Context("AdminFax", json));
        Assert.False(ByKey(tree, "follow").Disabled);
        Assert.True(ByKey(tree, "send").Disabled); // nothing is saved yet

        ByKey(tree, "save").OnClick();
        Assert.Equal("save", _acts[0].Action);
        UiValue saved = UiValue.FromJson(_acts[0].Params);
        Assert.Equal("Alpha Fax", saved.Str("faxName"));
        Assert.Equal("Nanotrasen Official Report", saved.Str("paperName"));
        Assert.Equal("Syndicate", saved.Str("fromWho"));
        Assert.Equal("Hello crew", saved.Str("rawText"));
        Assert.Equal("captain's rubber stamp", saved.Str("stamp"));
        Assert.Equal(12, saved.Num("stampX"));
        Assert.Equal(90, saved.Num("stampAngle"));

        tree = AdminFax.Render(Context("AdminFax", json));
        Assert.False(ByKey(tree, "send").Disabled);
        ByKey(tree, "send").OnClick();
        ByKey(tree, "preview").OnClick();
        ByKey(tree, "create").OnClick();
        ByKey(tree, "follow").OnClick();
        Assert.Equal(new[] { "save", "send", "preview", "createPaper", "follow" }, _acts.Select(a => a.Action).ToArray());
        Assert.Equal("{\"faxName\":\"Alpha Fax\"}", _acts[1].Params);

        ByKey(tree, "stamp-dropdown").OnSelected("None");
        tree = AdminFax.Render(Context("AdminFax", json));
        Assert.DoesNotContain(tree.Walk(), n => n.Key == "x-input");
    }
}
