using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The left and the right click reach tg as the button the player pressed, through a real server and the client's own click (PlaySession.Click),
/// on things where tg gives the two different jobs: a secure locker (attack_hand_secondary, closets.dm:1146: the right click toggles its lock; the
/// left click opens it), a table (tg's right click flips it, tables_racks.dm:277; here neither click does, only the radial's Flip, DV503), and
/// a vending machine (the left click opens its tgui window).
/// </summary>
public class RadialClickButtonsGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private static void Click(RealHeadlessWorld w, RealHeadlessWorld.Player p, atom a, ClickButton button, int ticks = Second)
    {
        Assert.True(p.Session.Click(On(a), button, ClickModifiers.None));
        w.Run(ticks);
    }

    private static T Beside<T>(RealHeadlessWorld w, mob me, float dir) where T : atom
        => In(w, () => Dm.@new<T>(get_step(me, dir)));

    [Fact]
    public void A_secure_locker_takes_the_right_click_as_its_lock_and_the_left_click_as_opening()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5311, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        mob me = w.MobOf(p);
        var locker = Beside<obj_structure_closet_secure_closet>(w, me, Dm.EAST);
        In(w, () => { locker.req_access = null; return 0; }); // anyone may work its lock
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(locker.locked)));

        Click(w, p, locker, ClickButton.Right);
        Assert.False(In(w, () => Dm.truthy(locker.locked)), "the right click unlocks it");
        Assert.False(In(w, () => Dm.truthy(locker.opened)), "and does not open it");

        Click(w, p, locker, ClickButton.Left);
        Assert.True(In(w, () => Dm.truthy(locker.opened)), "the left click opens it");
        Assert.False(In(w, () => Dm.truthy(locker.locked)));
    }

    [Fact]
    public void A_table_flips_from_the_radials_Flip_and_not_on_either_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5312, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        mob me = w.MobOf(p);
        In(w, () =>
        {
            foreach (obj_item held in new[] { me.get_item_for_held_index(1) as obj_item, me.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            return 0;
        });
        var table = Beside<obj_structure_table>(w, me, Dm.EAST);
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(table.can_flip)));

        Click(w, p, table, ClickButton.Left, 4 * Second);
        Assert.False(In(w, () => Dm.truthy(table.is_flipped)), "an empty hand's left click does not flip it");

        Click(w, p, table, ClickButton.Right, 8 * Second);
        Assert.False(In(w, () => Dm.truthy(table.is_flipped)), "DV503: the right click does not flip it");

        Assert.True(p.Session.ContextPick(On(table), "Flip"));
        w.Run(8 * Second); // tg's do_after: max_integrity * 0.25 deciseconds
        Assert.True(In(w, () => Dm.truthy(table.is_flipped)), "the radial's Flip flips it");
    }

    // microwave.dm:510 ui_interact: with ingredients in it tg shows its radial (eject, cook, charge) and acts only on the pick
    [Fact]
    public void A_loaded_microwave_shows_its_radial_on_the_left_click_and_on_E_and_waits_for_the_pick()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5314, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        mob me = w.MobOf(p);
        var oven = Beside<obj_machinery_microwave>(w, me, Dm.EAST);
        obj_item food = In(w, () =>
        {
            oven.machine_stat = 0; // powered whatever the rig's area
            var item = Dm.@new<obj_item_stack_sheet_mineral_plasma>(oven);
            Dm.append(ref oven.ingredients, item);
            return (obj_item)item;
        });
        w.Run(Second);

        foreach (bool key in new[] { false, true })
        {
            if (key)
                Assert.True(p.Session.Interact(On(oven)));
            else
                Assert.True(p.Session.Click(On(oven), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
            RadialMenuMessage menu = p.Session.Replica.TopRadial;
            Assert.NotNull(menu);
            string[] names = menu.Elements.Select(e => e.Name).ToArray();
            Assert.Contains("eject", names);
            Assert.Contains("cook", names);
            w.Run(3 * Second); // nothing is picked for the player
            Assert.Same(menu, p.Session.Replica.TopRadial);
            Assert.Same(oven, In(w, () => food.loc));
            Assert.False(In(w, () => Dm.truthy(oven.operating)));
            if (!key)
            {
                Assert.True(p.Session.RadialPick(menu.MenuId, 0)); // the centre: tg's close button, nothing done
                w.Run(Second);
                Assert.Null(p.Session.Replica.TopRadial);
                Assert.Same(oven, In(w, () => food.loc));
                continue;
            }
            Assert.True(p.Session.RadialPick(menu.MenuId, Array.IndexOf(names, "eject") + 1));
            w.Run(Second);
            Assert.NotSame(oven, In(w, () => food.loc));
        }
    }

    // buckling.dm attack_hand: an empty hand on a chair with someone buckled unbuckles them (user_unbuckle_mob)
    [Fact]
    public void A_left_click_on_a_chair_unbuckles_who_sits_in_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5315, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        RealHeadlessWorld.Player q = w.Join("Bob");
        mob me = w.MobOf(p);
        var him = (mob_living)w.MobOf(q);
        var chair = Beside<obj_structure_chair>(w, me, Dm.EAST);
        In(w, () =>
        {
            foreach (obj_item held in new[] { me.get_item_for_held_index(1) as obj_item, me.get_item_for_held_index(2) as obj_item })
                if (held != null)
                    qdel(held);
            Waiting.NoSleep(him.forceMove(chair.loc));
            Assert.True(Dm.truthy(Waiting.NoSleep(chair.buckle_mob(him, force: Dm.TRUE))));
            return 0;
        });
        w.Run(Second);
        Assert.Same(chair, In(w, () => him.buckled));

        Click(w, p, chair, ClickButton.Left);
        Assert.Null(In(w, () => him.buckled));
    }

    [Fact]
    public void A_vending_machine_opens_its_tgui_window_on_the_left_click()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 5313, TimeoutSteps = 8000 });
        RealHeadlessWorld.Player p = w.Join("Alice");
        mob me = w.MobOf(p);
        var vendor = Beside<obj_machinery_vending_snack>(w, me, Dm.EAST);
        In(w, () => { vendor.machine_stat = 0; return 0; }); // powered whatever the rig's area
        w.Run(Second);
        Assert.Empty(p.Session.Replica.UiWindows.Tgui());

        Click(w, p, vendor, ClickButton.Left);
        UiWindowState window = Assert.Single(p.Session.Replica.UiWindows.Tgui());
        Assert.Equal("Vending", window.Interface);
        Assert.Equal(2, window.Status); // interactive: the window takes the player's clicks
    }
}
