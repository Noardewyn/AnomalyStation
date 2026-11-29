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
/// Wing repair (operation_wing_repair.dm) through the real server on MetaStation: a doctor loads the operations into one of Meta's
/// operating computers, opens a moth's chest on its table with the scalpel, retractor and hemostat, and picks "repair wings" from the
/// radial. The burnt wings and antennae heal, the wings cushion a fall again, and the client sees tg's monarch wings instead of the
/// burnt-off sprite.
/// </summary>
public class WingRepairGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20; // ticks per second

    [MetaServerFact]
    public void A_doctor_repairs_a_moths_burnt_wings_and_antennae_and_the_client_sees_them_restored()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 31, TimeoutSteps = 20000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player p = w.Join("Doctor");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        var texts = new List<string>();
        p.Client.ServerTextReceived += t => texts.Add(t.Html);
        w.Run(2 * Second);

        T In<T>(Func<T> f)
        {
            using (w.World.Enter())
                return f();
        }
        void Do(Action f)
        {
            using (w.World.Enter())
                f();
        }

        // one of Meta's operating tables linked to its computer; a moth with burnt wings and antennae buckled to it, dosed with synthflesh
        var (table, computer) = In(() => Dm.each<obj_structure_table_optable>(world)
            .Where(t => t.computer is obj_machinery_computer_operating)
            .Select(t => (t, (obj_machinery_computer_operating)t.computer)).First());
        var (pat, wings, antennae) = In(() =>
        {
            var moth = Dm.@new<mob_living_carbon_human>(table.loc);
            moth.dna.features[FEATURE_MOTH_WINGS] = "Monarch";
            moth.dna.features[FEATURE_MOTH_ANTENNAE] = "Royal";
            moth.set_species(typeof(datum_species_moth));
            var mothWings = (obj_item_organ_wings_moth)moth.get_organ_slot(ORGAN_SLOT_EXTERNAL_WINGS);
            var mothAntennae = (obj_item_organ_antennae)moth.get_organ_slot(ORGAN_SLOT_EXTERNAL_ANTENNAE);
            mothWings.burn_wings();
            mothAntennae.burn_antennae();
            Waiting.NoSleep(moth.update_body_parts());
            Waiting.NoSleep(((datum_reagents)moth.reagents).add_reagent(typeof(datum_reagent_medicine_c2_synthflesh), 40));
            return (moth, mothWings, mothAntennae);
        });
        w.Run(Second);
        Do(() => Waiting.NoSleep(table.buckle_mob(pat, force: TRUE)));
        Do(() => Waiting.NoSleep(me.forceMove(get_step(computer, get_dir(computer, table)))));
        w.Run(Second);
        Assert.True(In(() => HAS_TRAIT(pat, TRAIT_READY_TO_OPERATE)), "the table's patient is ready to operate on");
        Assert.True(In(() => Dm.num(get_dist(me, table)) <= 1 && Dm.num(get_dist(me, computer)) <= 1), "the doctor reaches the table and the computer");
        int bootRuntimes = w.World.RuntimeErrorCount; // Meta's boot reaches code of later milestones (strict: false)
        var runtimes = new List<string>();
        Action<Exception> sink = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); sink?.Invoke(e); };

        List<string> WingLooks() => CrewOutfitTests.Icons(replica, replica.Entities.Single(e => e.Id == In(() => pat.dm_id)).State.Appearance)
            .Where(i => (i.Icon ?? "").EndsWith("moth_wings.dmi", StringComparison.Ordinal) || (i.Icon ?? "").EndsWith("moth_antennae.dmi", StringComparison.Ordinal))
            .Select(i => i.Icon + " " + i.State).ToList();
        List<string> before = WingLooks();
        output.WriteLine("before: " + string.Join(", ", before));
        Assert.Contains(before, s => s.Contains("moth_wings.dmi", StringComparison.Ordinal) && s.Contains("burnt_off", StringComparison.Ordinal));

        void Hold<T>() where T : obj_item => Do(() =>
        {
            if (me.get_active_held_item() is obj_item old)
                Waiting.NoSleep(me.dropItemToGround(old));
            Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_hands(Dm.@new<T>(me.loc)))));
        });
        ClickTarget Chest() => new ClickTarget(TargetKind.Entity, In(() => pat.dm_id), 0, 0, 0, 16, 16, AimZone.Chest);
        void Operate(float seconds)
        {
            Assert.True(p.Session.Click(Chest(), ClickButton.Left, ClickModifiers.None));
            w.Run((int)(seconds * Second) + Second);
        }

        // the operations disk into the computer, then the chest opened and clamped
        Hold<obj_item_disk_surgery_debug>();
        Assert.True(p.Session.Click(new ClickTarget(TargetKind.Entity, In(() => computer.dm_id), 0, 0, 0, 16, 16), ClickButton.Left, ClickModifiers.None));
        w.Run(2 * Second);
        Assert.Contains(typeof(datum_surgery_operation_organ_fix_wings), In(() => Dm.each(computer.advanced_surgeries).ToList()));
        Hold<obj_item_scalpel>();
        Operate(1.6f);
        Hold<obj_item_retractor>();
        Operate(2.4f);
        Hold<obj_item_hemostat>();
        Operate(2.4f);

        // tg's radial of the hemostat's operations on the client: "repair wings"
        Assert.True(p.Session.Click(Chest(), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        RadialMenuMessage menu = replica.TopRadial;
        Assert.True(menu != null, "no radial; chat: " + string.Join(" | ", texts.TakeLast(6)));
        output.WriteLine("radial: " + string.Join(", ", menu.Elements.Select(e => e.Name)));
        int slice = menu.Elements.FindIndex(e => (e.Name ?? "").Contains("repair wings", StringComparison.OrdinalIgnoreCase));
        Assert.True(slice >= 0, "no repair wings slice");
        Assert.True(p.Session.RadialPick(menu.MenuId, slice + 1));
        w.Run(24 * Second);

        Assert.Contains(texts, t => t.Contains("You succeed in repairing"));
        Assert.False(In(() => Dm.truthy(wings.burnt)), "the wings are still burnt");
        Assert.False(In(() => Dm.truthy(antennae.burnt)), "the antennae are still burnt");
        Assert.True(In(() => Dm.truthy(wings.can_soften_fall())));
        List<string> after = WingLooks();
        output.WriteLine("after: " + string.Join(", ", after));
        Assert.DoesNotContain(after, s => s.Contains("burnt_off", StringComparison.Ordinal));
        Assert.Contains(after, s => s.Contains("moth_wings.dmi", StringComparison.Ordinal) && s.Contains("monarch", StringComparison.Ordinal));
        Assert.Contains(after, s => s.Contains("moth_antennae.dmi", StringComparison.Ordinal) && s.Contains("royal", StringComparison.Ordinal));
        Assert.True(bootRuntimes == w.World.RuntimeErrorCount, string.Join("\n", runtimes));
    }
}
