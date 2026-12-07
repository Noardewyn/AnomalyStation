using System.IO;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public sealed partial class WizardRoundTests
{
    [MetaServerFact]
    public void A_willing_wizard_learns_and_recalls_an_item_while_crew_stay_private()
    {
        var folder = Directory.CreateTempSubdirectory("anomaly-wizard-");
        try
        {
            RunRound(folder.FullName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void RunRound(string folder)
    {
        var config = new ServerConfig
        {
            Lobby = true, Map = "metastation", MapsFolder = MetaServer.Folder(), Seed = 49,
            ConfigFile = Path.Combine(folder, "server.txt"), PlayerSavesFolder = Path.Combine(folder, "saves"),
            Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f,
        };
        Directory.CreateDirectory(config.PlayerSavesFolder);
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 49, TimeoutSteps = 60000 }, config, strict: false);
        T In<T>(Func<T> get) { using (w.World.Enter()) return get(); }
        for (int i = 0; i < 200 && In(() => SSticker.current_state) < Defines.GAME_STATE_PREGAME; i++)
            w.Run(1);
        var wizard = w.Join("Alice");
        var crew = w.Join("Bob");
        var crewText = new List<string>();
        crew.Client.ServerTextReceived += message => crewText.Add(message.Html);
        var windows = new TguiWindows { SendAct = (id, act, args) => wizard.Session.UiAct(id, act, args),
            SendClose = id => wizard.Session.UiClose(id) };
        TguiWindow Window(string name)
        {
            windows.Sync(wizard.Session.Replica.UiWindows, 1280, 720, 1);
            return windows.Open.Single(ui => ui.Interface == name);
        }

        Window(Limits.LobbyUiInterface).Context.Act("character_setup");
        w.Run(10);
        Window("PreferencesMenu").Content.Walk().Single(n => n.Key == "page:Antagonists").Children[0].OnClick();
        var preference = Window("PreferencesMenu").Content.Walk().Single(n => n.Key == "antag:wizard");
        preference.Walk().Single(n => n.Key == "icon").OnClick();
        w.Run(10);
        Assert.Equal("green", Window("PreferencesMenu").Content.Walk().Single(n => n.Key == "antag:wizard").Walk().Single(n => n.Key == "icon").Color);
        wizard.Session.UiClose(Window("PreferencesMenu").Index);
        w.Run(10);
        foreach (var player in new[] { wizard, crew })
        {
            var lobby = player.Session.Replica.UiWindows.Values.Single(x => x.Interface == Limits.LobbyUiInterface);
            player.Session.UiAct(lobby.Window, "ready_toggle", UiValue.ObjectOf());
        }
        w.Run(10);
        wizard.Session.DevCommand("dynamic-panel");
        w.Run(10);
        var panel = Window("DynamicAdmin");
        var rules = panel.Context.Data.Obj("all_rulesets").Single(pair => pair.Key == "roundstart").Value.Items;
        var wizardRule = rules.Single(rule => rule.Str("id") == "Roundstart Wizard");
        panel.Context.Act("add_queued_ruleset", ("ruleset_type", wizardRule.Str("typepath")));
        w.Run(10);
        Assert.Equal(0f, In(() => Dm.num(((datum_dynamic_ruleset_roundstart_wizard)SSdynamic.queued_rulesets[1]).get_weight(50, DYNAMIC_TIER_HIGH))));
        wizard.Session.UiClose(panel.Index);
        wizard.Session.DevCommand("startnow");
        for (int i = 0; i < 1800 && !wizard.Session.Replica.UiWindows.Values.Any(v => v.Interface == "TextInputModal" && v.Merged.Str("title") == "Name change"); i += 5)
            w.Run(5);
        var human = Assert.IsAssignableFrom<mob_living_carbon_human>(w.MobOf(wizard));
        var other = Assert.IsAssignableFrom<mob_living_carbon_human>(w.MobOf(crew));
        Assert.IsType<datum_job_space_wizard>(human.mind.assigned_role);
        Assert.Null(In(() => other.mind.has_antag_datum(typeof(datum_antagonist_wizard))));
        Assert.True(In(() => Dm.@in(get_turf(human), GLOB.wizardstart)));
        Assert.IsType<obj_item_clothing_suit_wizrobe>(human.wear_suit);
        Assert.IsType<obj_item_clothing_head_wizard>(human.head);
        var info = wizard.Session.Replica.UiWindows.Values.Single(ui => ui.Interface == "AntagInfoWizard");
        var objectives = info.Merged.Arr("objectives");
        Assert.NotEmpty(objectives);
        Assert.All(objectives, objective =>
        {
            string explanation = objective.Str("explanation");
            Assert.False(string.IsNullOrWhiteSpace(explanation));
            Assert.Contains(Window("AntagInfoWizard").Content.Walk(), n => n.Text?.Contains(explanation) == true);
            Assert.DoesNotContain(crewText, text => text.Contains(explanation));
        });
        Assert.DoesNotContain(crew.Session.Replica.UiWindows.Values, ui => ui.Interface == "AntagInfoWizard");
        var book = In(() => Dm.locate<obj_item_spellbook>(human.back));
        Assert.NotNull(book);
        Assert.Same(human.mind, book.owner);

        var namePrompt = Window("TextInputModal");
        Assert.Equal("Name change", namePrompt.Context.Data.Str("title"));
        Assert.False(string.IsNullOrWhiteSpace(namePrompt.Context.Data.Str("placeholder")));
        Assert.DoesNotContain(crew.Session.Replica.UiWindows.Values, ui => ui.Interface == "TextInputModal" && ui.Merged.Str("title") == "Name change");
        namePrompt.Context.Act("submit", ("entry", "Merlin Vale"));
        w.Run(20);
        Assert.Equal("Merlin Vale", human.real_name);
        Assert.Equal("Merlin Vale", human.mind.name);
        wizard.Session.UiClose(info.Window);
        w.Run(15);

        void ClickHud(long id) => Assert.True(wizard.Session.Click(new ClickTarget(TargetKind.Screen, id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        if (In(() => human.get_active_held_item()) != null)
        {
            wizard.Session.Keybinding(KeybindingCode.SwapHands);
            w.Run(5);
        }
        Assert.Null(In(() => human.get_active_held_item()));
        var casterText = new List<string>();
        wizard.Client.ServerTextReceived += message => casterText.Add(message.Html);
        // The outfit inserts the box first, then the book. The normal backpack shortcut draws its last item.
        wizard.Session.Keybinding(KeybindingCode.QuickEquipBag);
        w.Run(40);
        Assert.True(In(() => human.get_active_held_item() == book),
            In(() => $"Hand {human.get_active_held_item()}, bag {human.back}, last {human.back.contents[human.back.contents.len]}, book at {book.loc}, incapacitated {human.incapacitated}. ") +
            string.Join(" | ", casterText));
        wizard.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(20);
        var shop = Window("Spellbook");
        void Buy(string name, string verb = "Learn")
        {
            Window("Spellbook").Content.Walk().Single(n => n.Text?.StartsWith($"{verb} {name} (") == true).OnClick();
            w.Run(20);
        }
        Assert.Contains(shop.Content.Walk(), node => node.DmIconState == "knock" && !string.IsNullOrEmpty(node.DmIcon));
        Buy("Knock");
        Assert.Equal(9f, book.uses);
        var knock = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_aoe_knock>(human.actions)));
        var closet = In(() => Dm.@new<obj_structure_closet>(Builtins.get_step(human, Dm.EAST)));
        w.Run(10);
        In(() => closet.locked = Dm.TRUE);
        Cast(knock);
        w.Run(20);
        Assert.False(In(() => Dm.truthy(closet.locked)));
        Assert.True(In(() => Dm.truthy(closet.opened)));
        Window("Spellbook").Content.Walk().Single(node => node.Text == "Refund Knock").OnClick();
        w.Run(20);
        Assert.Equal(10f, book.uses);
        Buy("Summon Item");
        Assert.Equal(9f, book.uses);
        // tg's book keeps the button (SpellTabDisplay.tsx); the entry's limit refuses a second purchase (_entry.dm:68).
        var capped = Window("Spellbook").Content.Walk().Single(n => n.Text?.StartsWith("Learn Summon Item (") == true);
        shop.Context.Act("purchase", ("spellref", capped.Key));
        w.Run(10);
        Assert.Equal(9f, book.uses);
        Assert.DoesNotContain(crew.Session.Replica.UiWindows.Values, ui => ui.Interface == "Spellbook");
        var action = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_summonitem>(human.actions)));
        Assert.Empty(In(() => Dm.each<datum_action_cooldown_spell_summonitem>(other.actions).ToList()));
        Buy("Force Wall");
        Buy("Force Wall");
        var wall = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_forcewall>(human.actions)));
        Assert.Equal(2f, wall.spell_level);
        Assert.Equal(87.5f, Dm.num(wall.cooldown_time));
        Buy("Smoke");
        Buy("Blink");
        Assert.Equal(4f, book.uses);
        Buy("Teleport");
        Assert.Equal(2f, book.uses);
        Buy("Repulse");
        Assert.Equal(0f, book.uses);
        var unaffordable = Window("Spellbook").Content.Walk().Single(n => n.Text?.StartsWith("Learn Lesser Summon Bees (") == true);
        Assert.True(unaffordable.Disabled);
        shop.Context.Act("purchase", ("spellref", unaffordable.Key));
        w.Run(10);
        Assert.Empty(In(() => Dm.each<datum_action_cooldown_spell_conjure_bee>(human.actions).ToList()));
        var smoke = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_smoke>(human.actions)));
        var blink = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_teleport_radius_turf_blink>(human.actions)));
        var teleport = In(() => Assert.Single(Dm.each<datum_action_cooldown_spell_teleport_area_teleport_wizard>(human.actions),
            spell => spell.GetType() == typeof(datum_action_cooldown_spell_teleport_area_teleport_wizard)));
        wizard.Session.UiClose(shop.Index);
        void Cast(datum_action_cooldown_spell spell)
        {
            var button = In(() => Dm.each<atom_movable_screen_movable_action_button>(human.client.screen).Single(b => b.linked_action == spell).dm_id);
            ClickHud(button);
        }
        Cast(action);
        w.Run(20);
        Assert.Same(book, action.marked_item);
        wizard.Session.Keybinding(KeybindingCode.DropItem);
        w.Run(220);
        Assert.Same(In(() => get_turf(human)), book.loc);
        Cast(action);
        w.Run(30);
        Assert.True(In(() => Dm.truthy(human.is_holding(book))));

        CheckRepulse(w, wizard, human, Cast);
        Cast(wall);
        w.Run(15);
        Assert.Equal(3, wizard.Session.Replica.Entities.Count(e => e.TypePath == "/obj/effect/forcefield/wizard"));

        wizard.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(20);
        var refund = Window("Spellbook").Content.Walk().Single(n => n.Text == $"Refund {wall.name}");
        refund.OnClick();
        w.Run(20);
        Assert.Equal(2f, book.uses);
        Assert.Empty(In(() => Dm.each<datum_action_cooldown_spell_forcewall>(human.actions).ToList()));
        refund.OnClick();
        w.Run(10);
        Assert.Equal(2f, book.uses);
        Buy("Lesser Summon Bees");
        Assert.Equal(0f, book.uses);
        wizard.Session.UiClose(Window("Spellbook").Index);
        var bed = In(() => get_turf(human));
        Cast(blink);
        w.Run(60);
        Assert.Same(bed, In(() => get_turf(human)));

        // The Wizard's Teleport can leave the protected den, while Blink follows normal area restrictions.
        Cast(teleport);
        w.Run(20);
        var places = Window("ListInputWindow");
        var offered = places.Context.Data.Arr("items").Select(item => item.Text).ToList();
        string place = offered.FirstOrDefault(label => label == "Bar") ?? offered.First(label => label.Contains("Hallway", StringComparison.Ordinal));
        places.Context.Act("submit", ("entry", place));
        w.Run(30);
        var origin = In(() => (turf)get_turf(human));
        Assert.True(In(() => Dm.truthy(SSmapping.level_trait(origin.z, Defines.ZTRAIT_STATION))));
        Assert.Equal(In(() => ((area)GLOB.teleportlocs[teleport.last_chosen_area_name]).GetType()), In(() => get_area(human).GetType()));
        wizard.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(20);
        Window("Spellbook").Content.Walk().Single(n => n.Text == "Refund Blink").OnClick();
        w.Run(15);
        Assert.Equal(0f, book.uses);
        Assert.True(In(() => Dm.@in(blink, human.actions)));
        wizard.Session.UiClose(Window("Spellbook").Index);
        Cast(blink);
        w.Run(20);
        var destination = In(() => (turf)get_turf(human));
        Assert.NotSame(origin, destination);
        Assert.Equal(origin.z, destination.z);
        Assert.InRange(Math.Max(Math.Abs(origin.x - destination.x), Math.Abs(origin.y - destination.y)), 1f, blink.outer_tele_radius);

        // Blink can land by a wall or in space. Use open station floor to exercise smoke spread.
        using (w.World.Enter())
        {
            var floor = Dm.each<turf_open_floor>(Builtins.range(12, destination)).First(tile =>
                Dm.each<object>(GLOB.cardinals).All(dir => Builtins.get_step(tile, Dm.num(dir)) is turf_open_floor adjacent
                    && !Dm.truthy(Waiting.NoSleep(adjacent.is_blocked_turf(exclude_mobs: Dm.TRUE))))
                && !Dm.truthy(Waiting.NoSleep(tile.is_blocked_turf(exclude_mobs: Dm.TRUE))));
            Waiting.NoSleep(human.forceMove(floor));
            destination = floor;
        }
        w.Run(20);
        // The teleport spells can leave generic smoke too.
        int SmokeTiles() => wizard.Session.Replica.Entities.Where(e => e.TypePath == "/obj/effect/particle_effect/fluid/smoke" &&
            e.State.Z == destination.z && Math.Abs(e.State.X - destination.x) <= 4 && Math.Abs(e.State.Y - destination.y) <= 4)
            .Select(e => (e.State.X, e.State.Y)).Distinct().Count();
        for (int i = 0; i < 600 && SmokeTiles() > 0; i += 20)
            w.Run(20);
        Assert.Equal(0, SmokeTiles());
        Cast(smoke);
        for (int i = 0; i < 80 && SmokeTiles() < 2; i += 5)
            w.Run(5);
        Assert.True(SmokeTiles() > 1, $"Smoke should spread to several visible tiles around the Wizard. Saw {SmokeTiles()}.");
        CheckLesserSummonBees(w, wizard, human, Cast);
    }
}
