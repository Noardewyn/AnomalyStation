using Anomaly.Client.Render;
using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Maptext;
using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The maptext a client draws on things through the real server: a ticket's number (ticketmachine.dm:256) on the ticket lying in the world
/// and in the hand slot, and a written signboard's text (_signboard.dm:173-200), a private image over the board that only the hovering
/// player is given, gone when the pointer leaves it.
/// </summary>
public class WorldMaptextGameplayTests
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

    private static turf Beside(mob me) => Dm.each(range(1, me)).OfType<turf>()
        .Where(t => t is turf_open && !Dm.truthy(t.density) && t != me.loc && !Dm.each_cast<atom>(t.contents).Any(a => Dm.truthy(a.density)))
        .First();

    private static string Texts(ReplicaWorld replica, TableRef look)
        => string.Join(" | ", new MaptextCollector().Collect(new ReplicaTables(replica), look, rootOffset: false).Select(i => i.Text));

    [Fact]
    public void A_tickets_number_shows_on_the_ticket_and_in_the_hand()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19163, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Queuer");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        w.Run(10);
        var ticket = In(w, () => Dm.@new<obj_item_ticket_machine_ticket>(Beside(me), 7f));
        w.Run(Second);

        Assert.True(replica.TryGet(ticket.dm_id, out ReplicaEntity seen));
        Assert.Contains("7", Texts(replica, seen.State.Appearance));

        Do(w, () => Assert.True(Dm.truthy(Waiting.NoSleep(me.put_in_active_hand(ticket)))));
        w.Run(Second);
        HeldHandsView hands = HeldHands.Find(replica);
        TableRef held = hands.Left.IsNone ? hands.Right : hands.Left;
        Assert.False(held.IsNone, "the ticket in the hand slot");
        Assert.Contains("7", Texts(replica, held));
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    [Fact]
    public void A_signboards_text_shows_over_it_for_the_hovering_player()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19164, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Reader");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        w.Run(10);
        var sign = In(w, () =>
        {
            var made = Dm.@new<obj_structure_signboard>(Beside(me));
            Waiting.NoSleep(made.set_text("OPEN BAR", 1f));
            return made;
        });
        w.Run(Second);

        bool Shown() => replica.Images.Values.Any(i => i.AttachedTo == sign.dm_id && Texts(replica, i.Appearance).Contains("OPEN BAR"));
        Assert.False(Shown(), "no text before the hover");
        var target = new ClickTarget(TargetKind.Entity, sign.dm_id, 0, 0, 0, 16, 16);
        p.Session.Hover(target, w.Now);
        w.Run(Second);
        Assert.True(Shown(), "the text over the board: " + string.Join(", ", replica.Images.Values.Select(i => i.AttachedTo + ":" + Texts(replica, i.Appearance))));

        p.Session.Hover(ClickTarget.None, w.Now);
        w.Run(Second);
        Assert.False(Shown(), "gone when the pointer leaves the board");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }

    /// <summary>
    /// A holographic sign written while the player already looks at it: tg adds the text image only in MouseEntered (_signboard.dm:173),
    /// and the client sends the hover of a thing it keeps looking at again every half second (PlaySession.RepeatHoverInterval), so the
    /// new text shows over the board without the player looking away and back.
    /// </summary>
    [Fact]
    public void A_sign_written_while_hovered_shows_its_text()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19179, TimeoutSteps = 9000 });
        RealHeadlessWorld.Player p = w.Join("Writer");
        var me = (mob_living_carbon_human)w.MobOf(p);
        ReplicaWorld replica = p.Session.Replica;
        w.Run(10);
        var sign = In(w, () => Dm.@new<obj_structure_signboard_holosign>(Beside(me)));
        w.Run(Second);
        bool Shown() => replica.Images.Values.Any(i => i.AttachedTo == sign.dm_id && Texts(replica, i.Appearance).Contains("OPEN BAR"));
        var target = new ClickTarget(TargetKind.Entity, sign.dm_id, 0, 0, 0, 16, 16);
        p.Session.Hover(target, w.Now);
        w.Run(Second);
        Assert.False(Shown(), "a blank sign shows no text");

        Do(w, () => Waiting.NoSleep(sign.set_text("OPEN BAR")));
        for (int i = 0; i < 4; i++)
        {
            w.Run(Second / 4);
            p.Session.Hover(target, w.Now); // the client's per-frame hover of what the crosshair stays on
        }
        w.Run(Second);
        Assert.True(Shown(), "the new text over the board for the player still looking at it");
        Assert.Equal(0, w.World.RuntimeErrorCount);
    }
}
