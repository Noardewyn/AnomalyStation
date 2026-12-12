using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using MinimapInputKind = Anomaly.Protocol.MinimapInputKind;
using static Anomaly.Core.Tg.Builtins;
using static Anomaly.Core.Tg.Defines;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// The reconnaissance platform through the real server: the operatives' leader touches it, the hologram's startup plays and the station's
/// minimap opens as the leader's window with the pens; an operative who touches it gets the same map without them; the table's light pulses
/// on the clients (protocol version 114); the leader's stroke reaches the operative's window; the window's close button hides the map.
/// </summary>
public class MinimapTableGameplayTests(ITestOutputHelper output)
{
    private const int Second = 20;

    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    private static mob_living Implanted<T>(RealHeadlessWorld w, RealHeadlessWorld.Player who) where T : obj_item_implant_tacmap
    {
        mob_living mob = w.MobOf(who);
        In(w, () =>
        {
            var imp = Dm.@new<T>(mob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(imp.implant(mob, mob, 1f))));
            return imp;
        });
        return mob;
    }

    [Fact]
    public void The_leaders_drawing_at_the_table_reaches_the_operative_beside_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19237, TimeoutSteps = 6000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player leader = w.Join("Leader"), operative = w.Join("Operative");
        w.Run(Second);
        mob_living lead = Implanted<obj_item_implant_tacmap_nuclear_leader>(w, leader);
        mob_living op = Implanted<obj_item_implant_tacmap_nuclear>(w, operative);
        int errors = w.World.RuntimeErrorCount;
        obj_machinery_minimap_table table = In(w, () =>
        {
            turf at = get_turf(lead);
            if (!Dm.truthy(Dm.length(SSmapping.levels_by_trait(ZTRAIT_STATION))))
                SSmapping.z_trait_levels[ZTRAIT_STATION] = Dm.list(at.z); // a fixture map without the station's trait
            Waiting.NoSleep(op.forceMove(at));
            return Dm.@new<obj_machinery_minimap_table>(at);
        });
        w.Run(Second);
        Assert.True(In(w, () => table.minimap != null && Dm.truthy(table.is_operational)), "the table has no map or no power");

        In(w, () => Waiting.Detach(table.interact(lead)));
        w.Run(Second);
        Assert.Null(leader.Client.MinimapDisplay); // the hologram's startup first
        w.Run(5 * Second);
        MinimapDisplayMessage display = leader.Client.MinimapDisplay;
        Assert.NotNull(display);
        Assert.True(display.CanDraw);
        In(w, () => Waiting.Detach(table.interact(op)));
        w.Run(Second / 2);
        Assert.NotNull(operative.Client.MinimapDisplay);
        Assert.False(operative.Client.MinimapDisplay.CanDraw);

        ReplicaEntity seen = operative.Session.Replica.Entities.FirstOrDefault(e => e.Id == table.dm_id);
        Assert.NotNull(seen);
        output.WriteLine($"the table's light: {seen.Light}");
        Assert.True(seen.Light.Pulse, "the projecting table's light does not pulse on the client");

        int midX = display.Width / 2, midY = display.Height / 2;
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Tool, 2, 0, false)); // the purple pen
        w.Run(4);
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Press, midX, midY, false));
        w.Run(2);
        for (int x = midX; x <= midX + 8; x++)
        {
            leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Drag, x, midY, false));
            w.Run(1);
        }
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Release, midX + 8, midY, false));
        w.Run(6);
        MinimapDisplayMessage theirs = operative.Client.MinimapDisplay;
        Assert.Single(theirs.Colours);
        Assert.Contains(theirs.DrawingRuns, run => run.TypeIndex == 1);
        Assert.Equal(leader.Client.MinimapDisplay.Colours, theirs.Colours);

        operative.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Close, 0, 0, false));
        w.Run(10);
        Assert.Null(operative.Client.MinimapDisplay);
        Assert.NotNull(leader.Client.MinimapDisplay);
        Assert.Equal(errors, w.World.RuntimeErrorCount);
    }
}
