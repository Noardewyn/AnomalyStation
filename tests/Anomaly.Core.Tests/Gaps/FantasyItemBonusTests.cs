using System.Reflection;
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
/// The items' own fantasy bonuses: a grenade's blast, a storage's room, the gloves' insulation, the handcuffs' speed, the armor's
/// weight, a container's volume, a mop's speed and a magic gun's charges grow with the quality of a fantasy component and go back
/// when it is removed, and each item's list of recorded changes ends empty (tg's unit test modify_fantasy_variable).
/// </summary>
public class FantasyItemBonusTests
{
    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Listen(r);
        mob_living_carbon_human bob = r.Join(3, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static T Make<T>(AudioRoom r, int x = 4, int y = 4) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(locate(x, y, 1)));
        r.Step(2);
        return thing;
    }

    /// Adds a fantasy component of the given quality with a cosmetic prefix only (no affix list would roll random affixes).
    private static datum_component_fantasy Enchant(AudioRoom r, obj_item item, int quality)
    {
        r.In(() => Waiting.NoSleep(item.AddComponent(typeof(datum_component_fantasy), quality, Dm.list(Dm.@new<datum_fantasy_affix_cosmetic_prefixes>()))));
        r.Step(2);
        return r.In(() => item.GetComponent(typeof(datum_component_fantasy)) as datum_component_fantasy);
    }

    private static void Disenchant(AudioRoom r, datum_component_fantasy comp)
    {
        r.In(() => qdel(comp));
        r.Step(2);
    }

    private static void Bonus(AudioRoom r, obj_item item, int bonus) => r.In(() => Waiting.NoSleep(item.apply_fantasy_bonuses(bonus)));

    private static void Unbonus(AudioRoom r, obj_item item, int bonus) => r.In(() => Waiting.NoSleep(item.remove_fantasy_bonuses(bonus)));

    [Fact]
    public void AGrenadesBlastGrowsWithItsQualityAndShrinksBackWhenTheEnchantmentGoes()
    {
        var (r, _) = Room(17322);
        var bomb = Make<obj_item_grenade_syndieminibomb>(r);
        datum_component_fantasy comp = Enchant(r, bomb, 10);
        Assert.EndsWith("syndicate minibomb +10", r.In(() => bomb.name), StringComparison.Ordinal);
        // _grenade.dm:87: round(10 / 10), round(10 / 5), round(10 / 2) on top of 1, 2 and 4; the flame stays
        Assert.Equal(2f, r.In(() => bomb.ex_dev));
        Assert.Equal(4f, r.In(() => bomb.ex_heavy));
        Assert.Equal(9f, r.In(() => bomb.ex_light));
        Assert.Equal(2f, r.In(() => bomb.ex_flame));

        Disenchant(r, comp);
        Assert.Equal("syndicate minibomb", r.In(() => bomb.name)); // the prefix goes with it
        Assert.Equal(1f, r.In(() => bomb.ex_dev));
        Assert.Equal(2f, r.In(() => bomb.ex_heavy));
        Assert.Equal(4f, r.In(() => bomb.ex_light));
        Assert.Null(r.In(() => bomb.fantasy_modifications));

        // a bad quality takes the blast no lower than nothing, and gives back only what it took
        comp = Enchant(r, bomb, -20);
        Assert.Equal(0f, r.In(() => bomb.ex_dev));
        Assert.Equal(0f, r.In(() => bomb.ex_heavy));
        Assert.Equal(0f, r.In(() => bomb.ex_light));
        Disenchant(r, comp);
        Assert.Equal(1f, r.In(() => bomb.ex_dev));
        Assert.Equal(2f, r.In(() => bomb.ex_heavy));
        Assert.Equal(4f, r.In(() => bomb.ex_light));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void EachGrenadeKindScalesItsOwnPayload()
    {
        var (r, _) = Room(17323);
        var flash = Make<obj_item_grenade_flashbang>(r);
        var hypno = Make<obj_item_grenade_hypnotic>(r);
        var chem = Make<obj_item_grenade_chem_grenade>(r);
        var cluster = Make<obj_item_grenade_clusterbuster>(r);
        var c4 = Make<obj_item_grenade_c4>(r);

        Bonus(r, flash, 5);
        Bonus(r, hypno, 5);
        Bonus(r, chem, 5);
        Bonus(r, cluster, 5);
        Bonus(r, c4, 10);
        Assert.Equal(12f, r.In(() => flash.flashbang_range));
        Assert.Equal(12f, r.In(() => hypno.flashbang_range));
        Assert.Equal(1.5f, r.In(() => chem.threatscale), 3);
        Assert.Equal(6f, r.In(() => cluster.min_spawned));
        Assert.Equal(10f, r.In(() => cluster.max_spawned));
        // plastic.dm:34: C4's three blast sizes 0, 0, 3 grow by round(10 / 10), round(10 / 5), round(10 / 2)
        Assert.Equal(new[] { 1f, 2f, 8f }, r.In(() => new[] { Dm.num(c4.boom_sizes[1]), Dm.num(c4.boom_sizes[2]), Dm.num(c4.boom_sizes[3]) }));
        // a flashbang has no blast of its own: its override leaves the base's explosion alone
        Assert.Equal(0f, r.In(() => flash.ex_light));

        Unbonus(r, flash, 5);
        Unbonus(r, hypno, 5);
        Unbonus(r, chem, 5);
        Unbonus(r, cluster, 5);
        Unbonus(r, c4, 10);
        Assert.Equal(7f, r.In(() => flash.flashbang_range));
        Assert.Equal(7f, r.In(() => hypno.flashbang_range));
        Assert.Equal(1f, r.In(() => chem.threatscale), 3);
        Assert.Equal(4f, r.In(() => cluster.min_spawned));
        Assert.Equal(8f, r.In(() => cluster.max_spawned));
        Assert.Equal(new[] { 0f, 0f, 3f }, r.In(() => new[] { Dm.num(c4.boom_sizes[1]), Dm.num(c4.boom_sizes[2]), Dm.num(c4.boom_sizes[3]) }));
        foreach (obj_item item in new obj_item[] { flash, hypno, chem, cluster, c4 })
            Assert.Null(r.In(() => item.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGoodStorageHoldsMoreAndBiggerThingsUntilTheEnchantmentGoes()
    {
        var (r, _) = Room(17324);
        var box = Make<obj_item_storage_box>(r);
        float slots = r.In(() => box.atom_storage.max_slots);
        float total = r.In(() => box.atom_storage.max_total_storage);
        float specific = r.In(() => box.atom_storage.max_specific_storage);
        Assert.True(specific < WEIGHT_CLASS_BULKY);

        datum_component_fantasy comp = Enchant(r, box, 11);
        Assert.Equal(slots + 5, r.In(() => box.atom_storage.max_slots));
        Assert.Equal(total + 5, r.In(() => box.atom_storage.max_total_storage));
        Assert.Equal((float)WEIGHT_CLASS_BULKY, r.In(() => box.atom_storage.max_specific_storage));
        Disenchant(r, comp);
        Assert.Equal(slots, r.In(() => box.atom_storage.max_slots));
        Assert.Equal(total, r.In(() => box.atom_storage.max_total_storage));
        Assert.Equal(specific, r.In(() => box.atom_storage.max_specific_storage));

        // storage.dm:76: -10 and below make it small; tg's -15 branch after it is never reached
        comp = Enchant(r, box, -16);
        Assert.Equal((float)WEIGHT_CLASS_SMALL, r.In(() => box.atom_storage.max_specific_storage));
        Disenchant(r, comp);
        Assert.Equal(slots, r.In(() => box.atom_storage.max_slots));
        Assert.Equal(specific, r.In(() => box.atom_storage.max_specific_storage));
        Assert.Null(r.In(() => box.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    private static bool HasFishingElement(AudioRoom r, obj_item item) => r.In(() =>
    {
        object listeners = item._listen_lookup?[COMSIG_ITEM_EQUIPPED];
        return listeners is datum_element_adjust_fishing_difficulty
            || (listeners is DmList many && Dm.each<object>(many).Any(l => l is datum_element_adjust_fishing_difficulty));
    });

    [Fact]
    public void GlovesConductLessWithABetterQualityAndInsulatedGlovesKeepTheirFishingMalus()
    {
        var (r, _) = Room(17325);
        var black = Make<obj_item_clothing_gloves_color_black>(r);
        float siemens = r.In(() => black.siemens_coefficient);
        datum_component_fantasy comp = Enchant(r, black, -5);
        Assert.Equal(siemens + 0.5f, r.In(() => black.siemens_coefficient), 3);
        Disenchant(r, comp);
        Assert.Equal(siemens, r.In(() => black.siemens_coefficient), 3);

        var yellow = Make<obj_item_clothing_gloves_color_yellow>(r);
        Assert.True(HasFishingElement(r, yellow), "insulated gloves make fishing harder");
        comp = Enchant(r, yellow, 10);
        Assert.Equal(0f, r.In(() => yellow.siemens_coefficient));
        // insulated.dm:26 removes the element by its type alone; the element is bespoke (keyed by its modifier), so tg's call finds
        // nothing to remove and a +10 pair still hinders fishing; the removal's re-adding attaches the same element again
        Assert.True(HasFishingElement(r, yellow), "tg's removal by type alone leaves the bespoke element");
        Disenchant(r, comp);
        Assert.True(HasFishingElement(r, yellow), "and it is still there when the enchantment goes");
        Assert.Null(r.In(() => yellow.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void GoodHandcuffsCuffFasterButNeverInstantly()
    {
        var (r, _) = Room(17326);
        var cuffs = Make<obj_item_restraints_handcuffs>(r);
        Assert.Equal(40f, r.In(() => cuffs.handcuff_time));
        datum_component_fantasy comp = Enchant(r, cuffs, 10);
        Assert.Equal(20f, r.In(() => cuffs.handcuff_time));
        Disenchant(r, comp);
        Assert.Equal(40f, r.In(() => cuffs.handcuff_time));
        // handcuffs.dm:70: never under 0.3 seconds
        comp = Enchant(r, cuffs, 25);
        Assert.Equal(3f, r.In(() => cuffs.handcuff_time), 3);
        Disenchant(r, comp);
        Assert.Equal(40f, r.In(() => cuffs.handcuff_time), 3);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void BadArmorSlowsItsWearerAtOnceAndStopsWhenTheCurseGoes()
    {
        var (r, bob) = Room(17327);
        var vest = Make<obj_item_clothing_suit_armor_vest>(r);
        r.In(() => Waiting.NoSleep(bob.equip_to_slot_or_del(vest, ITEM_SLOT_OCLOTHING)));
        r.Step(2);
        float slowdown = r.In(() => vest.slowdown);
        Assert.Equal(0f, slowdown);
        Assert.False(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_equipment_speedmod)))));

        datum_component_fantasy comp = Enchant(r, vest, -10);
        Assert.Equal(1f, r.In(() => vest.slowdown), 3);
        Assert.True(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_equipment_speedmod)))), "the wearer is slowed at once");
        Disenchant(r, comp);
        Assert.Equal(0f, r.In(() => vest.slowdown), 3);
        Assert.False(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_equipment_speedmod)))), "and no longer");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AContainersVolumeGrowsByTenUnitsAPointAndKeepsFiveAtLeast()
    {
        var (r, _) = Room(17328);
        var beaker = Make<obj_item_reagent_containers_cup_beaker>(r);
        Assert.Equal(50f, r.In(() => ((datum_reagents)beaker.reagents).maximum_volume));
        datum_component_fantasy comp = Enchant(r, beaker, 3);
        Assert.Equal(80f, r.In(() => ((datum_reagents)beaker.reagents).maximum_volume));
        Assert.Equal(80f, r.In(() => beaker.volume));
        Disenchant(r, comp);
        Assert.Equal(50f, r.In(() => ((datum_reagents)beaker.reagents).maximum_volume));
        Assert.Equal(50f, r.In(() => beaker.volume));

        comp = Enchant(r, beaker, -10);
        Assert.Equal(5f, r.In(() => ((datum_reagents)beaker.reagents).maximum_volume));
        Disenchant(r, comp);
        Assert.Equal(50f, r.In(() => ((datum_reagents)beaker.reagents).maximum_volume));
        Assert.Null(r.In(() => beaker.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGoodMopMopsFaster()
    {
        var (r, _) = Room(17329);
        var mop = Make<obj_item_mop>(r);
        Assert.Equal(15f, r.In(() => mop.mopspeed));
        datum_component_fantasy comp = Enchant(r, mop, 5);
        Assert.Equal(10f, r.In(() => mop.mopspeed));
        Disenchant(r, comp);
        Assert.Equal(15f, r.In(() => mop.mopspeed));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AGoodMagicGunHoldsMoreChargesAndRechargesSooner()
    {
        var (r, _) = Room(17330);
        var hook = Make<obj_item_gun_magic_hook>(r);
        float rate = r.In(() => hook.recharge_rate), max = r.In(() => hook.max_charges), charges = r.In(() => hook.charges);
        datum_component_fantasy comp = Enchant(r, hook, 3);
        Assert.Equal(Math.Max(1, rate - 3), r.In(() => hook.recharge_rate));
        Assert.Equal(max + 3, r.In(() => hook.max_charges));
        Assert.Equal(charges + 3, r.In(() => hook.charges));
        Disenchant(r, comp);
        Assert.Equal(rate, r.In(() => hook.recharge_rate));
        Assert.Equal(max, r.In(() => hook.max_charges));
        Assert.Equal(charges, r.In(() => hook.charges));
        Assert.Null(r.In(() => hook.fantasy_modifications));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACursedIdCardLosesItsAccess()
    {
        var (r, _) = Room(17331);
        var card = Make<obj_item_card_id>(r);
        r.In(() => card.add_access(Dm.list(ACCESS_MAINT_TUNNELS), mode: FORCE_ADD_ALL));
        Assert.True(r.In(() => Dm.@in(ACCESS_MAINT_TUNNELS, card.access)));
        Enchant(r, card, -10);
        Assert.False(r.In(() => Dm.@in(ACCESS_MAINT_TUNNELS, card.access)));
        r.AssertNoRuntimes();
    }

    /// <summary>
    /// tg's unit test modify_fantasy_variable (modules/unit_tests/modify_fantasy_variable.dm): applying and removing the bonuses at
    /// 5, -5, 500 and -500 leaves an item's fantasy_modifications as long as it was. ADAPTED: tg runs it over every item type; here
    /// it runs over the item types that declare their own bonuses (the base item's are covered by every type), in the harness room.
    /// </summary>
    [Fact]
    public void EveryItemThatDeclaresItsOwnBonusesLeavesNoModificationBehind()
    {
        var (r, _) = Room(17332);
        string[] procs = { nameof(obj_item.apply_fantasy_bonuses), nameof(obj_item.remove_fantasy_bonuses), nameof(obj_item_grenade.apply_grenade_fantasy_bonuses), nameof(obj_item_grenade.remove_grenade_fantasy_bonuses) };
        var types = typeof(obj_item).Assembly.GetTypes()
            .Where(t => typeof(obj_item).IsAssignableFrom(t) && t != typeof(obj_item) && !t.IsAbstract)
            .Where(t => !t.IsDefined(typeof(DmGeneratedOnlyAttribute), inherit: false) && !t.IsDefined(typeof(DmInertAttribute), inherit: false))
            .Where(t => procs.Any(p => t.GetMethod(p, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) != null))
            .OrderBy(t => t.Name)
            .ToList();
        Assert.True(types.Count >= 20, "found only " + types.Count + " types");

        var failures = new List<string>();
        foreach (Type path in types)
        {
            var thing = r.In(() => Dm.@new(path, locate(5, 5, 1)) as obj_item);
            r.Step(1);
            int extant = r.In(() => (int)Dm.length(thing.fantasy_modifications));
            foreach (int bonus in new[] { 5, -5, 500, -500 })
            {
                Bonus(r, thing, bonus);
                Unbonus(r, thing, bonus);
                int now = r.In(() => (int)Dm.length(thing.fantasy_modifications));
                if (now != extant)
                    failures.Add(path.Name + " at " + bonus + ": " + now + " modifications, " + extant + " before");
            }
            r.In(() => qdel(thing, force: TRUE));
            r.Step(1);
        }
        Assert.Empty(failures);
        r.AssertNoRuntimes();
    }
}
