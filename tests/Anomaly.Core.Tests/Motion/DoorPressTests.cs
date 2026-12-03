using Anomaly.Core.Motion;
using static Anomaly.Core.Tests.Motion.MotionTest;

namespace Anomaly.Core.Tests.Motion;

/// <summary>
/// DV915: a capsule walking at an angle into a closed door (<see cref="ICollisionView.DoorAt"/>) is held in front of it, drawn to the
/// doorway's middle, and walks in once it opens; against a wall the same walk still slides along it.
/// </summary>
public class DoorPressTests
{
    private static GridView Corridor(bool door)
    {
        var view = new GridView();
        for (int x = 1; x <= 20; x++)
            if (x != 5)
                view.Solid(x, 8);
        return door ? view.Door(5, 8) : view.Solid(5, 8);
    }

    [Fact]
    public void AnAngledWalkIntoAClosedDoorWaitsAtItAndEntersWhenItOpens()
    {
        GridView view = Corridor(door: true);
        MotionState s = MotionState.AtTile(4, 6, 1); // reaches the door's face in its column
        for (int i = 0; i < 40; i++)
            Step(ref s, Frame(70, 110), Run, view); // about 30 degrees east of north
        Assert.Equal(5, s.TileX);
        Assert.Equal(7, s.TileY);
        Assert.Equal(5 * MotionMath.SubunitsPerTile, s.X); // in the doorway's middle

        view.Open(5, 8);
        for (int i = 0; i < 10; i++)
            Step(ref s, Frame(70, 110), Run, view);
        Assert.True(s.TileY >= 8);
    }

    [Fact]
    public void TheSameWalkSlidesAlongAWall()
    {
        GridView view = Corridor(door: false);
        MotionState s = MotionState.AtTile(4, 6, 1); // reaches the door's face in its column
        for (int i = 0; i < 40; i++)
            Step(ref s, Frame(70, 110), Run, view);
        Assert.True(s.TileX > 6);
        Assert.Equal(7, s.TileY);
    }
}
