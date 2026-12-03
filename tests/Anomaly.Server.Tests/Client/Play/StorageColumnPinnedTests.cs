using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>
/// ui-overhaul.md section 12, slice 4C-2: the right column with the other container's panel pinned at its bottom and the Nearby strip under it: where
/// they are at the reference size, the pinned panel's half-height cap and its own scroll, the own storages giving way first on a short column, the
/// strip's scroll and its empty cell, which part the wheel scrolls, and a fuzz over column sizes and entry counts (no throw, no overlap, all inside).
/// </summary>
public class StorageColumnPinnedTests
{
    private static readonly HudRect Column = new(1237, 141, 575, 843); // the reference column (StorageColumnTests): 1920 x 1080 at 100 %

    private static HudRect R(float x, float y, float w, float h) => new(x, y, w, h);

    private static HudRect[] Row(float left, float top, int count) => Enumerable.Range(0, count).Select(i => R(left + 48 * i, top, 48, 48)).ToArray();

    private static bool Overlaps(HudRect a, HudRect b) => a.Width > 0 && a.Height > 0 && b.Width > 0 && b.Height > 0 && a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static bool Inside(HudRect inner, HudRect outer) => inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;

    private static bool Whole(HudRect r) => r.Left == MathF.Round(r.Left) && r.Top == MathF.Round(r.Top) && r.Width == MathF.Round(r.Width) && r.Height == MathF.Round(r.Height);

    private static CarriedStorage Box(int slots, int items, long id = 900)
        => StorageColumnTests.Storage(id, StoragePlace.Other, "box", slots, items, slots * 2, Enumerable.Range(1, items).Select(i => StorageColumnTests.Item(id + i)));

    // the carried storages of StorageColumnTests.Carried (a backpack of 21, a pocket box of 7, a locked box) and the other container
    private static List<StoragePanel> With(CarriedStorage other, List<StoragePanel> own = null)
    {
        (List<CarriedStorage> s, HotbarModel bar) = StorageColumnTests.Carried(7, 3);
        List<StoragePanel> panels = own != null ? new List<StoragePanel>(own) : StorageColumn.Panels(s, StorageColumn.BeltOnBar(bar));
        if (other != null)
            panels.Add(StorageColumn.Panels(new List<CarriedStorage> { other }, null)[0]);
        return panels;
    }

    private static List<HudDrawn> DrawnOf(StorageColumnLayout l)
    {
        var d = new List<HudDrawn>();
        StorageColumn.Drawn(l, d);
        return d;
    }

    [Fact]
    public void AtTheReferenceSizeTheStripIsAtTheBottomThePinnedPanelOverItAndTheLineOverThat()
    {
        List<StoragePanel> panels = With(Box(7, 2));
        StorageColumnLayout l = StorageColumn.Layout(Column, 48f, 1f, panels, 0f, nearby: 3);
        // the Nearby panel (ui-overhaul.md 18): a backing as wide as the column, 136 tall at its bottom (984): its header's line (36) 4 inside it, one
        // row of 48 under it, its footer's line (36) under that
        NearbyStripRects strip = l.Strip;
        Assert.Equal(R(1237, 848, 575, 136), strip.Backing);
        Assert.Equal(R(1241, 852, 567, 36), strip.Title);
        Assert.Equal(R(1241, 892, 567, 48), strip.Clip);
        Assert.Equal(R(1241, 944, 567, 36), strip.Footer);
        Assert.Equal(Row(1241, 892, 3), strip.Cells);
        Assert.Equal((0f, 0f, 1, 48f), (strip.Scroll, strip.MaxScroll, strip.Rows, strip.RowStep));
        Assert.Equal(default, strip.Thumb);
        // the box (seven slots, one row) pinned 8 over it, as a carried storage's panel is drawn: its header and one row of seven cells
        Assert.Equal(panels.Count - 1, l.Pinned);
        StoragePanelRects box = l.Panels[l.Pinned];
        Assert.Equal(R(1237, 744, 575, 96), box.Backing);
        Assert.Equal(R(1241, 748, 567, 36), box.Header);
        Assert.Equal(R(1241, 748, 36, 36), box.Picture);
        Assert.Equal(R(1241, 788, 567, 48), l.PinnedClip);
        Assert.Equal(Row(1241, 788, 7), box.Cells);
        Assert.Equal(0f, l.PinnedMax);
        // the line, 1 thick, in the middle of the gap of 8 over it; the own storages above it, from the column's top, as before
        Assert.Equal(R(1237, 739, 575, 1), l.Line);
        Assert.Equal(R(1237, 141, 575, 595), l.Column);
        Assert.Equal(R(1237, 141, 575, 144), l.Panels[0].Backing);
        Assert.Equal(Column, l.Whole);
        // what the HUD pick gets: the box's backing and cells under its panel's ids, the strip's backing and cells under the strip's
        List<HudDrawn> drawn = DrawnOf(l);
        Assert.Equal(box.Backing, drawn.Single(d => d.EntryId == StorageColumn.PanelId(l.Pinned)).Rect);
        Assert.Equal(box.Cells[6], drawn.Single(d => d.EntryId == StorageColumn.CellId(l.Pinned, 6)).Rect);
        Assert.Equal(strip.Backing, drawn.Single(d => d.EntryId == StorageColumn.StripId).Rect);
        Assert.Equal(strip.Cells[2], drawn.Single(d => d.EntryId == StorageColumn.StripCellId(2)).Rect);
        // with no other container the line stands over the Nearby panel (one row: nothing nearby); with neither the column is as slice 4B-2 made it
        StorageColumnLayout plain = StorageColumn.Layout(Column, 48f, 1f, With(null), 0f, nearby: 0);
        Assert.Equal(-1, plain.Pinned);
        Assert.Equal(R(1237, 843, 575, 1), plain.Line);
        Assert.Equal(R(1237, 141, 575, 699), plain.Column);
        StorageColumnLayout before = StorageColumn.Layout(Column, 48f, 1f, With(null), 0f);
        Assert.Null(before.Strip);
        Assert.Equal(Column, before.Column);
        Assert.Equal(default, before.Line);
    }

