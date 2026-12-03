using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's exosuit construction (mecha_construction_paths.dm) through the real server on MetaStation: a roboticist clicks a Ripley
/// chassis with its five limbs, each drawn on it as it goes on, then with every tool, board, part and sheet of its construction path;
/// his client sees each step's sprite, and the last weld leaves a Ripley where the chassis stood.
/// </summary>
public class MechConstructionGameplayTests(ITestOutputHelper output)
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

    private static (string State, List<string> Overlays) Seen(ReplicaWorld replica, atom a)
    {
        var overlays = new List<string>();
        ReplicaEntity seen = replica.Entities.FirstOrDefault(e => e.Id == a.dm_id);
        if (seen == null || !replica.TryGetAppearance(seen.State.Appearance, out AppearanceEntry look))
            return (null, overlays);
        foreach (TableRef o in look.Overlays)
            if (replica.TryGetAppearance(o, out AppearanceEntry overlay))
                overlays.Add(replica.ResolveString(overlay.IconState));
        return (replica.ResolveString(look.IconState), overlays);
    }

    // a floor tile with a clear floor tile east of it
    private static (int X, int Y) ClearPair(RealHeadlessWorld w, int z)
        => In(w, () =>
        {
            int maxx = (int)Dm.num(world.maxx), maxy = (int)Dm.num(world.maxy);
            bool Clear(turf t) => t is turf_open_floor && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density) || a is obj_item);
            for (int y = 2; y < maxy - 1; y++)
                for (int x = 2; x < maxx - 2; x++)
                    if (Clear(locate(x, y, z) as turf) && Clear(locate(x + 1, y, z) as turf))
                        return (x, y);
            throw new InvalidOperationException("no clear floor");
        });

    [MetaServerFact]
    public void A_roboticist_builds_a_ripley_from_its_chassis_step_by_step()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16710, TimeoutSteps = 24000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player p = w.Join("Roboticist");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        w.Run(4 * Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        string Runtimes() => string.Join("\n----\n", runtimes);

        int z = In(w, () => (int)me.z);
        (int x, int y) = ClearPair(w, z);
        var chassis = In(w, () =>
        {
            Waiting.NoSleep(me.forceMove(locate(x, y, z)));
            return Dm.@new<obj_item_mecha_parts_chassis_ripley>(locate(x + 1, y, z));
        });
        w.Run(Second);

        void Use(Type type, float? amount = null)
        {
            Do(w, () =>
            {
                foreach (object held in Dm.each(me.held_items.Copy()))
                    if (held is obj_item old)
                        qdel(old);
                var item = (obj_item)(amount == null ? Dm.@new(type, me.loc) : Dm.@new(type, me.loc, amount.Value, FALSE));
                Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(item, merge_stacks: FALSE))));
                if (item is obj_item_weldingtool welder)
                    Waiting.NoSleep(welder.attack_self(me));
            });
            w.Run(2);
            Assert.True(p.Session.Click(new ClickTarget(TargetKind.Entity, chassis.dm_id, 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
            w.Run(Second);
        }

        // the limbs: each one is drawn on the chassis the client sees
        Use(typeof(obj_item_mecha_parts_part_ripley_torso));
        Assert.Contains("ripley_harness+o", Seen(replica, chassis).Overlays);
        Use(typeof(obj_item_mecha_parts_part_ripley_left_arm));
        Use(typeof(obj_item_mecha_parts_part_ripley_right_arm));
        Use(typeof(obj_item_mecha_parts_part_ripley_left_leg));
        Assert.Equal(4, Seen(replica, chassis).Overlays.Count);
        Use(typeof(obj_item_mecha_parts_part_ripley_right_leg));
        Assert.Equal("ripley0", Seen(replica, chassis).State);
        Assert.Empty(Seen(replica, chassis).Overlays);

        // the construction path, each step's sprite in the client
        var path = new (Type Key, float? Amount)[]
        {
            (typeof(obj_item_wrench), null), (typeof(obj_item_screwdriver), null), (typeof(obj_item_stack_cable_coil), 5),
            (typeof(obj_item_wirecutters), null), (typeof(obj_item_circuitboard_mecha_ripley_main), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_circuitboard_mecha_ripley_peripherals), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_stock_parts_scanning_module), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_stock_parts_capacitor), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_stock_parts_servo), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_stock_parts_power_store_cell_high), null), (typeof(obj_item_screwdriver), null),
            (typeof(obj_item_stack_sheet_iron), 5), (typeof(obj_item_wrench), null), (typeof(obj_item_weldingtool), null),
            (typeof(obj_item_stack_rods), 10),
        };
        for (int i = 0; i < path.Length; i++)
        {
            Use(path[i].Key, path[i].Amount);
            Assert.True(Seen(replica, chassis).State == "ripley" + (i + 1), $"step {i + 1} ({path[i].Key.Name}) shows {Seen(replica, chassis).State}; runtimes: " + Runtimes());
        }
        output.WriteLine($"the chassis reached {Seen(replica, chassis).State}");

        // the last weld: a Ripley stands where the chassis stood, and the client sees it
        Use(typeof(obj_item_weldingtool));
        Assert.True(In(w, () => QDELETED(chassis)), "the chassis became the exosuit; runtimes: " + Runtimes());
        var mech = In(w, () => Dm.each_cast<atom>(locate(x + 1, y, z).contents).OfType<obj_vehicle_sealed_mecha_ripley>().Single());
        w.Run(Second);
        Assert.Contains(replica.Entities, e => e.Id == mech.dm_id);
        Assert.True(In(w, () => HAS_TRAIT(mech, TRAIT_MECHA_CREATED_NORMALLY)));
        Assert.Empty(runtimes);
    }
}
