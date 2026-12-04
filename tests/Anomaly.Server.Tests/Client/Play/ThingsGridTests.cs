using Anomaly.Client.Shared;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md 18, "Things here": the grid panel beside the crosshair (Shared/Play/ThingsGrid): where it is at the mockup's 720 lines, that it stays
/// on the screen and clear of the crosshair at 720, 1080, 1440 and 2160 lines and the size option at 50, 100 and 200 %, its hit test, scroll clamp and number keys, the
/// cap of 64, the reach that keeps it open, and the Nearby panel's rows.
/// </summary>
public class ThingsGridTests
{
    private static readonly (float W, float H)[] Screens = { (1280f, 720f), (1920f, 1080f), (2560f, 1440f), (3840f, 2160f) };

    private static readonly float[] Sizes = { 0.5f, 1f, 2f }; // the wheels' size option (PlayOptions.RadialScale), which sizes the grid too

    private static bool Inside(HudRect inner, HudRect outer) => inner.Left >= outer.Left - 0.01f && inner.Right <= outer.Right + 0.01f && inner.Top >= outer.Top - 0.01f && inner.Bottom <= outer.Bottom + 0.01f;

    private static bool Overlaps(HudRect a, HudRect b) => a.Left < b.Right - 0.01f && b.Left < a.Right - 0.01f && a.Top < b.Bottom - 0.01f && b.Top < a.Bottom - 0.01f;

    private static (float X, float Y) Middle(HudRect r) => (r.Left + r.Width / 2f, r.Top + r.Height / 2f);

    [Fact]
    public void AtTheMockupsSizeTwelveThingsAreThreeRowsOfFiveBesideTheCrosshair()
    {
        ThingsGridLayout l = ThingsGrid.Layout(12, 0, 1280f, 720f, 1f);
        // 270 wide (five cells of 46, 4 apart, 12 in from each side), 30 + 8 + 3 rows of 50 + 52 tall, 62 right of the middle, centred on its height
        Assert.Equal(new HudRect(702f, 240f, 270f, 240f), l.Panel);
        Assert.Equal(new HudRect(702f, 240f, 270f, 30f), l.Header);
        Assert.Equal(new HudRect(702f, 428f, 270f, 52f), l.Footer);
        Assert.Equal((3, 0, 0, 12), (l.Rows, l.Top, l.MaxTop, l.Count));
        Assert.Equal(new HudRect(714f, 278f, 46f, 46f), l.CellAt(0));
        Assert.Equal(new HudRect(814f, 328f, 46f, 46f), l.CellAt(7));
        Assert.Equal(default, l.Track); // every row shown: no scroll bar
        // four rows at most: twenty-one things scroll by a row, with a scroll bar in the right padding
        ThingsGridLayout many = ThingsGrid.Layout(21, 0, 1280f, 720f, 1f);
        Assert.Equal((4, 1), (many.Rows, many.MaxTop));
        Assert.Equal(30f + 8f + 4 * 50f + 52f, many.Panel.Height);
        Assert.True(many.Track.Height > 0f && many.Track.Left >= many.CellAt(4).Right && many.Track.Right <= many.Panel.Right);
        Assert.Equal(many.Track.Top, many.Thumb.Top);
        ThingsGridLayout scrolled = ThingsGrid.Layout(21, 1, 1280f, 720f, 1f);
        Assert.Equal(scrolled.Track.Bottom, scrolled.Thumb.Bottom, 0.01f);
    }

