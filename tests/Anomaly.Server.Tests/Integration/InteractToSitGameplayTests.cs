using Anomaly.Client.Shared;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// DV724 through a real server: a click on a free chair with the switch on sends what the interact key sends, the wheel's Buckle (tg's drag of
/// oneself onto the seat), and Alice sits in it with tg's checks; tg's own empty-hand click on the free chair, what the click sends with the switch
/// off, leaves her standing; her click on the chair she sits in is tg's, which gets her up.
/// </summary>
public class InteractToSitGameplayTests
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static ClickTarget Entity(long id) => new(TargetKind.Entity, id, 0, 0, 0, 16, 16);

    [Fact]
    public void A_click_on_a_free_chair_sits_Alice_in_it_and_tgs_click_does_not()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7240, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(2 * Second);
        int runtimes = w.World.RuntimeErrorCount;
        var me = (mob_living_carbon_human)w.MobOf(alice);
        var chair = In(w, () => Dm.@new<obj_structure_chair>(me.loc));
        w.Run(Second / 2);

        // the switch off: tg's empty-hand click on the free chair does nothing
        Assert.True(alice.Session.Click(Entity(chair.dm_id), ClickButton.Left, ClickModifiers.None, null));
        w.Run(Second);
        Assert.Null(In(w, () => me.buckled));

        // the switch on: the client sends the Buckle (InteractToSit.ClickSits), tg's drag of herself onto it
        Assert.True(alice.Session.Drop(new DragRelease(Entity(me.dm_id), Entity(chair.dm_id), ClickButton.Left, ClickModifiers.None, 255)));
        w.Run(2 * Second);
        Assert.Same(chair, In(w, () => me.buckled));

        // her click on the chair she sits in is tg's, which unbuckles her (the client never sits on an occupied seat's click)
        Assert.True(alice.Session.Click(Entity(chair.dm_id), ClickButton.Left, ClickModifiers.None, null));
        w.Run(2 * Second);
        Assert.Null(In(w, () => me.buckled));
        Assert.Equal(runtimes, w.World.RuntimeErrorCount);
    }
}
