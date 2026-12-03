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
/// The scooter, the skateboards and the wheelys (tg's scooter.dm, skateboards.dm, wheelys.dm, their riding components and the
/// skateboard's actions) in a booted toy room with players: a skateboard used in hand rolls its rider along and his kickflip
/// catches it back into his hand; a kickflip on spent stamina drops him; a crash into a wall knocks him back, then throws him; the
/// walk speed brakes the board; an ollie onto a row of tables grinds along them; the wheelys pop out under their wearer and back;
/// the hoverboard floats free of gravity and the holy board resists magic; the scooter comes apart into a skateboard and a frame
/// and goes back together. A sweep makes, initializes and deletes every type made live.
/// </summary>
public class SkateboardTests
{
    private static string Diag(Feed feed, AudioRoom r) => "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static T Hold<T>(AudioRoom r, mob_living_carbon_human who) where T : obj_item
    {
        T item = r.In(() => (T)Dm.@new(typeof(T), who.loc));
        r.Step(2);
        r.In(() =>
        {
            Waiting.NoSleep(who.drop_all_held_items());
            Waiting.NoSleep(who.put_in_active_hand(item));
        });
        r.In(() => Assert.Same(item, who.get_active_held_item()));
        return item;
    }

    private static T ActionOf<T>(AudioRoom r, mob who) where T : datum_action
        => r.In(() => Dm.each<T>(who.actions).FirstOrDefault());

    private static obj_vehicle_ridden_scooter_skateboard Ride(AudioRoom r, mob_living_carbon_human bob)
    {
        var item = Hold<obj_item_melee_skateboard>(r, bob);
        r.In(() => Waiting.NoSleep(item.attack_self(bob)));
        r.Step(2);
        var board = r.In(() => bob.buckled as obj_vehicle_ridden_scooter_skateboard);
        Assert.NotNull(board);
        return board;
    }

