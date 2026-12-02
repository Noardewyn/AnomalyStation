using Anomaly.Client.Shared;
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
/// Telekinesis on a real server: Bob has the telekinesis gene and clicks a filing cabinet three tiles away. Each click searches the
/// cabinet at random; when a paper comes out it lands beside the cabinet, Bob's client sees it there, and his chat says what he
/// pulled out. His hands stay empty: a cabinet is searched, not grabbed.
/// </summary>
public class TelekinesisGameplayTests(ITestOutputHelper output)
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

    [Fact]
    public void A_telekinetic_pulls_a_paper_out_of_a_filing_cabinet_across_the_room()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16641, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;

        Do(w, () => Waiting.NoSleep(body.dna.add_mutation(typeof(datum_mutation_telekinesis), MUTATION_SOURCE_ACTIVATED)));
        obj_structure_filingcabinet cabinet = In(w, () =>
        {
            float x = Dm.num(body.x) + 3 <= world.maxx ? Dm.num(body.x) + 3 : Dm.num(body.x) - 3;
            var c = Dm.@new<obj_structure_filingcabinet>(locate(x, body.y, body.z));
            Dm.@new<obj_item_paper>(c);
            return c;
        });
        w.Run(Second);
        Assert.True(bob.Session.Replica.TryGet(cabinet.dm_id, out _));

        var click = new ClickTarget(TargetKind.Entity, cabinet.dm_id, 0, 0, 0, 16, 16);
        for (int i = 0; i < 12 && In(w, () => cabinet.contents.len) > 0; i++)
        {
            Assert.True(bob.Session.Click(click, ClickButton.Left, ClickModifiers.None));
            w.Run(Second / 2);
        }

        obj_item_paper paper = In(w, () => Dm.each<obj_item_paper>(range(1, cabinet)).SingleOrDefault(p => p.loc is turf));
        Assert.NotNull(paper);
        w.Run(Second / 2);
        Assert.True(bob.Session.Replica.TryGet(paper.dm_id, out var seen));
        Assert.Equal("/obj/item/paper", seen.TypePath);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("You pull a paper out of the filing cabinet at random.", StringComparison.Ordinal));
        Assert.Null(In(w, () => body.get_active_held_item()));
    }
}
