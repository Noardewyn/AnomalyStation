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
/// The radial's drags onto oneself (DV898) in a booted toy room with Bob as a player: each of tg's receivers of a drag of a thing onto
/// the dragger's own mob is offered, labelled by what it does, when that drag would act now (a bag opens, a watertank comes into the
/// hand, a wheelchair folds, a page comes out of the pH booklet, a desk bell is picked up, a headset is used, a corgi's strip menu
/// opens), and not when it would not; the choice is tg's own drag, which does it.
/// </summary>
public class DragOntoSelfTests
{
    private const string Drag = "left=1;button=left;drag=left";

    private static (AudioRoom R, mob_living_carbon_human Bob) Room(ulong seed)
    {
        var r = new AudioRoom(12, 9, seed: seed);
        Listen(r);
        mob_living_carbon_human bob = r.Join(4, 4, "Bob");
        r.Step(Second);
        return (r, bob);
    }

    private static List<(RadialExtra Kind, string Label)> Offered(AudioRoom r, mob who, atom target) => r.In(() => RadialExtras.Of(who, target));

    private static List<string> OntoSelf(AudioRoom r, mob who, atom target)
        => Offered(r, who, target).Where(e => e.Kind == RadialExtra.OntoSelf).Select(e => e.Label).ToList();

    // the radial's entry as the client sends it: tg's drag of the thing onto his own mob (ContextHintAction.DropOntoSelf)
    private static void DropOntoSelf(AudioRoom r, mob_living_carbon_human who, atom thing)
    {
        r.Command(() => ClientSeam.Drop(who.client, thing, who, Drag, Drag, 5));
        r.Step(Second);
    }

    [Fact]
    public void A_bag_beside_him_or_in_his_hand_opens_when_dragged_onto_himself()
    {
        var (r, bob) = Room(17601);
        var bag = Place<obj_item_storage_backpack>(r, 5, 4);
        Assert.Equal(new[] { "Open" }, OntoSelf(r, bob, bag));
        DropOntoSelf(r, bob, bag);
        r.In(() => Assert.True(Dm.@in(bob, bag.atom_storage.is_using), "the bag opened for him"));
        Assert.Same(bag.loc, r.In(() => locate(5, 4, 1)));

        var held = Place<obj_item_storage_backpack>(r, 4, 4);
        r.In(() => Waiting.NoSleep(bob.put_in_hands(held)));
        r.Step(2);
        Assert.Equal(new[] { "Open" }, OntoSelf(r, bob, held));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_watertank_comes_into_his_hand_and_a_held_one_offers_nothing()
    {
        var (r, bob) = Room(17602);
        var tank = Place<obj_item_watertank>(r, 5, 4);
        Assert.Equal(new[] { "Pick up" }, OntoSelf(r, bob, tank));
        DropOntoSelf(r, bob, tank);
        r.In(() => Assert.True(Dm.truthy(bob.is_holding(tank)), "the drag put the tank in his hand"));
        Assert.Empty(OntoSelf(r, bob, tank));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_wheelchair_folds_into_his_hand_unless_someone_sits_in_it()
    {
        var (r, bob) = Room(17603);
        var chair = Place<obj_vehicle_ridden_wheelchair>(r, 5, 4);
        Assert.Equal(new[] { "Fold up" }, OntoSelf(r, bob, chair));
        DropOntoSelf(r, bob, chair);
        r.In(() =>
        {
            Assert.True(QDELETED(chair), "the wheelchair folded");
            Assert.IsType<obj_item_wheelchair>(bob.get_active_held_item() ?? bob.get_inactive_held_item());
        });

        var taken = Place<obj_vehicle_ridden_wheelchair>(r, 4, 5);
        var carl = r.Join(4, 5, "Carl");
        r.In(() => Waiting.NoSleep(taken.buckle_mob(carl, TRUE)));
        r.Step(2);
        Assert.Empty(OntoSelf(r, bob, taken));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_ph_booklet_gives_a_page_until_it_is_empty()
    {
        var (r, bob) = Room(17604);
        var booklet = Place<obj_item_ph_booklet>(r, 5, 4);
        Assert.Equal(new[] { "Take a page" }, OntoSelf(r, bob, booklet));
        DropOntoSelf(r, bob, booklet);
        r.In(() =>
        {
            Assert.IsType<obj_item_ph_paper>(bob.get_active_held_item());
            Assert.Equal(49f, booklet.number_of_pages);
            booklet.number_of_pages = 0;
        });
        Assert.Empty(OntoSelf(r, bob, booklet));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_desk_bell_is_picked_up_and_a_headset_is_used()
    {
        var (r, bob) = Room(17605);
        var bell = Place<obj_structure_desk_bell>(r, 5, 4);
        Assert.Equal(new[] { "Pick up" }, OntoSelf(r, bob, bell));
        DropOntoSelf(r, bob, bell);
        r.In(() => Assert.IsType<obj_item_inhand_desk_bell>(bob.get_active_held_item() ?? bob.get_inactive_held_item()));

        var headset = Place<obj_item_radio_headset>(r, 3, 4);
        Assert.Equal(new[] { "Use in hand" }, OntoSelf(r, bob, headset));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_corgi_offers_its_strip_menu_and_a_human_keeps_his_one_strip_entry()
    {
        var (r, bob) = Room(17606);
        var corgi = Place<mob_living_basic_pet_dog_corgi>(r, 5, 4);
        Assert.Contains((RadialExtra.Strip, "Strip"), Offered(r, bob, corgi));
        var carl = r.Join(4, 5, "Carl");
        Assert.Single(Offered(r, bob, carl), e => e.Kind == RadialExtra.Strip);
        Assert.Empty(OntoSelf(r, bob, carl));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void Nothing_out_of_reach_is_offered()
    {
        var (r, bob) = Room(17607);
        var bag = Place<obj_item_storage_backpack>(r, 7, 4);
        Assert.Empty(OntoSelf(r, bob, bag));
        r.AssertNoRuntimes();
    }
}
