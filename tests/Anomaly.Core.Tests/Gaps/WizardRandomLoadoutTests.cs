using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;

namespace Anomaly.Core.Tests.Gaps;

public class WizardRandomLoadoutTests
{
    [Theory]
    [InlineData(19, "semirandomize", 12)]
    [InlineData(45, "semirandomize", 12)]
    [InlineData(27, "randomize", 15)]
    [InlineData(54, "randomize", 15)]
    [InlineData(62, "randomize", 15, true)]
    public void Random_loadouts_use_the_live_catalog_and_normal_prices(int seed, string mode, int budget, bool only_even_prices = false)
    {
        var room = TgToyRoom.Create(seed: (ulong)seed);
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var book = BookAt(tile, out var wizard);
        // These fixed seeds exercise pre-known actions and a book with only even-priced options.
        foreach (var entry in Dm.each<datum_spellbook_entry>(book.entries.Copy()))
        {
            if (entry.spell_type == null)
                book.entries.Remove(entry);
        }
        var catalog = Dm.each<datum_spellbook_entry>(book.entries).ToArray();
        if (mode == "randomize")
        {
            // A new book can be bound by a wizard who already has max-level spells.
            // Predict two distinct draws, max those actions and replay the same draw sequence.
            var candidates = book.entries.Copy();
            room.World.Rng.Reseed((ulong)seed, 0);
            var maxed = new List<datum_spellbook_entry>();
            for (var i = 0; i < 2; i++)
            {
                var entry = (datum_spellbook_entry)Dm.pick(candidates);
                maxed.Add(entry);
                candidates.Remove(entry);
            }
            if (only_even_prices)
                maxed = catalog.Where(entry => entry.cost % 2 != 0 && entry is not datum_spellbook_entry_arcane_barrage).ToList();
            foreach (var entry in maxed)
            {
                var spell = (datum_action_cooldown_spell)Dm.@new(entry.spell_type, wizard.mind);
                Waiting.NoSleep(spell.Grant(wizard));
                spell.spell_level = spell.spell_max_level;
            }
            room.World.Rng.Reseed((ulong)seed, 0);
        }
        Waiting.NoSleep(mode == "semirandomize" ? book.semirandomize(wizard, book.semi_random_bonus) : book.randomize(wizard, book.full_random_bonus));
        Assert.Equal(only_even_prices ? 1f : 0f, book.uses);
        var purchased = catalog.Where(entry => entry.times > 0).ToList();
        Assert.Equal(budget - book.uses, purchased.Sum(e => e.cost * e.times));
        Assert.All(purchased, entry => Assert.IsAssignableFrom<datum_action_cooldown_spell>(Dm.locate_type(entry.spell_type, wizard.actions)));
        if (mode == "semirandomize")
        {
            Assert.Contains(purchased, e => Dm.eq(e.category, "Mobility"));
            Assert.Contains(purchased, e => Dm.eq(e.category, "Offensive"));
        }
        Assert.Equal(0f, book.refunds_allowed);
    }

    [Fact]
    public void Semi_random_draw_preserves_learned_and_physical_equipment_grants()
    {
        // The draw follows every random number taken before it, so any change to the setup moves it. Every seed tried must spend
        // the budget exactly, lock refunds and run clean; the grants are then checked on the first seed from FirstSeed whose draw
        // holds both a learned spell and a physical item, instead of on one fixed seed.
        const int FirstSeed = 45, Seeds = 30;
        for (var seed = FirstSeed; seed < FirstSeed + Seeds; seed++)
        {
            var room = TgToyRoom.Create(seed: (ulong)seed);
            using var scope = room.World.Enter();
            var tile = locate(3, 3, 1);
            var book = BookAt(tile, out var wizard);
            var catalog = Dm.each<datum_spellbook_entry>(book.entries).ToArray();

            Waiting.NoSleep(book.semirandomize(wizard, book.semi_random_bonus));
            var purchased = catalog.Where(entry => entry.times > 0).ToArray();
            var learned = purchased.Where(entry => entry.spell_type != null).ToArray();
            var equipment = purchased.OfType<datum_spellbook_entry_item>().ToArray();
            // Spells Lottery (perks.dm:76) makes each later purchase a chance to be free, so a draw that holds it spends the budget
            // and may get more than it paid for
            float bought = purchased.Sum(entry => entry.cost * entry.times);
            if (purchased.Any(entry => entry is datum_spellbook_entry_perks_spell_lottery))
                Assert.True(bought >= 12f - book.uses, $"seed {seed}: {bought} bought for {12f - book.uses} spent");
            else
                Assert.Equal(12f - book.uses, bought);
            Assert.Equal(0f, book.refunds_allowed);
            Assert.Empty(room.Runtimes);
            if (learned.Length == 0 || equipment.Length == 0)
                continue;
            Assert.All(learned, entry =>
                Assert.IsAssignableFrom<datum_action_cooldown_spell>(Dm.locate_type(entry.spell_type, wizard.actions)));
            Assert.All(equipment, entry =>
                Assert.NotNull(Dm.locate_type(entry.item_path, wizard.contents) ?? Dm.locate_type(entry.item_path, tile.contents)));
            return;
        }
        Assert.Fail($"No seed from {FirstSeed} to {FirstSeed + Seeds - 1} drew both a learned spell and a physical item.");
    }

