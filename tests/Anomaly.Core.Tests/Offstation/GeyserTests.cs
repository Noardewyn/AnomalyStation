using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tests.M4bAudio;
using Anomaly.Core.Tg;
using static Anomaly.Core.DmShim.Dm;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Core.Tests.Offstation;

/// <summary>
/// Lavaland's geysers (`structures/lavaland/geyser.dm`) and the mining scanner's ore vent ping (`mineral_scanner.dm`): tg's
/// `unit_tests/geyser.dm` over every geyser type, the plumbing pump drawing from a geyser under it, a mining scanner discovering
/// a geyser, and the scanner's pulse pinging near an ore vent.
/// </summary>
public class GeyserTests
{
    private const int Second = 20;

    private static readonly Type[] GeyserTypes =
    {
        typeof(obj_structure_geyser), typeof(obj_structure_geyser_wittel), typeof(obj_structure_geyser_plasma_oxide),
        typeof(obj_structure_geyser_protozine), typeof(obj_structure_geyser_hollowwater), typeof(obj_structure_geyser_chiral_buffer),
        typeof(obj_structure_geyser_random),
    };

    private static datum_reagents Holder(atom a) => (datum_reagents)a.reagents;

    [Fact]
    public void Every_geyser_starts_with_its_reagent_and_refills_when_emptied()
    {
        var r = new AudioRoom(13, 11, seed: 71);
        var geysers = new List<obj_structure_geyser>();
        int x = 2;
        foreach (Type type in GeyserTypes)
        {
            int at = x++;
            geysers.Add(r.In(() => (obj_structure_geyser)Dm.@new(type, locate(at, 3, 1))));
        }
        foreach (obj_structure_geyser geyser in geysers)
        {
            r.In(() => geyser.potency = geyser.max_volume); // make it recharge in one process, as tg's test does
            Assert.True(r.In(() => Dm.truthy(Holder(geyser).has_reagent(geyser.reagent_id))), geyser.GetType().Name);
            r.In(() => Waiting.NoSleep(Holder(geyser).clear_reagents())); // this should awaken the geyser to start refilling
        }
        r.Step(5 * Second);
        foreach (obj_structure_geyser geyser in geysers)
        {
            Assert.Equal(geyser.max_volume, r.In(() => Dm.num(Holder(geyser).total_volume)));
            Assert.True(r.In(() => Dm.truthy(Holder(geyser).has_reagent(geyser.reagent_id))), geyser.GetType().Name);
        }
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_random_geyser_names_its_reagent()
    {
        var r = new AudioRoom(9, 9, seed: 72);
        var geyser = r.In(() => Dm.@new<obj_structure_geyser_random>(locate(4, 4, 1)));
        string reagentName = r.In(() => (string)Dm.initial(geyser.reagent_id, (datum_reagent p) => p.name));
        Assert.Equal(reagentName + " geyser", r.In(() => (string)geyser.true_name));
        Assert.Equal(500f, geyser.point_value);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_liquid_pump_draws_from_the_geyser_under_it()
    {
        var r = new AudioRoom(9, 9, seed: 73);
        var geyser = r.In(() => Dm.@new<obj_structure_geyser>(locate(4, 4, 1)));
        var pump = r.In(() => Dm.@new<obj_machinery_plumbing_liquid_pump>(locate(4, 4, 1)));
        r.In(() => Waiting.NoSleep(pump.set_anchored(TRUE)));
        r.In(() => pump.process(2));
        Assert.Same(geyser, pump.geyser);
        Assert.True(r.In(() => Dm.num(Holder(pump).get_reagent_amount(typeof(datum_reagent_fuel_oil)))) > 0);
        Assert.True(r.In(() => Dm.num(Holder(geyser).total_volume)) < geyser.max_volume);
        r.AssertNoRuntimes();
    }

    [Fact]
    public void A_mining_scanner_discovers_a_geyser_once_and_puts_it_on_the_gps()
    {
        var r = new AudioRoom(9, 9, seed: 74);
        var bob = r.Join(3, 4, "Bob");
        var geyser = r.In(() => Dm.@new<obj_structure_geyser_wittel>(locate(4, 4, 1)));
        var scanner = r.In(() => Dm.@new<obj_item_mining_scanner>(locate(3, 4, 1)));
        Assert.Equal((float)ITEM_INTERACT_SUCCESS, r.In(() => Dm.num(Waiting.NoSleep(geyser.item_interaction(bob, scanner, Dm.list())))));
        Assert.Equal(TRUE, geyser.discovered);
        Assert.Equal("wittel geyser", geyser.name);
        Assert.NotNull(r.In(() => geyser.GetComponent(typeof(datum_component_gps))));
        Assert.Equal((float)ITEM_INTERACT_BLOCKING, r.In(() => Dm.num(Waiting.NoSleep(geyser.item_interaction(bob, scanner, Dm.list())))));
        r.AssertNoRuntimes();
    }

    [Fact]
    public void The_scanner_pulse_pings_near_an_ore_vent()
    {
        var r = new AudioRoom(13, 11, seed: 75);
        var bob = r.Join(3, 4, "Bob");
        var vent = r.In(() => Dm.@new<obj_structure_ore_vent>(locate(6, 4, 1)));
        var scanner = r.In(() => Dm.@new<obj_item_mining_scanner>(locate(3, 4, 1)));

        // an undiscovered vent: tg's pulse plays the sonar ping (its "undiscovered" flag is set by a discovered vent)
        r.In(() => mineral_scan_pulse(get_turf(scanner), 5, scanner));
        r.Step();
        Assert.Contains(r.Sounds.Heard, h => h.File?.EndsWith("sonar-ping.ogg", StringComparison.Ordinal) == true);

        r.In(() => vent.discovered = TRUE);
        r.In(() => mineral_scan_pulse(get_turf(scanner), 5, scanner));
        r.Step();
        Assert.Contains(r.Sounds.Heard, h => h.File?.EndsWith("radar-ping.ogg", StringComparison.Ordinal) == true);

        // a tapped, discovered vent is not news: no ping
        int heard = r.Sounds.Heard.Count(h => h.File?.EndsWith("-ping.ogg", StringComparison.Ordinal) == true);
        r.In(() => vent.tapped = TRUE);
        r.In(() => mineral_scan_pulse(get_turf(scanner), 5, scanner));
        r.Step();
        Assert.Equal(heard, r.Sounds.Heard.Count(h => h.File?.EndsWith("-ping.ogg", StringComparison.Ordinal) == true));
        r.AssertNoRuntimes();
    }
}