    [Fact]
    public void EverySizeKeepsThePanelOnTheScreenRightOfTheCrosshairWithNothingOverlapping()
    {
        int checkedLayouts = 0;
        foreach ((float w, float h) in Screens)
            foreach (float ui in Sizes)
                foreach (int count in new[] { 1, 2, 5, 6, 9, 12, 20, 21, 40, 64, 200 })
                    foreach (int top in new[] { 0, 1, 3, 99 })
                    {
                        ThingsGridLayout l = ThingsGrid.Layout(count, top, w, h, ui);
                        string at = $"{w}x{h} at {ui}, {count} things from row {top}";
                        float s = WheelSizes.For(w, h, ui).Scale;
                        Assert.Equal(s, l.Scale);
                        // on the screen; its left edge 62 right of the crosshair (the screen's middle), its middle on the crosshair's height
                        Assert.True(Inside(l.Panel, new HudRect(0f, 0f, w, h)), $"{at}: {l.Panel} off the screen");
                        Assert.Equal(w / 2f + 62f * s, l.Panel.Left, 0.01f);
                        Assert.Equal(h / 2f, l.Panel.Top + l.Panel.Height / 2f, 0.01f);
                        Assert.Equal(270f * s, l.Panel.Width, 0.01f);
                        // the header on top, the footer at the bottom, the cells between them, none over another, the scroll bar right of them
                        Assert.True(Inside(l.Header, l.Panel) && Inside(l.Footer, l.Panel) && !Overlaps(l.Header, l.Footer), at);
                        var cells = new List<HudRect>();
                        for (int v = 0; v < l.Rows * ThingsGrid.Columns; v++)
                        {
                            if (l.ItemAt(v) < 0)
                                continue;
                            HudRect cell = l.CellAt(v);
                            Assert.True(Inside(cell, l.Panel) && !Overlaps(cell, l.Header) && !Overlaps(cell, l.Footer), $"{at}: cell {v} at {cell}");
                            Assert.All(cells, other => Assert.False(Overlaps(cell, other), $"{at}: cell {v} over {other}"));
                            Assert.Equal(l.ItemAt(v), ThingsGrid.HitTest(l, Middle(cell).X, Middle(cell).Y));
                            cells.Add(cell);
                            if (l.Track.Height > 0f)
                                Assert.False(Overlaps(cell, l.Track), at);
                        }
                        Assert.Equal(Math.Min(Math.Min(count, ThingsGrid.MaxItems) - l.Top * 5, 20), cells.Count);
                        if (l.Track.Height > 0f)
                            Assert.True(Inside(l.Track, l.Panel) && Inside(l.Thumb, l.Track), at);
                        // the cells' size follows the screen: 46 at 720 lines and 100 %
                        Assert.Equal(46f * s, l.Cell, 0.01f);
                        checkedLayouts++;
                    }
        Assert.Equal(4 * 3 * 11 * 4, checkedLayouts);
    }

    [Fact]
    public void TheHitTestFindsTheItemUnderThePointerAndNothingInGapsEmptyPlacesOrOutside()
    {
        ThingsGridLayout l = ThingsGrid.Layout(12, 0, 1280f, 720f, 1f);
        Assert.Equal(0, ThingsGrid.HitTest(l, 714f, 278f)); // the first cell's top left pixel
        Assert.Equal(0, ThingsGrid.HitTest(l, 759.9f, 323.9f)); // its bottom right
        Assert.Equal(-1, ThingsGrid.HitTest(l, 761f, 300f)); // the gap after it
        Assert.Equal(-1, ThingsGrid.HitTest(l, 737f, 325f)); // the gap under it
        Assert.Equal(11, ThingsGrid.HitTest(l, 737f + 50f, 301f + 100f)); // the twelfth: the third row's second
        Assert.Equal(-1, ThingsGrid.HitTest(l, 737f + 100f, 301f + 100f)); // past the last thing: an empty place
        Assert.Equal(-1, ThingsGrid.HitTest(l, 710f, 300f)); // left of the cells
        Assert.Equal(-1, ThingsGrid.HitTest(l, 737f, 260f)); // the header
        Assert.Equal(-1, ThingsGrid.HitTest(l, 737f, 450f)); // the footer
        Assert.Equal(-1, ThingsGrid.HitTest(l, 990f, 300f)); // right of the panel
        // scrolled a row down, the first cell shows the sixth thing
        ThingsGridLayout down = ThingsGrid.Layout(30, 1, 1280f, 720f, 1f);
        Assert.Equal(5, ThingsGrid.HitTest(down, Middle(down.CellAt(0)).X, Middle(down.CellAt(0)).Y));
        Assert.Equal(24, ThingsGrid.HitTest(down, Middle(down.CellAt(19)).X, Middle(down.CellAt(19)).Y));
    }

    [Fact]
    public void TheScrollIsKeptBetweenTheFirstRowAndTheLastFourRows()
    {
        Assert.Equal(6, ThingsGrid.TotalRows(30));
        Assert.Equal(0, ThingsGrid.ClampTop(-3, 30));
        Assert.Equal(2, ThingsGrid.ClampTop(9, 30));
        Assert.Equal(1, ThingsGrid.Scrolled(0, 1, 30));
        Assert.Equal(2, ThingsGrid.Scrolled(2, 1, 30));
        Assert.Equal(0, ThingsGrid.Scrolled(1, -5, 30));
        Assert.Equal(0, ThingsGrid.Scrolled(0, 1, 20)); // four rows or fewer: nothing to scroll
        Assert.Equal(0, ThingsGrid.Scrolled(0, 1, 0));
        Assert.Equal(2, ThingsGrid.Layout(30, 99, 1280f, 720f, 1f).Top); // the layout keeps it too
    }

