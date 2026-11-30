using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Gaps;

/// <summary>
/// A cup used on a floor residue scoops the residue's reagents (cleanable.dm:97): all of it deletes the residue, a part leaves the
/// rest, a full cup, an empty residue and anything but a cup do nothing.
/// </summary>
public class ResidueScoopTests
{
    private sealed class Feed : IMessageSink
    {
        public List<string> Chat { get; } = new();
        void IMessageSink.Chat(object target, DmList message) => Chat.Add(Dm.str(message?["html"]));
        public void Output(object target, string text) { }
        public void Balloon(object viewer, object atom, string text) { }
    }

    private static (AudioRoom R, mob_living_carbon_human Bob, Feed Feed) Room(ulong seed)
    {
        var r = new AudioRoom(9, 9, seed: seed);
        var feed = new Feed();
        PresentationSinks.Of(r.World).Messages = feed;
        return (r, r.Join(4, 4, "Bob"), feed);
    }

    private static float Amount(atom a, Type reagent) => Dm.num(((datum_reagents)a.reagents).get_reagent_amount(reagent));

    [Fact]
    public void A_beaker_scoops_a_whole_ash_pile_and_the_pile_is_gone()
    {
        var (r, bob, feed) = Room(9701);
        r.In(() =>
        {
            var ash = Dm.@new<obj_effect_decal_cleanable_ash>(locate(5, 4, 1));
            var beaker = Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(4, 4, 1));
            Assert.Equal(ITEM_INTERACT_SUCCESS, Dm.num(Waiting.NoSleep(ash.item_interaction(bob, beaker))));
            Assert.Equal(30f, Amount(beaker, typeof(datum_reagent_ash)));
            Assert.True(QDELETED(ash));
        });
        Assert.Contains(feed.Chat, c => c.Contains("You scoop up the ashes into the beaker!", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_nearly_full_beaker_takes_some_of_the_pile_and_a_full_one_takes_none()
    {
        var (r, bob, feed) = Room(9702);
        r.In(() =>
        {
            var ash = Dm.@new<obj_effect_decal_cleanable_ash>(locate(5, 4, 1));
            var beaker = Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(4, 4, 1));
            Waiting.NoSleep(((datum_reagents)beaker.reagents).add_reagent(typeof(datum_reagent_water), 40));

            Assert.Equal(ITEM_INTERACT_SUCCESS, Dm.num(Waiting.NoSleep(ash.item_interaction(bob, beaker))));
            Assert.Equal((10f, 20f), (Amount(beaker, typeof(datum_reagent_ash)), Amount(ash, typeof(datum_reagent_ash))));
            Assert.False(QDELETED(ash));

            Assert.Equal(ITEM_INTERACT_BLOCKING, Dm.num(Waiting.NoSleep(ash.item_interaction(bob, beaker))));
            Assert.Equal(20f, Amount(ash, typeof(datum_reagent_ash)));
        });
        Assert.Contains(feed.Chat, c => c.Contains("You scoop up some of the ashes into the beaker!", StringComparison.Ordinal));
        Assert.Contains(feed.Chat, c => c.Contains("beaker is full!", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_residue_without_reagents_is_too_thin_and_other_items_are_not_scoops()
    {
        var (r, bob, feed) = Room(9703);
        r.In(() =>
        {
            var web = Dm.@new<obj_effect_decal_cleanable_cobweb>(locate(5, 4, 1));
            var ash = Dm.@new<obj_effect_decal_cleanable_ash>(locate(5, 5, 1));
            var beaker = Dm.@new<obj_item_reagent_containers_cup_beaker>(locate(4, 4, 1));
            Assert.Equal(ITEM_INTERACT_BLOCKING, Dm.num(Waiting.NoSleep(web.item_interaction(bob, beaker))));
            Assert.Equal(0f, ((datum_reagents)beaker.reagents).total_volume);

            Assert.Equal(NONE, Dm.num(Waiting.NoSleep(ash.item_interaction(bob, Dm.@new<obj_item_rag>(locate(4, 4, 1))))));
            Assert.Equal(NONE, Dm.num(Waiting.NoSleep(ash.item_interaction(bob, Dm.@new<obj_item_knife>(locate(4, 4, 1))))));
            Assert.Null(ash.reagents);
        });
        Assert.Contains(feed.Chat, c => c.Contains("isn't thick enough to scoop up!", StringComparison.Ordinal));
        r.AssertNoRuntimes();
    }
}
