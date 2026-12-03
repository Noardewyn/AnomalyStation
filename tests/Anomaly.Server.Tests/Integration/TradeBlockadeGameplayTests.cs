using Anomaly.Client.Shared.Tgui;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The cargo shuttle's trade blockades (shuttle.dm:568-589): while something blockades the station (tg's pirate siphon), the supply
/// console's window shows the blockade warning and refuses to send the shuttle; a shuttle that is igniting is stranded, and lifting
/// the last blockade docks it again. The emergency shuttle's recall is broadcast to the dead (shuttle.dm:467).
/// </summary>
public class TradeBlockadeGameplayTests
{
    private const string Warning = "Bluespace instability detected. Shuttle movement impossible.";

    private static T In<T>(RealHeadlessWorld w, Func<T> f) { using (w.World.Enter()) return f(); }

    private static void Do(RealHeadlessWorld w, Action f) { using (w.World.Enter()) f(); }

    [MetaServerFact]
    public void A_blockade_holds_the_cargo_shuttle_and_strands_it_while_igniting()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17001, TimeoutSteps = 40000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder(), noInterest: true), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        var me = (mob_living_carbon_human)w.MobOf(alice);
        Assert.Equal("cargo_away", In(w, () => Dm.str(SSshuttle.supply.getDockedId())));
        var console = In(w, () =>
        {
            var c = Dm.each<obj_machinery_computer_cargo>(Dm.world).First(m => m is not obj_machinery_computer_cargo_request);
            turf_open front = Dm.each<turf>(orange(1, c)).OfType<turf_open>().First(t => !Dm.truthy(t.density));
            Waiting.NoSleep(me.forceMove(front));
            return c;
        });
        w.Run(10);

        // something blockades the station: the console's window warns and the shuttle stays where it is
        var siphon = In(w, () => Dm.@new<datum>());
        Do(w, () => SSshuttle.registerTradeBlockade(siphon));
        Assert.Equal(1f, In(w, () => SSshuttle.supply_blocked));
        Assert.True(alice.Session.Click(CryoGameplayTests.On(console), ClickButton.Left, ClickModifiers.None));
        w.Run(10);
        var windows = new TguiWindows { SendAct = (window, action, parameters) => alice.Session.UiAct(window, action, parameters), SendClose = window => alice.Session.UiClose(window) };
        windows.Sync(alice.Session.Replica.UiWindows, 1280, 720, 1);
        TguiWindow window = windows.Open.First(x => x.Interface == "Cargo");
        Assert.Contains(Warning, window.Content.AllText());
        window.Context.Act("send");
        w.Run(30);
        Assert.Equal(SHUTTLE_IDLE, In(w, () => Dm.str(SSshuttle.supply.mode)));
        Assert.Equal("cargo_away", In(w, () => Dm.str(SSshuttle.supply.getDockedId())));

        // a blockade that is gone (its source deleted) no longer counts: the shuttle leaves when sent
        Do(w, () => qdel(siphon));
        Do(w, () => SSshuttle.checkTradeBlockade());
        Assert.Equal(0f, In(w, () => SSshuttle.supply_blocked));
        w.Run(60);
        windows.Sync(alice.Session.Replica.UiWindows, 1280, 720, 1);
        window = windows.Open.First(x => x.Interface == "Cargo");
        Assert.DoesNotContain(Warning, window.Content.AllText());
        window.Context.Act("send");
        w.Run(10);
        Assert.NotEqual(SHUTTLE_IDLE, In(w, () => Dm.str(SSshuttle.supply.mode)));

        // a blockade raised while the shuttle ignites strands it; lifting it docks the shuttle again
        for (int i = 0; i < 2500 && !In(w, () => Dm.eq(SSshuttle.supply.mode, SHUTTLE_IGNITING)); i++)
            w.Run(1);
        Assert.Equal(SHUTTLE_IGNITING, In(w, () => Dm.str(SSshuttle.supply.mode)));
        var pirates = In(w, () => Dm.@new<datum>());
        Do(w, () => SSshuttle.registerTradeBlockade(pirates));
        Assert.Equal(SHUTTLE_STRANDED, In(w, () => Dm.str(SSshuttle.supply.mode)));
        Assert.Null(In(w, () => SSshuttle.supply.timer));
        w.Run(200);
        Assert.Equal(SHUTTLE_STRANDED, In(w, () => Dm.str(SSshuttle.supply.mode)));
        Assert.Equal("cargo_away", In(w, () => Dm.str(SSshuttle.supply.getDockedId())));
        Do(w, () => SSshuttle.clearTradeBlockade(pirates));
        Assert.Equal(SHUTTLE_DOCKED, In(w, () => Dm.str(SSshuttle.supply.mode)));
        Assert.Equal(0, In(w, () => SSshuttle.trade_blockade.len));
    }

    [MetaServerFact]
    public void The_dead_hear_who_recalled_the_emergency_shuttle()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 17002, TimeoutSteps = 40000 },
            MapJoinTests.MapConfig("metastation", MetaServer.Folder(), noInterest: true), strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        RealHeadlessWorld.Player bob = w.Join("Bob");
        var bobMob = (mob_living_carbon_human)w.MobOf(bob);
        var chat = new List<string>();
        alice.Client.ServerTextReceived += t => chat.Add(t.Html);
        Do(w, () => ((mob_living)w.MobOf(alice)).ghostize(Dm.TRUE));
        w.Run(10);

        Do(w, () => SSshuttle.emergency.request(null));
        w.Run(10);
        Assert.Equal(SHUTTLE_CALL, In(w, () => Dm.str(SSshuttle.emergency.mode)));
        Assert.True(In(w, () => Dm.truthy(Waiting.NoSleep(SSshuttle.cancel_evac(bobMob)))), "Bob may recall the shuttle");
        w.Run(10);
        Assert.Equal(SHUTTLE_RECALL, In(w, () => Dm.str(SSshuttle.emergency.mode)));
        string area = In(w, () => Dm.str(get_area_name(bobMob, Dm.TRUE)));
        Assert.True(chat.Any(c => c.Contains("has recalled the shuttle from", StringComparison.Ordinal) && c.Contains(area, StringComparison.Ordinal)),
            string.Join("\n", chat));
    }
}
