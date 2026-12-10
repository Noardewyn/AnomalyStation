using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The Die of Fate through the real server: a crew member rolls it in his hand with the use-in-hand key (Z); his client gets the
/// roll, the die's flare and, a second later, the face's outcome: on eleven a Cookie of Fate appears at his feet in a puff of
/// smoke, and the client sees both.
/// </summary>
public class DieOfFateGameplayTests
{
    private const int Second = 20; // ticks per second

    private readonly ITestOutputHelper _output;

    public DieOfFateGameplayTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Rolling_the_die_of_fate_in_hand_flares_and_a_second_later_its_cookie_appears_for_the_client()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18130, TimeoutSteps = 8000 });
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
            var die = Dm.@new<obj_item_dice_d20_fate>(body.loc);
            die.rigged = DICE_TOTALLY_RIGGED;
            die.rigged_value = 11;
            Assert.True(Dm.truthy(Waiting.NoSleep(body.put_in_active_hand(die))));
        }
        w.Run(Second / 2);
        bob.Session.Keybinding(KeybindingCode.ActivateInhand);
        w.Run(Second / 2);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("It lands on 11.", StringComparison.Ordinal));
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("Die of Fate flares briefly.", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, t => t.Html != null && t.Html.Contains("A cookie appears", StringComparison.Ordinal));

        w.Run(Second);
        Assert.Contains(texts, t => t.Html != null && t.Html.Contains("A cookie appears out of thin air!", StringComparison.Ordinal));
        long cookie;
        using (w.World.Enter())
        {
            var made = Assert.Single(Dm.each<obj_item_food_cookie>(body.loc));
            Assert.Equal("Cookie of Fate", Dm.str(made.name));
            cookie = made.dm_id;
        }
        w.Run(2);
        Assert.True(bob.Session.Replica.TryGet(cookie, out var seen));
        Assert.Equal("/obj/item/food/cookie", seen.TypePath);
        Assert.Contains(bob.Session.Replica.Entities, e => e.TypePath?.StartsWith("/obj/effect/particle_effect/fluid/smoke", StringComparison.Ordinal) == true);
        Assert.True(runtimes.Count == 0, string.Join("\n", runtimes));
    }
}
