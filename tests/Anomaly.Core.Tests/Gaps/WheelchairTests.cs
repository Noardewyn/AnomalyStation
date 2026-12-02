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
/// The wheelchairs (tg's wheelchair.dm, motorized_wheelchair.dm and their riding components) in a booted toy room with players:
/// a hand wheelchair rolls its rider along at a pace set by his hands, draws its armrest overlay over him and folds into an item
/// that unfolds again; a desk bell and a TTV are attached to one (the bell's action rings it); the motorized one drives on its
/// cell, refuses to move without one, opens its panel to a screwdriver and takes the emag's bomb; the paraplegic meltdown leaves a
/// wheelchair and the cerulean's job outfit sits her in one. A sweep makes, initializes and deletes every wheelchair type.
/// </summary>
public class WheelchairTests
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

    [Fact]
    public void A_hand_wheelchair_rolls_its_rider_at_his_hands_pace_and_folds_and_unfolds()
    {
        var r = new AudioRoom(13, 9, seed: 16801);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var chair = Place<obj_vehicle_ridden_wheelchair>(r, 4, 4);
        r.Step(Second);
        Assert.False(r.In(() => InertSeam.IsInert(chair)));
        Assert.True(r.In(() => HAS_TRAIT(chair, TRAIT_NO_IMMOBILIZE)));
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(chair.buckle_mob(bob, force: TRUE)))));
        var riding = r.In(() => chair.GetComponent(typeof(datum_component_riding_vehicle_wheelchair_hand)) as datum_component_riding_vehicle_wheelchair_hand);
        Assert.NotNull(riding);
        Assert.True(HasOverlay(r, chair, "wheelchair_overlay"), "the armrests are not drawn over the rider");

        // no key needed: he pushes the wheels east and rolls along with the chair
        r.In(() => chair.relaydrive(bob, EAST));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => chair.x));
        Assert.Equal(5f, r.In(() => bob.x));
        // run_delay * 6.2, rounded, over his two hands
        float run = r.In(() => Dm.num(config.Get(typeof(datum_config_entry_number_movedelay_run_delay))));
        Assert.Equal(MathF.Round(run * 6.2f) / 2f, r.In(() => riding.vehicle_move_delay), 3);
        r.AssertNoRuntimes();

        // up from the chair, he drags it onto himself and it folds into his hands; used in hand, it unfolds
        r.In(() => Waiting.NoSleep(chair.unbuckle_mob(bob, force: TRUE)));
        Assert.False(HasOverlay(r, chair, "wheelchair_overlay"));
        r.In(() => Waiting.NoSleep(chair.mouse_drop_dragged(bob, bob)));
        Assert.True(feed.Any("You collapse"), Diag(feed, r));
        Assert.True(r.In(() => QDELETED(chair)));
        var folded = r.In(() => bob.get_active_held_item() as obj_item_wheelchair);
        Assert.NotNull(folded);
        r.In(() => Waiting.NoSleep(folded.attack_self(bob)));
        r.Step(2);
        Assert.True(r.In(() => QDELETED(folded)));
        Assert.NotNull(r.In(() => Dm.locate<obj_vehicle_ridden_wheelchair>(bob.loc)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_desk_bell_and_a_TTV_are_attached_and_the_bell_action_rings()
    {
        var r = new AudioRoom(13, 9, seed: 16802);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        var chair = Place<obj_vehicle_ridden_wheelchair>(r, 5, 4);
        var deskBell = Place<obj_structure_desk_bell>(r, 6, 6);
        r.Step(Second);

        // the bell in hand on the chair: half a second, then it sits on the handle
        var handBell = Hold<obj_item_inhand_desk_bell>(r, bob, deskBell);
        r.In(() => Waiting.Detach(handBell.interact_with_atom(chair, bob, Dm.list())));
        r.Step(Second);
        Assert.Same(deskBell, r.In(() => chair.bell_attached));
        Assert.Same(chair, r.In(() => deskBell.loc));
        Assert.True(HasOverlay(r, chair, "wheelchair_bell"));
        r.In(() => Assert.Contains(Dm.each(Waiting.NoSleep(chair.examine(bob)) as DmList).Select(Dm.str), s => s.Contains("attached to the handle", StringComparison.Ordinal)));

        // a TTV with two tanks goes on the frame: the bell now arms it
        var ttv = Hold<obj_item_transfer_valve>(r, bob);
        r.In(() =>
        {
            ttv.tank_one = Dm.@new<obj_item_tank_internals_oxygen>(ttv);
            ttv.tank_two = Dm.@new<obj_item_tank_internals_oxygen>(ttv);
        });
        r.In(() => Waiting.Detach(ttv.interact_with_atom(chair, bob, Dm.list())));
        r.Step(Second);
        Assert.Same(ttv, r.In(() => chair.bomb_attached));
        Assert.True(HasOverlay(r, chair, "chair_ttvlr"));
        Assert.True(r.In(() => (chair._signal_procs?[chair] as DmList) is DmList procs && Dm.@in(COMSIG_WHEELCHAIR_BELL_RANG, procs)), "the bell does not arm the TTV");

        // seated, he has the bell action; it rings the microwave chime
        r.In(() => Waiting.NoSleep(chair.buckle_mob(bob, force: TRUE)));
        r.Step(2);
        var action = r.In(() => Dm.each<datum_action_vehicle_ridden_wheelchair_bell>(bob.actions).FirstOrDefault());
        Assert.NotNull(action);
        r.In(() => chair.bomb_attached = null); // keep the TTV from going off on the 20% roll
        r.In(() => Waiting.NoSleep(action.Trigger(bob)));
        r.Step(2);
        Assert.Contains(r.Sounds.Heard, h => h.File == "sound/machines/microwave/microwave-end.ogg");
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_motorized_wheelchair_drives_on_its_cell_and_takes_the_emag_bomb_under_its_open_panel()
    {
        var r = new AudioRoom(13, 9, seed: 16803);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.In(() => ADD_TRAIT(bob, TRAIT_ADVANCEDTOOLUSER, "test"));
        var chair = Place<obj_vehicle_ridden_wheelchair_motorized>(r, 4, 4);
        r.Step(Second);
        Assert.NotNull(r.In(() => chair.power_cell));
        Assert.Equal(3f, r.In(() => chair.speed)); // two tier-1 servos
        Assert.Equal(1f, r.In(() => chair.power_efficiency));
        Assert.Equal(3, r.In(() => Dm.length(chair.component_parts)));
        Assert.Equal("motorized_wheelchair", r.In(() => Dm.str(chair.icon_state)));
        r.In(() => Waiting.NoSleep(chair.buckle_mob(bob, force: TRUE)));
        Assert.NotNull(r.In(() => chair.GetComponent(typeof(datum_component_riding_vehicle_wheelchair_motorized))));

        // it drives east on the cell and draws a little of it
        float charge = r.In(() => chair.power_cell.charge);
        r.In(() => Waiting.NoSleep(chair.relaymove(bob, EAST)));
        r.Step(Second);
        Assert.Equal(5f, r.In(() => chair.x));
        Assert.True(r.In(() => chair.power_cell.charge) < charge);

        // the screwdriver opens its panel; with no cell it will not move
        var screwdriver = Hold<obj_item_screwdriver>(r, bob);
        r.In(() => Waiting.NoSleep(chair.screwdriver_act(bob, screwdriver)));
        Assert.Equal(1f, r.In(() => chair.panel_open));
        r.In(() => Waiting.NoSleep(bob.drop_all_held_items()));
        r.In(() => Waiting.NoSleep(chair.attack_hand(bob, Dm.list())));
        Assert.Null(r.In(() => chair.power_cell));
        Assert.True(feed.Any("You remove"), Diag(feed, r));
        r.Step(Second);
        r.In(() => Waiting.NoSleep(chair.relaymove(bob, EAST)));
        Assert.True(feed.Any("There seems to be no cell installed in"), Diag(feed, r));
        Assert.Equal(0f, r.In(() => chair.canmove));
        r.Step(3 * Second);
        Assert.Equal(1f, r.In(() => chair.canmove));

        // the emag plants its bomb; the open panel shows it
        var emag = Hold<obj_item_card_emag>(r, bob);
        Assert.True(r.In(() => Dm.truthy(Waiting.NoSleep(chair.emag_act(bob, emag)))));
        Assert.True(r.In(() => Dm.truthy(Dm.bitand(chair.obj_flags, EMAGGED))));
        Assert.True(feed.Any("A bomb appears in"), Diag(feed, r));
        r.In(() => Assert.Contains(Dm.each(Waiting.NoSleep(chair.examine(bob)) as DmList).Select(Dm.str), s => s.Contains("There is a bomb under the maintenance panel.", StringComparison.Ordinal)));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_paraplegic_meltdown_leaves_a_wheelchair_and_the_cerulean_is_sat_in_one()
    {
        var r = new AudioRoom(13, 9, seed: 16804);
        Feed feed = Listen(r);
        var bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        var meltdown = r.In(() => Dm.@new<datum_instability_meltdown_paraplegic>());
        r.In(() => Waiting.NoSleep(meltdown.meltdown(bob)));
        Assert.NotNull(r.In(() => Dm.locate<obj_vehicle_ridden_wheelchair>(bob.loc)));
        Assert.True(feed.Any("My flesh turned into a wheelchair"), Diag(feed, r));

        var ann = r.Join(8, 4, "Ann");
        r.In(() => Waiting.NoSleep(ann.put_in_wheelchair()));
        var chair = r.In(() => ann.buckled as obj_vehicle_ridden_wheelchair);
        Assert.NotNull(chair);
        Assert.Same(r.In(() => ann.loc), r.In(() => chair.loc));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Every_wheelchair_type_is_made_initialized_and_deleted()
    {
        var r = new AudioRoom(13, 9, seed: 16805);
        r.Step(Second);
        Type[] types =
        [
            typeof(obj_vehicle_ridden_wheelchair), typeof(obj_vehicle_ridden_wheelchair_gold), typeof(obj_vehicle_ridden_wheelchair_motorized),
            typeof(obj_vehicle_ridden_wheelchair_motorized_improved), typeof(obj_item_wheelchair), typeof(obj_item_wheelchair_gold),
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
        // the improved chair's tier-2 servo and plus cell
        var improved = r.In(() => Dm.@new<obj_vehicle_ridden_wheelchair_motorized_improved>(locate(6, 4, 1)));
        Assert.Equal(4f, r.In(() => improved.speed));
        Assert.IsType<obj_item_stock_parts_power_store_cell_upgraded_plus>(r.In(() => improved.power_cell));
        r.AssertNoRuntimes();
    }
}
