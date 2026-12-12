using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Controls;

/// <summary>
/// DV723: the SS14-style use in hand, the port verb <see cref="ClientSeam.UseHeldVerb"/> a player's use-in-hand key sends, in a booted toy room:
/// what it chooses for each kind of held thing (<see cref="ClientSeam.HeldUseOf"/>) and what tg then does through its own entry points.
/// </summary>
public class UseHeldTests
{
    private const int Second = 20;

    private static (AudioRoom R, mob_living_carbon_human Bob) Room()
    {
        var r = new AudioRoom(9, 9);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T item = r.In(() => Dm.@new<T>(who.loc));
        r.Step(2);
        r.In(() => Waiting.NoSleep(who.put_in_hands(item)));
        r.In(() => Assert.Same(item, who.get_active_held_item()));
        return item;
    }

    // the key: one Verb action, as the client sends it, then time for tg's cooldowns and do-afters
    private static void UseHeld(AudioRoom r, mob who, int seconds = 1)
    {
        r.Command(() => ClientSeam.RunVerb(who.client, ClientSeam.UseHeldVerb));
        r.Step(seconds * Second);
    }

    private static HeldUse Choice(AudioRoom r, obj_item item) => r.In(() => ClientSeam.HeldUseOf(item));

    private static bool Showing(AudioRoom r, obj_item storage, mob who) => r.In(() => Dm.@in(who, storage.atom_storage.is_using));

