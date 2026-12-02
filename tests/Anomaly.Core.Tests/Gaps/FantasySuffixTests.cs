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
/// The fantasy suffixes (tg's datums/components/fantasy/suffixes.dm): each puts its words after an item's name and adds its
/// component or element (a bane, a summoning, shrapnel, knockback, a squeak, a curse, speed, spooks, a click slow); removing
/// the fantasy component takes them away again.
/// </summary>
public class FantasySuffixTests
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

    private static void Disenchant(AudioRoom r, datum_component_fantasy comp)
    {
        r.In(() => qdel(comp));
        r.Step(2);
    }

    private static T Affix<T>(AudioRoom r) where T : datum_fantasy_affix => r.In(() => Dm.@new<T>());

    private static bool Listens(AudioRoom r, datum thing, string signal) => r.In(() => Dm.truthy(thing._listen_lookup?[signal]));

    [Fact]
    public void TheCosmeticSuffixNamesTheItemAndAHighQualityGlows()
    {
        var (r, _, _) = Room(17312);
        var cosmetic = Affix<datum_fantasy_affix_cosmetic_suffixes>(r);
        Assert.Equal(260f, r.In(() => Dm.num(cosmetic.weight)));
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 15, cosmetic);
        string name = r.In(() => crowbar.name);
        Assert.StartsWith("pocket crowbar of ", name, StringComparison.Ordinal);
        Assert.EndsWith(" +15", name, StringComparison.Ordinal);
        string suffix = name["pocket crowbar of ".Length..^" +15".Length];
        Assert.True(r.In(() => Dm.@in(suffix, cosmetic.goodSuffixes)), suffix + " is a good suffix");
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_unusual_effect))));

        Disenchant(r, comp);
        Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
        // tg does not count the glow among the applied components, so it stays
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_unusual_effect))));

        var plain = Make<obj_item_crowbar>(r, 5, 4);
        Enchant(r, plain, -2, Affix<datum_fantasy_affix_cosmetic_suffixes>(r));
        string bad = r.In(() => plain.name)["pocket crowbar of ".Length..^" -2".Length];
        Assert.True(r.In(() => Dm.@in(bad, cosmetic.badSuffixes)), bad + " is a bad suffix");
        Assert.Null(r.In(() => plain.GetComponent(typeof(datum_component_unusual_effect))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABaneSuffixSlaysTheTypeItNames()
    {
        var (r, _, bob) = Room(17313);
        var crowbar = Make<obj_item_crowbar>(r);
        var bane = Affix<datum_fantasy_affix_bane>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 3, bane);
        string name = r.In(() => crowbar.name);
        Assert.StartsWith("pocket crowbar of ", name, StringComparison.Ordinal);
        Assert.EndsWith(" slaying +3", name, StringComparison.Ordinal);
        // a bane may be added more than once, so it is read from the list of them
        var component = r.In(() => (crowbar.GetComponents(typeof(datum_component_bane)) as DmList)?[1] as datum_component_bane);
        Assert.NotNull(component);
        Assert.Equal(2f, r.In(() => component.damage_multiplier));
        Assert.NotNull(r.In(() => component.should_bane_callback));
        // the slaying is for the named mob type, or for a human of the named species
        Assert.True(r.In(() => Dm.truthy(bane.is_slain_type(typeof(mob_living_carbon_human), bob))));
        Assert.True(r.In(() => Dm.truthy(bane.is_slain_type(typeof(datum_species_human), bob))));
        Assert.False(r.In(() => Dm.truthy(bane.is_slain_type(typeof(datum_species_lizard), bob))));
        Assert.False(r.In(() => Dm.truthy(bane.is_slain_type(typeof(mob_living_simple_animal), bob))));

        Disenchant(r, comp);
        Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
        Assert.Equal(0f, r.In(() => Dm.length(crowbar.GetComponents(typeof(datum_component_bane)))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASummoningSuffixCallsUpMobsToItsLimit()
    {
        var (r, feed, bob) = Room(17314);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_summoning>(r));
        Assert.EndsWith(" summoning +4", r.In(() => crowbar.name), StringComparison.Ordinal);
        var summoning = r.In(() => crowbar.GetComponent(typeof(datum_component_summoning)) as datum_component_summoning);
        Assert.NotNull(summoning);
        // quality 4: two mobs at most, one every 30 - 3 * 4 seconds
        Assert.Equal(2f, r.In(() => Dm.num(summoning.max_mobs)));
        Assert.Equal(18 * 10f, r.In(() => Dm.num(summoning.spawn_delay)));
        Type picked = r.In(() => summoning.mob_types[1] as Type);
        Assert.False(typeof(mob_living_simple_animal_hostile_megafauna).IsAssignableFrom(picked), picked.Name);
        Assert.False(typeof(mob_living_basic_boss).IsAssignableFrom(picked), picked.Name);

        // the summons themselves, of a type known to behave in a bare room
        r.In(() => summoning.mob_types = Dm.list(typeof(mob_living_basic_mouse)));
        turf spot = r.In(() => locate(6, 4, 1) as turf);
        r.In(() => summoning.do_spawn_mob(spot, bob));
        r.Step(2);
        Assert.Equal(1f, r.In(() => Dm.length(summoning.spawned_mobs)));
        Assert.True(feed.Any("appears out of nowhere!"), "the summon is announced");
        // the cooldown holds the next one back
        r.In(() => summoning.do_spawn_mob(spot, bob));
        Assert.Equal(1f, r.In(() => Dm.length(summoning.spawned_mobs)));
        r.Step(19 * Second);
        r.In(() => summoning.do_spawn_mob(spot, bob));
        r.Step(2);
        Assert.Equal(2f, r.In(() => Dm.length(summoning.spawned_mobs)));
        r.Step(19 * Second);
        r.In(() => summoning.do_spawn_mob(spot, bob));
        Assert.Equal(2f, r.In(() => Dm.length(summoning.spawned_mobs)));
        // a dead summon frees its place
        var first = r.In(() => summoning.spawned_mobs[1] as mob_living);
        r.In(() => Waiting.NoSleep(first.death()));
        r.Step(2);
        Assert.Equal(1f, r.In(() => Dm.length(summoning.spawned_mobs)));

        Disenchant(r, comp);
        Assert.Null(r.In(() => crowbar.GetComponent(typeof(datum_component_summoning))));
        Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AShrapnelSuffixFitsOnlyGunsAndBurstsAroundWhatItHits()
    {
        var (r, _, bob) = Room(17315);
        var shrapnel = Affix<datum_fantasy_affix_shrapnel>(r);
        var crowbar = Make<obj_item_crowbar>(r);
        var gun = Make<obj_item_gun_energy_disabler>(r, 5, 4);
        Assert.False(r.In(() => Dm.truthy(shrapnel.validate(crowbar))));
        Assert.True(r.In(() => Dm.truthy(shrapnel.validate(gun))));

        datum_component_fantasy comp = Enchant(r, gun, 2, shrapnel);
        Assert.EndsWith(" shrapnel +2", r.In(() => gun.name), StringComparison.Ordinal);
        var mirv = r.In(() => gun.GetComponent(typeof(datum_component_mirv)) as datum_component_mirv);
        Assert.NotNull(mirv);
        Assert.True(typeof(obj_projectile).IsAssignableFrom(r.In(() => mirv.projectile_type)));
        Assert.True(Listens(r, gun, COMSIG_PROJECTILE_ON_HIT), "the gun's hits burst");

        // a burst of radius 1 fires one projectile at each of the eight turfs around the target
        r.In(() => mirv.projectile_type = typeof(obj_projectile_beam_disabler));
        int before = r.In(() => Dm.each<obj_projectile>(world.contents).Count());
        r.In(() => Waiting.NoSleep(mirv.do_shrapnel(bob, locate(6, 6, 1) as turf)));
        int fired = r.In(() => Dm.each<obj_projectile>(world.contents).Count()) - before;
        Assert.InRange(fired, 1, 8);
        r.Step(2 * Second);

        Disenchant(r, comp);
        Assert.Null(r.In(() => gun.GetComponent(typeof(datum_component_mirv))));
        Assert.False(Listens(r, gun, COMSIG_PROJECTILE_ON_HIT), "the burst is gone");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void StrengthDootingAndTheWindseekerAddTheirElementsAndRemoveThem()
    {
        var (r, _, _) = Room(17316);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_strength>(r));
        Assert.Equal("pocket crowbar of strength +4", r.In(() => crowbar.name));
        Assert.True(Listens(r, crowbar, COMSIG_ITEM_AFTERATTACK), "the knockback listens");
        Disenchant(r, comp);
        Assert.False(Listens(r, crowbar, COMSIG_ITEM_AFTERATTACK), "the knockback is gone");

        comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_doot>(r));
        string name = r.In(() => crowbar.name);
        Assert.Contains(name, new[] { "pocket crowbar of dooting +4", "pocket crowbar of spooks +4", "pocket crowbar of rattling +4", "pocket crowbar of the bones +4" });
        Assert.True(Listens(r, crowbar, COMSIG_ITEM_ATTACK), "the spooks listen");
        Disenchant(r, comp);
        Assert.False(Listens(r, crowbar, COMSIG_ITEM_ATTACK), "the spooks are gone");

        comp = Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_windseeker>(r));
        Assert.Equal("pocket crowbar of the Windseeker +4", r.In(() => crowbar.name));
        Assert.True(Listens(r, crowbar, COMSIG_ITEM_AFTERATTACK), "the click slow listens");
        Disenchant(r, comp);
        Assert.False(Listens(r, crowbar, COMSIG_ITEM_AFTERATTACK), "the click slow is gone");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AWindseekerHitSlowsTheTargetsClicks()
    {
        var (r, _, bob) = Room(17317);
        mob_living_carbon_human victim = r.In(() => Dm.@new<mob_living_carbon_human>(locate(4, 4, 1)));
        r.Step(2);
        var crowbar = Make<obj_item_crowbar>(r, 3, 4);
        Enchant(r, crowbar, 4, Affix<datum_fantasy_affix_windseeker>(r));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(crowbar)))));
        r.In(() => Waiting.NoSleep(crowbar.melee_attack_chain(bob, victim)));
        r.Step(2);
        var slow = r.In(() => victim.has_status_effect(typeof(datum_status_effect_cd_slow)) as datum_status_effect_cd_slow);
        Assert.NotNull(slow);
        // quality 4: round(sqrt(4) * 0.1, 0.1)
        Assert.Equal(0.2f, r.In(() => Dm.num(slow.nextmove_adjust())), 3);
        r.Step(5 * Second);
        Assert.Null(r.In(() => victim.has_status_effect(typeof(datum_status_effect_cd_slow))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheFoolHonks()
    {
        var (r, _, _) = Room(17318);
        var crowbar = Make<obj_item_crowbar>(r);
        datum_component_fantasy comp = Enchant(r, crowbar, -2, Affix<datum_fantasy_affix_fool>(r));
        Assert.Equal("pocket crowbar of the fool -2", r.In(() => crowbar.name));
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_squeak))));
        Disenchant(r, comp);
        Assert.Null(r.In(() => crowbar.GetComponent(typeof(datum_component_squeak))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCurseOfHungerStartsOnlyOnTheFloorAndAnnouncesItselfOnPickup()
    {
        var (r, feed, bob) = Room(17319);
        var hunger = Affix<datum_fantasy_affix_curse_of_hunger>(r);
        var held = Make<obj_item_crowbar>(r, 3, 4);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.put_in_active_hand(held)))));
        Assert.False(r.In(() => Dm.truthy(hunger.validate(held))), "not on someone");

        var crowbar = Make<obj_item_crowbar>(r);
        Assert.True(r.In(() => Dm.truthy(hunger.validate(crowbar))));
        datum_component_fantasy comp = Enchant(r, crowbar, -3, hunger);
        string name = r.In(() => crowbar.name);
        Assert.StartsWith("pocket crowbar", name, StringComparison.Ordinal);
        Assert.EndsWith(" -3", name, StringComparison.Ordinal);
        Assert.NotNull(r.In(() => crowbar.GetComponent(typeof(datum_component_curse_of_hunger))));

        r.In(() => Waiting.NoSleep(bob.dropItemToGround(held)));
        r.In(() => Waiting.NoSleep(crowbar.pickup(bob)));
        r.Step(2);
        Assert.True(feed.Any("pocket crowbar is cursed with the curse of hunger!"), "the curse is announced");
        Assert.NotNull(r.In(() => crowbar.get_filter("cursed_item")));
        // the quality stays at the end of the name; tg renames it with the item embedded in the text ("[cursed_item][new_name]"),
        // which puts "The" before an improper name
        Assert.Equal("The " + name, r.In(() => crowbar.name));

        Disenchant(r, comp);
        Assert.Null(r.In(() => crowbar.GetComponent(typeof(datum_component_curse_of_hunger))));
        Assert.Equal("pocket crowbar", r.In(() => crowbar.name));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCurseOfPolymorphFitsClothesOffABodyAndDropsOffWhenWorn()
    {
        var (r, feed, bob) = Room(17320);
        var polymorph = Affix<datum_fantasy_affix_curse_of_polymorph>(r);
        var crowbar = Make<obj_item_crowbar>(r);
        Assert.False(r.In(() => Dm.truthy(polymorph.validate(crowbar))), "only clothing");
        var shoes = Make<obj_item_clothing_shoes_sneakers>(r);
        Assert.True(r.In(() => Dm.truthy(polymorph.validate(shoes))));

        datum_component_fantasy comp = Enchant(r, shoes, -1, polymorph);
        Assert.EndsWith(" -1", r.In(() => shoes.name), StringComparison.Ordinal);
        var curse = r.In(() => shoes.GetComponent(typeof(datum_component_curse_of_polymorph)) as datum_component_curse_of_polymorph);
        Assert.NotNull(curse);
        Assert.Contains(r.In(() => Dm.str(curse.polymorph_type)), new[] { WABBAJACK_MONKEY, WABBAJACK_ROBOT, WABBAJACK_SLIME, WABBAJACK_XENO, WABBAJACK_HUMAN, WABBAJACK_ANIMAL });

        Disenchant(r, comp);
        Assert.Null(r.In(() => shoes.GetComponent(typeof(datum_component_curse_of_polymorph))));

        // worn, the curse drops the item and changes its wearer
        r.In(() => Waiting.NoSleep(shoes.AddComponent(typeof(datum_component_curse_of_polymorph), WABBAJACK_MONKEY)));
        r.In(() => { if (bob.shoes != null) Waiting.NoSleep(bob.dropItemToGround(bob.shoes as obj_item, TRUE)); });
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(shoes, ITEM_SLOT_FEET)))));
        r.Step(5 * Second);
        Assert.True(r.In(() => isturf(shoes.loc)), "the cursed shoes fall off");
        // the random transformation itself (living.dm:1489) waits for the wizard: its stub reports a runtime
        Assert.All(r.Room.RuntimeText, t => Assert.Contains("wabbajack", t, StringComparison.Ordinal));
    }

    [Fact]
    public void TheSpeedSuffixFitsOnlyShoesAndQuickensThem()
    {
        var (r, _, _) = Room(17321);
        var speed = Affix<datum_fantasy_affix_speed>(r);
        var crowbar = Make<obj_item_crowbar>(r);
        Assert.False(r.In(() => Dm.truthy(speed.validate(crowbar))));
        var shoes = Make<obj_item_clothing_shoes_sneakers>(r);
        Assert.True(r.In(() => Dm.truthy(speed.validate(shoes))));

        datum_component_fantasy comp = Enchant(r, shoes, 5, speed);
        Assert.EndsWith(" of speed +5", r.In(() => shoes.name), StringComparison.Ordinal);
        Assert.Equal(-1f, r.In(() => shoes.slowdown), 3);
        Disenchant(r, comp);
        Assert.Equal(0f, r.In(() => shoes.slowdown), 3);
        r.AssertNoRuntimes();
    }
}
