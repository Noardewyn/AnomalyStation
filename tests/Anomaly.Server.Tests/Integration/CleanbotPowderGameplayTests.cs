using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

public class CleanbotPowderGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    [Theory]
    [InlineData("rice", false)]
    [InlineData("rice", true)]
    [InlineData("sugar", false)]
    [InlineData("sugar", true)]
    public void An_autonomous_cleanbot_scrubs_dry_and_damp_powder_in_shares(string material, bool damp)
    {
        var bench = FloorPuddleGameplayTests.Bench.Start(85103);
        using var world = bench.World;
        var container = bench.Hold<obj_item_reagent_containers>(loc => material == "rice"
            ? Dm.@new<obj_item_reagent_containers_condiment_rice>(loc)
            : Dm.@new<obj_item_reagent_containers_cup_bottle_sugar>(loc));
        var chat = new List<ServerText>();
        bench.Player.Client.ServerTextReceived += chat.Add;
        float powderUnits = ((datum_reagents)container.reagents).total_volume;
        bench.Splash();
        if (damp)
        {
            bench.Beaker((typeof(datum_reagent_water), 5));
            bench.Splash();
        }

        obj_effect_decal_cleanable_powder_pile pile;
        datum_reagents holder;
        float start;
        using (world.World.Enter())
        {
            Assert.Equal(0, ((datum_reagents)container.reagents).total_volume);
            pile = Assert.IsType<obj_effect_decal_cleanable_powder_pile>(PowderPile.On(bench.Floor));
            holder = (datum_reagents)pile.reagents;
            Assert.Equal(damp ? 5 : 0, PowderPile.Liquid(holder), 3);
            start = holder.total_volume;
            Assert.Equal(powderUnits + (damp ? 5 : 0), start, 3);
        }

        bench.Player.Session.DevCommand("spawn /mob/living/basic/bot/cleanbot 12 10 1");
        float previous = start;
        for (int tick = 1; previous > 0 && tick <= 40 * Second; tick++)
        {
            world.Run(1);
            using (world.World.Enter())
            {
                float remaining = QDELETED(pile) ? 0 : holder.total_volume;
                if (remaining == previous)
                    continue;
                Assert.Equal(Math.Max(0, previous - 10), remaining, 3);
                if (damp && remaining > 0)
                    Assert.Equal(5 * remaining / start, PowderPile.Liquid(holder), 3);
                previous = remaining;
                output.WriteLine($"Tick {tick}: {remaining} u left.");
            }
        }
        world.Run(1);
        using (world.World.Enter())
            Assert.Null(PowderPile.On(bench.Floor));
        Assert.Contains(chat, line => line.Html.Contains("units from the powder pile. 0 units remain"));
        Assert.Equal(0, world.World.RuntimeErrorCount);
    }
}
