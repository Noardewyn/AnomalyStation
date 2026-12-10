using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The lipid extractor (fat_sucker.dm) through the real server on MetaStation, driven by two players' clicks. One stands in the open
/// machine and the other shuts him in: well fed, he loses nutrition into the machine while the client sees its running door, smoke,
/// stack and green lamp and hears the microwave loop; a click opens it and the store comes out as meat. Then the second player emags
/// it, locks the hatch on a thin subject (alt-click, no access needed any more) and the machine drains him to nothing.
/// </summary>
public class FatSuckerGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;
    private const int X = 46, Y = 122; // the arrivals corridor, open floor east and west

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static void In(RealHeadlessWorld w, Action f)
    {
        using (w.World.Enter())
            f();
    }

    private static List<string> States(ReplicaWorld replica, long id)
        => CrewOutfitTests.Icons(replica, replica.Entities.Single(e => e.Id == id).State.Appearance).Select(i => i.State).ToList();

    [MetaServerFact]
    public void A_player_is_drained_into_meat_and_the_emagged_machine_drains_a_thin_one_to_nothing()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 18020, TimeoutSteps = 8000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder()), strict: false);
        int bootRuntimes = w.World.RuntimeErrorCount;
        RealHeadlessWorld.Player p = w.Join("Assistant");
        RealHeadlessWorld.Player o = w.Join("Other");
        var me = (mob_living_carbon_human)w.MobOf(p);
        var other = (mob_living_carbon_human)w.MobOf(o);
        int z = In(w, () => (int)me.z);
        var chat = new List<string>();
        var heard = new List<SoundEvent>();
        o.Client.ServerTextReceived += t => chat.Add(t.Html);
        p.Session.Replica.SoundsReceived += events => heard.AddRange(events);
        bool Said(string text) => chat.Any(c => c.Contains(text, StringComparison.Ordinal));

        var sucker = In(w, () => Dm.@new<obj_machinery_fat_sucker>(locate(X + 1, Y, z)));
        In(w, () =>
        {
            Waiting.NoSleep(me.forceMove(locate(X, Y, z)));
            Waiting.NoSleep(other.forceMove(locate(X + 2, Y, z)));
        });
        w.Run(Second);

        // the other player opens it; the first steps in and is shut inside, fed far over the threshold
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(sucker.state_open)), "the machine opened");
        In(w, () =>
        {
            Waiting.NoSleep(me.forceMove(locate(X + 1, Y, z)));
            Waiting.NoSleep(me.set_nutrition(1000));
        });
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(4 * Second);
        Assert.Same(me, In(w, () => sucker.occupant));
        Assert.Equal(1f, In(w, () => sucker.processing));
        var running = States(p.Session.Replica, sucker.dm_id);
        output.WriteLine("the machine as the client sees it: " + string.Join(", ", running));
        foreach (string state in new[] { "fat", "fat_door_on", "fat_stack", "fat_smoke", "fat_green" })
            Assert.Contains(state, running);

        w.Run(20 * Second);
        Assert.Contains(heard, s => (s.File ?? "").Contains("microwave-mid", StringComparison.Ordinal));
        float stored = In(w, () => Dm.num(sucker.nutrients));
        Assert.True(stored >= 170, $"stored {stored}");
        Assert.True(In(w, () => me.nutrition) < 1000 - stored + 1);

        // a click opens it: the store comes out as meat on its tile and a cookie in the subject's hand
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(In(w, () => Dm.truthy(sucker.state_open)), "the machine opened");
        Assert.True(In(w, () => Dm.each<obj_item_food_meat_slab>(locate(X + 1, Y, z) as turf).Count()) >= 2, "two slabs or more");
        Assert.True(In(w, () => Dm.each(me.held_items).Cast<object>().Any(i => i is obj_item_food_cookie)), "the cookie is in hand");
        Assert.DoesNotContain("fat_door_on", States(p.Session.Replica, sucker.dm_id));

        // emagged by the other player, it takes a thin subject and locks him in
        In(w, () => DevCommands.Give(other, "/obj/item/card/emag"));
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(Said("You remove the access restrictions and lower the automatic ejection threshold!"), string.Join(" | ", chat));
        In(w, () =>
        {
            Waiting.NoSleep(other.dropItemToGround(other.get_active_held_item() as obj_item));
            Waiting.NoSleep(me.set_nutrition(300));
        });
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.Same(me, In(w, () => sucker.occupant));
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.Alt));
        w.Run(Second);
        Assert.True(Said("Safety hatch locked."), string.Join(" | ", chat));
        w.Run(3 * Second);
        Assert.Equal(1f, In(w, () => sucker.processing));
        Assert.True(o.Session.Click(sucker.dm_id, ClickButton.Left, ClickModifiers.None));
        w.Run(Second);
        Assert.True(Said("The safety hatch has been disabled!"), string.Join(" | ", chat));

        // drained to nothing, then thrown out
        w.Run(40 * Second);
        Assert.True(In(w, () => Dm.truthy(sucker.state_open)), "the machine threw him out");
        Assert.True(In(w, () => me.nutrition) <= 0, "drained to nothing");
        Assert.Contains(heard, s => (s.File ?? "").EndsWith("microwave-end.ogg", StringComparison.Ordinal));
        Assert.True(bootRuntimes == w.World.RuntimeErrorCount, w.Err.ToString());
    }
}