    [Fact]
    public void AMedkitOpens()
    {
        var (r, bob) = Room();
        var kit = Hold<obj_item_storage_medkit_surgery>(r, bob);
        Assert.Equal(HeldUse.Open, Choice(r, kit));
        UseHeld(r, bob);
        Assert.True(Showing(r, kit, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATrashBagEmpties()
    {
        var (r, bob) = Room();
        var bag = Hold<obj_item_storage_bag_trash>(r, bob);
        var trash = r.In(() => Dm.@new<obj_item_trash_candy>(bob.loc));
        r.In(() => bag.atom_storage.attempt_insert(trash, bob));
        r.In(() => Assert.Same(bag, trash.loc));
        Assert.Equal(HeldUse.InHand, Choice(r, bag));
        UseHeld(r, bob, seconds: 3);
        r.In(() => Assert.Same(bob.loc, trash.loc)); // tg's quick empty onto the floor
        Assert.False(Showing(r, bag, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ABoxWithSomethingInItOpensAndAnEmptyOneFolds()
    {
        var (r, bob) = Room();
        var box = Hold<obj_item_storage_box>(r, bob);
        var pen = r.In(() => Dm.@new<obj_item_pen>(bob.loc));
        r.In(() => box.atom_storage.attempt_insert(pen, bob));
        Assert.Equal(HeldUse.Open, Choice(r, box));
        UseHeld(r, bob);
        Assert.True(Showing(r, box, bob));

        r.In(() => qdel(pen));
        r.Step(2);
        Assert.Equal(HeldUse.InHand, Choice(r, box));
        UseHeld(r, bob);
        r.In(() =>
        {
            Assert.True(QDELETED(box)); // tg's attack_self folds it into cardboard
            Assert.IsType<obj_item_stack_sheet_cardboard>(bob.get_active_held_item());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACigarettePacketFlipsItsLid()
    {
        var (r, bob) = Room();
        var packet = Hold<obj_item_storage_fancy_cigarettes>(r, bob);
        Assert.Equal(HeldUse.InHand, Choice(r, packet)); // tg never shows its contents (display_contents off)
        float before = r.In(() => packet.open_status);
        UseHeld(r, bob);
        Assert.NotEqual(before, r.In(() => packet.open_status));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ALockedStorageKeepsTgsUseInHand()
    {
        var (r, bob) = Room();
        var lockbox = Hold<obj_item_storage_lockbox>(r, bob);
        Assert.Equal(HeldUse.InHand, Choice(r, lockbox));
        UseHeld(r, bob);
        Assert.False(Showing(r, lockbox, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ADonutIsEaten()
    {
        var (r, bob) = Room();
        var feed = Anomaly.Core.Tests.Gaps.GapsHarness.Listen(r);
        var donut = Hold<obj_item_food_donut_plain>(r, bob);
        Assert.Equal(HeldUse.OnSelf, Choice(r, donut));
        float before = r.In(() => Dm.num(((datum_reagents)donut.reagents).total_volume));
        UseHeld(r, bob, seconds: 3);
        Assert.True(r.In(() => QDELETED(donut) || Dm.num(((datum_reagents)donut.reagents).total_volume) < before), "no bite was taken: " + string.Join(" | ", feed.Chat.Select(c => c.Html)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnAppleIsEatenUnlessAWormIsInIt()
    {
        var (r, bob) = Room();
        var apple = Hold<obj_item_food_grown_apple>(r, bob);
        Assert.Equal(HeldUse.OnSelf, Choice(r, apple)); // tg's own attack_self only pulls a worm out
        r.In(() => apple.appleworm = Dm.@new<obj_item_food_bait_worm>(apple));
        Assert.Equal(HeldUse.InHand, Choice(r, apple));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void FoodWithNothingInItIsNotOfferedToEat()
    {
        // tg's IsFoodGone: a strange plant that rolled no chemicals cannot be eaten, so neither the key nor its hint eats it
        var (r, bob) = Room();
        var plant = Hold<obj_item_food_grown_random>(r, bob);
        r.In(() => Waiting.NoSleep(((datum_reagents)plant.reagents).clear_reagents()));
        Assert.Equal(HeldUse.InHand, Choice(r, plant));
        Assert.Null(r.In(() => HintExtras.Held(bob).Use));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ACupIsDrunkFrom()
    {
        var (r, bob) = Room();
        var glass = Hold<obj_item_reagent_containers_cup_glass_drinkingglass>(r, bob);
        r.In(() => Waiting.NoSleep(((datum_reagents)glass.reagents).add_reagent(typeof(datum_reagent_water), 20)));
        Assert.Equal(HeldUse.OnSelf, Choice(r, glass));
        UseHeld(r, bob, seconds: 2);
        Assert.True(r.In(() => Dm.num(((datum_reagents)glass.reagents).total_volume)) < 20, "no sip was taken");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ThingsTheClientCouldNotKnowAreCoveredToo()
    {
        var (r, bob) = Room();
        Assert.Equal(HeldUse.OnSelf, Choice(r, Hold<obj_item_food_meat_slab>(r, bob))); // a sprite file shared with non-food
        r.In(() => qdel(bob.get_active_held_item()));
        Assert.Equal(HeldUse.OnSelf, Choice(r, Hold<obj_item_food_bread_plain>(r, bob))); // the click tg's own self-click is
        r.In(() => qdel(bob.get_active_held_item()));
        Assert.Equal(HeldUse.InHand, Choice(r, Hold<obj_item_reagent_containers_cup_beaker>(r, bob))); // a chemistry cup: tg's transfer-amount cycle
        r.In(() => qdel(bob.get_active_held_item()));
        // a closed can keeps tg's use in hand, which opens it
        Assert.Equal(HeldUse.InHand, Choice(r, Hold<obj_item_reagent_containers_cup_soda_cans_cola>(r, bob)));
    }

    // what the key chooses for a fresh held T (edible or drinkable, so the fill-in could take it), the item gone after
    private static HeldUse ChoiceFor<T>(AudioRoom r, mob_living_carbon_human who, Action<T> setUp = null) where T : obj_item
    {
        T item = Hold<T>(r, who);
        if (setUp != null)
            r.In(() => setUp(item));
        Assert.True(r.In(() => IS_EDIBLE(item) || item is obj_item_reagent_containers_cup), typeof(T).Name + " is food or a cup");
        HeldUse use = Choice(r, item);
        r.In(() => qdel(item));
        r.Step(2);
        return use;
    }

    [Fact]
    public void ZIsTgsOwnUseInHandWhereThatDoesSomethingAndEatsOrDrinksOnlyOtherwise()
    {
        var (r, bob) = Room();
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_toy_crayon_red>(r, bob)); // the base attack_self opens its decal menu (ui_interact)
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_food_canned_beans>(r, bob)); // its attack_self opens the can
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_food_baguette>(r, bob)); // its attack_self strikes a pose
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_cigarette>(r, bob, cig => cig.lit = 1)); // its attack_self puts it out
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_reagent_containers_cup_glass_bottle_champagne>(r, bob)); // corked: its attack_self pops it
        Assert.Equal(HeldUse.OnSelf, ChoiceFor<obj_item_food_donut_plain>(r, bob));
        Assert.Equal(HeldUse.OnSelf, ChoiceFor<obj_item_cigarette>(r, bob)); // unlit: its attack_self does nothing, so it is eaten
        Assert.Equal(HeldUse.OnSelf, ChoiceFor<obj_item_reagent_containers_cup_glass_bottle_beer>(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ZOpensASealedCanAndThenDrinksFromIt()
    {
        var (r, bob) = Room();
        var can = Hold<obj_item_reagent_containers_cup_soda_cans_cola>(r, bob);
        Assert.Equal(HeldUse.InHand, Choice(r, can)); // sealed: tg's use in hand opens it
        UseHeld(r, bob);
        Assert.True(r.In(() => Dm.truthy(can.is_drainable())), "the can was opened");
        Assert.Equal(HeldUse.OnSelf, Choice(r, can)); // open: its own attack_self has nothing left, only the cup base's transfer amount
        float before = r.In(() => Dm.num(((datum_reagents)can.reagents).total_volume));
        UseHeld(r, bob, seconds: 2);
        Assert.True(r.In(() => Dm.num(((datum_reagents)can.reagents).total_volume)) < before, "no sip was taken");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ZUncorksChampagneAndThenDrinksFromIt()
    {
        var (r, bob) = Room();
        var bottle = Hold<obj_item_reagent_containers_cup_glass_bottle_champagne>(r, bob);
        Assert.Equal(HeldUse.InHand, Choice(r, bottle)); // corked: tg's use in hand pops the cork after its do-after
        UseHeld(r, bob, seconds: 3);
        Assert.True(r.In(() => Dm.truthy(bottle.is_open_container())), "the cork was popped");
        Assert.Equal(HeldUse.OnSelf, Choice(r, bottle));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ALitMolotovIsSnuffedAndAnUnlitOneDrunkFrom()
    {
        var (r, bob) = Room();
        Assert.Equal(HeldUse.InHand, ChoiceFor<obj_item_reagent_containers_cup_glass_bottle_molotov>(r, bob, m => m.active = 1)); // tg snuffs it
        Assert.Equal(HeldUse.OnSelf, ChoiceFor<obj_item_reagent_containers_cup_glass_bottle_molotov>(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ZOnACrayonOpensItsDecalMenuAndDoesNotEatIt()
    {
        var (r, bob) = Room();
        var crayon = Hold<obj_item_toy_crayon_red>(r, bob);
        float charges = r.In(() => Dm.num(crayon.charges_left));
        UseHeld(r, bob, seconds: 2);
        r.In(() =>
        {
            Assert.False(QDELETED(crayon));
            Assert.Equal(charges, Dm.num(crayon.charges_left)); // no bite
            Assert.NotNull(SStgui.get_open_ui(bob, crayon)); // tg's crayon window
        });
        r.AssertNoRuntimes();
    }

    // Alt+Z: one Verb action, then time for tg's slot click
    private static void AltUseHeld(AudioRoom r, mob who)
    {
        r.Command(() => ClientSeam.RunVerb(who.client, ClientSeam.AltUseHeldVerb));
        r.Step(Second);
    }

    [Fact]
    public void AltZPutsAHeldCigaretteInTheMouthAndZStillEatsIt()
    {
        var (r, bob) = Room();
        var cig = Hold<obj_item_cigarette>(r, bob);
        Assert.Equal(HeldUse.OnSelf, Choice(r, cig)); // Z: tg's click on oneself, which eats it (tg's edible cigarette)
        Assert.True(r.In(() => ClientSeam.GoesInMouth(cig)));
        AltUseHeld(r, bob);
        r.In(() =>
        {
            Assert.Same(cig, bob.get_item_by_slot(Defines.ITEM_SLOT_MASK));
            Assert.Null(bob.get_active_held_item());
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AltZKeepsTheCigaretteInHandWhileTheMouthIsCovered()
    {
        var (r, bob) = Room();
        var mask = Hold<obj_item_clothing_mask_breath>(r, bob);
        r.In(() => Waiting.NoSleep(bob.equip_to_slot_if_possible(mask, Defines.ITEM_SLOT_MASK)));
        r.In(() => Assert.Same(mask, bob.get_item_by_slot(Defines.ITEM_SLOT_MASK)));
        var cig = Hold<obj_item_cigarette>(r, bob);
        AltUseHeld(r, bob); // the mask slot is taken: tg's alt-click on the cigarette instead
        r.In(() =>
        {
            Assert.Same(mask, bob.get_item_by_slot(Defines.ITEM_SLOT_MASK));
            Assert.Same(cig, bob.get_active_held_item());
        });
        r.In(() => qdel(cig));
        Assert.False(r.In(() => ClientSeam.GoesInMouth(Hold<obj_item_food_donut_plain>(r, bob)))); // only smokables
        r.AssertNoRuntimes();
    }

    [Fact]
    public void AnEmptyHandIsTgsUseInHandAndTheVerbIsNotListed()
    {
        var (r, bob) = Room();
        UseHeld(r, bob); // tg's activate_inhand with nothing held: limb_attack_self, no runtime
        r.In(() => Assert.DoesNotContain(CommandVerbs.For(bob), v => v.Path == ClientSeam.UseHeldVerb));
        r.AssertNoRuntimes();
    }

    // A chemistry cup is not a drink: Z on an open beaker is tg's use in hand, which steps its transfer amount and drinks nothing, as with the
    // fill-in off; a drinking glass, of tg's drinks branch, is still drunk from
    [Fact]
    public void ZStepsABeakersTransferAmountAndDrinksNothingWhileAGlassIsStillDrunkFrom()
    {
        var (r, bob) = Room();
        var beaker = Hold<obj_item_reagent_containers_cup_beaker>(r, bob);
        r.In(() => Waiting.NoSleep(((datum_reagents)beaker.reagents).add_reagent(typeof(datum_reagent_water), 30)));
        Assert.Equal(HeldUse.InHand, Choice(r, beaker));
        float before = r.In(() => Dm.num(beaker.amount_per_transfer_from_this));
        UseHeld(r, bob, seconds: 2);
        r.In(() =>
        {
            Assert.NotEqual(before, Dm.num(beaker.amount_per_transfer_from_this));
            Assert.Equal(30f, Dm.num(((datum_reagents)beaker.reagents).total_volume)); // nothing drunk
        });

        r.In(() => qdel(beaker));
        var glass = Hold<obj_item_reagent_containers_cup_glass_drinkingglass>(r, bob);
        Assert.Equal(HeldUse.OnSelf, Choice(r, glass));
        r.AssertNoRuntimes();
    }

    // HeldUseOf counts an open cup type's own attack_self as nothing except where ActsOpen says it still acts. That holds for the cup types
    // reviewed here; a newly ported one (tg's heated mug, a chem pack) must be checked there before it joins this list.
    [Fact]
    public void EveryCupTypeWithItsOwnUseInHandIsOneHeldUseOfWasReviewedFor()
    {
        var reviewed = new[]
        {
            typeof(obj_item_reagent_containers_cup), // the transfer-amount cycle
            typeof(obj_item_reagent_containers_cup_soda_cans), // opens a sealed can; a lit fuse refuses (ActsOpen)
            typeof(obj_item_reagent_containers_cup_glass_bottle_champagne), // uncorks a sealed bottle
            typeof(obj_item_reagent_containers_cup_glass_bottle_molotov), // snuffs a lit one (ActsOpen)
            typeof(obj_item_reagent_containers_cup_blastoff_ampoule), // opens a sealed ampoule
        }.Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal);
        const System.Reflection.BindingFlags Declared = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        var found = typeof(obj_item_reagent_containers_cup).Assembly.GetTypes()
            .Where(t => typeof(obj_item_reagent_containers_cup).IsAssignableFrom(t) && t.GetMethods(Declared).Any(m => m.Name == "attack_self"))
            .Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal);
        Assert.Equal(reviewed, found);
    }
}