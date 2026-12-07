using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

public class WizardRitualPurchaseTests
{
    private readonly AudioRoom room = new(12, 9, seed: 7712);
    private readonly mob_living_carbon_human caster;
    private readonly obj_item_spellbook book;

    public WizardRitualPurchaseTests()
    {
        caster = room.Join(4, 4, "Caster");
        book = room.In(() =>
        {
            SSdynamic ??= new datum_controller_subsystem_dynamic();
            SSdynamic.current_tier = new datum_dynamic_tier_high();
            var item = Dm.@new<obj_item_spellbook>(get_turf(caster));
            item.owner = caster.mind;
            Waiting.NoSleep(caster.put_in_hands(item));
            Waiting.NoSleep(item.ui_interact(caster));
            return item;
        });
        room.Step(4);
    }

    private T Entry<T>() where T : datum_spellbook_entry => room.In(() => Dm.each<T>(book.entries).Single());

    private void Act(datum source, string action, DmList payload)
    {
        var id = room.In(() => Dm.str(Dm.each<datum_tgui>(caster.tgui_open_uis).Single(ui => ui.src_object == source).window.id));
        room.Command(() => ClientSeam.TguiMessage(caster.client, id, "act/" + action, payload));
        room.Step(5);
    }

    private void Buy(datum_spellbook_entry entry) =>
        Act(book, "purchase", room.In(() => Dm.list(Dm.kv("spellref", REF(entry)))));

    [Fact]
    public void BookRevealsGhostsAndReschedulesWizardEvents()
    {
        room.In(() =>
        {
            if (SSevents == null) Dm.@new<datum_controller_subsystem_events>();
            if (SSevents.control.len == 0) Waiting.NoSleep(SSevents.Initialize());
            Assert.NotNull(Dm.locate_type(typeof(datum_round_event_control_wizard_ghost), SSevents.control));
            GLOB.observer_default_invisibility = 60;
        });
        var witness = room.Join(5, 4, "Witness");
        var observer = room.In(() => Assert.IsType<mob_dead_observer>(witness.ghostize(Dm.TRUE)));
        Assert.NotEqual(0f, Dm.num(observer.invisibility));
        var start = book.uses;
        var ghosts = Entry<datum_spellbook_entry_summon_ghosts>();
        Buy(ghosts);
        Assert.Equal(1f, ghosts.times);
        Assert.Equal(start, book.uses);
        room.In(() =>
        {
            // The purchase schedules the event. Advance its regular processing if it has not run in this fixture yet.
            if (Dm.num(GLOB.observer_default_invisibility) != 0)
                Assert.Single(Dm.each<datum_round_event_wizard_ghost>(SSevents.running)).process();
            Assert.Equal(0f, Dm.num(observer.invisibility));
            Assert.Equal(0f, Dm.num(GLOB.observer_default_invisibility));
        });
        var events = Entry<datum_spellbook_entry_summon_events>();
        for (var n = 1; n <= 2; n++)
        {
            Buy(events);
            Assert.Equal(start - 2 * n, book.uses);
            room.In(() =>
            {
                Assert.True(Dm.truthy(SSevents.wizardmode));
                Assert.Equal(MINUTES, SSevents.frequency_lower);
                Assert.Equal((6 - n) * MINUTES, SSevents.frequency_upper);
                Assert.InRange(SSevents.scheduled - Dm.world.time, MINUTES - 10, SSevents.frequency_upper);
            });
        }
    }

