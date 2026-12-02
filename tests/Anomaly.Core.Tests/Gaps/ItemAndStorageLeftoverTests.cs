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
/// The items' and martial arts' leftovers: a welder rigged with plasma blows up when switched on, a CQC user sends a touch spell back
/// at its caster and smashes the table he slams a man onto, nobody beats a mess in combat mode, the living duffel bag sticks to its
/// wearer, eats food and bites him until poison makes it let go, the spess knife unfolds its tools from a radial, and the carpskin bag
/// and the Easter basket keep to their own kinds of things.
/// </summary>
public class ItemAndStorageLeftoverTests
{
    private const int Ty = 4;

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(13, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(3, Ty, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        r.Step(Second);
        return (r, feed, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T thing = r.In(() => Dm.@new<T>(who.loc));
        r.Step(2);
        r.In(() =>
        {
            if (who.get_active_held_item() is obj_item held)
                Waiting.NoSleep(who.dropItemToGround(held));
            Assert.True(Dm.truthy(Waiting.NoSleep(who.put_in_active_hand(thing))));
        });
        return thing;
    }

    private static void PickRadial(AudioRoom r, mob who, string name)
    {
        r.Step(2);
        (long id, int index) = r.In(() =>
        {
            datum_radial_menu menu = Dm.each_cast<datum_radial_menu>(who.client.dm_radial_menus).SingleOrDefault();
            Assert.True(menu != null, "no radial menu");
            int i = menu.dm_elements.FindIndex(e => e.Name != null && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            Assert.True(i >= 0, "no slice " + name + " in " + string.Join(", ", menu.dm_elements.Select(e => e.Name)));
            return (menu.dm_id, i + 1);
        });
        r.Command(() => ClientSeam.RadialPick(who.client, id, index));
        r.Step(6); // the radial's wait resumes, then the pick runs
    }

    private static List<string> Overlays(AudioRoom r, atom a) => r.In(() => Dm.each(a.overlays).Select(o => o is IDmAppearance x ? x.icon_state : Dm.str(o)).ToList());

    [Fact]
    public void AWelderRiggedWithPlasmaBlowsUpWhenSwitchedOnAndAPlainOneLights()
    {
        var (r, _, bob) = Room(16920);
        var plain = Hold<obj_item_weldingtool>(r, bob);
        r.Command(() => Waiting.Detach(plain.attack_self(bob)));
        r.Step(2);
        Assert.False(r.In(() => QDELETED(plain)));
        Assert.True(r.In(() => Dm.truthy(plain.welding)), "a plain welder lights");
        r.In(() => qdel(plain));

        var rigged = Hold<obj_item_weldingtool>(r, bob);
        r.In(() =>
        {
            // a full tank takes nothing more: pour some fuel out for the plasma
            var tank = (datum_reagents)rigged.reagents;
            Waiting.NoSleep(tank.remove_reagent(typeof(datum_reagent_fuel), 5));
            Waiting.NoSleep(tank.add_reagent(typeof(datum_reagent_toxin_plasma), 5));
            Assert.True(Dm.truthy(tank.has_reagent(typeof(datum_reagent_toxin_plasma))));
        });
        r.Command(() => Waiting.Detach(rigged.attack_self(bob)));
        r.Step(Second);
        Assert.True(r.In(() => QDELETED(rigged)), "the rigged welder blew up");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACqcUserSendsATouchSpellBackAtItsCasterAndSmashesTheTableHeSlamsAManOnto()
    {
        var (r, feed, bob) = Room(16921);
        mob_living_carbon_human rob = r.Join(4, Ty, "Rob");
        r.Step(2);
        r.In(() => Waiting.NoSleep(Dm.@new<datum_martial_art_cqc>().teach(bob)));
        var hand = r.In(() =>
        {
            var spell = Dm.@new<datum_action_cooldown_spell_touch_shock>(rob);
            Waiting.NoSleep(spell.Grant(rob));
            Assert.True(Dm.truthy(Waiting.NoSleep(spell.create_hand(rob))));
            return spell.attached_hand as obj_item_melee_touch_attack;
        });
        float robStamina = r.In(() => Dm.num(rob.get_stamina_loss()));
        float bobStamina = r.In(() => Dm.num(bob.get_stamina_loss()));

        object result = r.In(() => Waiting.NoSleep(bob.attackby(hand, rob)));
        r.Step(Second);
        Assert.Equal(COMPONENT_NO_AFTERATTACK, Dm.num(result));
        string robName = r.In(() => Dm.str(rob.name));
        Assert.True(feed.Any("twists " + robName + "'s arm"), "the twist is told");
        Assert.True(r.In(() => Dm.num(rob.get_stamina_loss())) >= robStamina + 20, "the caster took his own shock");
        Assert.Equal(bobStamina, r.In(() => Dm.num(bob.get_stamina_loss())));
        Assert.True(r.In(() => QDELETED(hand)), "the spent hand is gone");

        // the table slam: CQC smashes tables, so the slammed-onto table breaks
        var table = Place<obj_structure_table>(r, 4, Ty + 1);
        r.In(() => Waiting.NoSleep(rob.fully_heal(HEAL_ALL)));
        r.In(() =>
        {
            Waiting.NoSleep(rob.forceMove(locate(3, Ty + 1, 1)));
            Waiting.NoSleep(bob.forceMove(locate(3, Ty, 1)));
            bob.set_combat_mode(TRUE);
            Waiting.NoSleep(bob.start_pulling(rob));
            Waiting.NoSleep(bob.setGrabState(GRAB_AGGRESSIVE));
            return 0;
        });
        r.Command(() => Waiting.Detach(table.attack_hand(bob)));
        r.Step(Second);
        Assert.True(feed.Any("slams " + robName + " onto"), "the slam is told: " + string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.True(r.In(() => QDELETED(table)), "the table broke under the slam");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void NobodyBeatsAMessInCombatMode()
    {
        var (r, _, bob) = Room(16922);
        var crowbar = Hold<obj_item_crowbar>(r, bob);
        var dirt = Place<obj_effect_decal_cleanable_dirt>(r, 4, Ty);
        r.In(() => bob.set_combat_mode(TRUE));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(dirt.attackby(crowbar, bob)))), "the swing stops at the mess");
        r.In(() => bob.set_combat_mode(FALSE));
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(dirt.attackby(crowbar, bob)))), "out of combat mode the hit goes on");
        r.AssertNoRuntimes();
    }