    [Fact]
    public void ThePinnedPanelTakesAtMostHalfTheHeightOverTheStripAndScrollsItsRowsUnderItsHeader()
    {
        // a column 700 tall (141 to 841) and a bag of 64 slots: six rows of eleven (288 of grid, 336 of panel) are more than half of the 556 over the
        // Nearby panel (one row, 136 tall from 705): 278
        var column = new HudRect(1237, 141, 575, 700);
        List<StoragePanel> panels = With(Box(64, 40));
        StorageColumnLayout top = StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 0);
        StoragePanelRects bag = top.Panels[top.Pinned];
        Assert.Equal(R(1237, 705 - 8 - 278, 575, 278), bag.Backing);
        Assert.Equal(R(1241, 463, 567, 230), top.PinnedClip); // under the header (423 to 459) and its gap, 4 inside the backing's bottom
        Assert.Equal(288f - 230f, top.PinnedMax);
        Assert.Equal(top.PinnedClip.Top, bag.Cells[0].Top);
        // scrolled to its end: the last row ends at the clip's bottom, the header stays; the pick gets each cell only on its part inside the clip
        StorageColumnLayout end = StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 0, otherScroll: float.MaxValue);
        StoragePanelRects scrolled = end.Panels[end.Pinned];
        Assert.Equal(end.PinnedMax, end.PinnedScroll);
        Assert.Equal(end.PinnedClip.Bottom, scrolled.Cells[^1].Bottom);
        Assert.Equal(bag.Header, scrolled.Header);
        Assert.Equal(bag.Cells[0].Top - end.PinnedMax, scrolled.Cells[0].Top);
        List<HudDrawn> drawn = DrawnOf(end);
        Assert.DoesNotContain(drawn, d => d.EntryId == StorageColumn.CellId(end.Pinned, 0)); // the first row moved wholly out
        HudDrawn second = drawn.Single(d => d.EntryId == StorageColumn.CellId(end.Pinned, 11));
        Assert.Equal(R(1241, 463, 48, 96 - 58), second.Rect);
        Assert.All(Enumerable.Range(0, 64).Select(c => StorageColumn.CellId(end.Pinned, c)),
            id => Assert.All(drawn.Where(d => d.EntryId == id), d => Assert.True(Inside(d.Rect, end.PinnedClip), $"{id} at {d.Rect}")));
        // the scroll kept between its ends; the wheel's step is a row
        Assert.Equal(0f, StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 0, otherScroll: -30f).PinnedScroll);
        Assert.Equal(48f, StorageColumn.Scrolled(0f, 1, 1f, top.PinnedMax));
        // the own storages keep the rest above it
        Assert.Equal(R(1237, 141, 575, 419 - 8 - 141), top.Column);
    }

    [Fact]
    public void OnAShortColumnTheOwnStoragesGiveWayFirstThenThePinnedPanelAndAColumnTooShortForTheStripPlacesNothing()
    {
        List<StoragePanel> panels = With(Box(64, 40), StorageColumnTests.Many());
        // 300 tall: 156 over the Nearby panel (136); half (78) would leave the own storages 70, less than their first header and row (96 and the gap):
        // the pinned panel keeps its header and one row (96) and the own storages get what is left
        StorageColumnLayout l = StorageColumn.Layout(R(1237, 141, 575, 300), 48f, 1f, panels, 0f, nearby: 2);
        Assert.Equal(96f, l.Panels[l.Pinned].Backing.Height);
        Assert.Equal(52f, l.Column.Height);
        Assert.True(l.MaxScroll > 0f);
        // 240 tall: 96 over the Nearby panel, all of it the pinned panel's (its header and one row of six, which scrolls); the own storages none
        l = StorageColumn.Layout(R(1237, 141, 575, 240), 48f, 1f, panels, 0f, nearby: 2);
        Assert.Equal(96f, l.Panels[l.Pinned].Backing.Height);
        Assert.Equal(0f, l.Column.Height);
        Assert.Equal(default, l.Line);
        Assert.True(l.PinnedMax > 0f);
        Assert.DoesNotContain(DrawnOf(l), d => StorageColumn.Decode(d.EntryId, out int p, out _) && p != l.Pinned);
        // 140 tall: the Nearby panel alone; the pinned panel has no room even for its header, the own storages none
        l = StorageColumn.Layout(R(1237, 141, 575, 140), 48f, 1f, panels, 0f, nearby: 2);
        Assert.NotNull(l.Strip);
        Assert.Equal(-1, l.Pinned);
        Assert.DoesNotContain(DrawnOf(l), d => StorageColumn.Decode(d.EntryId, out _, out _));
        // 135 tall: too short for the Nearby panel's header, a row and its footer: nothing
        l = StorageColumn.Layout(R(1237, 141, 575, 135), 48f, 1f, panels, 0f, nearby: 2);
        Assert.Null(l.Strip);
        Assert.Empty(l.Panels);
        Assert.Empty(DrawnOf(l));
    }

    [Fact]
    public void TheNearbyPanelGrowsUpwardARowAtATimeWhileThereIsRoom()
    {
        // ui-overhaul.md 18: no storage over it: twenty items are two rows of eleven, all shown (88 of header, footer and paddings, 96 of rows)
        StorageColumnLayout l = StorageColumn.Layout(Column, 48f, 1f, new List<StoragePanel>(), 0f, nearby: 20);
        NearbyStripRects strip = l.Strip;
        Assert.Equal(R(1237, 984 - 184, 575, 184), strip.Backing);
        Assert.Equal(R(1241, 844, 567, 96), strip.Clip);
        Assert.Equal(R(1241, 944, 567, 36), strip.Footer);
        Assert.Equal((2, 0f), (strip.Rows, strip.MaxScroll));
        Assert.Equal(R(1241 + 48 * 10, 844, 48, 48), strip.Cells[10]); // the eleventh closes the first row, the twelfth starts the second
        Assert.Equal(R(1241, 892, 48, 48), strip.Cells[11]);
        Assert.Equal(default, strip.Thumb);
        // sixty-four (the cap) are six rows, still room: all shown; more items are not listed
        StorageColumnLayout full = StorageColumn.Layout(Column, 48f, 1f, new List<StoragePanel>(), 0f, nearby: 500);
        Assert.Equal((6, 0f, NearbyItems.MaxItems), (full.Strip.Rows, full.Strip.MaxScroll, full.Strip.Cells.Length));
        Assert.Equal(88f + 6 * 48f, full.Strip.Backing.Height);
        // nothing nearby: its title and one empty cell, the drop target, one row
        StorageColumnLayout empty = StorageColumn.Layout(Column, 48f, 1f, With(null), 0f, nearby: 0);
        Assert.Equal(Row(1241, 892, 1), empty.Strip.Cells);
        Assert.Equal((1, 0f), (empty.Strip.Rows, empty.Strip.MaxScroll));
        // with no storage at all the strip still stands (the column is the human HUD's under Tab)
        StorageColumnLayout bare = StorageColumn.Layout(Column, 48f, 1f, new List<StoragePanel>(), 0f, nearby: 0);
        Assert.NotNull(bare.Strip);
        Assert.False(bare.HasOwn);
        Assert.Equal(default, bare.Line);
    }

    [Fact]
    public void TheNearbyPanelStopsGrowingAtTheStorageOverItAndScrollsItsRowsByWholeRows()
    {
        // the carried storages (a backpack, a box and a locked box) keep their place from the column's top; sixty-four items want six rows: the
        // panel in a column 600 tall (141 to 741) grows until another row would reach into the gap over the storages' last panel (ending at 441):
        // 292 less its header, footer and paddings (88) hold four rows; it scrolls the other two
        var column = R(1237, 141, 575, 600);
        List<StoragePanel> panels = With(null);
        StorageColumnLayout l = StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 64);
        StorageColumnLayout before = StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 0);
        NearbyStripRects strip = l.Strip;
        float lastOwn = l.Panels[^1].Backing.Bottom;
        Assert.Equal(before.Panels.Select(p => p.Backing), l.Panels.Select(p => p.Backing)); // the storages keep their place
        Assert.True(strip.Backing.Top >= lastOwn + 8f, $"{strip.Backing} over the storages' last panel ending at {lastOwn}");
        Assert.True(strip.Backing.Top - strip.RowStep < lastOwn + 8f, "one more row would have fit");
        Assert.Equal((4, 441f), (strip.Rows, lastOwn));
        Assert.Equal((6 - strip.Rows) * 48f, strip.MaxScroll);
        Assert.True(l.Line.Top >= lastOwn && l.Line.Bottom <= strip.Backing.Top, $"the line {l.Line} between them");
        Assert.True(l.Column.Bottom <= strip.Backing.Top);
        // a scroll bar's thumb in the backing's right padding, beside the cells, at the top; the wheel moves the rows a row a step
        Assert.True(strip.Thumb.Height > 0f && strip.Thumb.Left >= strip.Clip.Right && strip.Thumb.Right <= strip.Backing.Right && strip.Thumb.Top == strip.Clip.Top);
        Assert.Equal(48f, strip.Scrolled(1));
        Assert.Equal(0f, strip.Scrolled(-1));
        Assert.Equal(strip.MaxScroll, strip.Scrolled(50));
        StorageColumnLayout end = StorageColumn.Layout(column, 48f, 1f, panels, 0f, nearby: 64, nearbyScroll: float.MaxValue);
        Assert.Equal(end.Strip.MaxScroll, end.Strip.Scroll);
        Assert.Equal(end.Strip.Clip.Bottom, end.Strip.Cells[^1].Bottom); // the last row ends at the rows' bottom
        Assert.Equal(end.Strip.Clip.Bottom, end.Strip.Thumb.Bottom);
        List<HudDrawn> drawn = DrawnOf(end);
        Assert.All(drawn.Where(d => StorageColumn.DecodeStrip(d.EntryId, out int c) && c >= 0), d => Assert.True(Inside(d.Rect, end.Strip.Clip), $"{d.Rect}"));
        Assert.DoesNotContain(drawn, d => d.EntryId == StorageColumn.StripCellId(0)); // the first row moved wholly out

        // the pinned other container sits on it: no growth, one row that scrolls
        StorageColumnLayout pinned = StorageColumn.Layout(Column, 48f, 1f, With(Box(7, 2)), 0f, nearby: 64);
        Assert.Equal((1, 5 * 48f, 136f), (pinned.Strip.Rows, pinned.Strip.MaxScroll, pinned.Strip.Backing.Height));
        Assert.Equal(pinned.Panels[pinned.Pinned].Backing.Bottom + 8f, pinned.Strip.Backing.Top);
        // own storages that scroll fill their area: no growth either
        StorageColumnLayout many = StorageColumn.Layout(Column, 48f, 1f, StorageColumnTests.Many(), 0f, nearby: 64);
        Assert.True(many.MaxScroll > 0f);
        Assert.Equal(1, many.Strip.Rows);
        // and a column with no room at all over its one row keeps that row (at least one)
        StorageColumnLayout tight = StorageColumn.Layout(R(1237, 141, 575, 136), 48f, 1f, new List<StoragePanel>(), 0f, nearby: 64);
        Assert.Equal((1, 5 * 48f), (tight.Strip.Rows, tight.Strip.MaxScroll));
    }

    [Fact]
    public void TheWheelScrollsThePartOfTheColumnItIsOver()
    {
        StorageColumnLayout l = StorageColumn.Layout(Column, 48f, 1f, With(Box(64, 40), StorageColumnTests.Many()), 0f, nearby: 30);
        Assert.Equal(ColumnArea.Own, StorageColumn.AreaAt(l, 1300, 200));
        Assert.Equal(ColumnArea.Other, StorageColumn.AreaAt(l, 1300, l.Panels[l.Pinned].Backing.Top + 1));
        Assert.Equal(ColumnArea.Nearby, StorageColumn.AreaAt(l, 1300, 950));
        Assert.Equal(ColumnArea.None, StorageColumn.AreaAt(l, 1300, l.Line.Top)); // the gap with the line
        Assert.Equal(ColumnArea.None, StorageColumn.AreaAt(l, 1000, 500)); // left of the column
        Assert.Equal(ColumnArea.None, StorageColumn.AreaAt(StorageColumnLayout.None, 1300, 200));
        // no own storages: their empty area is not the wheel's
        StorageColumnLayout bare = StorageColumn.Layout(Column, 48f, 1f, new List<StoragePanel>(), 0f, nearby: 0);
        Assert.Equal(ColumnArea.None, StorageColumn.AreaAt(bare, 1300, 200));
    }

    public static IEnumerable<object[]> Configs()
    {
        foreach (string own in new[] { "none", "carried", "many" })
            foreach (int other in new[] { -1, 0, 7, 64 })
                foreach (int nearby in new[] { -1, 0, 3, 64, 200 })
                    yield return new object[] { own, other, nearby };
    }

    [Theory]
    [MemberData(nameof(Configs))]
    public void AtAnySizeNothingThrowsNothingOverlapsAndEverythingIsInsideTheColumn(string own, int otherSlots, int nearby)
    {
        List<StoragePanel> ownPanels = own switch { "none" => new List<StoragePanel>(), "many" => StorageColumnTests.Many(), _ => null };
        List<StoragePanel> panels = With(otherSlots < 0 ? null : Box(otherSlots, Math.Min(otherSlots, 5)), ownPanels);
        bool pinnedWanted = otherSlots >= 0;
        IEnumerable<int> widths = Enumerable.Range(0, 21).Select(i => i * 3).Concat(Enumerable.Range(0, 28).Select(i => 61 + i * 23));
        IEnumerable<int> heights = Enumerable.Range(0, 66).Select(i => i * 2).Concat(Enumerable.Range(0, 31).Select(i => 131 + i * 29));
        foreach ((float cell, float unit) in new[] { (48f, 1f), (60f, 1.25f), (144f, 3f) })
        {
            foreach (int width in widths)
            {
                foreach (int height in heights)
                {
                    var column = new HudRect(1237, 141, width, height);
                    float scroll = (width * 7 + height) % 3 == 0 ? float.MaxValue : 37f;
                    StorageColumnLayout l = StorageColumn.Layout(column, cell, unit, panels, scroll, nearby, scroll, scroll);
                    string at = $"{width}x{height} at {unit}";
                    Assert.True(l.Panels.Length == 0 || l.Panels.Length == panels.Count, at);
                    Assert.True(l.Pinned == -1 || pinnedWanted && l.Pinned == panels.Count - 1, at);
                    Assert.InRange(l.Scroll, 0f, l.MaxScroll);
                    Assert.InRange(l.PinnedScroll, 0f, l.PinnedMax);
                    // the parts: the own storages' area (while they have panels), the line, the pinned panel, the strip: whole pixels, inside the
                    // column, none over another
                    var parts = new List<HudRect>();
                    if (l.HasOwn && l.Column.Height > 0f)
                        parts.Add(l.Column);
                    parts.Add(l.Line);
                    if (l.Pinned >= 0)
                        parts.Add(l.Panels[l.Pinned].Backing);
                    if (l.Strip != null)
                    {
                        Assert.True(nearby >= 0, at);
                        parts.Add(l.Strip.Backing);
                        Assert.InRange(l.Strip.Scroll, 0f, l.Strip.MaxScroll);
                        NearbyStripRects s = l.Strip;
                        Assert.True(Inside(s.Title, s.Backing) && Inside(s.Clip, s.Backing) && Inside(s.Footer, s.Backing), at);
                        Assert.True(!Overlaps(s.Title, s.Clip) && !Overlaps(s.Clip, s.Footer) && !Overlaps(s.Title, s.Footer) && Whole(s.Clip) && Whole(s.Footer), at);
                        Assert.Equal(Math.Max(1, Math.Min(nearby, NearbyItems.MaxItems)), s.Cells.Length);
                        Assert.Equal(column.Bottom, s.Backing.Bottom);
                        // ui-overhaul.md 18: at least one row, never more than its items fill; the rows it does not show scroll, a whole row a step
                        int perRow = s.Cells.Count(c => c.Top == s.Cells[0].Top);
                        int wanted = (s.Cells.Length + perRow - 1) / perRow;
                        Assert.InRange(s.Rows, 1, wanted);
                        Assert.Equal((wanted - s.Rows) * s.RowStep, s.MaxScroll);
                        Assert.Equal(s.Rows * s.RowStep - (s.RowStep - s.Cells[0].Height), s.Clip.Height);
                        Assert.True(s.MaxScroll == 0f ? s.Thumb.Height == 0f : Inside(s.Thumb, s.Backing) && s.Thumb.Left >= s.Clip.Right, at);
                        // it grows only while another row stays clear of what keeps its place over it: the pinned panel (no growth), own
                        // storages that scroll (none), the own storages' last panel and the gap under it, or the column's top
                        float between = MathF.Round(UiTokens.StoragePanelGap * unit), over = Math.Max(between, Math.Max(1f, MathF.Round(UiTokens.StorageLineWidth * unit)));
                        int ownCount = l.Panels.Length == 0 ? 0 : panels.Count > 0 && panels[^1].Place == StoragePlace.Other ? panels.Count - 1 : panels.Count;
                        float limit = l.Pinned >= 0 || l.MaxScroll > 0f ? float.PositiveInfinity
                            : ownCount > 0 ? l.Panels[ownCount - 1].Backing.Bottom + over : column.Top;
                        if (s.Rows > 1)
                            Assert.True(s.Backing.Top >= limit, $"{at}: Nearby grown to {s.Backing} over what ends at {limit}");
                        if (s.Rows < wanted && !float.IsPositiveInfinity(limit))
                            Assert.True(s.Backing.Top - s.RowStep < limit, $"{at}: Nearby {s.Backing} stopped with room for another row under {limit}");
                    }
                    for (int i = 0; i < parts.Count; i++)
                    {
                        if (parts[i].Width <= 0f || parts[i].Height <= 0f)
                            continue;
                        Assert.True(Whole(parts[i]) && Inside(parts[i], column), $"{at}: part {parts[i]}");
                        for (int j = 0; j < i; j++)
                            Assert.False(Overlaps(parts[i], parts[j]), $"{at}: {parts[i]} over {parts[j]}");
                    }
                    if (l.Pinned >= 0)
                    {
                        StoragePanelRects p = l.Panels[l.Pinned];
                        Assert.True(Inside(p.Header, p.Backing) && Inside(l.PinnedClip, p.Backing) && !Overlaps(p.Header, l.PinnedClip), at);
                        // at most half the height over the strip, unless that is less than its header and a row (the own storages give way)
                        float usable = (l.Strip?.Backing.Top ?? column.Bottom) - (l.Strip != null ? MathF.Round(UiTokens.StoragePanelGap * unit) : 0f) - column.Top;
                        float headerAndRow = l.PinnedClip.Top - p.Backing.Top + (p.Cells.Length > 0 ? p.Cells[0].Height : 0f) + Math.Max(1f, MathF.Round(UiTokens.StoragePanelPad * unit));
                        Assert.True(p.Backing.Height <= Math.Max(MathF.Floor(usable / 2f), headerAndRow), $"{at}: pinned {p.Backing} over {usable}");
                        Assert.True(p.Backing.Height <= usable, at);
                    }
                    // what the pick gets: whole pixels inside the column; the own panels' parts inside their area, the pinned cells inside its clip,
                    // the strip's cells inside its row
                    foreach (HudDrawn d in DrawnOf(l))
                    {
                        Assert.True(Whole(d.Rect) && Inside(d.Rect, column), $"{at}: {d.EntryId} at {d.Rect}");
                        if (StorageColumn.Decode(d.EntryId, out int panel, out int c))
                            Assert.True(Inside(d.Rect, panel == l.Pinned ? (c >= 0 ? l.PinnedClip : l.Panels[panel].Backing) : l.Column), $"{at}: {d.EntryId} at {d.Rect}");
                        else if (StorageColumn.DecodeStrip(d.EntryId, out c) && c >= 0)
                            Assert.True(Inside(d.Rect, l.Strip.Clip), $"{at}: strip cell at {d.Rect}");
                    }
                    Assert.All(l.Panels.SelectMany(p => p.Cells), c => Assert.True(c.Width >= UiTokens.TabCellMinPixels, $"{at}: {c}"));
                }
            }
        }
    }
}
