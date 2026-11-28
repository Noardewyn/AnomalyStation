using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The playtest's "why can't I left click the grinder, it just removes the beaker" through a real server and the client's own click and E key
/// (PlaySession.Click, PlaySession.Interact). tg's reagentgrinder.dm ui_interact (:326) builds its radial from what can be done now and hands it to
/// show_radial_menu, whose autopick_single_option (radial.dm:402, default TRUE) returns a lone choice without showing a menu: a grinder holding only
/// its empty beaker offers "eject" alone, so tg's left click takes the beaker out at once, as the right click does. With something to process
/// in it the left click shows tg's radial (grind, juice, eject; mix once the beaker holds reagents) and nothing happens until the player picks.
/// </summary>
public class GrinderRadialGameplayTests
{
    private const int Second = 20;

    private readonly ITestOutputHelper _output;

    public GrinderRadialGameplayTests(ITestOutputHelper output) => _output = output;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private static (RealHeadlessWorld W, RealHeadlessWorld.Player P, mob_living_carbon_human Me, obj_machinery_reagentgrinder Grinder) Rig(ulong seed)
    {
        var w = new RealHeadlessWorld(new LoopbackOptions { Seed = seed, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(p);
        obj_machinery_reagentgrinder grinder = In(w, () =>
        {
            foreach (obj_item held in new[] { me.get_item_for_held_index(1) as obj_item, me.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            var g = Dm.@new<obj_machinery_reagentgrinder>(get_step(me, Dm.EAST));
            g.beaker = Dm.@new<obj_item_reagent_containers_cup_beaker_large>(g); // what a mapped grinder starts with (tg Initialize, mapload)
            g.machine_stat = 0; // powered whatever the rig's area: tg's grind and juice are offered only to an operational grinder
            return g;
        });
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(grinder.beaker) && Dm.truthy(grinder.anchored)), "the grinder holds its beaker");
        return (w, p, me, grinder);
    }

    private static string[] Names(RadialMenuMessage menu) => menu.Elements.Select(e => e.Name).ToArray();

    [Fact]
    public void A_left_click_on_a_loaded_grinder_shows_tgs_radial_and_waits_for_the_pick_and_grind_runs()
    {
        var (w, p, me, grinder) = Rig(5301);
        using (w)
        {
            In(w, () => Dm.@new<obj_item_stack_sheet_mineral_plasma>(grinder));
            int runtimes = w.World.RuntimeErrorCount;
            Assert.Null(p.Session.Replica.TopRadial);

            Assert.True(p.Session.Click(On(grinder), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            RadialMenuMessage menu = p.Session.Replica.TopRadial;
            Assert.NotNull(menu);
            _output.WriteLine("radial: " + string.Join(", ", Names(menu)));
            Assert.Equal(new[] { "grind", "juice", "eject" }, Names(menu));
            w.Run(3 * Second); // nothing is picked for the player: the menu stays, the beaker stays in
            Assert.Same(menu, p.Session.Replica.TopRadial);
            Assert.NotNull(In(w, () => grinder.beaker));
            Assert.Null(In(w, () => me.get_active_held_item()));

            Assert.True(p.Session.RadialPick(menu.MenuId, Array.IndexOf(Names(menu), "grind") + 1));
            w.Run(Second);
            Assert.Null(p.Session.Replica.TopRadial);
            Assert.True(In(w, () => Dm.truthy(grinder.operating)), "grind starts");
            w.Run(8 * Second);
            Assert.False(In(w, () => Dm.truthy(grinder.operating)));
            Assert.True(In(w, () => Dm.num((grinder.beaker.reagents as datum_reagents).total_volume)) > 0, "the plasma is ground into the beaker");
            Assert.Equal(runtimes, w.World.RuntimeErrorCount);
        }
    }

    [Fact]
    public void The_E_key_on_a_loaded_grinder_shows_the_same_radial_and_eject_takes_the_beaker_out()
    {
        var (w, p, me, grinder) = Rig(5302);
        using (w)
        {
            obj_item_stack plasma = In(w, () => Dm.@new<obj_item_stack_sheet_mineral_plasma>(grinder));
            obj_item beaker = In(w, () => grinder.beaker);

            Assert.True(p.Session.Interact(On(grinder)));
            w.Run(Second);
            RadialMenuMessage menu = p.Session.Replica.TopRadial;
            Assert.NotNull(menu);
            Assert.Equal(new[] { "grind", "juice", "eject" }, Names(menu));
            Assert.Same(beaker, In(w, () => grinder.beaker));

            Assert.True(p.Session.RadialPick(menu.MenuId, Array.IndexOf(Names(menu), "eject") + 1));
            w.Run(Second);
            Assert.Null(In(w, () => grinder.beaker));
            Assert.Same(beaker, In(w, () => me.get_active_held_item()));
            Assert.NotSame(grinder, In(w, () => plasma.loc)); // tg's eject also dumps what was loaded
        }
    }

    [Fact]
    public void A_left_click_on_a_grinder_with_only_its_empty_beaker_takes_the_beaker_out_as_tg_autopicks_the_lone_choice()
    {
        var (w, p, me, grinder) = Rig(5303);
        using (w)
        {
            obj_item beaker = In(w, () => grinder.beaker);
            Assert.True(p.Session.Click(On(grinder), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            Assert.Null(p.Session.Replica.TopRadial); // show_radial_menu returned "eject" without a menu (tg's autopick_single_option)
            Assert.Null(In(w, () => grinder.beaker));
            Assert.Same(beaker, In(w, () => me.get_active_held_item()));
        }
    }
}