    private static obj_item_storage_backpack_duffelbag_cursed WearCursedBag(AudioRoom r, mob_living_carbon_human bob)
    {
        var bag = r.In(() => Dm.@new<obj_item_storage_backpack_duffelbag_cursed>(bob.loc));
        r.Step(2);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_if_possible(bag, ITEM_SLOT_BACK, disable_warning: TRUE)))));
        return bag;
    }

    [Fact]
    public void TheLivingDuffelBagCursesItsWearerUntilItIsDeleted()
    {
        // tg's unit test hunger_curse
        var (r, _, bob) = Room(16923);
        var bag = WearCursedBag(r, bob);
        Assert.True(r.In(() => HAS_TRAIT(bag, TRAIT_NODROP)), "the bag sticks");
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_CLUMSY)), "the wearer is clumsy");
        Assert.True(r.In(() => HAS_TRAIT(bob, TRAIT_PACIFISM)), "the wearer is a pacifist");
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(bag.item_flags, DROPDEL))), "the bag goes when it lets go");

        r.In(() => qdel(bag));
        r.Step(2);
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_CLUMSY)), "still clumsy");
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_PACIFISM)), "still a pacifist");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheLivingDuffelBagEatsFoodBitesItsWearerAndLetsGoWhenPoisoned()
    {
        var (r, feed, bob) = Room(16924);
        var bag = WearCursedBag(r, bob);
        var curse = r.In(() => bag.GetComponent(typeof(datum_component_curse_of_hunger)) as datum_component_curse_of_hunger);
        Assert.NotNull(curse);

        // poisoned food in the bag: eaten, and the bag looks sick afterwards
        var donut = r.In(() =>
        {
            var d = Dm.@new<obj_item_food_donut_plain>(bag);
            Waiting.NoSleep(((datum_reagents)d.reagents).add_reagent(typeof(datum_reagent_toxin), 5));
            return d;
        });
        r.In(() => curse.hunger = 60);
        for (int i = 0; i < 120 && !r.In(() => QDELETED(donut)); i++)
            r.Step(Second / 2);
        Assert.True(r.In(() => QDELETED(donut)), "the bag never ate the donut");
        Assert.Equal(1f, r.In(() => curse.current_health));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/eatfood.ogg");
        Assert.True(feed.Any("and looks"), "the sick bag is told");
        DmList examine = r.In(() => Waiting.NoSleep(bag.examine(bob)) as DmList);
        Assert.Contains(r.In(() => Dm.each(examine).Select(Dm.str).ToList()), l => l.Contains("looks sick from something it ate"));

        // no food: it bites the wearer and heals
        float brute = r.In(() => Dm.num(bob.get_brute_loss()));
        r.In(() => curse.hunger = 60);
        for (int i = 0; i < 120 && r.In(() => Dm.num(bob.get_brute_loss())) <= brute; i++)
            r.Step(Second / 2);
        Assert.True(r.In(() => Dm.num(bob.get_brute_loss())) > brute, "the bag never bit");
        Assert.True(feed.Any("bites you to sate"), "the bite is told");
        Assert.Equal(2f, r.In(() => curse.current_health));
        r.In(() => Waiting.NoSleep(bob.fully_heal(HEAL_ALL)));

        // poisoned to death: it lets go, leaves vomit and is gone
        r.In(() => curse.current_health = 0);
        r.Step(2 * Second);
        Assert.True(r.In(() => QDELETED(bag)), "the bag let go and was deleted");
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_CLUMSY)), "still clumsy");
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_PACIFISM)), "still a pacifist");
        Assert.True(r.In(() => Dm.each(get_turf(bob).contents).OfType<obj_effect_decal_cleanable_vomit>().Any()), "no vomit");
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/splat.ogg");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheSpessKnifeUnfoldsItsToolsFromARadial()
    {
        var (r, feed, bob) = Room(16925);
        var knife = Hold<obj_item_spess_knife>(r, bob);
        r.In(() => knife.wrong_tool_prob = 0);

        r.Command(() => Waiting.Detach(knife.attack_self(bob)));
        PickRadial(r, bob, TOOL_KNIFE);
        Assert.Equal(TOOL_KNIFE, r.In(() => knife.tool_behaviour));
        Assert.Equal(8f, r.In(() => knife.force));
        Assert.Equal((float)SHARP_EDGED, r.In(() => knife.sharpness));
        Assert.Equal((float)WEIGHT_CLASS_SMALL, r.In(() => knife.w_class));
        Assert.Equal("spess_knife_knife", r.In(() => knife.icon_state));
        Assert.Equal("spess_knife_unfolded", r.In(() => Dm.str(knife.inhand_icon_state)));
        Assert.Equal(1f, r.In(() => (knife.GetComponent(typeof(datum_component_butchering)) as datum_component_butchering).butchering_enabled));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/weapons/empty.ogg");
        DmList examine = r.In(() => Waiting.NoSleep(knife.examine(bob)) as DmList);
        Assert.Contains(r.In(() => Dm.each(examine).Select(Dm.str).ToList()), l => l.Contains("It has a knife extended out."));

        // a sure slip picks another tool than the wanted and the current one
        r.In(() => knife.wrong_tool_prob = 100);
        r.Command(() => Waiting.Detach(knife.attack_self(bob)));
        PickRadial(r, bob, TOOL_SCREWDRIVER);
        object slipped = r.In(() => knife.tool_behaviour);
        Assert.NotNull(slipped);
        Assert.NotEqual(TOOL_KNIFE, slipped);
        Assert.NotEqual(TOOL_SCREWDRIVER, slipped);
        Assert.Equal(0f, r.In(() => (knife.GetComponent(typeof(datum_component_butchering)) as datum_component_butchering).butchering_enabled));

        r.In(() => knife.wrong_tool_prob = 0);
        r.Command(() => Waiting.Detach(knife.attack_self(bob)));
        PickRadial(r, bob, "fold");
        Assert.Null(r.In(() => knife.tool_behaviour));
        Assert.Equal(0f, r.In(() => knife.force));
        Assert.Equal((float)WEIGHT_CLASS_TINY, r.In(() => knife.w_class));
        Assert.Equal("spess_knife", r.In(() => knife.icon_state));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheCarpskinBagHoldsFishingGearAndTheEasterBasketShowsItsEggs()
    {
        var (r, _, bob) = Room(16926);
        var carpskin = r.In(() => Dm.@new<obj_item_storage_bag_fishing_carpskin>(bob.loc));
        var screwdriver = r.In(() => Dm.@new<obj_item_screwdriver>(bob.loc));
        var hook = r.In(() => Dm.@new<obj_item_fishing_hook>(bob.loc));
        var shiny = r.In(() => Dm.@new<obj_item_fishing_hook_shiny>(bob.loc));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(carpskin.atom_storage.can_insert(screwdriver, bob, messages: FALSE))), "a screwdriver is no fishing gear");
        Assert.True(r.In(() => Dm.truthy(carpskin.atom_storage.attempt_insert(hook, bob, messages: FALSE))));
        Assert.True(r.In(() => Dm.truthy(carpskin.atom_storage.attempt_insert(shiny, bob, messages: FALSE))));
        DmList counted = r.In(() => carpskin.atom_storage.process_numerical_display() as DmList);
        Assert.Equal(1, r.In(() => counted.len));
        Assert.Equal(2f, r.In(() => Dm.num((counted["fishing_hook"] as datum_numbered_display).number)));

        var basket = r.In(() => Dm.@new<obj_item_storage_basket_easter>(bob.loc));
        var egg = r.In(() => Dm.@new<obj_item_food_egg>(bob.loc));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(basket.atom_storage.can_insert(screwdriver, bob, messages: FALSE))), "a screwdriver is no egg");
        Assert.True(r.In(() => Dm.truthy(basket.atom_storage.attempt_insert(egg, bob, messages: FALSE))));
        r.Step(2);
        Assert.Contains("basket-grass", Overlays(r, basket));
        Assert.Contains("basket-egg1", Overlays(r, basket));
        r.In(() => Waiting.NoSleep(egg.forceMove(bob.loc)));
        r.Step(2);
        Assert.Contains("basket-egg0", Overlays(r, basket));
        r.AssertNoRuntimes();
    }

    private static readonly Type[] Touched =
    {
        typeof(obj_item_weldingtool), typeof(obj_effect_decal_cleanable_dirt), typeof(obj_item_storage_backpack_duffelbag_cursed),
        typeof(obj_item_spess_knife), typeof(obj_item_storage_bag_fishing_carpskin), typeof(obj_item_storage_basket_easter),
    };

    [Fact]
    public void TheTouchedTypesSpawnAndDeleteCleanly()
    {
        var (r, _, bob) = Room(16927);
        foreach (Type t in Touched)
        {
            atom made = r.In(() => Dm.@new(t, bob.loc) as atom);
            r.Step(2);
            Assert.False(r.In(() => QDELETED(made)), t.Name);
            r.In(() => qdel(made));
            r.Step(2);
        }
        // the cursed element and its AI on a loose item, as the curse of hunger leaves it
        var bag = r.In(() => Dm.@new<obj_item_storage_backpack_duffelbag>(locate(6, Ty, 1)));
        r.Step(2);
        r.In(() => Waiting.NoSleep(bag.AddElement(typeof(datum_element_cursed), ITEM_SLOT_BACK)));
        Assert.True(r.In(() => bag.ai_controller is datum_ai_controller_cursed));
        Assert.True(r.In(() => HAS_TRAIT(bag, TRAIT_MOVE_FLYING)));
        r.Step(3 * Second);
        r.In(() => bag.RemoveElement(typeof(datum_element_cursed)));
        Assert.Null(r.In(() => bag.ai_controller));
        r.In(() => qdel(bag));
        r.Step(2);
        r.AssertNoRuntimes();
    }
}
