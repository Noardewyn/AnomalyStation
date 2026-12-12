using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// Protocol version 113: the minimap window's layout (tg's minimap display): the display pixel under a point, an element's place, the fit,
/// tg's hover text and the drawing's picture; and the stat panel's first place clear of the minimap at the join.
/// </summary>
public class MinimapWindowLayoutTests
{
    // a 3 x 2 level from (10, 20): medbay on the left column, the rest a hallway
    private static MinimapLayout Level()
    {
        var m = new MinimapMessage { Z = 1, MinX = 10, MinY = 20, Width = 3, Height = 2 };
        m.Colours.Add(0x5B97BCFF);
        m.AreaNames.Add("Medbay");
        m.AreaCodes.Add("MED");
        m.AreaNames.Add("Hallway");
        m.AreaCodes.Add("");
        foreach (int a in new[] { 1, 2, 2, 1, 2, 2 })
        {
            m.PixelRuns.Add(new TurfRun(1, a == 1 ? 1 : 0));
            m.AreaRuns.Add(new TurfRun(1, a));
        }
        return new MinimapLayout(m);
    }

    private static MinimapDisplayMessage Display()
    {
        var d = new MinimapDisplayMessage { Open = true, Z = 1, Floor = 2, Width = 6, Height = 4 };
        d.Blips.Add(new MinimapDisplayBlip(0, 0, 12, 21, "i", "s", false, "Operative", 1));
        d.Colours.Add(0xFF0000FF);
        d.DrawingRuns.Add(new TurfRun(1, 1)); // the lower left pixel red
        d.DrawingRuns.Add(new TurfRun(23, 0));
        return d;
    }

    [Fact]
    public void APointIsADisplayPixelFromTheLowerLeft()
    {
        Assert.Equal((1, 4), MinimapWindowLayout.PixelAt(0, 0, 3, 4)); // the top left
        Assert.Equal((2, 1), MinimapWindowLayout.PixelAt(3.5f, 11.9f, 3, 4));
        Assert.Equal((5, 3), MinimapWindowLayout.TopLeftOf(5, 0, 1, 4)); // a pixel tall element on the bottom row
        Assert.Equal(3f, MinimapWindowLayout.Fit(Display(), 20, 13));
        Assert.Equal(0.5f, MinimapWindowLayout.Fit(Display(), 3, 10));
    }

    [Fact]
    public void TheHoverTextIsANearBlipsNameElseTheArea()
    {
        MinimapLayout level = Level();
        MinimapDisplayMessage d = Display();
        Assert.Equal("Medbay", MinimapWindowLayout.HoverText(d, level, 1, 1)); // tile (10, 20), the blip two tiles off
        Assert.Equal("Operative", MinimapWindowLayout.HoverText(d, level, 3, 2)); // tile (11, 20), a tile from the blip
        Assert.Equal("Operative", MinimapWindowLayout.HoverText(d, level, 6, 4)); // the blip's own tile
        Assert.Equal(string.Empty, MinimapWindowLayout.HoverText(d, null, 1, 1));
        Assert.Equal("Floor\n2", MinimapWindowLayout.FloorText(d));
    }

    [Fact]
    public void TheDrawingIsAPictureTopRowFirst()
    {
        byte[] rgba = MinimapWindowLayout.DrawingRgba(Display());
        Assert.Equal(6 * 4 * 4, rgba.Length);
        int lowerLeft = 3 * 6 * 4;
        Assert.Equal(new byte[] { 0xFF, 0, 0, 0xFF }, rgba[lowerLeft..(lowerLeft + 4)]);
        Assert.Equal(2, rgba.Count(b => b != 0)); // red's red and alpha bytes
        Assert.Null(MinimapWindowLayout.DrawingRgba(new MinimapDisplayMessage()));
        Assert.Equal(7, MinimapWindowLayout.Tools.Select(t => t.Slot).Distinct().Count());
    }

    [Fact]
    public void AStrokeRunsFromThePressToTheReleaseAndAStillPressIsAClick()
    {
        var pointer = new MinimapWindowLayout.Pointer();
        var sent = new List<MinimapInputMessage>();
        sent.AddRange(pointer.Press(10, 5));
        sent.AddRange(pointer.Move(10, 5)); // no new pixel: nothing
        sent.AddRange(pointer.Move(30, 6)); // the engine's motions may skip pixels
        sent.AddRange(pointer.Release(50, 7)); // the release where no motion reached
        Assert.Equal(new[]
        {
            new MinimapInputMessage(MinimapInputKind.Press, 10, 5, false),
            new MinimapInputMessage(MinimapInputKind.Drag, 10, 5, false), // tg's first drag marks the line's start
            new MinimapInputMessage(MinimapInputKind.Drag, 30, 6, false),
            new MinimapInputMessage(MinimapInputKind.Drag, 50, 7, false),
            new MinimapInputMessage(MinimapInputKind.Release, 50, 7, false),
        }, sent);
        Assert.False(pointer.Pressed);
        Assert.Empty(pointer.Move(60, 7));

        Assert.Equal(new[]
        {
            new MinimapInputMessage(MinimapInputKind.Press, 4, 4, false),
            new MinimapInputMessage(MinimapInputKind.Drag, 4, 4, false),
            new MinimapInputMessage(MinimapInputKind.Release, 4, 4, false),
            new MinimapInputMessage(MinimapInputKind.Click, 4, 4, false),
        }, pointer.Press(4, 4).Concat(pointer.Release(4, 4)).ToList());
    }

    [Fact]
    public void TheStatPanelOpensUnderTheMinimapOrBesideIt()
    {
        var minimap = new HudRect(16, 90, 200, 200);
        HudRect under = HudFrame.StatPanelPlace(minimap, 1920, 1080, 340, 420, 8);
        Assert.Equal(new HudRect(16, 298, 340, 420), under);
        HudRect beside = HudFrame.StatPanelPlace(new HudRect(16, 90, 400, 400), 1280, 720, 340, 420, 8);
        Assert.Equal(424, beside.Left);
        Assert.Equal(90, beside.Top);
        Assert.True(beside.Bottom <= 720);
        Assert.True(under.Top >= minimap.Bottom);
        Assert.True(beside.Left >= 16 + 400); // clear of the larger minimap it stands beside
    }
}
