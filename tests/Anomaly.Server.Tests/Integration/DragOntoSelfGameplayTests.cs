using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The radial's drags onto oneself through the real server (DV898): a joined player hovers a bag or a wheelchair beside him, the
/// server's hints carry its entry (Open, Fold up) as a drop onto oneself, and the client's choice, tg's drag of the thing onto his own
/// mob, does it.
/// </summary>
public class DragOntoSelfGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    // A player and a thing of the type on a free tile beside him, with the radial's entry of that label for it.
    private (RealHeadlessWorld W, RealHeadlessWorld.Player P, mob_living_carbon_human Me, T Thing, RadialEntry Entry) Beside<T>(ulong seed, string label) where T : atom_movable
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 2400 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(p);
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        w.Run(10);
        T thing = In(w, () =>
        {
            turf free = new[] { EAST, WEST, NORTH, SOUTH }.Select(d => get_step(me, d) as turf)
                .First(t => t is turf_open && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density)));
            return Dm.@new<T>(free);
        });
        w.Run(Second);
        var hints = new List<ContextHintsMessage>();
        p.Client.ContextHintsReceived += hints.Add;
        p.Session.Rehover();
        p.Session.Hover(Entity(thing.dm_id), w.Now);
        w.Run(4);
        ContextHintsMessage answer = hints.LastOrDefault(h => h.Target == thing.dm_id);
        Assert.NotNull(answer);
        output.WriteLine(typeof(T).Name + ": " + string.Join(", ", answer.Hints.Select(h => h.Label + " " + h.Action)));
        RadialEntry entry = RadialModel.Build(answer, 0, true).Single(r => r.Label == label);
        return (w, p, me, thing, entry);
    }

    // The client's choice (GameScene's ExecuteChoice): tg's drag of the thing onto his own mob
    private static void DropOntoSelf(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom thing)
    {
        Assert.True(p.Session.Drop(new DragRelease(Entity(thing.dm_id), new ClickTarget(TargetKind.Entity, p.Client.OwnEntity, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(Second);
    }

    [Fact]
    public void A_player_opens_a_bag_beside_him_from_the_radial()
    {
        var (w, p, me, bag, entry) = Beside<obj_item_storage_backpack>(17651, "Open");
        using (w)
        {
            Assert.Equal(RadialKind.DropOntoSelf, entry.Kind);
            Assert.True(entry.DragsOntoSelf);
            Assert.Equal("door-open", entry.IconName);
            DropOntoSelf(w, p, bag);
            Assert.True(In(w, () => Dm.@in(me, bag.atom_storage.is_using)), "the bag opened for him");
        }
    }

    [Fact]
    public void A_player_folds_a_wheelchair_into_his_hand_from_the_radial()
    {
        var (w, p, me, chair, entry) = Beside<obj_vehicle_ridden_wheelchair>(17652, "Fold up");
        using (w)
        {
            Assert.True(entry.DragsOntoSelf);
            DropOntoSelf(w, p, chair);
            Assert.True(In(w, () => QDELETED(chair)), "the wheelchair folded");
            Assert.True(In(w, () => Dm.each_cast<obj_item>(me.held_items).Any(i => i is obj_item_wheelchair)), "the folded chair is in his hand");
        }
    }
}
