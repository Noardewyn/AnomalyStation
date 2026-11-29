using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// DV697: one press of the move-pulled key carries the pulled thing to the tile next to the player nearest the crosshair, repeating tg's one-step
/// turf click (<c>Move_Pulled</c>) at tg's pace until it stands there or something stops it.
/// </summary>
public class MovePulledCarryTests
{
    private const long Crate = 42;
    private static readonly (int X, int Y, int Z) Player = (10, 10, 1);

    // a crate pulled at the player's south-west corner, carried along the south side to the south-east corner: two steps east, as tg's
    // Move_Pulled steps straight toward the target (get_dir), never across the player's own tile
    private static MovePulledCarry Started(out bool first)
    {
        var carry = new MovePulledCarry();
        first = carry.Start(0, Crate, (9, 9, 1), Player, (11, 9, 1));
        return carry;
    }

    [Theory]
    [InlineData(13, 10, 11, 10)] // east, far: the tile east of the player
    [InlineData(10, 5, 10, 9)] // south, far
    [InlineData(15, 16, 11, 11)] // far on a diagonal: the diagonal tile
    [InlineData(15, 11, 11, 11)] // far, a tile off east: the diagonal is nearer it by tile centres (4, 0) than east (4, 1)
    [InlineData(9, 11, 9, 11)] // already next to the player: that tile
    [InlineData(10, 10, 10, 10)] // the player's own tile: tg's click there
    public void TargetIsTheTileAroundThePlayerNearestTheCursor(int cx, int cy, int tx, int ty)
        => Assert.Equal((tx, ty, 1), MovePulledCarry.TargetOf(Player, (cx, cy, 1)));

    [Fact]
    public void NoTargetOnAnotherLevel() => Assert.Null(MovePulledCarry.TargetOf(Player, (11, 10, 2)));

    [Fact]
    public void CarriesStepByStepUntilThePulledThingStandsOnTheTarget()
    {
        MovePulledCarry carry = Started(out bool first);
        Assert.True(first); // the first step goes on the press
        Assert.True(carry.Active);
        Assert.False(carry.Update(0.05, Crate, (9, 9, 1), Player, true)); // not shown yet: no second click
        Assert.False(carry.Update(0.10, Crate, (10, 9, 1), Player, true)); // shown, but within tg's click delay
        Assert.True(carry.Update(0.16, Crate, (10, 9, 1), Player, true)); // the second step
        Assert.False(carry.Update(0.20, Crate, (10, 9, 1), Player, true)); // waits for it
        Assert.False(carry.Update(0.30, Crate, (11, 9, 1), Player, true)); // it stands on the target: done
        Assert.False(carry.Active);
        Assert.False(carry.Update(0.50, Crate, (11, 9, 1), Player, true));
    }

    [Fact]
    public void NothingToCarryWhenAlreadyThereOrNothingPulled()
    {
        var carry = new MovePulledCarry();
        Assert.False(carry.Start(0, Crate, (10, 11, 1), Player, (10, 11, 1)));
        Assert.False(carry.Active);
        Assert.False(carry.Start(0, 0, (10, 9, 1), Player, (10, 11, 1)));
        Assert.False(carry.Active);
    }

    [Fact]
    public void AStepThatDidNotMoveItStopsTheCarry()
    {
        MovePulledCarry carry = Started(out _);
        Assert.False(carry.Update(MovePulledCarry.StepWait - 0.01, Crate, (9, 9, 1), Player, true));
        Assert.True(carry.Active); // still waiting for the step
        Assert.False(carry.Update(MovePulledCarry.StepWait, Crate, (9, 9, 1), Player, true));
        Assert.False(carry.Active); // blocked
    }

    [Fact]
    public void StopsWhenThePullEndsOrChanges()
    {
        MovePulledCarry carry = Started(out _);
        Assert.False(carry.Update(0.2, 0, (10, 9, 1), Player, true));
        Assert.False(carry.Active);
        carry = Started(out _);
        Assert.False(carry.Update(0.2, 7, (10, 9, 1), Player, true));
        Assert.False(carry.Active);
        carry = Started(out _);
        Assert.False(carry.Update(0.2, Crate, null, Player, true)); // the pulled thing left the replica
        Assert.False(carry.Active);
    }

    [Fact]
    public void StopsWhenTheActiveHandHoldsSomething()
    {
        MovePulledCarry carry = Started(out _);
        Assert.False(carry.Update(0.2, Crate, (10, 9, 1), Player, false));
        Assert.False(carry.Active);
    }

    [Fact]
    public void StopsWhenThePlayerMovesToAnotherTile()
    {
        MovePulledCarry carry = Started(out _);
        Assert.False(carry.Update(0.2, Crate, (10, 9, 1), (10, 11, 1), true));
        Assert.False(carry.Active);
    }

    [Fact]
    public void StopsOnAnotherClickOrTheKeyAgain()
    {
        MovePulledCarry carry = Started(out _);
        carry.Stop();
        Assert.False(carry.Active);
        Assert.False(carry.Update(0.2, Crate, (10, 9, 1), Player, true));
    }

    [Fact]
    public void StopsAfterTheTimeout()
    {
        var carry = new MovePulledCarry();
        Assert.True(carry.Start(0, Crate, (9, 9, 1), Player, (11, 11, 1)));
        // a thing that keeps moving without reaching the tile (sliding around something) is still let go after the timeout
        (int, int, int)[] tiles = { (10, 9, 1), (11, 9, 1), (10, 9, 1), (11, 9, 1) };
        double now = 0;
        int i = 0;
        while (now < MovePulledCarry.Timeout - 0.1)
        {
            now += 0.1;
            carry.Update(now, Crate, tiles[i++ % tiles.Length], Player, true);
            Assert.True(carry.Active);
        }
        Assert.False(carry.Update(MovePulledCarry.Timeout, Crate, tiles[i % tiles.Length], Player, true));
        Assert.False(carry.Active);
    }
}
