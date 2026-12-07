using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;

namespace Anomaly.Core.Tests.Gaps;

public class WizardShopRankTests
{
    [Fact]
    public void Rod_form_purchases_upgrade_the_existing_action_and_a_fresh_book_respects_its_cap()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var wizard = WizardAt(tile);
        var book = Dm.@new<obj_item_spellbook>(tile);
        var entry = Assert.Single(Dm.each<datum_spellbook_entry_rod_form>(book.entries));
        Assert.True(Buy(book, entry));
        var rod = Assert.Single(Dm.each<datum_action_cooldown_spell_rod_form>(wizard.actions));
        Assert.Equal((1f, 13f, 0f, 250f), State());
        Assert.True(Buy(book, entry));
        Assert.Equal((2f, 16f, 20f, 212.5f), State());
        Assert.Equal("Efficient Rod Form", rod.name);
        for (int rank = 3; rank <= rod.spell_max_level; rank++)
            Assert.True(Buy(book, entry));
        var fresh = Dm.@new<obj_item_spellbook>(tile);
        var freshEntry = Assert.Single(Dm.each<datum_spellbook_entry_rod_form>(fresh.entries));
        var before = State();
        Assert.False(Buy(fresh, freshEntry));
        Assert.Equal(before, State());
        Assert.Equal((10f, 0f), (fresh.uses, freshEntry.times));
        Assert.Same(rod, Assert.Single(Dm.each<datum_action_cooldown_spell_rod_form>(wizard.actions)));
        Assert.Empty(room.Runtimes);

        bool Buy(obj_item_spellbook from, datum_spellbook_entry row) =>
            Dm.truthy(Waiting.NoSleep(from.purchase_entry(row, wizard)));
        (float, float, float, float) State() =>
            (rod.spell_level, rod.rod_max_distance, rod.rod_damage_bonus, Dm.num(rod.cooldown_time));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Specialty_spell_purchases_apply_rank_effects_once(bool simians)
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var tile = locate(3, 3, 1);
        var wizard = WizardAt(tile);
        var feed = new GapsHarness.Feed();
        PresentationSinks.Of(room.World).Messages = feed;
        var book = Dm.@new<obj_item_spellbook>(tile);
        datum_spellbook_entry entry = simians
            ? Assert.Single(Dm.each<datum_spellbook_entry_summon_simians>(book.entries))
            : Assert.Single(Dm.each<datum_spellbook_entry_tie_shoes>(book.entries));
        for (var rank = 1; rank <= Dm.num(entry.limit); rank++)
        {
            Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(entry, wizard))));
            if (simians)
            {
                var spell = Assert.Single(Dm.each<datum_action_cooldown_spell_conjure_simian>(wizard.actions));
                Assert.Equal(3f + rank, spell.summon_amount);
                Assert.Equal(rank == spell.spell_max_level, spell.gorilla_transformation != null);
            }
            else
            {
                var spell = Assert.Single(Dm.each<datum_action_cooldown_spell_pointed_untie_shoes>(wizard.actions));
                Assert.Equal(rank >= 2, Dm.truthy(spell.bypass_tie_status));
                Assert.Equal(rank >= 3, Dm.truthy(spell.summons_shoes));
                Assert.Equal(rank == 4, spell.invocation_type == "none");
            }
        }
        var fresh = Dm.@new<obj_item_spellbook>(tile);
        var matching = Assert.Single(Dm.each<datum_spellbook_entry>(fresh.entries), e => e.GetType() == entry.GetType());
        Assert.False(Dm.truthy(Waiting.NoSleep(fresh.purchase_entry(matching, wizard))));
        Assert.Equal(10f, fresh.uses);
        // DEVIATION(DV1027): the refused upgrade from a fresh book changes nothing (tg's Simians and Untie Shoes go on after it).
        if (simians)
        {
            Assert.Single(Dm.each<datum_action_cooldown_spell_shapeshift_gorilla>(wizard.actions));
            Assert.Equal(8f, Assert.Single(Dm.each<datum_action_cooldown_spell_conjure_simian>(wizard.actions)).summon_amount);
        }
        else
            Assert.Single(feed.Chat, c => c.Html != null && c.Html.Contains("Your invocations are now silent!"));
        Assert.Empty(room.Runtimes);
    }

    private static mob_living_carbon_human WizardAt(turf tile)
    {
        if (GlobalProcs.SSjob == null)
            Dm.@new<datum_controller_subsystem_job>();
        GlobalProcs.SSdynamic ??= Dm.@new<datum_controller_subsystem_dynamic>();
        var wizard = Dm.@new<mob_living_carbon_human>(tile);
        wizard.mind ??= Dm.@new<datum_mind>();
        wizard.mind.set_current(wizard);
        return wizard;
    }
}
