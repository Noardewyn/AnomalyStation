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
/// The fireman carry and the piggyback (tg's human.dm:870-958 and the human riding component of riding_mob.dm:217-327) in a
/// booted toy room with players: a carrier who holds a lying crewman in an aggressive grab drags him onto himself and, after
/// five seconds, carries him across his shoulders with one arm, walking slower until he sets him down; a crewman held in an
/// aggressive grab drags himself onto the grabber and rides on his back, holding on with both arms; the carrier shoves his
/// rider off with a right click and drops him when he falls over; the checks refuse a standing body, an unconscious rider and
/// a buckle that is not forced.
/// </summary>
public class FiremanCarryTests
{
    private static string Diag(Feed feed, AudioRoom r) => "chat: " + string.Join(" | ", feed.Chat.Select(c => c.Html)) + " runtimes: " + string.Join("\n", r.Room.RuntimeText);

    private static (AudioRoom R, Feed Feed, mob_living_carbon_human Bob, mob_living_carbon_human Alice) Room(ulong seed)
    {
        var r = new AudioRoom(11, 9, seed: seed);
        Feed feed = Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        mob_living_carbon_human alice = r.Join(4, 4, "Alice");
        r.Step(Second);
        return (r, feed, bob, alice);
    }

    private static string Name(AudioRoom r, mob_living_carbon_human who) => r.In(() => Dm.str(who.name));

    private static string Names(AudioRoom r, string text, mob_living_carbon_human bob, mob_living_carbon_human alice)
        => text.Replace("Bob", Name(r, bob)).Replace("Alice", Name(r, alice));

    private static void Grab(AudioRoom r, mob_living_carbon_human grabber, mob_living_carbon_human grabbed) => r.In(() =>
    {
        Waiting.NoSleep(grabber.start_pulling(grabbed));
        Waiting.NoSleep(grabber.setGrabState(GRAB_AGGRESSIVE));
    });

    private static int Offhands(AudioRoom r, mob_living_carbon_human who) => r.In(() => Dm.each(who.held_items).Count(i => i is obj_item_riding_offhand));

    private static void LieDown(AudioRoom r, mob_living_carbon_human who) => r.In(() => { Waiting.NoSleep(who.set_resting(TRUE, TRUE)); });

