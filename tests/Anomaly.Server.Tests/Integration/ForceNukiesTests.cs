using Anomaly.Core.DmShim;
using Anomaly.Core.Tg;
using Anomaly.Net;

namespace Anomaly.Server.Tests.Integration;

/// <summary>DV704: <c>forcenukies</c> writes the flag file Dynamic reads at roundstart; the reboot carries it to the next world; <c>off</c> deletes it.</summary>
public class ForceNukiesTests
{
    [Fact]
    public void ForceNukiesFlagSurvivesTheRebootAndOffClearsIt()
    {
        var config = new ServerConfig { Seed = 7, RoomWidth = 24, RoomHeight = 24, Console = false, StatusEveryTicks = 100000, MoveSpeedScale = 1f, DevCommands = true };
        using var w = new RealHeadlessWorld(new LoopbackOptions { Seed = 7, TimeoutSteps = 4000 }, config, strict: false);
        RealHeadlessWorld.Player alice = w.Join("Alice");
        w.Run(10);

        alice.Session.DevCommand("forcenukies");
        w.Run(4);
        Assert.True(Flag(w));

        alice.Session.DevCommand("reboot now");
        for (int i = 0; i < 2000 && !(w.Host.Restarts == 1 && !w.Host.BuildingNextWorld); i++)
            w.Run(1);
        Assert.Equal(1, w.Host.Restarts);
        Assert.True(Flag(w), w.Out + "\n" + w.Err);

        // the waiting session joins the new world before it takes commands
        for (int i = 0; i < 200 && w.Host.WaitingSessions.Count > 0; i++)
            w.Run(1);
        w.Run(10);
        alice.Session.DevCommand("forcenukies off");
        w.Run(4);
        Assert.False(Flag(w));
    }

    private static bool Flag(RealHeadlessWorld w)
    {
        using (w.Host.World.Enter())
            return DmWorldState.Of(w.Host.World).Files.ReadText(datum_controller_subsystem_dynamic.FORCED_NUKIES_FILE) != null;
    }
}
