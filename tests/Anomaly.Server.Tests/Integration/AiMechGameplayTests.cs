using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Motion;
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
/// tg's AI in an exosuit (mecha_ai_interaction.dm) through the real server on MetaStation: Alice is made the AI, Carol cards her out
/// of her core and uploads her into a Ripley MK-II (the MK-I takes no AI); Alice's client takes the mech for her body, and her movement keys walk it.
/// </summary>
public class AiMechGameplayTests(ITestOutputHelper output)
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

    // A clear square of plain floor, so the walk below meets nothing.
    private static (int X, int Y) ClearSquare(RealHeadlessWorld w, int z, int half)
        => In(w, () =>
        {
            int maxx = (int)Dm.num(world.maxx), maxy = (int)Dm.num(world.maxy);
            for (int y = half + 1; y < maxy - half; y++)
                for (int x = half + 1; x < maxx - half; x++)
                {
                    bool clear = true;
                    for (int dy = -half; dy <= half && clear; dy++)
                        for (int dx = -half; dx <= half && clear; dx++)
                        {
                            turf t = locate(x + dx, y + dy, z) as turf;
                            clear = t is turf_open_floor && !Dm.truthy(t.density) && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density));
                        }
                    if (clear)
                        return (x, y);
                }
            throw new InvalidOperationException("no clear square");
        });

    [MetaServerFact]
    public void Alice_the_AI_carded_into_a_ripley_drives_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 16705, TimeoutSteps = 20000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player carol = w.Join("Carol");
        var chat = new List<string>();
        alice.Client.ServerTextReceived += t => chat.Add(t.ToString());
        w.Run(4 * Second);
        var runtimes = new List<string>();
        Action<Exception> previous = w.World.RuntimeErrorSink;
        w.World.RuntimeErrorSink = e => { runtimes.Add(e.ToString()); previous?.Invoke(e); };
        string Runtimes() => string.Join("\n----\n", runtimes);

        var human = (mob_living_carbon_human)w.MobOf(alice);
        Do(w, () => Waiting.Detach(human.AIize(human.client)));
        w.Run(4 * Second);
        var ai = w.MobOf(alice) as mob_living_silicon_ai;
        Assert.True(ai != null, "Alice is the AI; runtimes: " + Runtimes());

        // Carol cards Alice out of her core and carries her to a Ripley on a clear square
        var hand = (mob_living_carbon_human)w.MobOf(carol);
        int z = In(w, () => (int)ai.z);
        var card = In(w, () =>
        {
            Waiting.NoSleep(hand.forceMove(get_step(ai, SOUTH)));
            var c = Dm.@new<obj_item_aicard>(hand.loc);
            Waiting.NoSleep(hand.put_in_hands(c));
            return c;
        });
        Do(w, () => Waiting.Detach(card.interact_with_atom(ai, hand)));
        w.Run(2 * Second);
        Assert.True(In(w, () => card.AI == ai), "the card holds Alice; runtimes: " + Runtimes());

        (int cx, int cy) = ClearSquare(w, z, 4);
        output.WriteLine($"square at {cx},{cy}");
        obj_vehicle_sealed_mecha_ripley_mk2 mech = In(w, () =>
        {
            Waiting.NoSleep(hand.forceMove(locate(cx - 1, cy, z)));
            return Dm.@new<obj_vehicle_sealed_mecha_ripley_mk2>(locate(cx, cy, z));
        });
        w.Run(Second);
        Do(w, () => Waiting.Detach(card.interact_with_atom(mech, hand)));
        w.Run(2 * Second);
        Assert.True(In(w, () => ai.loc == mech), "Alice is in the Ripley; chat: " + string.Join(" | ", chat.TakeLast(5)) + "; runtimes: " + Runtimes());
        Assert.True(In(w, () => ai.remote_control == mech));
        Assert.Contains(chat, c => c.Contains("You have been uploaded to the exosuits onboard computer.", StringComparison.Ordinal));
        Assert.True(In(w, () => LocomotionSeam.IsMechWalked(mech)), "the mech has a capsule");
        Assert.Equal(mech.dm_id, alice.Client.OwnEntity); // her client takes the mech for her body

        // Alice's keys walk the Ripley off the tile grid
        MotionState Now() => In(w, () => { LocomotionSeam.TryGetState(w.World, mech.dm_id, out MotionState s, out _); return s; });
        MotionState from = Now();
        alice.Keys = MoveKeys.Forward;
        alice.Yaw = Math.PI / 2;
        w.Run(2 * Second);
        alice.Keys = MoveKeys.None;
        w.Run(Second / 2);
        MotionState to = Now();
        double moved = Math.Sqrt(Math.Pow((to.X - from.X) / 256.0, 2) + Math.Pow((to.Y - from.Y) / 256.0, 2));
        output.WriteLine($"the Ripley moved {moved:0.00} tiles, now at {In(w, () => $"{mech.x},{mech.y}")}");
        Assert.True(moved > 1, "Alice drove the Ripley; runtimes: " + Runtimes());
        Assert.True(In(w, () => ai.loc == mech));
        Assert.Empty(runtimes);
    }
}
