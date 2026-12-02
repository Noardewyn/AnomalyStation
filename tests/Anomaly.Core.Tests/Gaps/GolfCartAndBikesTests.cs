using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tests.Gaps.GapsHarness;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// The bicycle, the speedbike and the golf cart (tg's bicycle.dm, speedbike.dm, cars/golfcart/ and their riding components) and the
/// bots' riding components (riding_mob.dm's mulebot and ed_bot) in a booted toy room with players: the bicycle is ridden and fried
/// by a zap; the speedbike closes its cover over its rider and leaves a trail; the golf cart drives on its cell with its bed
/// following, backs up at half speed and stops without a cell; its bed carries a crate or two passengers; the hotrod runs over a
/// lying man and flings a standing one; the parts kit is screwed together into a cart; a MULE carries a rider at its platform
/// height and only a switched-on, emagged ED-209 lets one ride. A sweep makes, initializes and deletes every new type.
/// </summary>
public class GolfCartAndBikesTests
{
    private static string Diag(Feed feed, AudioRoom r) => "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who, params object[] args) where T : obj_item
    {
        T item = r.In(() => (T)Dm.@new(typeof(T), new object[] { who.loc }.Concat(args).ToArray()));
        r.Step(2);
        r.In(() =>
        {
            Waiting.NoSleep(who.drop_all_held_items());
            Waiting.NoSleep(who.put_in_active_hand(item));
        });
        r.In(() => Assert.Same(item, who.get_active_held_item()));
        return item;
    }

    private static bool HasOverlay(AudioRoom r, atom a, string state) => r.In(() =>
        Dm.each(a.overlays).Any(o => (o is IDmAppearance x ? x.icon_state : Dm.str(o)) == state));