    [Fact]
    public void A_skateboard_put_on_its_wheels_rolls_its_rider_and_his_kickflip_catches_it()
    {
        var r = new AudioRoom(13, 9, seed: 16812);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        var item = Hold<obj_item_melee_skateboard>(r, bob);

        // used in hand: the board goes down under him and he stands on it, the item inside the vehicle
        r.In(() => Waiting.NoSleep(item.attack_self(bob)));
        r.Step(2);
        var board = r.In(() => bob.buckled as obj_vehicle_ridden_scooter_skateboard);
        Assert.NotNull(board);
        Assert.False(r.In(() => InertSeam.IsInert(board)));
        Assert.Same(item, r.In(() => board.board_item));
        Assert.Same(board, r.In(() => item.loc));
        Assert.True(r.In(() => Dm.truthy(board.density)), "a ridden board is dense");
        var riding = r.In(() => board.GetComponent(typeof(datum_component_riding_vehicle_scooter_skateboard)) as datum_component_riding_vehicle_scooter_skateboard);
        Assert.NotNull(riding);
        Assert.Equal(1.5f, r.In(() => riding.vehicle_move_delay));

        // he kicks off east: the board rolls him along
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => board.x));
        Assert.Equal(5f, r.In(() => bob.x));
        r.In(() => Assert.Contains(Dm.each(Waiting.NoSleep(board.examine(bob)) as DmList).Select(Dm.str), s => s.Contains("prevent crashing", StringComparison.Ordinal)));

        // the kickflip: the board flies up and lands back in his hand half a second later
        var kickflip = ActionOf<datum_action_vehicle_ridden_scooter_skateboard_kickflip>(r, bob);
        Assert.NotNull(kickflip);
        Assert.NotNull(ActionOf<datum_action_vehicle_ridden_scooter_skateboard_ollie>(r, bob));
        r.In(() => Waiting.NoSleep(kickflip.Trigger(bob)));
        Assert.True(feed.Any("sick kickflip"), Diag(feed, r));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/vehicles/skateboard_ollie.ogg");
        Assert.Null(r.In(() => bob.buckled));
        Assert.Equal(10f, r.In(() => Dm.num(bob.get_stamina_loss())), 3); // the board's instability
        r.Step(Second);
        Assert.True(r.In(() => QDELETED(board)));
        Assert.Same(item, r.In(() => bob.get_active_held_item()));
        Assert.Null(ActionOf<datum_action_vehicle_ridden_scooter_skateboard_kickflip>(r, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_kickflip_on_spent_stamina_drops_the_skater_and_leaves_the_board()
    {
        var r = new AudioRoom(13, 9, seed: 16813);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        var board = Ride(r, bob);
        r.In(() => Waiting.NoSleep(bob.adjust_stamina_loss(92)));
        var kickflip = ActionOf<datum_action_vehicle_ridden_scooter_skateboard_kickflip>(r, bob);
        r.In(() => Waiting.NoSleep(kickflip.Trigger(bob)));
        Assert.True(feed.Any("You fall flat onto the board!") || feed.Any("You smack against the board"), Diag(feed, r));
        Assert.Null(r.In(() => bob.buckled));
        Assert.True(r.In(() => Dm.truthy(bob.IsParalyzed())));
        r.Step(Second);
        Assert.False(r.In(() => QDELETED(board)), "a failed kickflip does not catch the board");
        Assert.False(r.In(() => Dm.truthy(board.density)), "an empty board is not dense");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_crash_into_a_wall_knocks_the_skater_back_then_throws_him_and_walking_prevents_it()
    {
        var r = new AudioRoom(13, 9, seed: 16814);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.In(() => Waiting.NoSleep(locate(6, 4, 1).ChangeTurf(typeof(turf_closed_wall))));
        r.Step(Second);
        var board = Ride(r, bob);
        var riding = r.In(() => board.GetComponent(typeof(datum_component_riding_vehicle_scooter_skateboard)) as datum_component_riding_vehicle_scooter_skateboard);
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => board.x));

        // walking: the board goes slower and does not crash into the wall
        r.In(() => Waiting.NoSleep(bob.set_move_intent(MOVE_INTENT_WALK)));
        Assert.Equal(2.1f, r.In(() => riding.vehicle_move_delay), 3);
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(0f, r.In(() => Dm.num(bob.get_stamina_loss())), 3);
        Assert.Same(board, r.In(() => bob.buckled));

        // running into it: a bang, sixty stamina and a step back with a spin
        r.In(() => Waiting.NoSleep(bob.set_move_intent(MOVE_INTENT_RUN)));
        Assert.Equal(1.5f, r.In(() => riding.vehicle_move_delay), 3);
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(2);
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/effects/bang.ogg");
        Assert.Equal(60f, r.In(() => Dm.num(bob.get_stamina_loss())), 3);
        Assert.Equal(4f, r.In(() => board.x));
        Assert.Same(board, r.In(() => bob.buckled));

        // again: past a hundred stamina he is thrown off, hurts his head without a helmet and lies stunned
        r.Step(Second);
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(Second);
        r.In(() => board.relaydrive(bob, EAST));
        r.Step(2);
        Assert.True(feed.Any("crashes into the wall, sending"), Diag(feed, r));
        Assert.Null(r.In(() => bob.buckled));
        Assert.True(r.In(() => Dm.num(bob.get_organ_loss(ORGAN_SLOT_BRAIN)) >= 5));
        Assert.True(r.In(() => Dm.truthy(bob.IsParalyzed())));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void An_ollie_onto_a_row_of_tables_grinds_along_them()
    {
        var r = new AudioRoom(13, 9, seed: 16815);
        Feed feed = Listen(r);
        var bob = r.Join(3, 4, "Bob");
        for (int x = 4; x <= 6; x++)
            Place<obj_structure_table>(r, x, 4);
        r.Step(Second);
        var board = Ride(r, bob);
        r.In(() => Waiting.NoSleep(board.setDir(EAST)));
        var ollie = ActionOf<datum_action_vehicle_ridden_scooter_skateboard_ollie>(r, bob);
        Assert.NotNull(ollie);
        r.In(() => Waiting.NoSleep(ollie.Trigger(bob)));
        Assert.Equal(4f, r.In(() => board.x));
        Assert.Equal(4f, r.In(() => bob.x));
        Assert.True(r.In(() => Dm.truthy(board.grinding)));
        Assert.Equal("skateboard-grind", r.In(() => board.icon_state));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/vehicles/skateboard_ollie.ogg");
        Assert.False(r.In(() => HAS_TRAIT(bob, TRAIT_PASSTABLE)));
        // the board will not take his steps while it grinds
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(board.relaymove(bob, NORTH)))));

        // it grinds on along the tables and stops past the last one
        r.Step(Second);
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/vehicles/skateboard_roll.ogg");
        Assert.False(r.In(() => Dm.truthy(board.grinding)));
        Assert.Equal("skateboard", r.In(() => board.icon_state));
        Assert.Equal(7f, r.In(() => board.x));
        Assert.Same(board, r.In(() => bob.buckled));
        Assert.True(r.In(() => Dm.num(bob.get_stamina_loss()) > 7.5f), "grinding drains the skater's stamina");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_wheelys_pop_out_under_their_wearer_and_back_and_the_ski_shoes_keep_to_snow()
    {
        var r = new AudioRoom(13, 9, seed: 16816);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        var shoes = r.In(() => Dm.@new<obj_item_clothing_shoes_wheelys>(bob.loc));
        r.Step(2);
        Assert.False(r.In(() => InertSeam.IsInert(shoes)));
        var wheels = r.In(() => shoes.wheels as obj_vehicle_ridden_scooter_skateboard_wheelys);
        Assert.NotNull(wheels);
        Assert.Same(shoes, r.In(() => wheels.shoes));
        Assert.Null(r.In(() => wheels.loc));

        // in hand, the button refuses; worn, it pops the wheels out under him
        r.In(() => Waiting.NoSleep(bob.put_in_active_hand(shoes)));
        r.In(() => Waiting.NoSleep(shoes.ui_action_click(bob, null)));
        Assert.Null(r.In(() => bob.buckled));
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_or_del(shoes, ITEM_SLOT_FEET)))));
        r.In(() => Waiting.NoSleep(shoes.ui_action_click(bob, null)));
        Assert.Same(wheels, r.In(() => bob.buckled));
        Assert.Equal("wheelys-on", r.In(() => shoes.worn_icon_state));
        Assert.True(feed.Any("You pop out the wheels"), Diag(feed, r));
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/items/weapons/tap.ogg");
        Assert.Equal(0f, r.In(() => (wheels.GetComponent(typeof(datum_component_riding_vehicle_scooter_skateboard_wheelys)) as datum_component_riding)!.vehicle_move_delay));

        r.In(() => wheels.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => bob.x));

        // the button again: the wheels go back into the heels
        r.In(() => Waiting.NoSleep(shoes.ui_action_click(bob, null)));
        Assert.Null(r.In(() => bob.buckled));
        Assert.Null(r.In(() => wheels.loc));
        Assert.Equal("wheelys", r.In(() => shoes.worn_icon_state));
        Assert.True(feed.Any("You pop the wheels back into place"), Diag(feed, r));

        // taken off while rolling, they put him down
        r.In(() => Waiting.NoSleep(shoes.ui_action_click(bob, null)));
        Assert.Same(wheels, r.In(() => bob.buckled));
        r.In(() => Waiting.NoSleep(bob.dropItemToGround(shoes)));
        Assert.Null(r.In(() => bob.buckled));
        Assert.Equal(0f, r.In(() => shoes.wheelToggle));

        // the ski shoes' skis only take snow
        var skis = r.In(() => Dm.@new<obj_item_clothing_shoes_wheelys_skishoes>(bob.loc));
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(bob.equip_to_slot_or_del(skis, ITEM_SLOT_FEET)))));
        r.In(() => Waiting.NoSleep(skis.ui_action_click(bob, null)));
        var skiVehicle = r.In(() => bob.buckled as obj_vehicle_ridden_scooter_skateboard_wheelys_skishoes);
        Assert.NotNull(skiVehicle);
        Assert.True(feed.Any("You pop out the skis"), Diag(feed, r));
        float x0 = r.In(() => bob.x);
        r.In(() => skiVehicle.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(x0, r.In(() => bob.x));
        Assert.True(feed.Any("can not go onto"), Diag(feed, r));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_hoverboard_floats_free_of_gravity_the_holy_board_resists_magic_and_the_scooter_comes_apart()
    {
        var r = new AudioRoom(13, 9, seed: 16817);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.Step(Second);

        // the hoverboard: its rider ignores gravity on solid ground
        var hover = Place<obj_vehicle_ridden_scooter_skateboard_hoverboard>(r, 4, 4);
        r.Step(2);
        r.In(() => Assert.True(Dm.truthy(Waiting.NoSleep(hover.buckle_mob(bob, force: TRUE)))));
        var hovering = r.In(() => hover.GetComponent(typeof(datum_component_riding_vehicle_scooter_skateboard_hover)) as datum_component_riding_vehicle_scooter_skateboard_hover);
        Assert.NotNull(hovering);
        Assert.Equal(TRUE, r.In(() => hovering.override_allow_spacemove));
        Assert.Equal(0f, r.In(() => Dm.num(hover.has_gravity())));
        Assert.IsType<obj_item_melee_skateboard_hoverboard>(r.In(() => hover.board_item));
        r.In(() => Waiting.NoSleep(hover.unbuckle_mob(bob, force: TRUE)));

        // the holy board carries the anti-magic component
        var holy = Place<obj_vehicle_ridden_scooter_skateboard_hoverboard_holyboarded>(r, 6, 6);
        r.Step(2);
        Assert.NotNull(r.In(() => holy.GetComponent(typeof(datum_component_anti_magic))));
        Assert.IsType<obj_item_melee_skateboard_holyboard>(r.In(() => holy.board_item));

        // the scooter: a wrench takes the handlebars off (a skateboard and two rods), rods put them back on
        var scooter = Place<obj_vehicle_ridden_scooter>(r, 5, 4);
        r.Step(2);
        var wrench = Hold<obj_item_wrench>(r, bob);
        r.In(() => Waiting.Detach(scooter.wrench_act(bob, wrench)));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(scooter)));
        var improvised = r.In(() => Dm.locate<obj_vehicle_ridden_scooter_skateboard_improvised>(locate(5, 4, 1)));
        Assert.NotNull(improvised);
        Assert.Equal(2f, r.In(() => Dm.each<obj_item_stack_rods>(locate(5, 4, 1)).Sum(s => s.amount)));
        var rods = r.In(() => Dm.locate<obj_item_stack_rods>(locate(5, 4, 1)));
        r.In(() =>
        {
            Waiting.NoSleep(bob.drop_all_held_items());
            Waiting.NoSleep(bob.put_in_active_hand(rods));
        });
        r.In(() => Waiting.Detach(improvised.item_interaction(bob, rods, Dm.list())));
        r.Step(5 * Second);
        Assert.True(r.In(() => QDELETED(improvised)));
        var rebuilt = r.In(() => Dm.locate<obj_vehicle_ridden_scooter>(locate(5, 4, 1)));
        Assert.NotNull(rebuilt);
        Assert.True(feed.Any("creating handlebars"), Diag(feed, r));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Every_scooter_skateboard_and_wheely_type_is_made_initialized_and_deleted()
    {
        var r = new AudioRoom(13, 9, seed: 16818);
        r.Step(Second);
        Type[] types =
        [
            typeof(obj_vehicle_ridden_scooter), typeof(obj_vehicle_ridden_scooter_skateboard), typeof(obj_vehicle_ridden_scooter_skateboard_pro),
            typeof(obj_vehicle_ridden_scooter_skateboard_pro_holodeck), typeof(obj_vehicle_ridden_scooter_skateboard_hoverboard),
            typeof(obj_vehicle_ridden_scooter_skateboard_hoverboard_holyboarded), typeof(obj_vehicle_ridden_scooter_skateboard_hoverboard_admin),
            typeof(obj_vehicle_ridden_scooter_skateboard_improvised), typeof(obj_vehicle_ridden_scooter_skateboard_wheelys),
            typeof(obj_vehicle_ridden_scooter_skateboard_wheelys_rollerskates), typeof(obj_vehicle_ridden_scooter_skateboard_wheelys_skishoes),
            typeof(obj_item_melee_skateboard), typeof(obj_item_melee_skateboard_improvised), typeof(obj_item_melee_skateboard_pro),
            typeof(obj_item_melee_skateboard_hoverboard), typeof(obj_item_melee_skateboard_hoverboard_admin), typeof(obj_item_melee_skateboard_holyboard),
            typeof(obj_item_scooter_frame), typeof(obj_item_clothing_shoes_wheelys), typeof(obj_item_clothing_shoes_wheelys_rollerskates),
            typeof(obj_item_clothing_shoes_wheelys_skishoes),
        ];
        foreach (Type t in types)
        {
            var made = r.In(() => (atom)Dm.@new(t, locate(6, 4, 1)));
            r.Step(2);
            Assert.False(r.In(() => InertSeam.IsInert(made)), t.Name + " is inert");
            r.In(() => qdel(made));
            r.Step(2);
            Assert.True(r.In(() => QDELETED(made)), t.Name + " was not deleted");
        }
        r.AssertNoRuntimes();
    }
}
