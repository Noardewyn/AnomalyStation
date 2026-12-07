using Anomaly.Client.Shared.Tgui;
using Anomaly.Client.Shared.Tgui.Interfaces;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Tgui;

public class WizardShopViewTests
{
    // tg's ui_data and ui_static_data (wizard_spellbook.dm:129-157) with the row art of DV1017.
    private static readonly string Book = """
        {"owner":"Merlin","points":2,"semi_random_bonus":12,"full_random_bonus":15,"entries":[
          {"ref":"first","cat":"Offensive","name":"Rod Form","buyword":"Learn","cost":2,"cooldown":25,"refundable":1,"requires_wizard_garb":1,"icon":"rod.dmi","icon_state":"immrod"},
          {"ref":"second","cat":"Offensive","name":"Staff of Change","buyword":"Summon","cost":3,"refundable":0},
          {"ref":"wall","cat":"Defensive","name":"Force Wall","buyword":"Learn","cost":1,"cooldown":10,"refundable":1},
          {"ref":"blink","cat":"Mobility","name":"Blink","buyword":"Learn","cost":2,"refundable":1},
          {"ref":"recall","cat":"Assistance","name":"Summon Item","buyword":"Learn","cost":1,"refundable":1},
          {"ref":"sword","cat":"Challenges","name":"Multiverse Sword","buyword":"Accept","cost":2,"refundable":0},
          {"ref":"ghosts","cat":"Rituals","name":"Summon Ghosts","buyword":"Cast","cost":0,"times":2,"refundable":0}]}
        """;

    [Fact]
    public void Rows_show_tg_data_with_the_row_art_and_send_tg_actions()
    {
        var calls = new List<(string Action, UiValue Args)>();
        var c = new TguiContext(1, "Spellbook", "w", 2, UiValue.FromJson(Book), (a, p) => calls.Add((a, p)), new TguiLocalState());
        var tree = WizardSpellbook.Render(c);
        Assert.Equal(new[] { "Deadly Invocations", "Defensive Invocations", "Magical Transportation", "Assistance and Summoning", "Challenges", "Rituals" },
            tree.Walk().Where(n => n.Key is "Offensive" or "Defensive" or "Mobility" or "Assistance" or "Challenges" or "Rituals").Select(n => n.Text));
        tree.Walk().Single(n => n.Key == "Offensive").OnClick();
        tree = WizardSpellbook.Render(c);
        var buttons = tree.Walk().Where(n => n.Key is "first" or "second" or "wall").ToArray();
        Assert.Equal(new[] { "Learn Rod Form (2)", "Summon Staff of Change (3)" }, buttons.Select(n => n.Text));
        Assert.False(buttons[0].Disabled);
        Assert.True(buttons[1].Disabled); // tg disables only on points < cost
        Assert.Contains(tree.Walk(), n => n.DmIcon == "rod.dmi" && n.DmIconState == "immrod");
        Assert.Contains(tree.Walk(), n => n.Text == "25s Cooldown · 2 points · Requires wizard garb.");
        Assert.Contains(tree.Walk(), n => n.Key == "norefund:second" && n.Text == "No refunds.");
        tree.Walk().Single(n => n.Key == "refund:first").OnClick();
        buttons[0].OnClick();
        Assert.Equal(new[] { "refund", "purchase" }, calls.Select(call => call.Action));
        Assert.All(calls, call => Assert.Equal("first", call.Args.Str("spellref")));
    }

    [Fact]
    public void Challenges_are_locked_and_rituals_count_their_casts()
    {
        var c = new TguiContext(1, "Spellbook", "w", 2, UiValue.FromJson(Book), (_, _) => { }, new TguiLocalState());
        var tree = WizardSpellbook.Render(c);
        Assert.Contains(tree.Walk(), n => n.Text == "The Wizard Federation has locked this page.");
        Assert.True(tree.Walk().Single(n => n.Key == "sword").Disabled);
        Assert.Contains(tree.Walk(), n => n.Text == "Cast 2 times. · 0 points");
    }

    [Fact]
    public void Loadouts_and_randomizing_need_all_ten_points_and_confirm_first()
    {
        var calls = new List<(string Action, UiValue Args)>();
        var c = new TguiContext(1, "Spellbook", "w", 2, UiValue.FromJson(Book), (a, p) => calls.Add((a, p)), new TguiLocalState());
        var tree = WizardSpellbook.Render(c);
        Assert.Contains(tree.Walk(), n => n.Text == "You do not have enough points to use this page.");
        Assert.True(tree.Walk().Single(n => n.Key == "randomize").Disabled);
        Assert.True(tree.Walk().Single(n => n.Key == "loadout_classic").Disabled);

        var full = Book.Replace("\"points\":2", "\"points\":10");
        c = new TguiContext(1, "Spellbook", "w", 2, UiValue.FromJson(full), (a, p) => calls.Add((a, p)), new TguiLocalState());
        tree = WizardSpellbook.Render(c);
        Assert.DoesNotContain(tree.Walk(), n => n.Text == "You do not have enough points to use this page.");
        tree.Walk().Single(n => n.Key == "loadout_tap").OnClick();
        Assert.Empty(calls);
        WizardSpellbook.Render(c).Walk().Single(n => n.Key == "loadout_tap").OnClick();
        Assert.Equal("purchase_loadout", calls.Single().Action);
        Assert.Equal("loadout_tap", calls.Single().Args.Str("id"));
        tree = WizardSpellbook.Render(c);
        tree.Walk().Single(n => n.Key == "randomize").OnClick();
        var confirm = WizardSpellbook.Render(c).Walk().Single(n => n.Key == "randomize");
        Assert.Equal("Cowabunga it is?", confirm.Text);
        confirm.OnClick();
        Assert.Equal("randomize", calls.Last().Action);
    }

    [Fact]
    public void The_wizard_info_window_draws_tg_s_wizard_panel()
    {
        var data = UiValue.FromJson("""
            {"objectives":[{"count":1,"name":"steal","explanation":"Steal at least five magical artefacts!","complete":0}],
             "can_change_objective":1,"ritual":{"remaining":7,"next_area":"Bar"}}
            """);
        var calls = new List<string>();
        var c = new TguiContext(1, "AntagInfoWizard", "w", 2, data, (a, _) => calls.Add(a), new TguiLocalState());
        var text = TguiInterfaces.Find("AntagInfoWizard")(c).Walk().Select(n => n.Text).Where(t => t != null).ToList();
        Assert.Contains("You are the Space Wizard!", text);
        Assert.Contains("The Space Wizard Federation has given you the following tasks:", text);
        Assert.Contains("#1: Steal at least five magical artefacts!", text);
        Assert.Contains("You must complete the ritual 7 more times.", text);
        Assert.Contains("Your next ritual location is the Bar.", text);
        Assert.Contains("Remember: Do not forget to prepare your spells.", text);
        Assert.Equal("wizard", c.WindowTheme);
    }
}
