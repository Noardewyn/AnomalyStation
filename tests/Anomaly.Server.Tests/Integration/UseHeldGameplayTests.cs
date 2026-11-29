using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV723 through a real server: with the SS14-style use in hand on, the use-in-hand key sends one Verb action (<see cref="PlayOptions.UseHeldVerb"/>,
/// what <c>GameScene</c> sends for the key); the server opens a held medkit (its storage listed to the client), eats a held donut, and opens a
/// held crayon's decal menu (tg's own use in hand of it) without eating it, and opens a sealed soda can, then drinks from it; the verb is not among the stat panel's verbs the client gets.
/// </summary>
public class UseHeldGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static T Hold<T>(RealHeadlessWorld w, mob_living_carbon_human who) where T : obj_item
    {
        T item = In(w, () =>
        {
            T made = Dm.@new<T>(who.loc);
            Waiting.NoSleep(who.put_in_hands(made));
            return made;
        });
        w.Run(Second / 2);
        Assert.True(In(w, () => who.get_active_held_item() == item), "the item is in the active hand");
        return item;
    }

    [Fact]
    public void The_use_in_hand_key_opens_a_held_medkit_eats_a_held_donut_and_opens_a_crayons_menu()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7260, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(2 * Second);
        int runtimes = w.World.RuntimeErrorCount;
        var me = (mob_living_carbon_human)w.MobOf(alice);
        Assert.DoesNotContain(alice.Session.Replica.Verbs, v => v.Path == PlayOptions.UseHeldVerb);

        var kit = Hold<obj_item_storage_medkit_regular>(w, me);
        alice.Session.RunVerb(PlayOptions.UseHeldVerb);
        w.Run(Second);
        Assert.True(In(w, () => Dm.@in(me, kit.atom_storage.is_using)), "tg's storage opened for her");

        In(w, () => { qdel(kit); return 0; });
        var donut = Hold<obj_item_food_donut_plain>(w, me);
        float before = In(w, () => Dm.num(((datum_reagents)donut.reagents).total_volume));
        alice.Session.RunVerb(PlayOptions.UseHeldVerb);
        w.Run(3 * Second);
        Assert.True(In(w, () => QDELETED(donut) || Dm.num(((datum_reagents)donut.reagents).total_volume) < before), "she took a bite");

        // a crayon is edible too, but tg's own use in hand of it opens its decal menu: the key does that, and nothing is eaten
        In(w, () => { qdel(donut); return 0; });
        var crayon = Hold<obj_item_toy_crayon_red>(w, me);
        float charges = In(w, () => Dm.num(crayon.charges_left));
        alice.Session.RunVerb(PlayOptions.UseHeldVerb);
        w.Run(2 * Second);
        Assert.True(In(w, () => !QDELETED(crayon) && Dm.num(crayon.charges_left) == charges), "the crayon was not eaten");
        Assert.True(In(w, () => SStgui.get_open_ui(me, crayon) != null), "tg's crayon window opened for her");

        // a sealed soda can: the first press opens it (tg's own use in hand), the second drinks from it
        In(w, () => { qdel(crayon); return 0; });
        var can = Hold<obj_item_reagent_containers_cup_soda_cans_cola>(w, me);
        alice.Session.RunVerb(PlayOptions.UseHeldVerb);
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(can.is_drainable())), "the can was opened");
        float full = In(w, () => Dm.num(((datum_reagents)can.reagents).total_volume));
        alice.Session.RunVerb(PlayOptions.UseHeldVerb);
        w.Run(2 * Second);
        Assert.True(In(w, () => Dm.num(((datum_reagents)can.reagents).total_volume)) < full, "she drank from it");

        Assert.DoesNotContain(alice.Session.Replica.Verbs, v => v.Path == PlayOptions.UseHeldVerb);
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
