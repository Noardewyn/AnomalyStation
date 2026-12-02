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
/// A body's transformation on a real server: Bob's DNA melts down into the corgi meltdown; his body drops what it wore and is gone,
/// a corgi stands in its place, and Bob's client now controls and sees the corgi (its own entity, drawn with the corgi's sprite)
/// with the corgi's message in his chat.
/// </summary>
public class TransformationGameplayTests(ITestOutputHelper output)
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
    public void A_corgi_meltdown_turns_the_player_into_a_corgi_that_their_client_follows()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16611, TimeoutSteps = 8000 });
        w.World.RuntimeErrorSink = e => output.WriteLine("RUNTIME: " + e);
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var body = (mob_living_carbon_human)w.MobOf(bob);
        w.Run(Second);
        var texts = new List<ServerText>();
        bob.Client.ServerTextReceived += texts.Add;
        Assert.Equal(body.dm_id, bob.Session.Replica.OwnEntity);

        Do(w, () => Waiting.Detach(Dm.@new<datum_instability_meltdown_corgi>().meltdown(body)));
        w.Run(Second);

        var corgi = w.MobOf(bob) as mob_living_basic_pet_dog_corgi;
        Assert.NotNull(corgi);
        Assert.True(In(w, () => QDELETED(body)));
        Assert.True(In(w, () => Dm.truthy(corgi.combat_mode)));
        Assert.Equal(corgi.dm_id, bob.Session.Replica.OwnEntity);
        Assert.True(bob.Session.Replica.TryGet(corgi.dm_id, out var seen));
        Assert.Equal("/mob/living/basic/pet/dog/corgi", seen.TypePath);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("You are now a Corgi. Yap Yap!", StringComparison.Ordinal));
    }
}
