using System.Text.Json;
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
/// Service's pieces: tg's custom vendor (modules/vending/custom.dm) linked to its owner's account by an ID swipe, stocked with
/// priced items and bought from at the owner's price; the tattoo kit (datums/memory/tattoo_kit.dm, components/tattoo.dm) engraving a
/// memory on a limb; the spray can's paint on a face (the face decal) and on a robotic limb (its restyling radial); the crude shuttle
/// blueprints' crayon check; a syringe in a foam dart (components/dart_insert.dm); and a sweep of the types these make live.
/// </summary>
public class ServiceTests
{
    private const int X = 5, Y = 4;

    private static AudioRoom Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        r.Step(Second);
        // the toy room has no APC: free power, as use_energy gives shuttles
        r.In(() => (get_area(locate(X, Y, 1)) as area).requires_power = FALSE);
        return r;
    }

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item => r.In(() =>
    {
        var item = Dm.@new<T>(who.loc);
        Waiting.NoSleep(who.put_in_active_hand(item));
        return item;
    });

    // the answer to tg's input window of that interface the player has open (ListInputWindow)
    private static void Answer(AudioRoom r, mob who, string iface, object entry)
    {
        r.Step(2);
        var open = r.In(() => Dm.each_cast<datum_tgui>(who.tgui_open_uis).Select(u => Dm.str(u.@interface)).ToList());
        Assert.True(open.Contains(iface), "no " + iface + " open; open: " + string.Join(", ", open));
        string window = r.In(() => Dm.str(Dm.each_cast<datum_tgui>(who.tgui_open_uis).Last(u => Dm.str(u.@interface) == iface).window.id));
        r.Command(() => ClientSeam.TguiMessage(who.client, window, "act/submit", Dm.list(Dm.kv("entry", entry))));
        r.Step(4);
    }

    private static void PickRadial(AudioRoom r, mob who, string name)
    {
        r.Step(2);
        (long id, int index) = r.In(() =>
        {
            datum_radial_menu menu = Dm.each_cast<datum_radial_menu>(who.client.dm_radial_menus).SingleOrDefault();
            Assert.True(menu != null, "no radial menu");
            int i = menu.dm_elements.FindIndex(e => e.Name != null && e.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            Assert.True(i >= 0, "no slice " + name + " in " + string.Join(", ", menu.dm_elements.Select(e => e.Name)));
            return (menu.dm_id, i + 1);
        });
        r.Command(() => ClientSeam.RadialPick(who.client, id, index));
        r.Step(4);
    }

    private static object Use(AudioRoom r, mob_living_carbon_human who, atom target, obj_item tool)
        => r.In(() => Waiting.NoSleep(target.base_item_interaction(who, tool, Dm.list())));

    [Fact]
    public void TheOwnerLinksStocksAndPricesACustomVendorAndAnotherCrewmanBuysFromItAtThatPrice()
    {
        var r = Room(16301);
        GapsHarness.Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(6, 4, "Alice");
        datum_bank_account bobAccount = VendingTests.Funds(r, bob, 10);
        datum_bank_account aliceAccount = VendingTests.Funds(r, alice, 100);
        var vendor = Place<obj_machinery_vending_custom>(r, X, Y);
        r.In(() =>
        {
            Assert.False(InertSeam.IsInert(vendor));
            Assert.NotNull(Dm.locate<obj_item_vending_refill_custom>(vendor.component_parts)); // its board's canister
        });

        // nobody owns it yet: its window does not open
        Take(alice);
        Click(r, alice, vendor);
        Assert.True(feed.Any("balloon: no registered owner!"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.Empty(r.In(() => Dm.each_cast<datum_tgui>(alice.tgui_open_uis).ToList()));

        // Bob swipes his ID: the vendor is his
        obj_item_card_id bobCard = r.In(() => bob.wear_id as obj_item_card_id);
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, Dm.num(Use(r, bob, vendor, bobCard)));
        Assert.Same(bobAccount, r.In(() => vendor.linked_account));

        // an item with no price set is refused; a priced one goes in under its hash (not a crayon or a pen: their renaming
        // element takes a click on the vendor, which tg lets players rename)
        var unpriced = Hold<obj_item_food_chips>(r, bob);
        r.In(() => unpriced.custom_price = null);
        Use(r, bob, vendor, unpriced);
        Assert.True(feed.Any("Item needs to have a custom price set."), "the vendor names the missing price");
        Assert.Same(bob, r.In(() => unpriced.loc));
        Assert.Equal(0, r.In(() => vendor.products.len));
        r.In(() => qdel(unpriced));
        var crayon = Hold<obj_item_food_candy>(r, bob);
        r.In(() => crayon.custom_price = 40);
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, Dm.num(Use(r, bob, vendor, crayon)));
        string hash = r.In(() => obj_machinery_vending_custom.ITEM_HASH(crayon));
        Assert.Same(vendor, r.In(() => crayon.loc));
        Assert.Equal(1f, r.In(() => Dm.num(vendor.products[hash])));

        // Alice opens the window: the product shows with Bob's price and the candy's picture; it is not free for her
        Take(alice);
        r.Step(Second);
        Click(r, alice, vendor);
        JsonElement payload = LastUpdate(Take(alice), out string window);
        Assert.Equal("Vending", InterfaceOf(payload));
        JsonElement record = payload.GetProperty("static_data").GetProperty("product_records").EnumerateArray().Single();
        Assert.Equal(hash, record.GetProperty("path").GetString());
        Assert.Equal(40, record.GetProperty("price").GetInt32());
        Assert.Equal(("icons/obj/food/food.dmi", "candy"), (record.GetProperty("icon").GetString(), record.GetProperty("icon_state").GetString()));
        JsonElement stock = payload.GetProperty("data").GetProperty("stock").GetProperty(hash);
        Assert.Equal(1, stock.GetProperty("amount").GetInt32());
        Assert.Equal(0, stock.GetProperty("free").GetInt32());

        // she buys it: her account pays Bob's, the candy comes into her hand and the stock is empty
        float aliceBefore = r.In(() => aliceAccount.account_balance), bobBefore = r.In(() => bobAccount.account_balance);
        Act(r, alice, window, "vend", ("ref", hash));
        Assert.Equal(aliceBefore - 40, r.In(() => aliceAccount.account_balance));
        Assert.Equal(bobBefore + 40, r.In(() => bobAccount.account_balance));
        Assert.Same(crayon, r.In(() => alice.get_active_held_item()));
        Assert.Equal(0, r.In(() => vendor.products.len));
        Assert.True(feed.Any("Thank you for your patronage"), "the vendor thanks the buyer");

        // the owner takes his own stock back for free
        var marker = Hold<obj_item_food_chips>(r, bob);
        r.In(() => marker.custom_price = 15);
        Use(r, bob, vendor, marker);
        string markerHash = r.In(() => obj_machinery_vending_custom.ITEM_HASH(marker));
        Take(bob);
        r.Step(Second);
        Click(r, bob, vendor);
        JsonElement ownerView = LastUpdate(Take(bob), out string bobWindow).GetProperty("data");
        Assert.Equal(1, ownerView.GetProperty("stock").GetProperty(markerHash).GetProperty("free").GetInt32());
        bobBefore = r.In(() => bobAccount.account_balance);
        Act(r, bob, bobWindow, "vend", ("ref", markerHash));
        Assert.Same(marker, r.In(() => bob.get_active_held_item()));
        Assert.Equal(bobBefore, r.In(() => bobAccount.account_balance));

        // unlinked, its stock goes into the canister when it is taken apart
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, Dm.num(Use(r, bob, vendor, marker)));
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, Dm.num(Use(r, bob, vendor, bobCard)));
        Assert.Null(r.In(() => vendor.linked_account));
        var canister = r.In(() => Dm.locate<obj_item_vending_refill_custom>(vendor.component_parts));
        r.In(() => Waiting.NoSleep(vendor.on_deconstruction(TRUE)));
        Assert.Same(canister, r.In(() => marker.loc));
        Assert.Equal(1f, r.In(() => Dm.num(canister.products[markerHash])));
        Assert.Equal(1f, r.In(() => Dm.num(canister.get_part_rating())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ATattooKitEngravesAMemoryOnTheChosenLimbThatShowsWhenTheBodyIsExamined()
    {
        var r = Room(16302);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(5, 4, "Alice");
        r.In(() => bob.add_mob_memory(typeof(datum_memory_kissed), Dm.named("protagonist", bob), Dm.named("deuteragonist", alice)));
        datum_memory memory = r.In(() =>
        {
            DmList memories = (bob.mind as datum_mind).memories;
            return Dm.each(memories).Select(key => memories[key] as datum_memory).Single();
        });
        string memoryName = r.In(() => Dm.str(memory.name));
        var kit = Hold<obj_item_tattoo_kit>(r, bob);
        r.In(() => bob.zone_selected = BODY_ZONE_CHEST);
        Assert.Contains(r.In(() => Dm.each(Waiting.NoSleep(kit.examine(bob)) as DmList).Select(Dm.str).ToList()), l => l.Contains("enough ink for 1 use."));

        Click(r, bob, alice);
        Answer(r, bob, "ListInputWindow", memoryName);
        r.Step(6 * Second); // the five-second do_after
        obj_item_bodypart chest = r.In(() => alice.get_bodypart(BODY_ZONE_CHEST) as obj_item_bodypart);
        var tattoo = r.In(() => chest.GetComponent(typeof(datum_component_tattoo)) as datum_component_tattoo);
        Assert.NotNull(tattoo);
        Assert.False(string.IsNullOrEmpty(r.In(() => Dm.str(tattoo.tattoo_description))));
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(memory.memory_flags, MEMORY_FLAG_ALREADY_USED))), "the memory is spent");

        // the bare chest shows the tattoo to whoever examines Alice; a jumpsuit hides it
        List<string> lines = r.In(() => Dm.each(Waiting.NoSleep(alice.examine(bob)) as DmList).Select(Dm.str).ToList());
        Assert.Contains(lines, l => l.Contains("has a tattoo!"));
        r.In(() => Waiting.NoSleep(alice.equip_to_slot_or_del(Dm.@new<obj_item_clothing_under_color_grey>(alice.loc), ITEM_SLOT_ICLOTHING)));
        lines = r.In(() => Dm.each(Waiting.NoSleep(alice.examine(bob)) as DmList).Select(Dm.str).ToList());
        Assert.DoesNotContain(lines, l => l.Contains("has a tattoo!"));
        // and the limb carries it on its own
        lines = r.In(() => Dm.each(Waiting.NoSleep(chest.examine(bob)) as DmList).Select(Dm.str).ToList());
        Assert.Contains(lines, l => l.Contains(r.In(() => Dm.str(tattoo.tattoo_description))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASprayCanPaintsTheFaceItIsSprayedIntoAndRestylesARoboticLimb()
    {
        var r = Room(16303);
        GapsHarness.Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var alice = r.Join(5, 4, "Alice");
        var can = Hold<obj_item_toy_crayon_spraycan>(r, bob);
        r.In(() => can.is_capped = FALSE);
        object paint = r.In(() => can.paint_color);

        Click(r, bob, alice);
        Assert.True(feed.Any("into the face of"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        var decal = r.In(() => alice.GetComponent(typeof(datum_component_face_decal)) as datum_component_face_decal);
        Assert.NotNull(decal);
        r.In(() =>
        {
            Assert.Equal("spray_human", Dm.str(decal.bodypart_overlay.icon_state));
            Assert.True(Dm.eq(paint, decal.bodypart_overlay.draw_color));
            Assert.Contains(decal.bodypart_overlay, Dm.each_cast<datum_bodypart_overlay>((alice.get_bodypart(BODY_ZONE_HEAD) as obj_item_bodypart).bodypart_overlays));
        });

        // a robotic arm on the floor: the radial offers the four augment styles, the pick repaints it in the security one
        var arm = Place<obj_item_bodypart_arm_left_robot>(r, 5, 5);
        float charges = r.In(() => Dm.num(can.charges_left));
        r.Step(Second);
        Click(r, bob, arm);
        PickRadial(r, bob, "security");
        Assert.Equal("icons/mob/augmentation/augments_security.dmi", r.In(() => Dm.str(arm.icon_static)));
        Assert.Equal(charges - 5, r.In(() => Dm.num(can.charges_left)));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/spray.ogg");
        // tg's face spray exposes the target to its reagents at a volume of `. / maximum_volume` where `.` is still null, so its
        // reagents.expose stack-traces "Volume modifier 0 must be +ve" every time (crayons.dm:927): kept, the only runtime
        Assert.All(r.Room.RuntimeText.ToList(), t => Assert.Contains("must be +ve", t));
    }

    [Fact]
    public void TheShuttleBlueprintsNeedACrayonWithTenChargesAndSpendThemOnTheFinalCheck()
    {
        var r = Room(16304);
        var bob = r.Join(4, 4, "Bob");
        r.In(() =>
        {
            var recipe = Dm.@new<datum_crafting_recipe_shuttle_blueprints>();
            var blue = Dm.@new<obj_item_toy_crayon_blue>(bob.loc);
            var red = Dm.@new<obj_item_toy_crayon_red>(bob.loc);
            Assert.False(Dm.truthy(recipe.check_tools(bob, Dm.list(red), FALSE))); // not one of its crayons
            float charges = Dm.num(blue.charges_left);
            Assert.True(charges >= 10);
            Assert.True(Dm.truthy(recipe.check_tools(bob, Dm.list(blue), FALSE)));
            Assert.Equal(charges, Dm.num(blue.charges_left));
            Assert.True(Dm.truthy(recipe.check_tools(bob, Dm.list(blue), TRUE)));
            Assert.Equal(charges - 10, Dm.num(blue.charges_left));
            blue.charges_left = 5;
            Assert.False(Dm.truthy(recipe.check_tools(bob, Dm.list(blue), FALSE)));
        });
        r.AssertNoRuntimes();
    }

    [Fact]
    public void ASyringeRidesInAModifiedFoamDartAndComesOutInHand()
    {
        var r = Room(16305);
        GapsHarness.Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var dart = Place<obj_item_ammo_casing_foam_dart>(r, 5, 4);
        var syringe = Hold<obj_item_reagent_containers_syringe>(r, bob);
        obj_projectile projectile = r.In(() => dart.loaded_projectile);
        float damage = r.In(() => Dm.num(projectile.damage));

        // the safety cap keeps it out
        Click(r, bob, dart);
        Assert.True(feed.Any("The safety cap prevents you"), string.Join(" | ", feed.Chat.Select(c => c.Html)));
        Assert.Same(bob, r.In(() => syringe.loc));

        r.In(() =>
        {
            dart.modified = TRUE;
            (projectile as obj_projectile_bullet_foam_dart).modified = TRUE;
        });
        r.Step(Second);
        Click(r, bob, dart);
        Assert.Same(projectile, r.In(() => syringe.loc));
        Assert.True(r.In(() => HAS_TRAIT(dart, TRAIT_DART_HAS_INSERT)));
        Assert.Equal(damage + 6, r.In(() => Dm.num(projectile.damage))); // the syringe's max(6, volume / 5)
        Assert.Equal(1f, r.In(() => Dm.num(dart.harmful)));
        Assert.Contains(r.In(() => Dm.each(dart.overlays).Select(o => Dm.str((o as IDmAppearance)?.icon_state)).ToList()), s => s == "overlay_syringe");

        // used in hand, the dart gives the syringe back
        r.In(() =>
        {
            Waiting.NoSleep(bob.put_in_inactive_hand(dart));
            Waiting.NoSleep(dart.attack_self(bob));
        });
        r.Step(2);
        Assert.Same(bob, r.In(() => syringe.loc));
        Assert.False(r.In(() => HAS_TRAIT(dart, TRAIT_DART_HAS_INSERT)));
        Assert.Equal(damage, r.In(() => Dm.num(projectile.damage)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void TheServiceTypesAreLiveAndComeAndGoCleanly()
    {
        var r = Room(16306);
        foreach (Type type in new[]
        {
            typeof(obj_machinery_vending_custom), typeof(obj_machinery_vending_custom_unbreakable), typeof(obj_machinery_vending_custom_greed),
            typeof(obj_item_vending_refill_custom), typeof(obj_item_tattoo_kit), typeof(mob_living_basic_tree),
            typeof(obj_item_clothing_suit_chaplainsuit_nun), typeof(obj_item_clothing_suit_chaplainsuit_armor_templar),
            typeof(obj_item_clothing_suit_chaplainsuit_armor_clock), typeof(obj_item_clothing_suit_chaplainsuit_armor_crusader_red),
            typeof(obj_item_clothing_suit_chaplainsuit_armor_ancient), typeof(obj_item_clothing_suit_chaplainsuit_armor_heretic),
            typeof(obj_item_clothing_suit_hooded_chaplainsuit_monkhabit), typeof(obj_item_clothing_suit_hooded_chaplain_hoodie),
            typeof(obj_item_clothing_head_helmet_chaplain_ancient), typeof(obj_item_clothing_head_helmet_chaplain_heretic),
        })
        {
            atom thing = r.In(() => (atom)Dm.@new(type, locate(6, 4, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(thing)), type.Name + " is live");
            r.In(() => qdel(thing));
            r.Step(2);
        }
        foreach (Type type in new[] { typeof(datum_component_tattoo), typeof(datum_component_dart_insert) })
            Assert.False(type.IsDefined(typeof(DmInertAttribute), inherit: false), type.Name + " is live");
        // the chaplain's robes take the chaplain's suit storage list
        r.In(() =>
        {
            var robe = Dm.@new<obj_item_clothing_suit_chaplainsuit_nun>(locate(6, 4, 1));
            Assert.Same(GLOB.chaplain_suit_allowed, robe.allowed);
            qdel(robe);
        });
        r.AssertNoRuntimes();
    }
}
