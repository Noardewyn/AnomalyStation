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
/// ui-overhaul.md section 19, round B: a gun in the other hand, a tool in the active one, and the gun's hand box looked at. With an item in the active
/// hand the hints name only tg's own lines (ballistic.dm:549's item_interaction names none), so the gun's left click is no entry, whatever tool is held.
/// The click itself still does what tg's item_interaction does, which these tests press through the real click path.
/// </summary>
public class ToolNamesGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void A_held_tool_on_a_gun_gives_no_left_entry_and_its_click_still_does_tgs_act()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 4613, TimeoutSteps = 15000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var body = (mob_living_carbon_human)w.MobOf(alice);
        int z = (int)In(w, () => Dm.num(body.z));
        const int X = 10, Y = 10;
        In(w, () =>
        {
            for (int x = X; x <= X + 1; x++)
            {
                turf cell = locate(x, Y, z);
                foreach (obj thing in Dm.each_cast<obj>(cell).ToList())
                    qdel(thing);
                if (cell is not turf_open_floor_iron)
                    Waiting.NoSleep(cell.ChangeTurf(typeof(turf_open_floor_iron)));
            }
            foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null)
                    qdel(item);
            return Waiting.NoSleep(body.forceMove(locate(X, Y, z)));
        });
        w.Run(Second);
        int runtimes = w.World.RuntimeErrorCount;
        var hints = new List<ContextHintsMessage>();
        alice.Client.ContextHintsReceived += hints.Add;
        ContextHintsMessage Look(ClickTarget target)
        {
            alice.Session.Rehover();
            Assert.True(alice.Session.Hover(new ClickTarget(TargetKind.Turf, 0, X + 1, Y, z, 16, 16), w.Now));
            w.Run(4);
            int before = hints.Count;
            Assert.True(alice.Session.Hover(target, w.Now));
            w.Run(4);
            Assert.True(hints.Count > before, "the server answered the look");
            return hints.Last(h => KeyChips.AnswerFor(h, target) != null);
        }
        ClickTarget Box(atom gun) => InventoryRules.MenuTarget(In(w, () => gun.dm_id));
        // the gun in the other hand and the tool in the active one, the hands emptied first
        void Hold(obj_item_gun_ballistic gun, Func<obj_item> tool) => In(w, () =>
        {
            foreach (obj_item item in new[] { body.get_active_held_item() as obj_item, body.get_inactive_held_item() as obj_item })
                if (item != null && item != gun)
                    qdel(item);
            if (gun.loc != body)
                Waiting.NoSleep(body.put_in_inactive_hand(gun));
            return Waiting.NoSleep(body.put_in_active_hand(tool()));
        });
        string LeftClick(ContextHintsMessage m) => m.Hints.Where(h => h.Button == ClickButton.Left && h.Modifiers == ClickModifiers.None).Select(h => $"{h.Label} {h.Action}").FirstOrDefault();
        void Press(obj_item_gun_ballistic gun)
        {
            Assert.True(alice.Session.Click(Box(gun), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
        }

        // a suppressor in hand on a Makarov: no left entry, and the click attaches it (tg's item_interaction, ballistic.dm:575-594)
        var pistol = In(w, () => Dm.@new<obj_item_gun_ballistic_automatic_pistol_no_mag>(body.loc));
        Hold(pistol, () => Dm.@new<obj_item_suppressor>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(pistol))));
        Press(pistol);
        Assert.True(In(w, () => Dm.truthy(pistol.suppressed)), "the click attached the suppressor");

        // a second suppressor on the suppressed gun: no left entry either
        Hold(pistol, () => Dm.@new<obj_item_suppressor>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(pistol))));

        // a magazine of the gun's type into its empty well: no left entry, and the click loads it
        obj_item_ammo_box_magazine first = null;
        Hold(pistol, () => first = Dm.@new<obj_item_ammo_box_magazine_m9mm>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(pistol))));
        Press(pistol);
        Assert.Same(first, In(w, () => pistol.magazine));

        // another of its type with one in: no left entry, and the click swaps them
        obj_item_ammo_box_magazine second = null;
        Hold(pistol, () => second = Dm.@new<obj_item_ammo_box_magazine_m9mm>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(pistol))));
        Press(pistol);
        Assert.Same(second, In(w, () => pistol.magazine));

        // a magazine of another type: no left entry, and tg's insert refuses it
        Hold(pistol, () => Dm.@new<obj_item_ammo_box_magazine_m10mm>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(pistol))));

        // a .357 round into a revolver with an empty chamber: no left entry, and the click loads it
        var revolver = In(w, () =>
        {
            qdel(pistol);
            var gun = Dm.@new<obj_item_gun_ballistic_revolver>(body.loc);
            qdel(gun.magazine.stored_ammo[1] as obj_item_ammo_casing);
            gun.magazine.stored_ammo[1] = null; // one chamber emptied
            return gun;
        });
        long Rounds() => In(w, () => (long)Dm.length(revolver.magazine.ammo_list()));
        long rounds = Rounds();
        Hold(revolver, () => Dm.@new<obj_item_ammo_casing_c357>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(revolver))));
        Press(revolver);
        Assert.Equal(rounds + 1, Rounds());
        // the cylinder full again: a round has no chamber to go in, and still no left entry
        Hold(revolver, () => Dm.@new<obj_item_ammo_casing_c357>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(revolver))));

        // a speedloader on the revolver with two chambers emptied: no left entry; looking at the gun must make no rounds (the looked-at box
        // keeps its stored type paths), and the click loads
        In(w, () =>
        {
            foreach (int i in new[] { 1, 2 })
            {
                qdel(revolver.magazine.stored_ammo[i] as obj_item_ammo_casing);
                revolver.magazine.stored_ammo[i] = null;
            }
            return 0;
        });
        obj_item_ammo_box speedloader = null;
        Hold(revolver, () => speedloader = Dm.@new<obj_item_ammo_box_speedloader_c357>(body.loc));
        w.Run(Second);
        Assert.True(In(w, () => speedloader.stored_ammo[1] is Type), "the box keeps its rounds as type paths until it loads");
        rounds = Rounds();
        Assert.Null(LeftClick(Look(Box(revolver))));
        Assert.True(In(w, () => speedloader.stored_ammo[1] is Type), "looking at the gun made no rounds");
        Press(revolver);
        Assert.True(Rounds() > rounds, "the click loaded from the box");

        // a pump shotgun, its tube full with one spent shell: no left entry, and the click does tg's load (its internal magazine replaces a spent round)
        var shotgun = In(w, () =>
        {
            qdel(revolver);
            var gun = Dm.@new<obj_item_gun_ballistic_shotgun>(body.loc);
            while (Dm.length(gun.magazine.stored_ammo) < gun.magazine.max_ammo) // the tube topped off past the chambered round
                gun.magazine.give_round(Dm.@new<obj_item_ammo_casing_shotgun_buckshot>(gun.magazine));
            var spent = Dm.each<obj_item_ammo_casing>(gun.magazine.ammo_list()).First();
            spent.loaded_projectile = null;
            return gun;
        });
        bool AnySpent() => In(w, () => Dm.each<obj_item_ammo_casing>(shotgun.magazine.ammo_list()).Any(c => c.loaded_projectile == null));
        Assert.True(AnySpent());
        Hold(shotgun, () => Dm.@new<obj_item_ammo_casing_shotgun_buckshot>(body.loc));
        w.Run(Second);
        Assert.Null(LeftClick(Look(Box(shotgun))));
        Press(shotgun);
        Assert.False(AnySpent(), "the click replaced the spent shell");
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
