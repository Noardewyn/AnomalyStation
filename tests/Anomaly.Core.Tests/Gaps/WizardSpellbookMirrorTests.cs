using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Tg;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>The Wizard's spellbook as tg's wizard_spellbook.dm and spellbook_entries/_entry.dm run it.</summary>
public class WizardSpellbookMirrorTests
{
    [Fact]
    public void The_book_lists_every_purchasable_entry_subtype_with_its_cooldown_and_the_challenges()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var book = Dm.@new<obj_item_spellbook>(locate(3, 3, 1));
        var listed = Dm.each<datum_spellbook_entry>(book.entries).Select(entry => entry.GetType()).ToList();
        var expected = Dm.each<Type>(GlobalProcs.subtypesof(typeof(datum_spellbook_entry)))
            .Where(type => type.Assembly == typeof(datum_spellbook_entry).Assembly)
            .Where(type => Dm.truthy(((datum_spellbook_entry)Dm.@new(type)).can_be_purchased())).ToList();
        Assert.Equal(expected, listed);
        Assert.Contains(typeof(datum_spellbook_entry_challenge_multiverse), listed);
        Assert.Contains(typeof(datum_spellbook_entry_challenge_antiwizard), listed);
        Assert.DoesNotContain(typeof(datum_spellbook_entry_perks), listed);
        var fireball = Assert.Single(Dm.each<datum_spellbook_entry_fireball>(book.entries));
        Assert.Equal(Dm.num(Dm.initial(fireball.spell_type, (datum_action_cooldown_spell p) => p.cooldown_time)) / 10, Dm.num(fireball.cooldown));
        var challenge = Assert.Single(Dm.each<datum_spellbook_entry_challenge_multiverse>(book.entries));
        Assert.False(Dm.truthy(challenge.can_buy(Wizard(room), book)));
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void Refund_runs_through_the_entry_and_only_at_the_lair()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var wizard = Wizard(room);
        var feed = new GapsHarness.Feed();
        PresentationSinks.Of(room.World).Messages = feed;
        var book = Dm.@new<obj_item_spellbook>(wizard.loc);
        var knock = Assert.Single(Dm.each<datum_spellbook_entry_knock>(book.entries));
        Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(knock, wizard))));
        Assert.Equal((10f - knock.cost, 1f), (book.uses, knock.times));
        Assert.True(Dm.truthy(knock.can_refund(wizard, book)));
        Assert.Equal(-1f, Dm.num(knock.refund_spell(wizard, book)));
        Assert.True(feed.Any("You can only refund spells at the wizard lair!"));

        GLOB.areas_by_type[typeof(area_centcom_wizard_station)] = get_area(wizard);
        World.Current.usr = wizard;
        var parameters = Dm.list();
        parameters["spellref"] = REF(knock);
        Assert.True(Dm.truthy(Waiting.NoSleep(book.ui_act("refund", parameters, new datum_tgui()))));
        Assert.Equal((10f, 0f), (book.uses, knock.times));
        Assert.Empty(Dm.each<datum_action_cooldown_spell_aoe_knock>(wizard.actions));
        Assert.False(Dm.truthy(knock.can_refund(wizard, book)));

        book.refunds_allowed = Dm.FALSE;
        Assert.True(Dm.truthy(Waiting.NoSleep(book.purchase_entry(knock, wizard))));
        Assert.False(Dm.truthy(knock.can_refund(wizard, book)));
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void The_classic_loadout_spends_all_ten_points_and_locks_refunds()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var wizard = Wizard(room);
        var book = Dm.@new<obj_item_spellbook>(wizard.loc);
        World.Current.usr = wizard;
        var parameters = Dm.list();
        parameters["id"] = Defines.WIZARD_LOADOUT_CLASSIC;
        Assert.True(Dm.truthy(Waiting.NoSleep(book.ui_act("purchase_loadout", parameters, new datum_tgui()))));
        Assert.Equal((0f, 0f), (book.uses, book.refunds_allowed));
        Assert.Equal(2f, Assert.Single(Dm.each<datum_spellbook_entry_jaunt>(book.entries)).times);
        foreach (var bought in new[] { typeof(datum_spellbook_entry_fireball), typeof(datum_spellbook_entry_magicm), typeof(datum_spellbook_entry_disintegrate) })
            Assert.Equal(1f, Assert.Single(Dm.each<datum_spellbook_entry>(book.entries), entry => entry.GetType() == bought).times);
        Assert.Equal(2f, Assert.Single(Dm.each<datum_action_cooldown_spell_jaunt_ethereal_jaunt>(wizard.actions)).spell_level);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void Row_art_is_the_only_static_data_beyond_tgs_and_upgrades_keep_tgs_name()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var wizard = Wizard(room);
        var book = Dm.@new<obj_item_spellbook>(wizard.loc);
        var data = (DmList)Waiting.NoSleep(book.ui_static_data(wizard));
        var rows = Dm.each<DmList>((DmList)data["entries"]).ToList();
        var tgKeys = new[] { "name", "desc", "ref", "requires_wizard_garb", "cost", "times", "cooldown", "cat", "refundable", "buyword" };
        // DEVIATION(DV1017): icon and icon_state are the only additions.
        Assert.All(rows, row => Assert.Equal(tgKeys.Append("icon").Append("icon_state"), Dm.each<string>(row)));
        var knock = rows.Single(row => Dm.eq(row["name"], "Knock"));
        Assert.Equal(("knock", "icons/mob/actions/actions_spells.dmi"), ((string)knock["icon_state"], Dm.str(knock["icon"])));
        var soulstones = rows.Single(row => Dm.eq(row["ref"], REF(Assert.Single(Dm.each<datum_spellbook_entry_item_soulstones>(book.entries)))));
        Assert.False(string.IsNullOrEmpty(Dm.str(soulstones["icon_state"])));
        var dejavu = rows.Single(row => Dm.eq(row["ref"], REF(Assert.Single(Dm.each<datum_spellbook_entry_perks_dejavu>(book.entries)))));
        Assert.Equal(("icons/hud/perks.dmi", "dejavu"), (Dm.str(dejavu["icon"]), Dm.str(dejavu["icon_state"])));
        Assert.Equal(new object[] { 12f, 15f }, new[] { data["semi_random_bonus"], data["full_random_bonus"] });
        var live = (DmList)Waiting.NoSleep(book.ui_data(wizard));
        Assert.Same(book.owner, live["owner"]);
        Assert.Equal(10f, live["points"]);
        Assert.Empty(room.Runtimes);
    }

    [Fact]
    public void Examine_names_the_owner_destroy_drops_the_owner_and_entries_and_apprentices_get_tgs_warning()
    {
        var room = TgToyRoom.Create();
        using var scope = room.World.Enter();
        var wizard = Wizard(room);
        var feed = new GapsHarness.Feed();
        PresentationSinks.Of(room.World).Messages = feed;
        var book = Dm.@new<obj_item_spellbook>(wizard.loc);
        Assert.Contains("It appears to have no author.", Dm.each<string>(Waiting.NoSleep(book.examine(wizard))));
        Waiting.NoSleep(book.attack_self(wizard));
        Assert.Same(wizard.mind, book.owner);
        Assert.Contains(Dm.each<string>(Waiting.NoSleep(book.examine(wizard))), line => line.StartsWith("There is a small signature on the front cover:"));

        var student = Dm.@new<mob_living_carbon_human>(wizard.loc);
        student.mind = Dm.@new<datum_mind>();
        student.mind.set_current(student);
        Waiting.NoSleep(student.mind.add_antag_datum(Dm.@new<datum_antagonist_wizard_apprentice>()));
        Waiting.NoSleep(book.attack_self(student));
        Assert.Contains(feed.Chat, c => c.Target == student && c.Html.Contains("expelled from the Wizard Academy"));

        var entries = book.entries;
        Assert.True(entries.len > 0);
        GlobalProcs.qdel(book);
        Assert.Null(book.owner);
        Assert.Equal(0, entries.len);
    }

    private static mob_living_carbon_human Wizard(TgToyRoom room)
    {
        if (GlobalProcs.SSjob == null)
            Dm.@new<datum_controller_subsystem_job>();
        GlobalProcs.SSdynamic ??= Dm.@new<datum_controller_subsystem_dynamic>();
        var wizard = Dm.@new<mob_living_carbon_human>(locate(3, 3, 1));
        wizard.mind ??= Dm.@new<datum_mind>();
        wizard.mind.set_current(wizard);
        return wizard;
    }
}
