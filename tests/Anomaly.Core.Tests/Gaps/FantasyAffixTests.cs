using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;
using static Anomaly.Core.Tests.Gaps.GapsHarness;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The fantasy component (tg's datums/components/fantasy/): an item's quality (a +N or -N after its name) changes its force, throw
/// force, wound bonuses and tool speed, and its affixes add words to the name and components or elements to the item; removing
/// the component restores all of it. A mythril item gets one by its material and keeps its bonuses against other magic.
/// </summary>
public class FantasyAffixTests
{
    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Make<T>(AudioRoom r, int x = 4, int y = 4) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(locate(x, y, 1)));
        r.Step(2);
        return thing;
    }

    private static datum_component_fantasy Fantasy(AudioRoom r, obj_item item) =>
        r.In(() => item.GetComponent(typeof(datum_component_fantasy)) as datum_component_fantasy);

    private static datum_component_fantasy Enchant(AudioRoom r, obj_item item, int quality, params datum_fantasy_affix[] affixes)
    {
        r.In(() => Waiting.NoSleep(item.AddComponent(typeof(datum_component_fantasy), quality, Dm.list(affixes.Cast<object>().ToArray()))));
        r.Step(2);
        return Fantasy(r, item);
    }

    private static T Affix<T>(AudioRoom r) where T : datum_fantasy_affix => r.In(() => Dm.@new<T>());

    [Fact]
    public void AMythrilCoinGetsAnAffixAndLosesItWithItsMythril()
    {
        var (r, _, _) = Room(17301);
        r.World.Rng.Reseed(17301, 1);
        var coin = Make<obj_item_coin_mythril>(r);
        datum_component_fantasy comp = Fantasy(r, coin);
        Assert.NotNull(comp);
        Assert.True(r.In(() => HAS_TRAIT(coin, TRAIT_INNATELY_FANTASTICAL_ITEM)));
        string original = r.In(() => Dm.str(comp.originalName));
        float quality = r.In(() => Dm.num(comp.quality));
        // tg applies a material's effects before it puts the material's name before the item's (atom_materials.dm:237, :272),
        // so the affixes wrap the bare name and "mythril" comes first
        Assert.Equal("coin", original);
        Assert.InRange(quality, -15, 15);
        string name = r.In(() => coin.name);
        Assert.StartsWith("mythril ", name, StringComparison.Ordinal);
        Assert.Contains("coin", name, StringComparison.Ordinal);
        if (quality != 0)
            Assert.EndsWith((quality > 0 ? "+" : "") + quality.ToString(System.Globalization.CultureInfo.InvariantCulture), name, StringComparison.Ordinal);
        Assert.NotEqual(0, r.In(() => Dm.length(comp.affixes)) + (quality != 0 ? 1 : 0));
        // the bonus is recorded as applied; a coin's force goes no lower than zero
        float applied = r.In(() => Dm.num(coin.fantasy_modifications["throwforce"]));
        Assert.True(applied == quality || (quality < 0 && applied > quality), "throwforce bonus " + applied + " for quality " + quality);

        // swapping its mythril for iron takes the trait first, then the component with its bonuses and its name
        r.In(() => Waiting.NoSleep(coin.set_custom_materials(Dm.list(Dm.kv(typeof(datum_material_iron), SHEET_MATERIAL_AMOUNT)))));
        r.Step(2);
        Assert.Null(Fantasy(r, coin));
        Assert.False(r.In(() => HAS_TRAIT(coin, TRAIT_INNATELY_FANTASTICAL_ITEM)));
        Assert.Equal("iron coin", r.In(() => coin.name));
        Assert.Null(r.In(() => coin.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheQualityRaisesAnItemsNumbersAndNamesItThenRemovingItRestoresThem()
    {
        var (r, _, _) = Room(17302);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 5, Affix<datum_fantasy_affix_tactical>(r));
        Assert.NotNull(comp);
        Assert.Equal("tactical pocket crowbar +5", r.In(() => crowbar.name));
        Assert.Equal(10f, r.In(() => crowbar.force));
        Assert.Equal(12f, r.In(() => crowbar.throwforce));
        Assert.Equal(0.5f, r.In(() => crowbar.toolspeed), 3);
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_tactical))));

        r.In(() => qdel(comp));
        r.Step(2);
        Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
        Assert.Equal(5f, r.In(() => crowbar.force));
        Assert.Equal(7f, r.In(() => crowbar.throwforce));
        Assert.Equal(1f, r.In(() => crowbar.toolspeed), 3);
        Assert.Null(r.In(() => crowbar.GetComponent(typeof(datum_component_tactical))));
        Assert.Null(r.In(() => crowbar.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ANegativeQualityStopsAtTheMinimumAndRestoresOnlyWhatItTook()
    {
        var (r, _, _) = Room(17303);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, -15, Affix<datum_fantasy_affix_ugly>(r));
        string name = r.In(() => crowbar.name);
        Assert.EndsWith(" pocket crowbar -15", name, StringComparison.Ordinal);
        Assert.Contains(name.Split(' ')[0], new[] { "fugly", "ugly", "grotesque", "hideous" });
        Assert.Equal(0f, r.In(() => crowbar.force));
        Assert.Equal(0f, r.In(() => crowbar.throwforce));
        Assert.Equal(2.5f, r.In(() => crowbar.toolspeed), 3);
        // tg records the change it made (5 taken, not 15)
        Assert.Equal(-5f, r.In(() => Dm.num(crowbar.fantasy_modifications["force"])));

        r.In(() => qdel(comp));
        r.Step(2);
        Assert.Equal(5f, r.In(() => crowbar.force));
        Assert.Equal(7f, r.In(() => crowbar.throwforce));
        Assert.Equal(1f, r.In(() => crowbar.toolspeed), 3);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAffixThatTakesTheSameSlotOrDoesNotFitIsDropped()
    {
        var (r, _, _) = Room(17304);
        var crowbar = Make<obj_item_crowbar>(r);
        // two prefixes: the second is dropped; soul-stealing does not fit an item with force
        datum_component_fantasy comp = Enchant(r, crowbar, 2, Affix<datum_fantasy_affix_soul_stealer>(r), Affix<datum_fantasy_affix_tactical>(r), Affix<datum_fantasy_affix_pyromantic>(r));
        Assert.Equal(1f, r.In(() => Dm.length(comp.affixes)));
        Assert.Equal("tactical pocket crowbar +2", r.In(() => crowbar.name));
        Assert.Null(r.In(() => crowbar.GetComponent(typeof(datum_component_igniter))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AddingMoreQualityStacksOntoTheComponent()
    {
        var (r, _, _) = Room(17305);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 3, Affix<datum_fantasy_affix_tactical>(r));
        r.In(() => Waiting.NoSleep(crowbar.AddComponent(typeof(datum_component_fantasy), 2)));
        r.Step(2);
        Assert.Same(comp, Fantasy(r, crowbar));
        Assert.Equal(5f, r.In(() => Dm.num(comp.quality)));
        Assert.Equal("tactical pocket crowbar +5", r.In(() => crowbar.name));
        Assert.Equal(10f, r.In(() => crowbar.force));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheAnnouncementNamesTheGlowAndTheNewName()
    {
        var (r, feed, _) = Room(17306);
        var crowbar = Make<obj_item_crowbar>(r);
        r.In(() => Waiting.NoSleep(crowbar.AddComponent(typeof(datum_component_fantasy), 4, Dm.list(Dm.@new<datum_fantasy_affix_tactical>()), FALSE, TRUE)));
        r.Step(2);
        Assert.True(feed.Any("shimmering golden glow"), "the good glow");
        Assert.True(feed.Any("transforms into"), "the new name");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ARandomRollPicksAQualityAndAtLeastOneAffixSlot()
    {
        var (r, _, _) = Room(17307);
        for (int i = 0; i < 12; i++)
        {
            var crowbar = Make<obj_item_crowbar>(r);
            r.In(() => Waiting.NoSleep(crowbar.AddComponent(typeof(datum_component_fantasy))));
            r.Step(1);
            datum_component_fantasy comp = Fantasy(r, crowbar);
            float quality = r.In(() => Dm.num(comp.quality));
            Assert.InRange(quality, -15, 15);
            Assert.Equal(Math.Max(0, 5 + quality), r.In(() => crowbar.force));
            r.In(() => qdel(comp));
            r.Step(1);
            Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
            Assert.Equal(5f, r.In(() => crowbar.force));
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void FantasyStacksDoNotMerge()
    {
        var (r, _, _) = Room(17308);
        var a = Make<obj_item_stack_sheet_mineral_mythril>(r);
        var b = Make<obj_item_stack_sheet_mineral_mythril>(r, 5, 4);
        Assert.NotNull(Fantasy(r, a));
        Assert.False(r.In(() => Dm.truthy(a.can_merge(b))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThePrefixesAddTheirElementsAndRemoveThem()
    {
        var (r, _, _) = Room(17309);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_vampiric>(r));
        Assert.StartsWith("vampiric ", r.In(() => crowbar.name), StringComparison.Ordinal);
        Assert.True(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ON_HIT_EFFECT])), "the lifesteal element listens");
        r.In(() => qdel(comp));
        r.Step(1);
        Assert.False(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ON_HIT_EFFECT])), "the lifesteal element is gone");

        comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_thunderfury>(r));
        Assert.Equal("Thunderfury, Blessed pocket crowbar +4", r.In(() => crowbar.name));
        Assert.True(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ITEM_AFTERATTACK])), "the chain lightning listens");
        r.In(() => qdel(comp));
        r.Step(1);
        Assert.False(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ITEM_AFTERATTACK])), "the chain lightning is gone");

        comp = Enchant(r, crowbar, 2, Affix<datum_fantasy_affix_beautiful>(r));
        Assert.True(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ENTER_AREA])), "the beauty element listens");
        r.In(() => qdel(comp));
        r.Step(1);
        Assert.False(r.In(() => Dm.truthy(crowbar._listen_lookup?[COMSIG_ENTER_AREA])), "the beauty element is gone");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void APyromanticWeaponSetsItsTargetOnFire()
    {
        var (r, _, bob) = Room(17310);
        mob_living_carbon_human victim = r.In(() => Dm.@new<mob_living_carbon_human>(locate(4, 4, 1)));
        r.Step(2);
        var crowbar = Make<obj_item_crowbar>(r, 3, 4);
        Enchant(r, crowbar, 3, Affix<datum_fantasy_affix_pyromantic>(r));
        Assert.Equal("pyromantic pocket crowbar +3", r.In(() => crowbar.name));
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_igniter))));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(crowbar)))));
        r.In(() => Waiting.NoSleep(crowbar.melee_attack_chain(bob, victim)));
        r.Step(2);
        Assert.True(r.In(() => victim.fire_stacks) > 0, "the hit adds fire stacks");
        Assert.True(r.In(() => Dm.truthy(victim.on_fire)), "and lights them");
    }

    [Fact]
    public void ASoulStealingItemSaysSoOnExamine()
    {
        var (r, _, bob) = Room(17311);
        // soul-stealing takes only an item without force or storage
        var coin = Make<obj_item_paper>(r);
        datum_component_fantasy comp = Enchant(r, coin, 1, Affix<datum_fantasy_affix_soul_stealer>(r));
        Assert.StartsWith("soul-", r.In(() => coin.name), StringComparison.Ordinal);
        var seen = r.In(() => Waiting.NoSleep(coin.examine(bob)) as DmList);
        var lines = r.In(() => Dm.each(seen).Select(o => Dm.str(o)).ToList());
        Assert.Contains(lines, l => l.Contains("It will steal the soul", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("It has not consumed any souls yet.", StringComparison.Ordinal));
        r.In(() => qdel(comp));
        r.Step(1);
        Assert.Null(r.In(() => coin.GetComponent(typeof(datum_component_soul_stealer))));
        r.AssertNoRuntimes();
    }
}