    /// <summary>A golf cart with its key in, its driver buckled in it.</summary>
    private static void Drive(AudioRoom r, obj_vehicle_ridden_golfcart cart, mob_living_carbon_human driver)
    {
        var key = Hold<obj_item_key_golfcart>(r, driver);
        r.In(() => Waiting.NoSleep(cart.item_interaction(driver, key, Dm.list())));
        Assert.Same(key, r.In(() => cart.inserted_key));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(cart.buckle_mob(driver, force: TRUE)))));
        Assert.NotNull(r.In(() => cart.GetComponent(typeof(datum_component_riding_vehicle_golfcart))));
    }

    [Fact]
    public void A_bicycle_is_ridden_and_a_zap_fries_it_for_good()
    {
        var r = new AudioRoom(13, 9, seed: 16821);
        var bob = r.Join(4, 4, "Bob");
        var bike = Place<obj_vehicle_ridden_bicycle>(r, 4, 4);
        Assert.False(r.In(() => InertSeam.IsInert(bike)));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bike.buckle_mob(bob, force: TRUE)))));
        Assert.NotNull(r.In(() => bike.GetComponent(typeof(datum_component_riding_vehicle_bicycle))));

        // no key: he pedals east and rides along
        r.In(() => Waiting.NoSleep(bike.relaymove(bob, EAST)));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => bike.x));
        Assert.Equal(5f, r.In(() => bob.x));
        r.AssertNoRuntimes();

        // a zap fries it: renamed, browned, its rider thrown off and nobody gets on again
        r.In(() => Waiting.NoSleep(bike.zap_act(1000, 0)));
        r.Step(2);
        Assert.Equal(1f, r.In(() => bike.fried));
        Assert.Equal("fried bicycle", r.In(() => Dm.str(bike.name)));
        Assert.Equal(0f, r.In(() => Dm.num(bike.can_buckle)));
        Assert.Null(r.In(() => bob.buckled));
        Assert.Equal(0f, r.In(() => Dm.num(bike.can_still_fix())));
    }

    [Fact]
    public void A_speedbike_closes_its_cover_over_the_rider_and_leaves_a_trail()
    {
        var r = new AudioRoom(13, 9, seed: 16822);
        var bob = r.Join(4, 4, "Bob");
        var bike = Place<obj_vehicle_ridden_speedbike_red>(r, 4, 4);
        Assert.False(HasOverlay(r, bike, "cover_red"));
        r.In(() => Waiting.NoSleep(bike.buckle_mob(bob, force: TRUE)));
        Assert.NotNull(r.In(() => bike.GetComponent(typeof(datum_component_riding_vehicle_speedbike))));
        Assert.True(HasOverlay(r, bike, "cover_red"), "the cover is not drawn over the rider");

        r.In(() => Waiting.NoSleep(bike.relaymove(bob, EAST)));
        r.Step(2);
        Assert.Equal(5f, r.In(() => bike.x));
        Assert.NotNull(r.In(() => Dm.locate<obj_effect_temp_visual_dir_setting_speedbike_trail>(locate(4, 4, 1))));
        // tg's parent offsets: the 64-pixel bike is drawn 18 pixels left of its tile facing east
        Assert.Equal(-18f, r.In(() => bike.pixel_x));

        r.In(() => Waiting.NoSleep(bike.unbuckle_mob(bob, force: TRUE)));
        Assert.False(HasOverlay(r, bike, "cover_red"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_golf_cart_drives_on_its_cell_with_its_bed_following_and_backs_up_at_half_speed()
    {
        var r = new AudioRoom(13, 9, seed: 16823);
        Feed feed = Listen(r);
        var bob = r.Join(6, 4, "Bob");
        var cart = Place<obj_vehicle_ridden_golfcart_loaded>(r, 6, 4);
        Assert.False(r.In(() => InertSeam.IsInert(cart)));
        // the bed takes the free tile north, so the cart faces south
        Assert.Equal((float)SOUTH, r.In(() => Dm.num(cart.dir)));
        var bed = r.In(() => cart.child);
        Assert.Equal((6f, 5f), r.In(() => (bed.x, bed.y)));
        Assert.True(HasOverlay(r, cart, "rear"));
        Assert.True(HasOverlay(r, cart, "roof"));
        Assert.NotNull(r.In(() => cart.cell));
        Drive(r, cart, bob);

        // forward: south one tile on the cell, the bed one tile behind
        float charge = r.In(() => Dm.num(cart.cell.charge));
        r.In(() => Waiting.NoSleep(cart.relaymove(bob, SOUTH)));
        r.Step(Second);
        Assert.Equal((6f, 3f), r.In(() => (cart.x, cart.y)));
        Assert.Equal((6f, 4f), r.In(() => (bed.x, bed.y)));
        Assert.Equal((6f, 3f), r.In(() => (bob.x, bob.y)));
        Assert.True(r.In(() => Dm.num(cart.cell.charge)) < charge, "the cart drew no charge");
        Assert.Equal(obj_vehicle_ridden_golfcart.base_movedelay, r.In(() => cart.movedelay), 3);

        // reverse: north into the bed's tile, still facing south, twice as slow
        r.In(() => Waiting.NoSleep(cart.relaymove(bob, NORTH)));
        r.Step(Second);
        Assert.Equal((6f, 4f), r.In(() => (cart.x, cart.y)));
        Assert.Equal((6f, 5f), r.In(() => (bed.x, bed.y)));
        Assert.Equal((float)SOUTH, r.In(() => Dm.num(cart.dir)));
        Assert.Equal(obj_vehicle_ridden_golfcart.base_movedelay * 2, r.In(() => cart.movedelay), 3);
        r.AssertNoRuntimes();

        // someone else pops the hood and takes the cell out: the cart will not move
        var ann = r.Join(7, 4, "Ann");
        r.In(() => Waiting.NoSleep(cart.click_alt(ann)));
        Assert.Equal(1f, r.In(() => cart.hood_open));
        Assert.True(HasOverlay(r, cart, "hood"));
        Assert.True(feed.Any("hood"), Diag(feed, r));
        r.In(() => Waiting.NoSleep(ann.drop_all_held_items()));
        r.In(() => Waiting.NoSleep(cart.attack_hand(ann, Dm.list())));
        Assert.Null(r.In(() => cart.cell));
        Assert.IsType<obj_item_stock_parts_power_store_cell_lead>(r.In(() => ann.get_active_held_item()));
        r.Step(Second);
        r.In(() => Waiting.NoSleep(cart.relaymove(bob, SOUTH)));
        r.Step(Second);
        Assert.Equal((6f, 4f), r.In(() => (cart.x, cart.y)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_golf_cart_bed_carries_a_crate_or_two_standing_passengers()
    {
        var r = new AudioRoom(13, 9, seed: 16824);
        var bob = r.Join(5, 5, "Bob");
        var cart = Place<obj_vehicle_ridden_golfcart>(r, 6, 4);
        var bed = r.In(() => cart.child);
        var crate = Place<obj_structure_closet_crate>(r, 5, 6);

        // the crate dragged onto the cart lands on the bed, drawn on it
        r.In(() => Waiting.NoSleep(cart.mouse_drop_receive(crate, bob)));
        Assert.Same(crate, r.In(() => bed.cargo));
        Assert.Same(bed, r.In(() => crate.loc));
        Assert.NotNull(r.In(() => cart.cargo_image));
        Assert.Contains("crate", r.In(() => Dm.str(Waiting.NoSleep(cart.examine(bob)) is DmList l ? string.Join(" ", Dm.each(l).Select(Dm.str)) : "")));
        // nobody sits on a loaded bed
        var ann = r.Join(6, 6, "Ann");
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(bed.buckle_mob(ann)))));

        // a hand on the bed unloads it behind the cart
        r.In(() => Waiting.NoSleep(bed.attack_hand(bob, Dm.list())));
        Assert.Null(r.In(() => bed.cargo));
        Assert.True(r.In(() => isturf(crate.loc)));
        Assert.Null(r.In(() => cart.cargo_image));

        // two standing passengers ride the bed, a third finds it full
        var cal = r.Join(7, 5, "Cal");
        var dan = r.Join(5, 4, "Dan");
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bed.buckle_mob(ann, force: TRUE)))));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bed.buckle_mob(cal, force: TRUE)))));
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(bed.buckle_mob(dan, force: TRUE)))));
        Assert.Equal(2, r.In(() => Dm.length(bed.buckled_mobs)));
        // facing south the second passenger is drawn below the first
        Assert.True(r.In(() => ann.layer) > r.In(() => cal.layer));
        r.In(() => Waiting.NoSleep(bed.unbuckle_mob(cal, force: TRUE)));
        Assert.Equal(r.In(() => Dm.num(initial(cal, "layer"))), r.In(() => cal.layer));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_hotrod_golf_cart_runs_over_a_lying_man_and_flings_a_standing_one()
    {
        var r = new AudioRoom(13, 9, seed: 16825);
        Feed feed = Listen(r);
        var bob = r.Join(6, 5, "Bob");
        var cart = Place<obj_vehicle_ridden_golfcart_hotrod>(r, 6, 5);
        Assert.True(r.In(() => cart.is_hotrod()));
        Assert.Equal("icons/obj/toys/golfcart_hotrod_split.dmi", r.In(() => Dm.str(cart.icon)));
        Drive(r, cart, bob);

        var ann = r.Join(6, 4, "Ann");
        r.In(() => Waiting.NoSleep(ann.set_body_position(LYING_DOWN)));
        r.Step(2);
        float brute = r.In(() => Dm.num(ann.get_brute_loss()));
        r.In(() => Waiting.NoSleep(cart.relaymove(bob, SOUTH)));
        r.Step(Second);
        Assert.Equal(4f, r.In(() => cart.y));
        Assert.True(r.In(() => Dm.num(ann.get_brute_loss())) > brute, "the hotrod did not hurt the man it ran over. " + Diag(feed, r));
        Assert.True(feed.Any("drives over"), Diag(feed, r));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/splat.ogg");
        Assert.NotNull(r.In(() => cart.GetComponent(typeof(datum_component_blood_walk))));

        // a standing man in the way is hit at full speed and thrown
        var cal = r.Join(6, 3, "Cal");
        r.Step(2);
        r.In(() => Waiting.NoSleep(cart.relaymove(bob, SOUTH)));
        r.Step(2 * Second);
        Assert.True(feed.Any("at full speed"), Diag(feed, r));
        Assert.NotEqual((6f, 3f), r.In(() => (cal.x, cal.y)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_golf_cart_kit_is_screwed_together_into_a_cart()
    {
        var r = new AudioRoom(13, 9, seed: 16826);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var kit = Place<obj_item_golfcart_kit>(r, 5, 4);
        r.In(() => Assert.Contains(Dm.each(Waiting.NoSleep(kit.examine(bob)) as DmList).Select(Dm.str), s => s.Contains("screwed", StringComparison.Ordinal)));
        var screwdriver = Hold<obj_item_screwdriver>(r, bob);
        r.In(() => Waiting.Detach(kit.screwdriver_act(bob, screwdriver)));
        r.Step(9 * Second);
        Assert.True(r.In(() => QDELETED(kit)), Diag(feed, r));
        Assert.NotNull(r.In(() => Dm.locate<obj_vehicle_ridden_golfcart>(locate(5, 4, 1))));
        Assert.True(feed.Any("You assemble"), Diag(feed, r));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/tools/ratchet.ogg");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_MULE_carries_a_rider_on_its_platform_and_only_an_emagged_ED_209_takes_one()
    {
        var r = new AudioRoom(13, 9, seed: 16827);
        var bob = r.Join(4, 4, "Bob");
        var mule = Place<mob_living_basic_bot_mulebot>(r, 4, 4);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(mule.load_mob(bob)))));
        Assert.NotNull(r.In(() => mule.GetComponent(typeof(datum_component_riding_creature_mulebot))));
        // tg's rider offset on the platform: 12 pixels up, drawn below a piggybacker
        Assert.Equal(MOB_BELOW_PIGGYBACK_LAYER, r.In(() => bob.layer), 3);

        var ann = r.Join(8, 4, "Ann");
        var ed = Place<mob_living_basic_bot_secbot_ed209>(r, 8, 4);
        Assert.Equal(1f, r.In(() => Dm.num(ed.can_buckle)));
        r.In(() => Waiting.NoSleep(ed.buckle_mob(ann, force: TRUE)));
        var riding = r.In(() => ed.GetComponent(typeof(datum_component_riding_creature_ed_bot)) as datum_component_riding_creature_ed_bot);
        Assert.NotNull(riding);
        Assert.False(r.In(() => Dm.truthy(riding.ride_check(ann, FALSE))));
        r.In(() => ed.bot_access_flags = Dm.num(Dm.bitor(ed.bot_access_flags, BOT_COVER_EMAGGED)));
        Assert.True(r.In(() => Dm.truthy(riding.ride_check(ann, FALSE))));
        r.In(() => ed.bot_mode_flags = Dm.num(Dm.bitand(ed.bot_mode_flags, ~BOT_MODE_ON)));
        Assert.False(r.In(() => Dm.truthy(riding.ride_check(ann, FALSE))));

        // the operatives' ED-209 takes whoever shares its faction
        var cal = r.Join(10, 4, "Cal");
        var nukie = Place<mob_living_basic_bot_secbot_ed209_nukie>(r, 10, 4);
        r.In(() => Waiting.NoSleep(nukie.buckle_mob(cal, force: TRUE)));
        var nukie_riding = r.In(() => nukie.GetComponent(typeof(datum_component_riding_creature_ed_bot_nukie)) as datum_component_riding_creature_ed_bot_nukie);
        Assert.NotNull(nukie_riding);
        Assert.False(r.In(() => Dm.truthy(nukie_riding.ride_check(cal, FALSE))));
        r.In(() => cal.faction = (nukie.faction as DmList).Copy());
        Assert.True(r.In(() => Dm.truthy(nukie_riding.ride_check(cal, FALSE))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Every_new_vehicle_type_is_made_initialized_and_deleted()
    {
        var r = new AudioRoom(13, 9, seed: 16828);
        r.Step(Second);
        Type[] types =
        [
            typeof(obj_vehicle_ridden_bicycle), typeof(obj_vehicle_ridden_speedbike), typeof(obj_vehicle_ridden_speedbike_red),
            typeof(obj_vehicle_ridden_golfcart), typeof(obj_vehicle_ridden_golfcart_loaded), typeof(obj_vehicle_ridden_golfcart_hotrod),
            typeof(obj_item_golfcart_kit), typeof(obj_item_key_golfcart),
        ];
        foreach (Type t in types)
        {
            var made = r.In(() => (atom)Dm.@new(t, locate(6, 4, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(made)), t.Name + " is inert");
            var bed = r.In(() => (made as obj_vehicle_ridden_golfcart)?.child);
            r.In(() => qdel(made));
            r.Step(2);
            Assert.True(r.In(() => QDELETED(made)), t.Name + " was not deleted");
            if (bed != null)
                Assert.True(r.In(() => QDELETED(bed)), t.Name + "'s bed was not deleted");
        }
        // deleting the bed takes the cart with it
        var cart = r.In(() => Dm.@new<obj_vehicle_ridden_golfcart>(locate(6, 4, 1)));
        r.Step(2);
        r.In(() => qdel(cart.child));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(cart)));
        r.AssertNoRuntimes();
    }
}
