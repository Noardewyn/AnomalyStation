using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>A stand-in for the billboard: <see cref="Shown"/> is what the board draws (null: its own picture).</summary>
internal sealed class FocusTestBoard
{
    public object Shown;
}

/// <summary>
/// ui-overhaul.md section 20 (package 6a): which board the anatomical focus paints and which it restores, frame by frame (<see cref="FocusPaint{TBoard,TPicture}"/>).
/// The boards are <see cref="FocusTestBoard"/>s and the pictures are strings; each step is applied to the boards the way the scene applies it.
/// </summary>
public class FocusPaintTests
{
    private static void Apply(FocusStep<FocusTestBoard> step, FocusPaint<FocusTestBoard, string> focus)
    {
        if (step.Restore != null)
            step.Restore.Shown = null;
        if (step.Paint != null)
            step.Paint.Shown = focus.Picture + " " + focus.Hovered;
    }

    [Fact]
    public void HoldingOverOneMobPaintsItsBoardAndNoOther()
    {
        var a = new FocusTestBoard();
        var b = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        FocusStep<FocusTestBoard> step = focus.ShowZones(a, "pa", AimZone.Head);
        Apply(step, focus);
        Assert.Null(step.Restore);
        Assert.Same(a, step.Paint);
        Assert.True(step.Moved);
        Assert.Equal("pa Head", a.Shown);
        Assert.Null(b.Shown);
    }

    [Fact]
    public void MovingTheHoverOnTheSameBoardRepaintsItWithoutRestoringIt()
    {
        var a = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        Apply(focus.ShowZones(a, "pa", AimZone.Head), focus);
        FocusStep<FocusTestBoard> step = focus.ShowZones(a, "pa", AimZone.Chest);
        Apply(step, focus);
        Assert.Null(step.Restore);
        Assert.Same(a, step.Paint);
        Assert.False(step.Moved);
        Assert.Equal("pa Chest", a.Shown);
    }

    [Fact]
    public void AFrameWithNothingNewDoesNothing()
    {
        var a = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        Apply(focus.ShowZones(a, "pa", AimZone.Head), focus);
        FocusStep<FocusTestBoard> step = focus.ShowZones(a, "pa", AimZone.Head);
        Assert.Equal(new FocusStep<FocusTestBoard>(null, null, false), step);
        Assert.Equal("pa Head", a.Shown);
    }

    [Fact]
    public void SwitchingFromAToBWithoutLettingGoRestoresAAndPaintsB()
    {
        // the stale paint: A's zones must go when the crosshair moves on to B while the key is still held
        var a = new FocusTestBoard();
        var b = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        Apply(focus.ShowZones(a, "pa", AimZone.Head), focus);
        FocusStep<FocusTestBoard> step = focus.ShowZones(b, "pb", AimZone.Head);
        Assert.Same(a, step.Restore);
        Assert.Same(b, step.Paint);
        Assert.True(step.Moved);
        Apply(step, focus);
        Assert.Null(a.Shown);
        Assert.Equal("pb Head", b.Shown);
        Assert.Same(b, focus.Board);
    }

    [Fact]
    public void SwitchingFromAToBAndThenLettingGoRestoresBothBoards()
    {
        var a = new FocusTestBoard();
        var b = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        Apply(focus.ShowZones(a, "pa", AimZone.Head), focus);
        Apply(focus.ShowZones(b, "pb", AimZone.Head), focus);
        FocusStep<FocusTestBoard> release = focus.Clear();
        Apply(release, focus);
        Assert.Same(b, release.Restore);
        Assert.Null(release.Paint);
        Assert.Null(a.Shown);
        Assert.Null(b.Shown);
        Assert.Null(focus.Board);
        Assert.Equal(AimZone.None, focus.Hovered);
    }

    [Fact]
    public void TheSameBoardWithANewPictureIsRestoredBeforeItIsPainted()
    {
        var a = new FocusTestBoard();
        var focus = new FocusPaint<FocusTestBoard, string>();
        Apply(focus.ShowZones(a, "pa", AimZone.Head), focus);
        FocusStep<FocusTestBoard> step = focus.ShowZones(a, "pa2", AimZone.Head);
        Assert.Same(a, step.Restore);
        Assert.Same(a, step.Paint);
        Assert.True(step.Moved);
        Apply(step, focus);
        Assert.Equal("pa2 Head", a.Shown);
    }

    [Fact]
    public void LettingGoWithNothingFocusedDoesNothing()
    {
        var focus = new FocusPaint<FocusTestBoard, string>();
        Assert.Equal(new FocusStep<FocusTestBoard>(null, null, false), focus.Clear());
        Assert.Null(focus.Board);
    }

    [Fact]
    public void AtMostTheFocusedBoardIsPaintedAtAnyFrame()
    {
        // a fixed run of frames over three boards: a null board is letting go; after each frame only the focused board may show zones
        var boards = new[] { new FocusTestBoard(), new FocusTestBoard(), new FocusTestBoard() };
        var focus = new FocusPaint<FocusTestBoard, string>();
        (int Board, AimZone Hover)?[] frames =
        {
            (0, AimZone.Head), (0, AimZone.Chest), (1, AimZone.Head), (2, AimZone.Head), (2, AimZone.Head), null,
            (1, AimZone.Eyes), (0, AimZone.Head), (0, AimZone.Head), null, null, (2, AimZone.Groin), (1, AimZone.Head), (2, AimZone.Head),
        };
        foreach ((int Board, AimZone Hover)? frame in frames)
        {
            FocusStep<FocusTestBoard> step = frame is { } f ? focus.ShowZones(boards[f.Board], "p" + f.Board, f.Hover) : focus.Clear();
            Apply(step, focus);
            for (int i = 0; i < boards.Length; i++)
            {
                bool focused = focus.Board != null && ReferenceEquals(boards[i], focus.Board);
                Assert.Equal(focused, boards[i].Shown != null);
            }
        }
    }
}