    private static obj_item_spellbook BookAt(turf tile, out mob_living_carbon_human wizard)
    {
        wizard = Dm.@new<mob_living_carbon_human>(tile);
        if (GlobalProcs.SSjob == null)
            Dm.@new<datum_controller_subsystem_job>();
        GlobalProcs.SSdynamic ??= Dm.@new<datum_controller_subsystem_dynamic>();
        wizard.mind ??= Dm.@new<datum_mind>();
        wizard.mind.set_current(wizard);
        World.Current.usr = wizard;
        var book = Dm.@new<obj_item_spellbook>(tile);
        book.owner = wizard.mind;
        // The rituals reach round-wide systems the toy room does not build: Summon Ghosts reads SSevents.control
        // (right_and_wrong.dm:198), which tg's MC always creates. A random draw here must not land on them.
        foreach (var ritual in Dm.each<datum_spellbook_entry_summon>(book.entries.Copy()))
            book.entries.Remove(ritual);
        return book;
    }
    [Fact]
    public void Failed_draws_retry_after_progress_and_free_entries_can_only_win_once()
    {
        using var scope = new World(0).Enter();
        var wizard = new mob_living_carbon_human { mind = new datum_mind() };
        var attempts = new List<string>();
        var free = new TestEntry { name = "free", cost = 0 };
        var dependent = new TestEntry { name = "dependent", cost = 2 };
        var blocked = new TestEntry { name = "blocked" };
        var book = new obj_item_spellbook { owner = wizard.mind, entries = Dm.list(free, dependent, blocked) };
        foreach (var entry in new[] { free, dependent, blocked })
            entry.Allow = () =>
            {
                attempts.Add((string)entry.name);
                Assert.True(attempts.Count <= 6);
                return entry == free || (entry == dependent && free.times == 1);
            };
        World.Current.Rng.Reseed(0, 0);
        Waiting.NoSleep(book.randomize(wizard, book.full_random_bonus));
        Assert.Equal(new[] { "blocked", "dependent", "free" }, attempts.Take(3));
        Assert.Equal((1f, 1f, 0f), (free.times, dependent.times, blocked.times));
        Assert.Equal(13f, book.uses);
        Assert.Equal(0f, book.refunds_allowed);
    }

    private sealed class TestEntry : datum_spellbook_entry
    {
        public Func<bool> Allow;
        public override object can_buy(mob_living_carbon_human user, obj_item_spellbook book) => Allow() ? Dm.TRUE : Dm.FALSE;
        public override DmTask<object> buy_spell(mob_living_carbon_human user, obj_item_spellbook book, float? log_buy = null) =>
            DmTask<object>.FromResult(Dm.TRUE);
    }

    [Theory]
    [InlineData("randomize")]
    [InlineData("semirandomize")]
    [InlineData("purchase_loadout")]
    public void Full_point_pages_refuse_a_book_with_spent_points(string action)
    {
        var room = TgToyRoom.Create(seed: 23);
        using var scope = room.World.Enter();
        var wizard = new mob_living_carbon_human { mind = new datum_mind() };
        var entry = new datum_spellbook_entry_blink();
        var book = new obj_item_spellbook { owner = wizard.mind, entries = Dm.list(entry), uses = 9 };
        World.Current.usr = wizard;
        var parameters = Dm.list();
        parameters["id"] = Defines.WIZARD_LOADOUT_CLASSIC;
        // tg's ui_act (wizard_spellbook.dm:188): the random and loadout pages need every spell point. The window is
        // interactive: without one the parent ui_act refuses first (tgui/external.dm:103).
        Assert.False(Dm.truthy(Waiting.NoSleep(book.ui_act(action, parameters, new datum_tgui()))));
        Assert.Equal((9f, 0f, 1f), (book.uses, entry.times, book.refunds_allowed));
    }
}