    [Fact]
    public void A_lying_crewman_is_lifted_over_the_shoulders_carried_slower_and_set_down()
    {
        var (r, feed, bob, alice) = Room(17401);
        LieDown(r, alice);
        Grab(r, bob, alice);

        // the drag of the grabbed body onto the carrier starts the five-second lift
        r.Command(() => Waiting.Detach(bob.mouse_buckle_handling(alice, bob)));
        r.Step(Second);
        Assert.True(feed.Any(Names(r, "Bob starts lifting Alice onto ", bob, alice)), Diag(feed, r));
        Assert.True(feed.Any(Names(r, "You start to lift Alice onto your back", bob, alice)), Diag(feed, r));
        Assert.Null(r.In(() => alice.buckled));
        r.Step(5 * Second);
        Assert.Same(bob, r.In(() => alice.buckled));

        var riding = r.In(() => bob.GetComponent(typeof(datum_component_riding_creature_human)) as datum_component_riding_creature_human);
        Assert.NotNull(riding);
        Assert.False(Attribute.IsDefined(typeof(datum_component_riding_creature_human), typeof(DmInertAttribute)), "the human riding is live");
        Assert.Equal(90f, r.In(() => Dm.num(bob.buckle_lying)));
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(riding.ride_check_flags, CARRIER_NEEDS_ARM))));
        Assert.Equal(1, Offhands(r, bob));
        Assert.True(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_human_carry)))), "the carrier walks slower");
        float carrying = r.In(() => Dm.num(bob.cached_multiplicative_slowdown));
        // tg's fireman offsets: six pixels up whichever way the carrier faces, and the lying body's own six back
        Assert.Equal(6f - PIXEL_Y_OFFSET_LYING, r.In(() => Dm.num(alice.pixel_z)));

        // the carried body goes where the carrier goes
        r.In(() => Waiting.NoSleep(bob.Move(get_step(bob, EAST), EAST)));
        r.Step(2);
        Assert.Equal(5f, r.In(() => bob.x));
        Assert.Equal(5f, r.In(() => alice.x));
        Assert.Same(bob, r.In(() => alice.buckled));

        // set down: the slowdown and the offhand go with the component
        r.In(() => Waiting.NoSleep(bob.unbuckle_mob(alice)));
        r.Step(2);
        Assert.Null(r.In(() => alice.buckled));
        Assert.Equal(0, Offhands(r, bob));
        Assert.False(r.In(() => Dm.truthy(bob.has_movespeed_modifier(typeof(datum_movespeed_modifier_human_carry)))));
        Assert.Equal(carrying - HUMAN_CARRY_SLOWDOWN, r.In(() => Dm.num(bob.cached_multiplicative_slowdown)), 3);
        Assert.True(r.In(() => QDELETED(riding)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_quick_carrier_lifts_faster_and_a_standing_body_cannot_be_carried()
    {
        var (r, feed, bob, alice) = Room(17402);

        // standing: refused with tg's line, and the drag does nothing
        r.In(() => Waiting.NoSleep(bob.fireman_carry(alice)));
        Assert.True(feed.Any(Names(r, "You can't fireman carry Alice while ", bob, alice)), Diag(feed, r));
        Assert.False(r.In(() => Dm.truthy(bob.can_be_firemanned(alice))));
        Grab(r, bob, alice);
        Assert.Null(r.In(() => Waiting.NoSleep(bob.mouse_buckle_handling(alice, bob))));

        // TRAIT_QUICKER_CARRY takes two seconds off the five: lifted "very quickly" in three
        LieDown(r, alice);
        Grab(r, bob, alice);
        r.In(() => ADD_TRAIT(bob, TRAIT_QUICKER_CARRY, "test"));
        Assert.True(r.In(() => Dm.truthy(bob.can_be_firemanned(alice))));
        r.Command(() => Waiting.Detach(bob.mouse_buckle_handling(alice, bob)));
        r.Step(Second);
        Assert.True(feed.Any(Names(r, "starts very quickly lifting Alice", bob, alice)), Diag(feed, r));
        r.Step(2 * Second + 5);
        Assert.Same(bob, r.In(() => alice.buckled));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_grabbed_crewman_climbs_onto_the_grabbers_back_and_holds_on_with_both_arms()
    {
        var (r, feed, bob, alice) = Room(17403);
        Grab(r, bob, alice);

        // she drags herself onto him: a second and a half of climbing
        r.Command(() => Waiting.Detach(bob.mouse_buckle_handling(alice, alice)));
        r.Step(Second / 2);
        Assert.True(feed.Any(Names(r, "Alice starts to climb onto Bob", bob, alice)), Diag(feed, r));
        r.Step(2 * Second);
        Assert.Same(bob, r.In(() => alice.buckled));
        Assert.Equal(0f, r.In(() => Dm.num(bob.buckle_lying)));
        Assert.Equal(2, Offhands(r, alice));
        Assert.Equal(0, Offhands(r, bob));
        Assert.True(r.In(() => HAS_TRAIT_FROM(alice, TRAIT_UNDENSE, VEHICLE_TRAIT)));
        Assert.Equal(8f, r.In(() => Dm.num(alice.pixel_z)));
        Assert.Null(r.In(() => bob.pulling)); // the riding stops the carrier's pull

        // the rider goes where the carrier goes
        r.In(() => Waiting.NoSleep(bob.Move(get_step(bob, EAST), EAST)));
        r.Step(2);
        Assert.Equal(5f, r.In(() => bob.x));
        Assert.Equal(5f, r.In(() => alice.x));
        Assert.Same(bob, r.In(() => alice.buckled));

        // the carrier shoves her off with a right click: down for four seconds, and the trait goes
        r.In(() => Waiting.NoSleep(bob.UnarmedAttack(alice, TRUE, Dm.list(Dm.kv(RIGHT_CLICK, "1")))));
        r.Step(2);
        Assert.Null(r.In(() => alice.buckled));
        Assert.True(feed.Any(Names(r, "Bob pushes Alice off of ", bob, alice)), Diag(feed, r));
        Assert.True(r.In(() => HAS_TRAIT(alice, TRAIT_KNOCKEDOUT) || alice.body_position == LYING_DOWN), "knocked down");
        Assert.False(r.In(() => HAS_TRAIT_FROM(alice, TRAIT_UNDENSE, VEHICLE_TRAIT)));
        Assert.Equal(0, Offhands(r, alice));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_carrier_who_falls_over_brings_his_rider_down_with_him()
    {
        var (r, feed, bob, alice) = Room(17404);
        Grab(r, bob, alice);
        r.Command(() => Waiting.Detach(bob.mouse_buckle_handling(alice, alice)));
        r.Step(3 * Second);
        Assert.Same(bob, r.In(() => alice.buckled));

        r.In(() => Waiting.NoSleep(bob.Knockdown(2 * SECONDS)));
        r.Step(2);
        Assert.Null(r.In(() => alice.buckled));
        Assert.True(feed.Any(Names(r, "You fall to the ground, bringing Alice with you!", bob, alice)), Diag(feed, r));
        Assert.True(feed.Any(Names(r, "Bob falls to the ground, bringing you with ", bob, alice)), Diag(feed, r));
        Assert.True(r.In(() => alice.body_position == LYING_DOWN), "the rider is down too");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_checks_refuse_an_unconscious_rider_an_unforced_buckle_and_a_mob_that_cannot_mount()
    {
        var (r, feed, bob, alice) = Room(17405);
        Assert.True(r.In(() => Dm.truthy(bob.can_piggyback(alice))));
        Assert.True(r.In(() => Dm.truthy(bob.can_buckle)), "the ridable element makes a human buckleable");

        // a buckle that is not forced always fails: only the carry and the piggyback buckle onto a human
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(bob.is_buckle_possible(alice, FALSE, TRUE)))));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bob.is_buckle_possible(alice, TRUE, TRUE)))));

        // without TRAIT_CAN_MOUNT_HUMANS she can't seem to mount him
        r.In(() => REMOVE_TRAIT(alice, TRAIT_CAN_MOUNT_HUMANS, INNATE_TRAIT));
        Assert.False(r.In(() => Dm.truthy(Waiting.NoSleep(bob.is_buckle_possible(alice, TRUE, TRUE)))));
        Assert.True(feed.Any(Names(r, "Alice really can't seem to mount Bob...", bob, alice)), Diag(feed, r));
        r.In(() => ADD_TRAIT(alice, TRAIT_CAN_MOUNT_HUMANS, INNATE_TRAIT));

        // unconscious: no piggyback
        r.In(() => Waiting.NoSleep(alice.Unconscious(10 * SECONDS)));
        r.Step(2);
        Assert.False(r.In(() => Dm.truthy(bob.can_piggyback(alice))));
        r.In(() => Waiting.NoSleep(bob.piggyback(alice)));
        Assert.True(feed.Any(Names(r, "You can't piggyback ride Bob right now!", bob, alice)), Diag(feed, r));
        Assert.Null(r.In(() => alice.buckled));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_human_riding_component_is_made_and_deleted_cleanly()
    {
        var (r, _, bob, alice) = Room(17406);
        LieDown(r, alice);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(bob.buckle_mob(alice, TRUE, TRUE, CARRIER_NEEDS_ARM)))));
        var riding = r.In(() => bob.GetComponent(typeof(datum_component_riding_creature_human)) as datum_component_riding_creature_human);
        Assert.NotNull(riding);
        r.In(() => qdel(riding));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(riding)));
        Assert.Equal(0, Offhands(r, bob));
        r.In(() => bob.unbuckle_all_mobs());
        r.Step(2);

        // a human dies and the riding goes with the buckle; a dead human takes no rider
        r.In(() => Waiting.NoSleep(bob.buckle_mob(alice, TRUE, TRUE, CARRIER_NEEDS_ARM)));
        Assert.Same(bob, r.In(() => alice.buckled));
        r.In(() => Waiting.NoSleep(bob.death()));
        r.Step(2);
        Assert.Null(r.In(() => alice.buckled));
        Assert.False(r.In(() => Dm.truthy(bob.can_buckle)));
        r.AssertNoRuntimes();
    }

    // The radial's entries Bob or Alice is offered on the other, as the hover asks them
    private static RadialExtra[] Offered(AudioRoom r, mob_living_carbon_human user, mob_living_carbon_human target)
        => r.In(() => RadialExtras.Of(user, target).Select(e => e.Kind).ToArray());

    // The radial's choice sends tg's drag, which the server takes as the client's drop (the first-person drags of the own sprite)
    private static void Drop(AudioRoom r, mob_living_carbon_human by, atom dragged, atom over)
        => r.Command(() => ClientSeam.Drop(by.client, dragged, over, "left=1;button=left;drag=left", "left=1;button=left;drag=left", 5));

    [Fact]
    public void The_radial_offers_Carry_on_a_lying_body_held_in_an_aggressive_grab_and_its_choice_lifts_it()
    {
        var (r, feed, bob, alice) = Room(17407);
        LieDown(r, alice);
        r.Step(2);
        RadialExtra[] kinds = Offered(r, bob, alice);
        Assert.DoesNotContain(RadialExtra.Carry, kinds); // no grab: tg's drag opens her strip menu instead
        Assert.Contains(RadialExtra.Strip, kinds);
        Grab(r, bob, alice);
        kinds = Offered(r, bob, alice);
        Assert.Contains(RadialExtra.Carry, kinds);
        Assert.DoesNotContain(RadialExtra.Strip, kinds); // should_strip says no to a carrier (human_stripping.dm:26)
        Assert.Contains((RadialExtra.Carry, "Carry"), r.In(() => RadialExtras.Of(bob, alice)));
        Assert.DoesNotContain(RadialExtra.Carry, Offered(r, alice, bob)); // the grabbed one carries no one

        // the choice is tg's drag of her body onto himself: the five-second lift, then she is over his shoulders and offered nothing more
        Drop(r, bob, alice, bob);
        r.Step(Second);
        Assert.True(feed.Any(Names(r, "You start to lift Alice onto your back", bob, alice)), Diag(feed, r));
        r.Step(5 * Second);
        Assert.Same(bob, r.In(() => alice.buckled));
        Assert.DoesNotContain(RadialExtra.Carry, Offered(r, bob, alice));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_radial_offers_Piggyback_to_the_one_held_in_an_aggressive_grab_and_its_choice_climbs_on()
    {
        var (r, feed, bob, alice) = Room(17408);
        Assert.DoesNotContain(RadialExtra.Piggyback, Offered(r, alice, bob)); // not held
        r.In(() => Waiting.NoSleep(bob.start_pulling(alice)));
        Assert.DoesNotContain(RadialExtra.Piggyback, Offered(r, alice, bob)); // a passive pull is not enough (mouse_buckle_handling)
        Grab(r, bob, alice);
        Assert.Contains((RadialExtra.Piggyback, "Piggyback"), r.In(() => RadialExtras.Of(alice, bob)));
        Assert.DoesNotContain(RadialExtra.Piggyback, Offered(r, bob, alice)); // the grabber climbs on no one
        Assert.DoesNotContain(RadialExtra.Carry, Offered(r, bob, alice)); // she stands: no fireman carry

        // the choice is tg's drag of herself onto him: a second and a half of climbing, then she rides
        Drop(r, alice, alice, bob);
        r.Step(Second / 2);
        Assert.True(feed.Any(Names(r, "Alice starts to climb onto Bob", bob, alice)), Diag(feed, r));
        r.Step(2 * Second);
        Assert.Same(bob, r.In(() => alice.buckled));
        Assert.DoesNotContain(RadialExtra.Piggyback, Offered(r, alice, bob));
        r.AssertNoRuntimes();
    }
}
