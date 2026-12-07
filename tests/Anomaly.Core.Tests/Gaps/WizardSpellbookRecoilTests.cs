using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

// The recoils of the barnyard, blind, charge, fireball, forcewall, knock and mindswap spellbooks (code/game/objects/items/granters/magic/*.dm).
public class WizardSpellbookRecoilTests
{
    private static (AudioRoom room, mob_living_carbon_human user) Room(Type book, out obj_item_book_granter_action_spell granter)
    {
        var room = new AudioRoom(7, 7);
        var user = room.Join(3, 3, "Reader");
        room.Step(10);
        obj_item_book_granter_action_spell made = null;
        room.In(() => made = Dm.@new(book, user.loc) as obj_item_book_granter_action_spell);
        granter = made;
        return (room, user);
    }

    [Fact]
    public void TheBlindBookBlindsItsReader()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_blind), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.recoil(user));
            Assert.True(Dm.truthy(user.has_status_effect(typeof(datum_status_effect_temporary_blindness))));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheKnockBookKnocksItsReaderDown()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_knock), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.recoil(user));
            Assert.True(Dm.truthy(user.IsParalyzed()));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheForcewallBookStunsAndPetrifiesItsReader()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_forcewall), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.recoil(user));
            Assert.IsType<obj_structure_statue_petrified>(user.loc);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheBarnyardBookPutsACursedHorseMaskOnAHumanAndBurnsAway()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_barnyard), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.recoil(user));
            Assert.IsType<obj_item_clothing_mask_animal_horsehead_cursed>(user.wear_mask);
            Assert.True(QDELETED(book));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheFireballBookExplodesAndIsSpent()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_fireball), out var book);
        room.In(() => Waiting.NoSleep(book.recoil(user)));
        room.Step(10);
        room.In(() => Assert.True(QDELETED(book)));
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheChargeBookPulsesAndLeavesItsReaderAlone()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_charge), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.recoil(user));
            Assert.False(QDELETED(book));
            Assert.False(Dm.eq(user.stat, DEAD));
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheMindswapBookRemembersTheFirstReaderAndSwapsTheSecond()
    {
        var (room, first) = Room(typeof(obj_item_book_granter_action_spell_mindswap), out var granter);
        var second = room.Join(5, 3, "Second");
        room.Step(10);
        var book = (obj_item_book_granter_action_spell_mindswap)granter;
        room.In(() =>
        {
            var first_mind = first.mind;
            var second_mind = second.mind;
            Waiting.NoSleep(book.recoil(first));
            Assert.Same(first, book.stored_swap_ref.resolve());
            Waiting.NoSleep(book.recoil(second));
            Assert.Null(book.stored_swap_ref);
            Assert.Same(second_mind, first.mind);
            Assert.Same(first_mind, second.mind);
        });
        room.AssertNoRuntimes();
    }

    [Fact]
    public void TheMindswapBookDisguisesItselfAsAnotherSpellbookWhenRead()
    {
        var (room, user) = Room(typeof(obj_item_book_granter_action_spell_mindswap), out var book);
        room.In(() =>
        {
            Waiting.NoSleep(book.on_reading_finished(user));
            Assert.StartsWith("spellbook of ", Dm.str(book.name));
            Assert.Equal("book" + Dm.str(book.action_name), Dm.str(book.icon_state));
        });
        room.AssertNoRuntimes();
    }
}
