using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.Gaps;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// The shuttle props of `shuttle/misc/`: the navigation gigabeacon and its folded item, the shuttle remote, the wabbajack statue and
/// its altars (an energy cannon that fires while two altars hold sleepers), the bardrone, the luxury shuttle's ticket field and the
/// hammer and sickle decal.
/// </summary>
public class ShuttleMiscTests
{
    private const int Second = 20;

    private sealed class Feed : IMessageSink
    {
        public List<(object Target, string Text)> Lines { get; } = new();

        void IMessageSink.Chat(object target, DmList message) => Lines.Add((target, Dm.str(message?["html"])));

        public void Output(object target, string text) { }

        public void Balloon(object viewer, object atom, string text) => Lines.Add((viewer, "balloon: " + text));

        public bool Any(string text) => Lines.Any(l => l.Text != null && l.Text.Contains(text, StringComparison.Ordinal));
    }

    private static Feed Listen(AudioRoom r)
    {
        var feed = new Feed();
        PresentationSinks.Of(r.World).Messages = feed;
        return feed;
    }

    private static string Text(object lines) => string.Join("\n", Dm.each(lines as DmList).Cast<object>().Select(Dm.str));

    // ---------------------------------------------------------------- the navigation gigabeacon

    [Fact]
    public void The_beacon_names_itself_joins_the_beacon_list_and_leaves_it_when_destroyed()
    {
        var r = new AudioRoom(9, 9, seed: 8101);
        var beacon = r.In(() => Dm.@new<obj_machinery_spaceship_navigation_beacon>(locate(4, 4, 1)));
        Assert.StartsWith("radio navigation gigabeacon 1-", beacon.name);
        Assert.Equal("beacon_active", beacon.icon_state);
        Assert.True(r.In(() => Dm.@in(beacon, SSshuttle.beacon_list)));
        Assert.NotNull(beacon.radio);
        Assert.Equal((float)FREQ_RADIO_NAV_BEACON, Dm.num(r.In(() => beacon.radio.frequency)));
        Assert.Equal((float)RADIO_FREQENCY_LOCKED, Dm.num(r.In(() => beacon.radio.freqlock)));

        r.In(() => qdel(beacon));
        r.Step(2);
        Assert.False(r.In(() => Dm.@in(beacon, SSshuttle.beacon_list)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_multitool_right_click_locks_and_unlocks_the_beacon_and_an_emp_locks_it()
    {
        var r = new AudioRoom(9, 9, seed: 8102);
        var bob = r.Join(3, 4, "Bob");
        var beacon = r.In(() => Dm.@new<obj_machinery_spaceship_navigation_beacon>(locate(4, 4, 1)));
        var tool = r.In(() => Dm.@new<obj_item_multitool>(bob.loc));

        Assert.Equal(TRUE, r.In(() => Dm.num(Waiting.NoSleep(beacon.multitool_act_secondary(bob, tool)))));
        Assert.Equal(TRUE, beacon.locked);
        Assert.Equal("beacon_locked", beacon.icon_state);
        string locked = r.In(() => Text(Waiting.NoSleep(beacon.examine(bob))));
        Assert.Contains("LOCKED", locked);
        Assert.Contains("145.5 kHz", locked);

        r.In(() => Waiting.NoSleep(beacon.multitool_act_secondary(bob, tool)));
        Assert.Equal(FALSE, beacon.locked);
        Assert.Equal("beacon_active", beacon.icon_state);
        Assert.Contains("operating normally", r.In(() => Text(Waiting.NoSleep(beacon.examine(bob)))));

        r.In(() => Waiting.NoSleep(beacon.emp_act(1)));
        r.Step(2);
        Assert.Equal(TRUE, beacon.locked);
        Assert.Equal("beacon_locked", beacon.icon_state);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_beacon_announces_its_position_on_its_radio_when_its_cooldown_is_over()
    {
        var r = new AudioRoom(9, 9, seed: 8103);
        var beacon = r.In(() => Dm.@new<obj_machinery_spaceship_navigation_beacon>(locate(4, 4, 1)));
        float before = r.In(() => Dm.num(beacon.next_automatic_message_time));
        Assert.True(before > 0);

        // not yet: process leaves the cooldown alone
        r.In(() => beacon.process(2));
        Assert.Equal(before, Dm.num(beacon.next_automatic_message_time));

        r.In(() => beacon.next_automatic_message_time = 0);
        r.In(() => beacon.process(2));
        Assert.True(Dm.num(beacon.next_automatic_message_time) >= beacon.automatic_message_cooldown);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_folded_gigabeacon_deploys_into_a_beacon_after_three_seconds()
    {
        var r = new AudioRoom(9, 9, seed: 8104);
        var bob = r.Join(3, 4, "Bob");
        var item = r.In(() => Dm.@new<obj_item_folded_navigation_gigabeacon>(bob.loc));
        Assert.NotNull(r.In(() => item.GetComponent(typeof(datum_component_deployable))));
        Assert.Contains("deployed <b>in hand</b>", r.In(() => Text(Waiting.NoSleep(item.examine(bob)))));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(item)));
        r.Step(2);

        r.In(() => Waiting.Detach(item.attack_self(bob)));
        r.Step(Second);
        Assert.Empty(r.In(() => Dm.each<obj_machinery_spaceship_navigation_beacon>().ToList()));
        r.Step(3 * Second);

        var beacons = r.In(() => Dm.each<obj_machinery_spaceship_navigation_beacon>().ToList());
        Assert.Single(beacons);
        Assert.True(r.In(() => Dm.@in(beacons[0], SSshuttle.beacon_list)));
        Assert.True(r.In(() => QDELETED(item)));
        r.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the shuttle remote

    private static obj_machinery_computer_shuttle Console(AudioRoom r, int x, int y, bool remote = true) => r.In(() =>
    {
        var console = Dm.@new<obj_machinery_computer_shuttle>(locate(x, y, 1));
        console.may_be_remote_controlled = remote ? TRUE : FALSE;
        return console;
    });

    [Fact]
    public void The_remote_links_to_a_console_that_allows_it_once_and_beeps()
    {
        var r = new AudioRoom(9, 9, seed: 8105);
        var bob = r.Join(3, 4, "Bob");
        var feed = Listen(r);
        var remote = r.In(() => Dm.@new<obj_item_shuttle_remote>(bob.loc));
        var console = Console(r, 4, 4);
        var wall = r.In(() => Dm.@new<obj_structure_table>(locate(5, 4, 1)));

        Assert.Equal(NONE, r.In(() => Dm.num(Waiting.NoSleep(remote.interact_with_atom(wall, bob, Dm.list())))));

        Assert.Equal(ITEM_INTERACT_SUCCESS, r.In(() => Dm.num(Waiting.NoSleep(remote.interact_with_atom(console, bob, Dm.list())))));
        Assert.Same(console, r.In(() => remote.computer_ref.resolve()));
        Assert.Same(remote, r.In(() => console.remote_ref.resolve()));
        r.Step();
        Assert.Contains(r.Sounds.Heard, h => h.File?.EndsWith("beep.ogg", StringComparison.Ordinal) == true);
        Assert.True(feed.Any("balloon: linked"));

        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Dm.num(Waiting.NoSleep(remote.interact_with_atom(console, bob, Dm.list())))));
        Assert.True(feed.Any("balloon: already linked!"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_remote_refuses_a_console_that_is_taken_or_not_remote_controllable()
    {
        var r = new AudioRoom(9, 9, seed: 8106);
        var bob = r.Join(3, 4, "Bob");
        var feed = Listen(r);
        var first = r.In(() => Dm.@new<obj_item_shuttle_remote>(bob.loc));
        var second = r.In(() => Dm.@new<obj_item_shuttle_remote>(bob.loc));
        var console = Console(r, 4, 4);
        var plain = Console(r, 4, 6, remote: false);

        r.In(() => Waiting.NoSleep(first.interact_with_atom(console, bob, Dm.list())));
        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Dm.num(Waiting.NoSleep(second.interact_with_atom(console, bob, Dm.list())))));
        Assert.Equal(ITEM_INTERACT_BLOCKING, r.In(() => Dm.num(Waiting.NoSleep(second.interact_with_atom(plain, bob, Dm.list())))));
        Assert.Equal(2, feed.Lines.Count(l => l.Text == "balloon: occupied signal!"));
        Assert.Null(second.computer_ref);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_maploaded_remote_links_to_the_console_on_its_tile()
    {
        var r = new AudioRoom(9, 9, seed: 8107);
        var console = Console(r, 4, 4);
        var remote = r.In(() => Dm.@new<obj_item_shuttle_remote>(locate(4, 4, 1)));
        Assert.Null(remote.computer_ref); // a runtime remote does not look
        // the map loader's Initialize(mapload = TRUE) on a fresh remote
        remote.flags_1 = Dm.num(Dm.bitand(remote.flags_1, ~INITIALIZED_1));
        r.In(() => remote.Initialize(TRUE));
        Assert.Same(console, r.In(() => remote.computer_ref.resolve()));
        Assert.Same(remote, r.In(() => console.remote_ref.resolve()));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_remote_cannot_be_used_unlinked_or_with_a_locked_console()
    {
        var r = new AudioRoom(9, 9, seed: 8108);
        var bob = r.Join(3, 4, "Bob");
        var feed = Listen(r);
        var remote = r.In(() => Dm.@new<obj_item_shuttle_remote>(bob.loc));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(remote)));
        r.Step(2);

        Assert.Equal(FALSE, r.In(() => Dm.num(Waiting.NoSleep(remote.can_use(bob)))));
        Assert.True(feed.Any("balloon: no nav computer!"));

        var console = Console(r, 4, 4);
        r.In(() => Waiting.NoSleep(remote.interact_with_atom(console, bob, Dm.list())));
        console.locked = TRUE;
        Assert.Equal(FALSE, r.In(() => Dm.num(Waiting.NoSleep(remote.can_use(bob)))));
        Assert.True(feed.Any("balloon: nav computer locked!"));
        r.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the energy cannon and the wabbajack statue

    [Fact]
    public void The_energy_cannon_is_live_and_fires_without_power()
    {
        var r = new AudioRoom(13, 9, seed: 8109);
        var cannon = r.In(() => Dm.@new<obj_machinery_power_emitter_energycannon>(locate(4, 4, 1)));
        Assert.Equal(TRUE, cannon.active);
        Assert.Equal(TRUE, cannon.welded);
        Assert.Equal(0f, Dm.num(cannon.last_shot));
        r.Step(15 * Second);
        Assert.True(Dm.num(cannon.last_shot) > 0, "the cannon never fired");
        r.AssertNoRuntimes();
    }

    private static (obj_machinery_power_emitter_energycannon_magical Statue, obj_structure_table_abductor_wabbajack Left, obj_structure_table_abductor_wabbajack Right) Altar(AudioRoom r)
    {
        var statue = r.In(() => Dm.@new<obj_machinery_power_emitter_energycannon_magical>(locate(6, 6, 1)));
        var left = r.In(() => Dm.@new<obj_structure_table_abductor_wabbajack_left>(locate(5, 4, 1)));
        var right = r.In(() => Dm.@new<obj_structure_table_abductor_wabbajack_right>(locate(7, 4, 1)));
        return (statue, left, right);
    }

    [Fact]
    public void An_altar_without_a_statue_is_inert_and_with_one_takes_its_name_back()
    {
        var r = new AudioRoom(13, 9, seed: 8110);
        var lone = r.In(() => Dm.@new<obj_structure_table_abductor_wabbajack_left>(locate(5, 4, 1)));
        r.In(() => lone.process(2));
        Assert.Equal("inert wabbajack altar", lone.name);
        Assert.Null(lone.our_statue);

        var statue = r.In(() => Dm.@new<obj_machinery_power_emitter_energycannon_magical>(locate(6, 6, 1)));
        r.In(() => lone.process(2));
        Assert.Equal("wabbajack altar", lone.name);
        Assert.Same(statue, lone.our_statue);
        Assert.Equal("You sleep so it may wake.", lone.desc);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Two_occupied_altars_wake_the_statue_and_it_sleeps_again_when_one_empties()
    {
        var r = new AudioRoom(13, 9, seed: 8111);
        var (statue, left, right) = Altar(r);
        Assert.Equal(FALSE, statue.active);
        Assert.Equal("wabbajack_statue", statue.icon_state);
        var one = r.Dummy(5, 4);
        var two = r.Dummy(7, 4);

        r.In(() => left.process(2));
        // the sleeper is purple, asleep, and the first altar speaks its description
        Assert.True(Dm.@in(one, left.sleepers));
        Assert.NotNull(r.In(() => one.IsSleeping()));
        Assert.Equal(FALSE, r.In(() => Dm.num(left.never_spoken)));
        r.In(() => statue.process_early(2));
        Assert.Equal(FALSE, statue.active); // one altar is not enough

        r.In(() => right.process(2));
        r.In(() => statue.process_early(2));
        Assert.Equal(TRUE, statue.active);
        Assert.Equal("wabbajack_statue_on", statue.icon_state);
        Assert.Equal(2, statue.active_tables.len);

        // the second sleeper steps off: its altar loses it, and the statue closes its eyes
        r.In(() => Waiting.NoSleep(two.forceMove(locate(9, 6, 1))));
        r.In(() => right.process(2));
        r.In(() => statue.process_early(2));
        Assert.Equal(FALSE, statue.active);
        Assert.Equal("wabbajack_statue", statue.icon_state);
        Assert.Equal(1, statue.active_tables.len);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_sleeper_dreams_only_while_still_on_the_altar()
    {
        var r = new AudioRoom(13, 9, seed: 8112);
        var (_, left, _) = Altar(r);
        var bob = r.Join(5, 4, "Bob");
        var feed = Listen(r);
        r.In(() => left.process(2));
        Assert.True(Dm.@in(bob, left.sleepers));
        r.Step(10 * Second + 2);
        Assert.True(feed.Any("strangest dream"));
        r.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the bardrone and the bar table

    [Fact]
    public void The_bardrone_starts_hacked_unshy_and_is_barstaff()
    {
        var r = new AudioRoom(9, 9, seed: 8113);
        var drone = r.In(() => Dm.@new<mob_living_basic_drone_snowflake_bardrone>(locate(4, 4, 1)));
        Assert.Equal("Bardrone", drone.name);
        Assert.Equal(TRUE, drone.hacked);
        Assert.Equal(FALSE, drone.shy);
        Assert.Contains("1. Serve drinks.", Dm.str(drone.laws));
        Assert.Equal(FALSE, Dm.num(drone.unique_name));
        Assert.NotNull(r.In(() => drone.GetComponent(typeof(datum_component_area_based_godmode))));
        Assert.False(r.In(() => HAS_TRAIT(drone, TRAIT_GODMODE))); // the toy room is not the escape shuttle

        var bar = r.In(() => Dm.@new<obj_structure_table_wood_shuttle_bar>(locate(5, 4, 1)));
        Assert.Equal(TRUE, r.In(() => Dm.num(bar.is_barstaff(drone))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_bardrone_is_invulnerable_on_the_escape_shuttle()
    {
        var r = new AudioRoom(9, 9, seed: 8114);
        r.In(() =>
        {
            var escape = Dm.@new<area_shuttle_escape>();
            DmList turfs = Dm.list();
            for (int x = 5; x <= 7; x++)
                Dm.append(turfs, locate(x, 4, 1));
            set_turfs_to_area(turfs, escape);
        });
        var drone = r.In(() => Dm.@new<mob_living_basic_drone_snowflake_bardrone>(locate(3, 4, 1)));
        Assert.False(r.In(() => HAS_TRAIT(drone, TRAIT_GODMODE)));
        r.In(() => Waiting.NoSleep(drone.forceMove(locate(6, 4, 1))));
        r.Step(2);
        Assert.True(r.In(() => HAS_TRAIT(drone, TRAIT_GODMODE)));
        r.In(() => Waiting.NoSleep(drone.forceMove(locate(3, 4, 1))));
        r.Step(2);
        Assert.False(r.In(() => HAS_TRAIT(drone, TRAIT_GODMODE)));
        r.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the luxury shuttle's ticket field

    private static obj_machinery_scanner_gate_luxury_shuttle Gate(AudioRoom r) => r.In(() =>
    {
        var gate = Dm.@new<obj_machinery_scanner_gate_luxury_shuttle>(locate(5, 4, 1));
        Waiting.NoSleep(gate.set_anchored(TRUE));
        return gate;
    });

    private static bool Passes(AudioRoom r, obj_machinery_scanner_gate_luxury_shuttle gate, atom_movable who) =>
        r.In(() => Dm.truthy(Waiting.NoSleep(gate.CanAllowThrough(who, EAST))));

    [Fact]
    public void The_gate_lets_items_through_but_stops_an_unpaid_person()
    {
        var r = new AudioRoom(9, 9, seed: 8115);
        var gate = Gate(r);
        var bob = r.Dummy(4, 4);
        var item = r.In(() => Dm.@new<obj_item_pen>(locate(4, 5, 1)));
        Assert.Equal(FALSE, gate.density);
        Assert.False(Passes(r, gate, bob));
        Assert.True(Passes(r, gate, item));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Paying_the_threshold_with_a_holochip_approves_the_passenger_and_returns_the_change()
    {
        var r = new AudioRoom(9, 9, seed: 8116);
        var gate = Gate(r);
        var bob = r.Join(4, 4, "Bob");
        var feed = Listen(r);
        var chip = r.In(() => Dm.@new<obj_item_holochip>(bob.loc, 600));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(chip)));
        r.Step(2);

        r.In(() => gate.Bumped(bob));
        r.Step(Second);
        Assert.True(r.In(() => QDELETED(chip)));
        Assert.True(Passes(r, gate, bob));
        var change = r.In(() => Dm.each<obj_item_holochip>(bob.get_all_contents()).Single());
        Assert.Equal(100f, Dm.num(change.credits));
        Assert.True(feed.Any("Welcome to first class"));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Paying_too_little_keeps_the_gate_closed_and_remembers_the_payment()
    {
        var r = new AudioRoom(9, 9, seed: 8117);
        var gate = Gate(r);
        var bob = r.Join(4, 4, "Bob");
        var feed = Listen(r);
        var chip = r.In(() => Dm.@new<obj_item_holochip>(bob.loc, 300));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(chip)));
        r.Step(2);

        r.In(() => gate.Bumped(bob));
        r.Step(Second);
        Assert.False(Passes(r, gate, bob));
        Assert.True(feed.Any("300"));
        Assert.True(feed.Any("200"));
        Assert.Equal(300f, r.In(() => Dm.num(gate.payees[bob])));

        // a second chip makes up the rest
        var more = r.In(() => Dm.@new<obj_item_holochip>(bob.loc, 250));
        r.In(() => Waiting.NoSleep(bob.put_in_hands(more)));
        r.Step(2);
        r.In(() => gate.Bumped(bob));
        r.Step(Second);
        Assert.True(Passes(r, gate, bob));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_bank_account_pays_the_ticket()
    {
        var r = new AudioRoom(9, 9, seed: 8118);
        var gate = Gate(r);
        var bob = r.Join(4, 4, "Bob");
        var account = VendingTests.Funds(r, bob, 800);
        float before = r.In(() => Dm.num(account.account_balance));

        r.In(() => gate.Bumped(bob));
        Assert.Equal(before - 500f, r.In(() => Dm.num(account.account_balance))); // charged at once; the payroll comes later
        r.Step(Second);
        Assert.True(Passes(r, gate, bob));
        r.AssertNoRuntimes();
    }

    // ---------------------------------------------------------------- the hammer and sickle

    [Fact]
    public void The_hammer_and_sickle_turns_with_its_shuttle_and_keeps_its_offset()
    {
        var r = new AudioRoom(9, 9, seed: 8119);
        var decal = r.In(() => Dm.@new<obj_effect_decal_hammerandsickle>(locate(4, 4, 1)));
        Assert.Equal(-32f, Dm.num(decal.pixel_x));
        Assert.Equal(-32f, Dm.num(decal.pixel_y));
        Assert.Equal("communist", decal.icon_state);
        decal.dir = NORTH;
        r.In(() => Waiting.NoSleep(decal.shuttleRotate(90)));
        Assert.Equal((float)EAST, Dm.num(decal.dir));
        Assert.Equal(-32f, Dm.num(decal.pixel_x));
        r.AssertNoRuntimes();
    }
}