    [Fact]
    public void TheNumberKeysClickTheFirstNineVisibleCells()
    {
        ThingsGridLayout l = ThingsGrid.Layout(12, 0, 1280f, 720f, 1f);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, Enumerable.Range(1, 9).Select(n => ThingsGrid.KeyItem(l, n)));
        Assert.Equal(-1, ThingsGrid.KeyItem(l, 0));
        Assert.Equal(-1, ThingsGrid.KeyItem(l, 10));
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 0, 0 }, Enumerable.Range(0, 11).Select(ThingsGrid.NumberOf));
        // fewer things than keys: the keys past them click nothing
        ThingsGridLayout few = ThingsGrid.Layout(7, 0, 1280f, 720f, 1f);
        Assert.Equal((6, -1, -1), (ThingsGrid.KeyItem(few, 7), ThingsGrid.KeyItem(few, 8), ThingsGrid.KeyItem(few, 9)));
        // scrolled two rows down: the keys follow the visible cells
        ThingsGridLayout down = ThingsGrid.Layout(40, 2, 1280f, 720f, 1f);
        Assert.Equal((10, 18), (ThingsGrid.KeyItem(down, 1), ThingsGrid.KeyItem(down, 9)));
    }

    [Fact]
    public void ItListsAtMostSixtyFourThings()
    {
        ThingsGridLayout l = ThingsGrid.Layout(500, 99, 1280f, 720f, 1f);
        Assert.Equal((64, 13, 9), (l.Count, ThingsGrid.TotalRows(500), l.Top));
        Assert.Equal(63, ThingsGrid.HitTest(l, Middle(l.CellAt(18)).X, Middle(l.CellAt(18)).Y)); // the last row holds four
        Assert.Equal(-1, ThingsGrid.HitTest(l, Middle(l.CellAt(19)).X, Middle(l.CellAt(19)).Y));
        Assert.Equal(ThingsGrid.MaxItems, UiTokens.StorageMaxCells);
    }

    [Fact]
    public void ItStaysOpenOnThePilesTileAndNextToItOnly()
    {
        Assert.True(ThingsGrid.InReach(5, 5, 1, 5, 5, 1)); // on it
        Assert.True(ThingsGrid.InReach(4, 6, 1, 5, 5, 1)); // a diagonal neighbour
        Assert.True(ThingsGrid.InReach(6, 5, 1, 5, 5, 1));
        Assert.False(ThingsGrid.InReach(7, 5, 1, 5, 5, 1)); // two away
        Assert.False(ThingsGrid.InReach(5, 3, 1, 5, 5, 1));
        Assert.False(ThingsGrid.InReach(5, 5, 2, 5, 5, 1)); // another level
    }

    [Fact]
    public void TheNearbyPanelShowsTheRowsItsItemsFillThatTheRoomHoldsAtLeastOne()
    {
        Assert.Equal(1, ThingsGrid.NearbyRows(0, 11, 1000f, 48f, 0f)); // nothing nearby: the one empty cell's row
        Assert.Equal(1, ThingsGrid.NearbyRows(11, 11, 1000f, 48f, 0f));
        Assert.Equal(2, ThingsGrid.NearbyRows(12, 11, 1000f, 48f, 0f));
        Assert.Equal(6, ThingsGrid.NearbyRows(500, 11, 1000f, 48f, 0f)); // the cap of 64: six rows of eleven
        Assert.Equal(3, ThingsGrid.NearbyRows(64, 11, 150f, 48f, 0f)); // the room stops it: 3 rows of 48 in 150
        Assert.Equal(2, ThingsGrid.NearbyRows(64, 11, 150f, 48f, 30f)); // with gaps: 48 + 30 + 48 in 150, not a third
        Assert.Equal(1, ThingsGrid.NearbyRows(64, 11, 10f, 48f, 0f)); // no room: still one
        Assert.Equal(1, ThingsGrid.NearbyRows(64, 11, -50f, 48f, 0f));
    }

    [Fact]
    public void LayingTheGridOutEachFrameAllocatesNothing()
    {
        // GameScene.ThingsHere lays the panel out every frame it is open (ThingsGrid.Layout, WheelSizes.For, RadialWheel.Margins)
        ThingsGrid.Layout(12, 0, 1920f, 1080f, 1f); // warm-up: the wheel's margins worked out once, the code compiled
        long before = GC.GetAllocatedBytesForCurrentThread();
        float panels = 0f;
        for (int i = 0; i < 1000; i++)
            panels += ThingsGrid.Layout(1 + i % ThingsGrid.MaxItems, i % 7, 1280f + i, 720f + i % 400, 0.5f + i % 31 * 0.05f).Panel.Width;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(panels > 0f);
        Assert.Equal(0L, allocated);
    }
}
