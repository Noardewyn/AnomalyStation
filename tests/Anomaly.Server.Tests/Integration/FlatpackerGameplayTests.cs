using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The flatpacker and the RCD's silo link on a real server, through Bob's client: he puts a recharger board into the flatpacker, opens its
/// Flatpacker window, prints, and unpacks the flatpack with a multitool into a working recharger. Then he links an RCD with the silo
/// upgrade to an ore silo with the multitool, turns the link on, and the RCD reads and spends the silo's iron.
/// </summary>
public class FlatpackerGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void Do(RealHeadlessWorld w, Action a)
    {
        using (w.World.Enter())
            a();
    }

    private static ClickTarget On(atom a) => new(TargetKind.Entity, a.dm_id, 0, 0, 0, 16, 16);

    private static UiNode Shown(RealHeadlessWorld w, TguiWindows windows, RealHeadlessWorld.Player p, string ui)
    {
        w.Run(Second);
        windows.Sync(p.Session.Replica.UiWindows, 1280, 720, 1);
        UiWindowState state = p.Session.Replica.UiWindows.Values.Single(v => v.Interface == ui);
        return windows.Get(state.Window).Content;
    }

    private static T Hold<T>(RealHeadlessWorld w, mob_living_carbon_human who) where T : obj_item
        => In(w, () =>
        {
            foreach (obj_item held in Dm.each<obj_item>(who.held_items))
                qdel(held);
            var thing = Dm.@new<T>(who.loc);
            Waiting.NoSleep(who.put_in_active_hand(thing));
            return thing;
        });

    // DV1030: things of a type on the tile of the centre and the eight around it (an item left on a machine's tile is moved to a free neighbour)
    private static List<T> Around<T>(atom centre) where T : atom_movable
    {
        var found = new List<T>();
        if (get_turf(centre) is not turf here)
            return found;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (locate(Dm.num(here.x) + dx, Dm.num(here.y) + dy, here.z) is turf t)
                    found.AddRange(Dm.each<T>(t));
        return found;
    }

    [Fact]
    public void Bob_flatpacks_a_recharger_board_unpacks_it_and_links_an_RCD_to_the_ore_silo()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16401, TimeoutSteps = 9000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        In(w, () => ((area)get_area(bobMob)).requires_power = FALSE); // the sandbox has no APC
        var windows = new TguiWindows
        {
            SendAct = (window, action, parameters) => bob.Session.UiAct(window, action, parameters),
            SendClose = window => bob.Session.UiClose(window),
        };

        var packer = In(w, () =>
        {
            var p = Dm.@new<obj_machinery_flatpacker>(get_step(bobMob, EAST));
            Waiting.NoSleep(p.materials.insert_amount_mat(10 * SHEET_MATERIAL_AMOUNT, typeof(datum_material_iron)));
            Waiting.NoSleep(p.materials.insert_amount_mat(3 * SHEET_MATERIAL_AMOUNT, typeof(datum_material_glass)));
            return p;
        });
        w.Run(Second);

        // the board goes in: the board's overlay on the machine
        var board = Hold<obj_item_circuitboard_machine_recharger>(w, bobMob);
        w.Run(2);
        Assert.True(bob.Session.Click(On(packer), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(board, In(w, () => packer.inserted_board));
        Assert.True(In(w, () => Dm.truthy(packer.needed_mats[typeof(datum_material_iron)])));

        Do(w, () => Waiting.Detach(packer.ui_interact(bobMob)));
        UiNode ui = Shown(w, windows, bob, "Flatpacker");
        Assert.Contains(ui.Walk(), n => n.Key == "label" && n.Text == "Recharger");
        UiNode print = ui.Walk().Single(n => n.Key == "printButton");
        Assert.False(print.Disabled, print.Tooltip);
        Assert.Contains(ui.Walk(), n => n.Key == "icon" && n.DmIconState == "recharger");
        print.OnClick();
        for (int i = 0; i < Second && !In(w, () => Dm.truthy(packer.busy)); i++)
            w.Run(1);
        Assert.True(In(w, () => Dm.truthy(packer.busy)));
        w.Run((int)(In(w, () => packer.flatpack_time) / 10f * Second) + Second);
        var pack = In(w, () => Around<obj_item_flatpack>(packer).SingleOrDefault());
        Assert.NotNull(pack);
        Assert.False(In(w, () => Dm.truthy(packer.busy)));

        // the multitool unpacks it into the machine
        Do(w, () => Waiting.NoSleep(pack.forceMove(get_step(bobMob, NORTH))));
        Hold<obj_item_multitool>(w, bobMob);
        w.Run(2);
        Assert.True(bob.Session.Click(On(pack), ClickButton.Left, ClickModifiers.None));
        w.Run(3 * Second);
        Assert.NotNull(In(w, () => Dm.locate<obj_machinery_recharger>(get_step(bobMob, NORTH))));
        Assert.True(In(w, () => QDELETED(pack)));

        // the RCD with the silo upgrade, linked to a silo with the multitool
        var silo = In(w, () => Dm.@new<obj_machinery_ore_silo>(get_step(bobMob, SOUTH)));
        var rcd = In(w, () =>
        {
            var r = Dm.@new<obj_item_construction_rcd>(get_step(bobMob, WEST));
            Waiting.NoSleep(r.install_upgrade(Dm.@new<obj_item_rcd_upgrade_silo_link>(r.loc), bobMob));
            return r;
        });
        w.Run(Second);
        Assert.NotNull(In(w, () => rcd.silo_mats));
        Assert.True(bob.Session.Click(On(silo), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(bob.Session.Click(On(rcd), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(silo, In(w, () => rcd.silo_mats.silo));
        Do(w, () =>
        {
            Waiting.NoSleep(silo.materials.insert_amount_mat(5 * SHEET_MATERIAL_AMOUNT, typeof(datum_material_iron)));
            Assert.True(Dm.truthy(rcd.toggle_silo(bobMob)));
        });
        string examine = In(w, () => string.Join("\n", Dm.each(Waiting.NoSleep(rcd.examine(bobMob)) as DmList).Select(Dm.str)));
        Assert.Contains("Remote storage link state: ON", examine);
        Assert.Contains("Remote connection has iron in equivalent to", examine);
        float before = In(w, () => Waiting.NoSleep(silo.materials.get_material_amount(typeof(datum_material_iron))));
        Assert.True(In(w, () => Dm.truthy(Waiting.NoSleep(rcd.useResource(4, bobMob)))));
        float after = In(w, () => Waiting.NoSleep(silo.materials.get_material_amount(typeof(datum_material_iron))));
        Assert.Equal(before - 4 * SHEET_MATERIAL_AMOUNT / 4f, after); // SILO_USE_AMOUNT (RHD.dm:1) a unit
    }
}
