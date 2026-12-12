using Anomaly.Core.DmShim;
using Anomaly.Core.Kernel;
using Anomaly.Core.Tg;
using Anomaly.Net;
using Anomaly.Protocol;
using Anomaly.Server.Tests.M3Maps.R4;
using Xunit.Abstractions;
using MinimapInputKind = Anomaly.Protocol.MinimapInputKind;
using static Anomaly.Core.Tg.GlobalProcs;

namespace Anomaly.Server.Tests.Integration;

/// <summary>
/// tg's minimap display as the client's window (protocol version 113) through the real server: the operatives' leader opens it with the
/// implant's minimap action, picks the red pen and draws a stroke with the window's mouse, the window shows the stroke, and its close
/// button closes the display; another player is sent no display.
/// </summary>
public class MinimapDisplayGameplayTests(ITestOutputHelper output)
{
    private static T In<T>(RealHeadlessWorld w, Func<T> f)
    {
        using (w.World.Enter())
            return f();
    }

    [Fact]
    public void The_leader_opens_the_minimap_draws_on_it_and_closes_it()
    {
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 19230, TimeoutSteps = 4000 }, MapJoinTests.MapConfig("p2load", MapJoinTests.FixtureMaps()), strict: false);
        RealHeadlessWorld.Player leader = w.Join("Leader"), crew = w.Join("Crewman");
        w.Run(20);
        mob_living mob = w.MobOf(leader);
        int errors = w.World.RuntimeErrorCount;
        datum_action_minimap action = In(w, () =>
        {
            var imp = Dm.@new<obj_item_implant_tacmap_nuclear_leader>(mob.loc);
            Assert.True(Dm.truthy(Waiting.NoSleep(imp.implant(mob, mob, 1f))));
            return Dm.locate<datum_action_minimap>(imp.actions);
        });
        w.Run(10);
        Assert.Null(leader.Client.MinimapDisplay);
        In(w, () => Waiting.Detach(action.Trigger(mob)));
        w.Run(20);

        MinimapDisplayMessage display = leader.Client.MinimapDisplay;
        Assert.NotNull(display);
        output.WriteLine($"z {display.Z} floor {display.Floor} {display.Width}x{display.Height} blips {display.Blips.Count}");
        Assert.Equal(In(w, () => (int)get_turf(mob).z), display.Z);
        Assert.True(display.CanDraw);
        Assert.NotNull(leader.Client.MinimapOf(display.Z)); // the level's picture the window draws under the display
        Assert.Null(crew.Client.MinimapDisplay);

        int midX = display.Width / 2, midY = display.Height / 2;
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Tool, 0, 0, false));
        w.Run(4);
        Assert.Equal(1, leader.Client.MinimapDisplay.ActiveTool);
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Press, midX, midY, false));
        w.Run(2);
        for (int x = midX + 1; x <= midX + 8; x++)
        {
            leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Drag, x, midY, false));
            w.Run(1);
        }
        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Release, midX + 8, midY, false));
        w.Run(6);

        display = leader.Client.MinimapDisplay;
        Assert.Equal(0xFF0000FFu, Assert.Single(display.Colours));
        Assert.Contains(display.DrawingRuns, run => run.TypeIndex == 1);

        leader.Client.SendMinimapInput(new MinimapInputMessage(MinimapInputKind.Close, 0, 0, false));
        w.Run(10);
        Assert.Null(leader.Client.MinimapDisplay);
        Assert.Equal(errors, w.World.RuntimeErrorCount);
    }
}
