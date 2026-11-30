using System.Collections.Generic;
using System.Linq;
using Anomaly.Client.Shared;
using Anomaly.Protocol;

namespace Anomaly.Server.Tests.Client.Play;

/// <summary>DV780: the hands' row with the hands together and with tg's worn storage slots at its ends (<see cref="LiveHud.Hands"/>).</summary>
public class HandsRowTests
{
    private static readonly (int W, int H)[] Screens = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3840, 2160) };
    private static readonly float[] HudScales = { 1f, 1.5f, 2f, 3f };
    private static readonly float[] BarScales = { 0.5f, 1f, 1.25f, 2f };

    private static IEnumerable<HudMetrics> AllMetrics()
        => from s in Screens from u in HudScales from b in BarScales select new HudMetrics(s.W, s.H, u) { BarScale = b };

    private static readonly uint[] StorageSlots = LiveHud.StorageLeft.Concat(LiveHud.StorageRight).ToArray();

    private static List<HudRect> Pieces(in HandsLayout row)
    {
        var pieces = new List<HudRect> { row.Left, row.Right };
        for (int cell = 1; cell <= HotbarMessage.CellCount; cell++)
            pieces.Add(LiveHud.BarCell(row, cell));
        foreach (uint slot in StorageSlots)
        {
            HudRect cell = LiveHud.RowStorageCell(row, slot);
            if (cell.Width > 0f)
                pieces.Add(cell);
        }
        return pieces;
    }

    private static bool Over(HudRect a, HudRect b) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    // upstream's row as 1.19.0 lays it out (LiveHud.Row before the options): the bar centred at the bottom at the bottom row's unit, a hand box
    // either side of it, each at the active or the inactive size
    private static (HudRect Left, HudRect Right, HudRect Hotbar) UpstreamRow(in HudMetrics metrics, bool leftActive, bool rightActive)
    {
        float k = LiveHud.BandUnit(metrics);
        float bottom = MathF.Round(metrics.Height - UiTokens.HotbarMargin * k);
        float slot = MathF.Round(UiTokens.HotbarSlot * k), width = MathF.Round(UiTokens.HotbarWidth * k);
        var hotbar = new HudRect(MathF.Round((metrics.Width - width) / 2f), bottom - slot, width, slot);
        float active = MathF.Round(UiTokens.HandActive * k), other = MathF.Round(UiTokens.HandInactive * k), handGap = MathF.Round(UiTokens.HandGap * k);
        float leftSide = leftActive ? active : other, rightSide = rightActive ? active : other;
        return (new HudRect(hotbar.Left - handGap - leftSide, bottom - leftSide, leftSide, leftSide), new HudRect(hotbar.Right + handGap, bottom - rightSide, rightSide, rightSide), hotbar);
    }

    // the options off (Split, no storage slots, the defaults) draw upstream's row exactly; upstream's own layout tests (LiveHudTests, HudScaleTests,
    // TabInventoryTests, ChatPlaceTests) pin the default row too
    [Fact]
    public void TheOptionsOffDrawUpstreamsRow()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach ((bool l, bool r) in new[] { (true, false), (false, true), (false, false) })
            {
                HandsLayout split = LiveHud.Hands(metrics, l, r, arrangement: HandsArrangement.Split, storageEnds: false);
                Assert.Equal(UpstreamRow(metrics, l, r), (split.Left, split.Right, split.Hotbar));
                Assert.Equal(LiveHud.BandUnit(metrics), split.Unit);
                Assert.Equal(split, LiveHud.Hands(metrics, l, r));
                Assert.Equal(0, split.SplitAt);
                Assert.False(split.StorageEnds);
                Assert.All(StorageSlots, slot => Assert.Equal(default, LiveHud.RowStorageCell(split, slot)));
            }
        }
    }

    // no arrangement reaches past upstream's row on either side, so the chat, the bottom-right group and the hint strip keep their places
    [Fact]
    public void EveryArrangementStaysWithinUpstreamsReach()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            HandsLayout upstream = LiveHud.Hands(metrics, true, true);
            float left = upstream.Left.Left, right = upstream.Right.Right, top = Math.Min(upstream.Left.Top, upstream.Right.Top);
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                foreach (bool storage in new[] { false, true })
                {
                    foreach ((bool l, bool r) in new[] { (true, false), (false, true) })
                    {
                        HandsLayout row = LiveHud.Hands(metrics, l, r, arrangement: arrangement, storageEnds: storage);
                        foreach (HudRect piece in Pieces(row))
                        {
                            Assert.True(piece.Left >= left && piece.Right <= right, $"{metrics} {arrangement} {storage}: {piece} outside {left}..{right}");
                            Assert.True(piece.Top >= top && piece.Bottom <= metrics.Height, $"{metrics} {arrangement} {storage}: {piece} above {top}");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void NoPieceOfTheRowCoversAnother()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                foreach (bool storage in new[] { false, true })
                {
                    List<HudRect> pieces = Pieces(LiveHud.Hands(metrics, true, false, arrangement: arrangement, storageEnds: storage));
                    Assert.Equal(storage ? 2 + HotbarMessage.CellCount + StorageSlots.Length : 2 + HotbarMessage.CellCount, pieces.Count);
                    for (int i = 0; i < pieces.Count; i++)
                        for (int j = i + 1; j < pieces.Count; j++)
                            Assert.False(Over(pieces[i], pieces[j]), $"{metrics} {arrangement} {storage}: {pieces[i]} over {pieces[j]}");
                }
            }
        }
    }

    // together: the boxes side by side on the screen's middle, the belt's first five cells left of them and the rest right, read left to right
    [Fact]
    public void TogetherPutsTheBoxesInTheMiddleWithTheBarRoundThem()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            HandsLayout row = LiveHud.Hands(metrics, true, false, arrangement: HandsArrangement.Together);
            Assert.True(row.Left.Right < row.Right.Left);
            Assert.InRange((row.Left.Right + row.Right.Left) / 2f, metrics.Width / 2f - 1f, metrics.Width / 2f + 1f);
            for (int cell = 1; cell <= HotbarMessage.CellCount; cell++)
            {
                HudRect rect = LiveHud.BarCell(row, cell);
                if (cell <= LiveHud.TogetherCellsLeft)
                    Assert.True(rect.Right <= row.Left.Left, $"{metrics}: cell {cell} {rect} not left of {row.Left}");
                else
                    Assert.True(rect.Left >= row.Right.Right, $"{metrics}: cell {cell} {rect} not right of {row.Right}");
                if (cell > 1)
                    Assert.True(rect.Left >= LiveHud.BarCell(row, cell - 1).Right);
            }
        }
    }

    // a swap moves neither the bar's cells, the storage slots nor the boxes' facing edges
    [Fact]
    public void ASwapMovesNothingButTheBoxSizes()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                HandsLayout a = LiveHud.Hands(metrics, true, false, arrangement: arrangement, storageEnds: true);
                HandsLayout b = LiveHud.Hands(metrics, false, true, arrangement: arrangement, storageEnds: true);
                for (int cell = 1; cell <= HotbarMessage.CellCount; cell++)
                    Assert.Equal(LiveHud.BarCell(a, cell), LiveHud.BarCell(b, cell));
                Assert.All(StorageSlots, slot => Assert.Equal(LiveHud.RowStorageCell(a, slot), LiveHud.RowStorageCell(b, slot)));
                Assert.Equal(arrangement == HandsArrangement.Together ? a.Left.Right : a.Right.Left, arrangement == HandsArrangement.Together ? b.Left.Right : b.Right.Left);
            }
        }
    }

    // the backpack and the belt at the left end, the suit storage at the right end, all on the bar's bottom line at the bar's cell size
    [Fact]
    public void TheStorageSlotsStandAtTheRowsEnds()
    {
        foreach (HudMetrics metrics in AllMetrics())
        {
            foreach (HandsArrangement arrangement in Enum.GetValues<HandsArrangement>())
            {
                HandsLayout row = LiveHud.Hands(metrics, true, false, arrangement: arrangement, storageEnds: true);
                List<HudRect> rest = Pieces(row with { StorageEnds = false });
                float leftmost = rest.Min(p => p.Left), rightmost = rest.Max(p => p.Right), side = LiveHud.BarCell(row, 1).Width;
                foreach (uint slot in LiveHud.StorageLeft)
                    Assert.True(LiveHud.RowStorageCell(row, slot).Right <= leftmost, $"{metrics} {arrangement}: slot {slot}");
                foreach (uint slot in LiveHud.StorageRight)
                    Assert.True(LiveHud.RowStorageCell(row, slot).Left >= rightmost, $"{metrics} {arrangement}: slot {slot}");
                Assert.All(StorageSlots, slot =>
                {
                    HudRect cell = LiveHud.RowStorageCell(row, slot);
                    Assert.Equal(side, cell.Width);
                    Assert.Equal(row.Hotbar.Bottom, cell.Bottom);
                });
                Assert.Equal(default, LiveHud.RowStorageCell(row, 1u << 15)); // a pocket is the bar's own cell
            }
        }
    }

    [Fact]
    public void TheOptionsRoundTripAndRefuseOtherValues()
    {
        var errors = new List<string>();
        PlayOptions options = PlayOptions.Parse("hud.hands=together\nhud.storage_slots=on\n", errors);
        Assert.Empty(errors);
        Assert.Equal(HandsArrangement.Together, options.Hud.Hands);
        Assert.True(options.Hud.StorageSlots);
        PlayOptions back = PlayOptions.Parse(options.ToText(), errors);
        Assert.Empty(errors);
        Assert.Equal(options.ToText(), back.ToText());
        PlayOptions.Parse("hud.hands=both\nhud.storage_slots=yes\n", errors);
        Assert.Equal(2, errors.Count);
    }
}
