using Anomaly.Client.Shared;
using Anomaly.Client.Shared.Icons;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// The riding minigame's arrows on the first-person HUD (DV899): each arrow drawn in the column and pointing the way of the movement key
/// that moves the mount its way, by the view's nearest quarter turn; the hearts and anything else untouched; and the places the server
/// gives the minigame's two rows land right of and below the screen's middle.
/// </summary>
public class RidingMinigameHudTests
{
    private const double Quarter = Math.PI / 2;

    [Fact]
    public void Facing_north_every_arrow_stays_as_tg_draws_it()
    {
        foreach (string state in new[] { "north_arrow", "west_arrow", "south_arrow", "east_arrow" })
        {
            RidingArrowTurn turn = RidingMinigameHud.TurnOf(state, ByondDir.South, 0, 16, -20);
            Assert.True(turn.IsArrow);
            Assert.Equal(0, turn.ShiftPixels);
            Assert.Equal(0f, turn.Rotation);
        }
        RidingArrowTurn blank = RidingMinigameHud.TurnOf("blank_arrow", ByondDir.West, 0, 16, 20);
        Assert.Equal((ByondDir.West, 0, 32, 36), (blank.WorldDir, blank.ShiftPixels, blank.CentreX, blank.CentreY));
    }

    [Fact]
    public void Facing_east_the_north_arrow_points_left_in_the_left_column()
    {
        // facing east, north is on the left: the strafe-left key moves the mount north
        RidingArrowTurn north = RidingMinigameHud.TurnOf("north_arrow", ByondDir.South, Quarter, 0, -50);
        Assert.Equal(ByondDir.North, north.WorldDir);
        Assert.Equal(16, north.ShiftPixels); // from tg's north column (0) to its west column (16)
        Assert.Equal((float)-Quarter, north.Rotation, 5); // an up arrow turned a quarter anticlockwise points left
        // east is ahead: the east arrow goes to the up column, pointing up
        RidingArrowTurn east = RidingMinigameHud.TurnOf("east_arrow", ByondDir.South, Quarter, 48, -50);
        Assert.Equal(-48, east.ShiftPixels);
        // the blank arrows trade columns the same way, so the strip still reads up, left, down, right
        int[] shifted = new[] { ByondDir.North, ByondDir.West, ByondDir.South, ByondDir.East }
            .Select((d, i) => i * 16 + RidingMinigameHud.TurnOf("blank_arrow", d, Quarter, i * 16, 20).ShiftPixels).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 0, 16, 32, 48 }, shifted);
    }

    [Fact]
    public void Facing_south_or_west_the_arrows_turn_by_the_nearest_quarter()
    {
        RidingArrowTurn south = RidingMinigameHud.TurnOf("north_arrow", ByondDir.South, 2 * Quarter, 0, 0);
        Assert.Equal(32, south.ShiftPixels); // north is behind: the back key, tg's south column
        RidingArrowTurn west = RidingMinigameHud.TurnOf("north_arrow", ByondDir.South, -Quarter, 0, 0);
        Assert.Equal(48, west.ShiftPixels); // facing west, north is on the right
        Assert.Equal(0, RidingMinigameHud.QuartersOf(0.7)); // under half a quarter off north still reads north
        Assert.Equal(1, RidingMinigameHud.QuartersOf(0.9));
        Assert.Equal(3, RidingMinigameHud.QuartersOf(-Quarter));
        Assert.Equal(0, RidingMinigameHud.QuartersOf(4 * Quarter));
        Assert.Equal(ByondDir.West, RidingMinigameHud.Turned(ByondDir.North, 1));
        Assert.Equal(ByondDir.North, RidingMinigameHud.Turned(ByondDir.North, 4));
    }

    [Fact]
    public void Hearts_and_other_states_are_not_arrows()
    {
        Assert.False(RidingMinigameHud.TurnOf("full_heart", ByondDir.South, Quarter, 0, 0).IsArrow);
        Assert.False(RidingMinigameHud.TurnOf(null, ByondDir.South, Quarter, 0, 0).IsArrow);
        // a flick of a blank arrow keeps its column's direction
        Assert.Equal(ByondDir.East, RidingMinigameHud.TurnOf("blank_arrow_win", ByondDir.East, 0, 48, 20).WorldDir);
    }

    [Fact]
    public void The_minigame_rows_sit_right_of_and_below_the_screen_middle()
    {
        var metrics = new HudMetrics(1600, 900, 2f);
        Assert.True(ScreenLoc.TryParse("CENTER+1,CENTER", out ScreenLocSpec arrows));
        Assert.True(ScreenLoc.TryParse("CENTER,CENTER-1", out ScreenLocSpec hearts));
        HudRect a = ScreenLoc.Place(arrows, metrics, 32, 32, 0, 0, out _);
        HudRect h = ScreenLoc.Place(hearts, metrics, 32, 32, 0, 0, out _);
        Assert.True(a.Left > 800f, "the arrows' column starts right of the middle");
        Assert.True(h.Top > 450f, "the hearts' row is below the middle");
        Assert.True(h.Left < 800f && h.Left + h.Width > 800f, "the hearts' tile spans the middle");
    }
}
