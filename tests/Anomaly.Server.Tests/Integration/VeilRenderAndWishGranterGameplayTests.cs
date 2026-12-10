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
/// The veal render and the wish granter through the real server: using the render in hand opens a rend the client sees, and a
/// cow comes out of it once the player steps off; two clicks on the wish granter make the player its avatar, with the texts
/// the client reads.
/// </summary>
public class VeilRenderAndWishGranterGameplayTests
{
    private const int Second = 20; // ticks per second

    private readonly ITestOutputHelper _output;

    public VeilRenderAndWishGranterGameplayTests(ITestOutputHelper output) => _output = output;

    private static ClickTarget Thing(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    [Fact]
    public void Using_the_veal_render_opens_a_rend_the_client_sees_and_it_pours_out_a_cow()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18170, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); _output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;

        using (w.World.Enter())
        {
            if (body.get_active_held_item() is obj_item held)
                Waiting.NoSleep(body.dropItemToGround(held));
            var blade = Dm.@new<obj_item_veilrender_vealrender>(body.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(blade))));
        }
        w.Run(Second / 2);
        bob.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("deals a blow to hunger itself!", StringComparison.Ordinal));
        long rendId;
        using (w.World.Enter())
            rendId = Assert.Single(Dm.each<obj_effect_rend>(Dm.world)).dm_id;
        w.Run(2);
        Assert.True(bob.Session.Replica.TryGet(rendId, out var seen));
        Assert.Equal("/obj/effect/rend", seen.TypePath);

        // the rend waits while a mob stands in it; off it, a cow comes out
        using (w.World.Enter())
        {
            Assert.Empty(Dm.each<mob_living_basic_cow>(Dm.world));
            var rend = Assert.Single(Dm.each<obj_effect_rend>(Dm.world));
            var away = Dm.each<turf_open>(range(3, rend)).First(t => get_dist(t, rend) >= 2 && !Dm.truthy(Waiting.NoSleep(t.is_blocked_turf())));
            Waiting.NoSleep(body.forceMove(away));
        }
        w.Run(4 * Second);
        long cowId;
        using (w.World.Enter())
            cowId = Dm.each<mob_living_basic_cow>(Dm.world).First().dm_id;
        w.Run(2);
        Assert.True(bob.Session.Replica.TryGet(cowId, out var cow));
        Assert.Equal("/mob/living/basic/cow", cow.TypePath);
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }

    [Fact]
    public void Two_clicks_on_the_wish_granter_make_the_player_its_avatar()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18171, TimeoutSteps = 8000 });
        var runtimes = new List<string>();
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); _output.WriteLine("RUNTIME: " + e); };
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;

        long granter;
        using (w.World.Enter())
        {
            if (body.get_active_held_item() is obj_item held)
                Waiting.NoSleep(body.dropItemToGround(held));
            granter = Dm.@new<obj_machinery_wish_granter>(body.loc).dm_id;
        }
        w.Run(Second / 2);
        Assert.True(bob.Session.Click(Thing(granter), ClickButton.Left, ClickModifiers.None));
        w.Run(Second / 2);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("Your first touch makes the Wish Granter stir", StringComparison.Ordinal));
        w.Run(Second);
        Assert.True(bob.Session.Click(Thing(granter), ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("You are the avatar of the Wish Granter", StringComparison.Ordinal));
        using (w.World.Enter())
        {
            Assert.IsType<datum_antagonist_wishgranter>(body.mind.has_antag_datum(typeof(datum_antagonist_wishgranter)));
            Assert.True(Dm.truthy(body.dna.check_mutation(typeof(datum_mutation_hulk))));
        }
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }
}