    [Fact]
    public void TeachingGambleDrawsForEachStudentAndKeepsItsCatalogForLateJoiners()
    {
        var student = room.Join(5, 4, "Student");
        room.In(() =>
        {
            GLOB.station_levels_cache = Dm.list(1);
            Dm.@new<datum_record_locked>(Dm.named("name", student.real_name), Dm.named("rank", "Assistant"),
                Dm.named("locked_dna", student.dna), Dm.named("mind_ref", student.mind));
            // Limit the fixture to three observable rewards, including the last catalog row.
            foreach (var perk in Dm.each<datum_spellbook_entry_perks>(book.entries.Copy()))
                book.entries.Remove(perk);
            book.entries.Add(Dm.@new<datum_spellbook_entry_perks_gamble>(), Dm.@new<datum_spellbook_entry_perks_fourhands>(),
                Dm.@new<datum_spellbook_entry_perks_transparence>(), Dm.@new<datum_spellbook_entry_perks_wormborn>());
        });
        var ritual = Entry<datum_spellbook_entry_summon_specific_spell>();
        var gamble = Entry<datum_spellbook_entry_perks_gamble>();
        var points = book.uses;
        Buy(ritual);
        var prompt = room.In(() => Dm.each<datum_tgui>(caster.tgui_open_uis).Select(ui => ui.src_object).OfType<datum_tgui_list_input>().Single());
        Act(prompt, "submit", room.In(() => Dm.list(Dm.kv("entry", gamble.name))));
        room.Step(10);
        var draws = new HashSet<int>();
        void Check(mob_living_carbon_human who)
        {
            var hands = who.held_items.len == 4;
            var transparent = HAS_TRAIT(who, TRAIT_UNHITTABLE_BY_PROJECTILES);
            var worm = who.GetComponent(typeof(datum_component_wormborn)) != null;
            Assert.Equal(2, new[] { hands, transparent, worm }.Count(enabled => enabled));
            Assert.False(HAS_TRAIT(who.mind, TRAIT_MAGICALLY_GIFTED)); // /tg/ grants the trait only through the wizard role datums
            Assert.NotNull(GLOB.wizard_spellbook_purchases_by_key[who.key]);
            draws.Add((hands ? 1 : 0) | (transparent ? 2 : 0) | (worm ? 4 : 0));
        }
        room.In(() =>
        {
            Check(student);
            book.entries.Cut();
        });
        for (var i = 0; i < 12; i++)
        {
            var late = room.Join(6, 4, $"Late{i}");
            room.In(() =>
            {
                GLOB.mass_teaching.on_latejoin(null, late, null);
                GLOB.mass_teaching.on_latejoin(null, late, null);
                Check(late);
            });
        }
        Assert.Equal(3, draws.Count);
        Assert.Equal(points - 5, book.uses);
        Assert.Equal(1f, ritual.times);
        room.AssertNoRuntimes();
    }
    [Fact]
    public void TeachingCancelAndAcceptChargeOnlyTheSuccessfulGrant()
    {
        var recipient = room.Join(5, 4, "Student");
        room.In(() =>
        {
            GLOB.station_levels_cache = Dm.list(1);
            Dm.@new<datum_record_locked>(Dm.named("name", recipient.real_name), Dm.named("rank", "Assistant"),
                Dm.named("locked_dna", recipient.dna), Dm.named("mind_ref", recipient.mind));
        });
        var ritual = Entry<datum_spellbook_entry_summon_specific_spell>();
        var spell = Entry<datum_spellbook_entry_blink>();
        var points = book.uses;
        var price = ritual.cost + spell.cost;
        foreach (var accept in new[] { false, true })
        {
            Buy(ritual);
            var prompt = room.In(() => Dm.each<datum_tgui>(caster.tgui_open_uis).Select(ui => ui.src_object).OfType<datum_tgui_list_input>().Single());
            Act(prompt, accept ? "submit" : "cancel", room.In(() => Dm.list(Dm.kv("entry", spell.name))));
            room.Step(10);
            Assert.Equal(accept ? points - price : points, book.uses);
            Assert.Equal(accept ? 1f : 0f, ritual.times);
            room.In(() =>
            {
                Assert.Equal(accept, GLOB.mass_teaching != null);
                var action = Dm.locate_type(spell.spell_type, recipient.actions) as datum_action_cooldown_spell;
                Assert.Equal(accept, action != null);
                if (accept) Assert.False(Dm.truthy(Dm.bitand(action.spell_requirements, SPELL_REQUIRES_WIZARD_GARB)));
            });
        }
    }
}
